using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Jets: taxi, take off, fly the mission, come home, rearm.</summary>
public sealed class AirSystem(World w)
{
    private const float TaxiSpeed = 15,
        PatrolSeconds = 55,
        Gate = 150;

    // ----- bases ----------------------------------------------------------

    private readonly record struct Frame(Vector2 Pos, Vector2 F, Vector2 S, float Half, float Runway, float Stand, float Alt);

    private static Frame FrameOf(Entity b)
    {
        Vector2 f = b.Forward,
            s = new(-f.Y, f.X);
        return b.Def.IsBuilding
            ? new Frame(b.Pos, f, s, b.Def.SizeX * GameMap.Cell / 2 - 3, -b.Def.SizeY * GameMap.Cell * 0.3f, b.Def.SizeY * GameMap.Cell * 0.14f, b.Alt + 0.3f)
            : new Frame(b.Pos, f, s, b.Def.Radius * 1.7f, b.Def.Radius * -0.375f, b.Def.Radius * 0.28f, b.Def.Height * 0.52f);
    }

    public static Vector2 SlotPos(Entity b, int slot)
    {
        var fr = FrameOf(b);
        int n = b.Slots!.Length;
        // on an air base the control tower takes the right end of the apron
        return b.Def.IsBuilding
            ? fr.Pos + fr.F * (-fr.Half * 0.93f + fr.Half * 1.62f * (slot + 0.5f) / n) + fr.S * fr.Stand
            : fr.Pos + fr.F * (-fr.Half * 0.86f + fr.Half * 1.72f * (slot + 0.5f) / n) + fr.S * fr.Stand;
    }

    /// <summary>Middle of the stand, or of both stands, that this aircraft holds.</summary>
    private static Vector2 StandOf(Entity jet, Entity b)
    {
        int slot = jet.Air!.Slot,
            last = b.Def.IsBuilding ? Math.Min(slot + jet.Def.Stands, b.Slots!.Length) - 1 : slot;
        return (SlotPos(b, slot) + SlotPos(b, last)) / 2;
    }

    /// <summary>First free stand for this kind of aircraft or -1. Large ones start from the other end, so that pairs stay free, and never use a ship.</summary>
    public static int FreeStand(Entity b, EntityDef? d)
    {
        int need = d?.Stands ?? 1;
        if (need == 1)
            return Array.IndexOf(b.Slots!, 0);
        if (!b.Def.IsBuilding)
            return -1;
        for (int i = b.Slots!.Length - need; i >= 0; i--)
        {
            int k = 0;
            while (k < need && b.Slots[i + k] == 0)
                k++;
            if (k == need)
                return i;
        }
        return -1;
    }

    private static Vector2 RunwayStart(Entity b)
    {
        var fr = FrameOf(b);
        return fr.Pos - fr.F * fr.Half + fr.S * fr.Runway;
    }

    private static Vector2 RunwayEnd(Entity b)
    {
        var fr = FrameOf(b);
        return fr.Pos + fr.F * fr.Half + fr.S * fr.Runway;
    }

    public Entity? BaseWithRoom(int player, Vector2 near, EntityDef? d = null)
    {
        Entity? best = null;
        float dist = float.MaxValue;
        foreach (var b in w.Of(player))
        {
            if (b.Slots == null || b.Site != null || FreeStand(b, d) < 0)
                continue;
            float away = Vector2.Distance(b.Pos, near);
            if (away < dist)
            {
                dist = away;
                best = b;
            }
        }
        return best;
    }

    public int FreeSlots(int player) => w.Of(player).Where(b => b.Slots != null && b.Site == null).Sum(b => b.Slots!.Count(s => s == 0));

    public bool Assign(Entity jet, Entity b)
    {
        int i = FreeStand(b, jet.Def);
        if (i < 0)
            return false;
        for (int k = 0; k < jet.Def.Stands; k++)
            b.Slots![i + k] = jet.Id;
        jet.Air!.BaseId = b.Id;
        jet.Air.Slot = i;
        return true;
    }

    /// <summary>Puts a new aircraft on its stand.</summary>
    public void Park(Entity jet, Entity b)
    {
        if (!Assign(jet, b))
            return;
        jet.Pos = jet.PrevPos = StandOf(jet, b);
        jet.Facing = jet.PrevFacing = b.Facing - MathF.PI / 2;
        jet.Alt = jet.PrevAlt = FrameOf(b).Alt;
    }

    public void ReleaseSlot(Entity jet)
    {
        if (jet.Air is not { BaseId: not 0 } a || w.Get(a.BaseId) is not { Slots: { } slots })
            return;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] == jet.Id)
                slots[i] = 0;
    }

    public void OnBaseLost(Entity b)
    {
        foreach (int id in b.Slots!)
        {
            if (w.Get(id) is not { } jet)
                continue;
            jet.Air!.BaseId = 0;
            if (jet.Air.Phase is AirPhase.Parked or AirPhase.Taxi or AirPhase.TaxiIn or AirPhase.Landing)
                w.Kill(jet, quiet: true);
        }
    }

    // ----- orders ---------------------------------------------------------

    private static bool Flies(OrderKind k) =>
        k is OrderKind.Move or OrderKind.AttackMove or OrderKind.Attack or OrderKind.AttackGround or OrderKind.Strike or OrderKind.Guard;

    /// <summary>Parked, repaired enough and fully armed.</summary>
    public static bool Ready(Entity e) =>
        e.Air is { Phase: AirPhase.Parked, Rearm: <= 0 } && e.HealthShare > 0.35f && e.Weapons.All(s => s.Mount.Ammo == 0 || s.Ammo == s.Mount.Ammo);

    public void OnOrder(Entity e, Order o)
    {
        var a = e.Air!;
        a.PassDone = false;
        a.Timer = 0;
        a.DropsLeft = 0;
        if (o.Kind != OrderKind.Strike && a.StrikeWeapon != null && a.Phase == AirPhase.Parked)
        {
            a.StrikeWeapon = null;
            a.Loadout = "";
        }
        if (o.Kind is OrderKind.Idle or OrderKind.Hold or OrderKind.ReturnToBase && a.Phase == AirPhase.Flying)
            e.Order = new Order(OrderKind.ReturnToBase);
    }

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Air == null)
                continue;
            if (w.Tick < e.DisabledUntil)
            {
                if (e.IsAirborne && (e.Alt -= 9 * World.Dt) <= 3)
                    w.Kill(e);
                continue;
            }
            w.Combat.Cool(e);
            var a = e.Air;
            var b = w.Get(a.BaseId);
            switch (a.Phase)
            {
                case AirPhase.Parked:
                    Stand(e, a, b);
                    break;
                case AirPhase.Taxi:
                    Taxi(e, a, b);
                    break;
                case AirPhase.TakeOff:
                    TakeOff(e, a, b);
                    break;
                case AirPhase.Flying:
                    Mission(e, a, b);
                    break;
                case AirPhase.Approach:
                    Approach(e, a, b);
                    break;
                case AirPhase.Landing:
                    Land(e, a, b);
                    break;
                case AirPhase.TaxiIn:
                    TaxiIn(e, a, b);
                    break;
            }
            e.Turret = e.Facing;
        }
    }

    private void Stand(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        var fr = FrameOf(b);
        e.Pos = StandOf(e, b);
        e.Facing = b.Facing - MathF.PI / 2;
        e.Alt = fr.Alt;
        e.Speed = 0;
        if (a.Rearm > 0)
            a.Rearm -= World.Dt * (w.Players[e.Owner].LowPower ? 0.5f : 1);
        else
            foreach (var s in e.Weapons)
                s.Ammo = s.Mount.Ammo;
        if (e.HealthShare < 1)
            e.Health = MathF.Min(e.MaxHealth, e.Health + e.MaxHealth * 0.03f * World.Dt);

        if (!Flies(e.Order.Kind) || a.Rearm > 0 || w.Tick < b.RunwayFreeAt || w.Tick < b.DisabledUntil)
            return;
        b.RunwayFreeAt = w.Tick + 20;
        a.Phase = AirPhase.Taxi;
    }

    private bool Roll(Entity e, Vector2 to, float speed)
    {
        Vector2 d = to - e.Pos;
        if (d.Length() < 1.4f)
            return true;
        e.Facing = Geo.TurnTowards(e.Facing, Geo.Angle(d), 4.2f * World.Dt);
        e.Speed = Geo.Approach(e.Speed, speed, 16 * World.Dt);
        e.Pos += Geo.Normalize(d) * MathF.Min(e.Speed * World.Dt, d.Length());
        return false;
    }

    private void Taxi(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        if (Roll(e, RunwayStart(b), TaxiSpeed))
        {
            a.Phase = AirPhase.TakeOff;
            e.Facing = b.Facing;
            e.Speed = 4;
        }
    }

    private void TakeOff(Entity e, AirPart a, Entity? b)
    {
        float cruise = e.Def.Speed * e.SpeedMul;
        e.Speed = Geo.Approach(e.Speed, cruise, 30 * World.Dt);
        e.Pos += e.Forward * (e.Speed * World.Dt);
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), 0);
        bool rolling = b != null && Vector2.Dot(e.Pos - b.Pos, b.Forward) < FrameOf(b).Half * 0.35f;
        if (!rolling)
            e.Alt = Geo.Approach(e.Alt, ground + e.Def.Altitude, 17 * World.Dt);
        if (e.Alt > ground + e.Def.Altitude * 0.45f)
            a.Phase = AirPhase.Flying;
    }

    // ----- flying ---------------------------------------------------------

    private void Steer(Entity e, AirPart a, Vector2 to, float speedShare = 1)
    {
        float cruise = e.Def.Speed * e.SpeedMul * w.Weather.AirSpeed * speedShare * (w.Tick < e.BoostUntil ? 1.25f : 1);
        float turn = e.Def.TurnRate * (MathF.PI / 180) * World.Dt,
            before = e.Facing;
        e.Facing = Geo.TurnTowards(e.Facing, Geo.Angle(to - e.Pos), turn);
        a.Bank += (Geo.Wrap(e.Facing - before) / MathF.Max(turn, 1e-4f) - a.Bank) * 0.12f;
        e.Speed = Geo.Approach(e.Speed, cruise, 30 * World.Dt);
        e.Pos += e.Forward * (e.Speed * World.Dt);
        // looks ahead, so that it is already high enough when the mountains come
        float ground = 0;
        for (int k = 0; k < 4; k++)
            ground = MathF.Max(ground, w.Map.SurfaceAt(w.Map.Clamp(e.Pos + e.Forward * (k * 45))));
        float want = ground + e.Def.Altitude;
        e.Alt = Geo.Approach(e.Alt, want, (want > e.Alt ? 26 : 12) * World.Dt);
    }

    private void Mission(Entity e, AirPart a, Entity? b)
    {
        if (b == null && w.Tick % 20 == 0)
        {
            if (BaseWithRoom(e.Owner, e.Pos, e.Def) is { } other)
                Assign(e, other);
            else if ((e.Health -= e.MaxHealth * 0.025f) <= 0)
            {
                w.Kill(e, quiet: true);
                return;
            }
        }
        switch (e.Order.Kind)
        {
            case OrderKind.Attack:
                if (w.Get(e.Order.Target) is { Contained: false } t && (t.Def.IsBuilding || w.Vision.CanSee(e.Owner, t)))
                    Pass(e, a, t, t.Pos);
                else if (e.Queue.Count > 0)
                    w.Orders.Next(e);
                else
                    GoHome(e);
                break;
            case OrderKind.AttackGround:
                Pass(e, a, null, e.Order.Pos);
                break;
            case OrderKind.Strike:
                Strike(e, a);
                break;
            case OrderKind.Move or OrderKind.AttackMove or OrderKind.Guard:
                Patrol(e, a);
                break;
            default:
                GoHome(e);
                if (b == null)
                    Steer(e, a, e.Pos + Geo.Rotate(e.Forward, 0.6f) * 20);
                else
                {
                    a.Phase = AirPhase.Approach;
                    Steer(e, a, RunwayStart(b));
                }
                break;
        }
    }

    private static void GoHome(Entity e)
    {
        e.Order = new Order(OrderKind.ReturnToBase);
        e.Target = 0;
    }

    private void Patrol(Entity e, AirPart a)
    {
        a.Timer += World.Dt;
        if (a.Timer > PatrolSeconds)
        {
            if (e.Queue.Count > 0)
                w.Orders.Next(e);
            else
                GoHome(e);
            return;
        }
        if (w.Get(e.Target) is { } t && w.Vision.CanSee(e.Owner, t) && Vector2.Distance(t.Pos, e.Order.Pos) < 260)
        {
            Pass(e, a, t, t.Pos);
            return;
        }
        e.Target = 0;
        Vector2 off = e.Pos - e.Order.Pos;
        float dist = off.Length();
        Vector2 around = e.Order.Pos + Geo.Rotate(dist > 1 ? off / dist : e.Forward, 0.7f) * 72;
        Steer(e, a, dist > 105 ? e.Order.Pos : around, dist > 105 ? 1 : 0.75f);

        if ((w.Tick + e.Id) % 8 != 0)
            return;
        bool groundToo = e.Order.Kind != OrderKind.Move;
        float best = 230;
        foreach (var o in w.Grid.Near(e.Pos, 230))
        {
            if (!o.Alive || !w.Hostile(e, o) || o.Contained || (!o.IsAirborne && !groundToo) || !w.Vision.CanSee(e.Owner, o))
                continue;
            if (w.Combat.RangeAgainst(e, o) <= 0)
                continue;
            float d =
                Vector2.Distance(o.Pos, e.Pos)
                - (
                    o.IsAirborne ? 40
                    : o.Armed ? 15
                    : 0
                );
            if (d < best)
            {
                best = d;
                e.Target = o.Id;
            }
        }
    }

    /// <summary>Flies at the target, fires, breaks away and comes round again while there is ammunition.</summary>
    private void Pass(Entity e, AirPart a, Entity? t, Vector2 aim)
    {
        if (a.PassDone)
        {
            // away from the target in a wide turn, not straight on over the guns
            Steer(e, a, e.Pos + Geo.Rotate(e.Forward, (e.Id & 1) == 0 ? 0.5f : -0.5f) * 40);
            if ((a.Timer -= World.Dt) > 0)
                return;
            a.PassDone = false;
            a.Timer = 0;
            if (!HasRounds(e, a, t))
            {
                if (e.Order.Kind != OrderKind.Attack && e.Queue.Count > 0)
                    w.Orders.Next(e);
                else
                    GoHome(e);
            }
            return;
        }
        if (!HasRounds(e, a, t))
        {
            GoHome(e);
            return;
        }

        Steer(e, a, aim);
        float dist = Vector2.Distance(e.Pos, aim) - (t?.Def.Radius ?? 0),
            off = MathF.Abs(Geo.Wrap(Geo.Angle(aim - e.Pos) - e.Facing));
        bool busy = false,
            fired = false;
        var loaded = (a.StrikeWeapon != null ? [a.StrikeWeapon] : e.Weapons).Where(s => t != null ? CombatSystem.CanHit(s.Def, t) : s.Def.HitsGround).ToList();
        foreach (var s in loaded)
        {
            if (!s.HasAmmo && s.BurstLeft == 0)
                continue;
            if (dist > w.Combat.RangeOf(e, s.Def) || off > 0.42f)
            {
                if (s.BurstLeft > 0)
                    busy = true;
                continue;
            }
            fired |= w.Combat.TryFire(e, s, t, aim, e.Pos);
            // bombs and missiles leave the aircraft one close after the other, so that one attack run is enough
            if (Heavy(s) && s.HasAmmo)
            {
                s.Cooldown = MathF.Min(s.Cooldown, 0.16f);
                busy = true;
            }
            if (s.BurstLeft > 0)
                busy = true;
            else if (s.Cooldown > 0)
                fired = true;
        }
        bool overshoot = dist < 9 && !busy;
        if ((fired && !busy && loaded.All(s => s.Cooldown > 0 || !s.HasAmmo)) || overshoot)
        {
            a.PassDone = true;
            a.Timer = t is { IsAirborne: true } ? 0.5f : 1.7f;
        }
    }

    private bool HasRounds(Entity e, AirPart a, Entity? t)
    {
        if (a.StrikeWeapon != null)
            return a.StrikeWeapon.HasAmmo || a.StrikeWeapon.BurstLeft > 0;
        foreach (var s in e.Weapons)
            if (
                (s.HasAmmo || s.BurstLeft > 0)
                && s.Mount.Ammo > 0
                && (t == null ? s.Def.HitsGround && Heavy(s) : CombatSystem.CanHit(s.Def, t) && Worthwhile(s.Def, t))
            )
                return true;
        return false;
    }

    private static bool Heavy(WeaponState s) => s.Mount.Ammo > 0 && s.Def.Projectile is ProjectileKind.Bomb or ProjectileKind.Missile && s.Def.HitsGround;

    /// <summary>Nobody flies circles above air-defence guns to scratch a building with a cannon.</summary>
    private bool Worthwhile(WeaponDef d, Entity t) => t.IsAirborne || w.DamageFactor(d.Damage, t.Def.Armor) >= 0.3f || t.HealthShare < 0.08f;

    private void Strike(Entity e, AirPart a)
    {
        var def = w.Data.Strikes[a.Loadout == "" ? e.Order.Id : a.Loadout];
        if (a.StrikeWeapon == null)
        {
            GoHome(e);
            return;
        }
        if (def.Pattern != StrikePattern.Line)
        {
            var t = w.Get(e.Order.Target);
            Pass(e, a, t, t?.Pos ?? e.Order.Pos);
            return;
        }

        // carpet run: line up on the first point, then release evenly until the second point
        Vector2 from = e.Order.Pos,
            to = e.Order.Pos2,
            dir = Geo.Normalize(to - from);
        if (a.DropsLeft == 0)
        {
            Vector2 entry = from - dir * 90;
            bool lined = MathF.Abs(Geo.Wrap(Geo.Angle(dir) - e.Facing)) < 0.35f;
            if (Vector2.Distance(e.Pos, from) < 24 && lined)
            {
                a.DropsLeft = a.StrikeWeapon.Ammo;
                a.Timer = 0;
            }
            else
                Steer(e, a, !a.PassDone && Vector2.Distance(e.Pos, entry) > 26 ? entry : from);
            if (!a.PassDone && Vector2.Distance(e.Pos, entry) <= 26)
                a.PassDone = true;
            if (a.PassDone && Vector2.Distance(e.Pos, from) > 150)
                a.PassDone = false;
            return;
        }
        Steer(e, a, to + dir * 40);
        float spacing = Vector2.Distance(from, to) / Math.Max(1, a.StrikeWeapon.Mount.Ammo - 1);
        a.Timer += e.Speed * World.Dt;
        if (a.Timer < spacing && a.DropsLeft < a.StrikeWeapon.Mount.Ammo)
            return;
        a.Timer = 0;
        a.DropsLeft--;
        a.StrikeWeapon.Ammo--;
        w.Shots.Fire(e, a.StrikeWeapon.Def, null, w.Map.Clamp(e.Pos + e.Forward * 9), e.Pos, e.Facing);
        if (e.Def.Stealth)
            e.Exposure += 10;
        if (a.DropsLeft <= 0)
        {
            a.PassDone = false;
            GoHome(e);
        }
    }

    // ----- landing --------------------------------------------------------

    private void Approach(Entity e, AirPart a, Entity? b)
    {
        if (Flies(e.Order.Kind))
        {
            a.Phase = AirPhase.Flying;
            return;
        }
        if (b == null)
        {
            a.Phase = AirPhase.Flying;
            return;
        }
        Vector2 gate = RunwayStart(b) - b.Forward * Gate;
        float dist = Vector2.Distance(e.Pos, gate);
        Steer(e, a, gate, dist < 170 ? 0.6f : 1);
        if (dist < 22)
        {
            a.Phase = AirPhase.Landing;
            a.Timer = 0;
        }
    }

    private void Land(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            a.Phase = AirPhase.Flying;
            return;
        }
        Vector2 touch = RunwayStart(b),
            end = RunwayEnd(b);
        float deck = FrameOf(b).Alt,
            left = Vector2.Dot(touch - e.Pos, b.Forward);
        if (left > 0)
        {
            Vector2 line = touch - b.Forward * MathF.Max(0, left - 24);
            e.Facing = Geo.TurnTowards(e.Facing, Geo.Angle(line - e.Pos), 3.4f * World.Dt);
            e.Speed = Geo.Approach(e.Speed, 34, 22 * World.Dt);
            e.Pos += e.Forward * (e.Speed * World.Dt);
            e.Alt = MathF.Min(e.Alt, deck + left * 0.32f + 0.4f);
            a.Bank *= 0.9f;
            return;
        }
        a.Bank = 0;
        e.Alt = Geo.Approach(e.Alt, deck, 6 * World.Dt);
        e.Facing = Geo.TurnTowards(e.Facing, b.Facing, 3 * World.Dt);
        e.Speed = Geo.Approach(e.Speed, 9, 20 * World.Dt);
        e.Pos += Geo.Normalize(end - e.Pos) * (e.Speed * World.Dt);
        if (e.Speed <= 12 || Vector2.Distance(e.Pos, end) < 4)
            a.Phase = AirPhase.TaxiIn;
    }

    private void TaxiIn(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        e.Alt = FrameOf(b).Alt;
        if (!Roll(e, StandOf(e, b), TaxiSpeed))
            return;
        a.Phase = AirPhase.Parked;
        bool used = a.StrikeWeapon != null || e.Weapons.Any(s => s.Ammo < s.Mount.Ammo);
        a.Rearm = used ? e.Def.RearmSeconds * w.Players[e.Owner].Bonus(e.Def, "rearm") : 0;
        a.StrikeWeapon = null;
        a.Loadout = "";
        if (e.Order.Kind == OrderKind.ReturnToBase)
            e.Order = Order.Idle;
        if (e.Queue.Count > 0)
            w.Orders.Next(e);
    }
}
