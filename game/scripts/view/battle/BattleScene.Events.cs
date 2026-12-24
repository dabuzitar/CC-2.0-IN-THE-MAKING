using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Audio;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Turns what happens in the rules into fire, smoke and sound.</summary>
public partial class BattleScene
{
    // ----- reacting to the rules ---------------------------------------------------------

    private static float FlashSize(string sound) =>
        sound switch
        {
            "rifle" => 0.6f,
            "silenced" => 0.3f,
            "mg" => 0.8f,
            "autocannon" => 1.4f,
            "aa_gun" => 1.5f,
            "jet_gun" => 1.5f,
            "cannon" => 3.0f,
            "cannon_heavy" => 3.9f,
            "howitzer" => 4.2f,
            "howitzer_heavy" => 5.6f,
            "mortar" => 2.0f,
            "rocket" => 1.6f,
            "missile" => 1.6f,
            "missile_heavy" => 2.4f,
            "rocket_salvo" => 2.2f,
            "launch" => 5,
            _ => 0,
        };

    private void React(SimEvent e)
    {
        switch (e.Kind)
        {
            case SimEventKind.Shot:
                Shot(e);
                break;
            case SimEventKind.Explosion:
                Explode(e.Id, e.From.To3(), e.Size, e.Player == Me);
                break;
            case SimEventKind.Nuclear:
            {
                Vector3 at = e.From.To3();
                Fx.Nuclear(at, e.Size);
                // the heat is there almost at once, the shock wave follows at the speed of sound
                Scenery.Burn(at.ToSim(), e.Size * 1.1f, 2500);
                Scenery.Knock(at.ToSim(), e.Size * 1.8f, V2.Zero, SoundBoard.Speed);
                Audio.Boom("nuke", at);
                break;
            }
            case SimEventKind.SonicBoom when e.Player == Me || CanSee(e.From.To3().ToSim()):
                Units.Barrier(e);
                break;
            case SimEventKind.Touchdown when e.Player == Me || CanSee(e.From.To3().ToSim()):
                Units.Touchdown(e);
                Audio.At("touchdown", e.From.To3(), -5, 0.12f, 0.1f, 800);
                break;
            case SimEventKind.Flares when e.Player == Me || CanSee(e.From.To3().ToSim()):
                Flares(e);
                break;
            case SimEventKind.Launch:
            {
                Vector3 at = e.From.To3();
                Units.Muzzle(e.Entity, 1, out _, out _);
                Audio.At("launch", at, 8); // the blast itself belongs to the flight, see data/flights
                break;
            }
            case SimEventKind.Intercept:
                if (e.Size > 0)
                {
                    Fx.Play("airburst", e.To.To3(), 1.5f);
                    Audio.Boom("airburst", e.To.To3());
                }
                break;
            case SimEventKind.Crater:
            {
                V2 at = new(e.From.X, e.From.Z);
                var (cx, cy) = World.Map.CellOf(at - new V2(e.Size));
                int span = (int)(e.Size * 2 / GameMap.Cell) + 2;
                Terrain.Reshape(cx, cy, span, span);
                Terrain.Scorch(at, e.Size * 1.5f, 0.75f, 1);
                Scenery.Clear(at, e.Size * 0.7f);
                Scenery.Settle(at, e.Size + 4);
                break;
            }
            case SimEventKind.WellFire:
                Explode("fire", e.From.To3(), 9, false);
                break;
            case SimEventKind.Converted:
                Fx.Play("signal", e.From.To3() + Vector3.Up, 0.2f);
                break;
            case SimEventKind.Collapse when World.Get(e.Entity) is { Span: { } span }:
            {
                Terrain.ShowBridge(span);
                Vector3 at = span.Pos.To3(World.Map.DeckHeight);
                if (!CanSee(span.Pos))
                    break;
                Fx.Play("collapse_large", at, 1.1f);
                for (int i = -1; i <= 1; i++)
                    Fx.Play("water", (span.Pos + span.Dir * (i * span.Length * 0.3f)).To3(0), 1.3f);
                Units.Throw(at, 22, 1.4f);
                Audio.Boom("collapse_large", at);
                break;
            }
            case SimEventKind.Death or SimEventKind.Collapse:
                Units.OnDeath(e);
                if (
                    e.Kind == SimEventKind.Collapse && CanSee(new V2(e.From.X, e.From.Z))
                    || World.Data.Entities.TryGetValue(e.Id, out var dead)
                        && dead.Kind != EntityKind.Infantry
                        && !dead.Expendable
                        && CanSee(new V2(e.From.X, e.From.Z))
                )
                    Audio.Boom(
                        e.Kind == SimEventKind.Collapse
                            ? e.Size > 6
                                ? "collapse_large"
                                : "collapse_small"
                            : "vehicle_death",
                        e.From.To3()
                    );
                break;
            case SimEventKind.Created:
                if (World.Data.Entities.TryGetValue(e.Id, out var made) && made.IsBuilding && !made.Open)
                {
                    if (World.Get(e.Entity) is { } house)
                    {
                        Settle(house);
                        var (hw, hh) = World.Footprint(made, house.Facing);
                        Terrain.Reshape(house.CellX, house.CellY, hw, hh);
                    }
                }
                break;
            case SimEventKind.CivilianHit:
                if (e.Id == "car" && CanSee(new V2(e.From.X, e.From.Z)))
                    Fx.Play("small", World.Map.Clamp(new V2(e.From.X, e.From.Z)).To3(World.Map.SurfaceAt(new V2(e.From.X, e.From.Z)) + 0.5f));
                break;
            case SimEventKind.Sold:
            case SimEventKind.BuildingFinished:
                if (World.Get(e.Entity)?.Span is { } mended)
                    Terrain.ShowBridge(mended);
                if (e.Player == Me)
                    for (int i = 0; i < 14; i++)
                        Fx.Puff(
                            e.From.To3() + new Vector3((_rng.NextSingle() - 0.5f) * 2 * e.Size, -2, (_rng.NextSingle() - 0.5f) * 2 * e.Size),
                            new Vector3((_rng.NextSingle() - 0.5f) * 8, 1.6f, (_rng.NextSingle() - 0.5f) * 8),
                            2.6f,
                            2.4f,
                            1.8f,
                            new Color(0.7f, 0.66f, 0.58f),
                            0.45f,
                            1.6f
                        );
                break;
            case SimEventKind.Operation:
                Operation(e);
                break;
        }
        Happened?.Invoke(e);
    }

    private void Shot(SimEvent e)
    {
        var d = World.Data.Weapons[e.Id];
        Vector3 from = e.From.To3(),
            to = e.To.To3(),
            origin = from;
        if (!CanSee(from.ToSim()) && e.Player != Me && !CanSee(to.ToSim()))
            return;
        bool bullet = d.Projectile == ProjectileKind.Bullet;
        float size = FlashSize(d.Sound);
        bool known = Units.Muzzle(e.Entity, bullet ? 0.25f : 1, out var muzzle, out var dir, d.Projectile is ProjectileKind.Missile or ProjectileKind.Cruise);
        if (known)
            from = muzzle;
        if (dir == Vector3.Zero)
            dir = (to - from).Normalized();
        if (size > 0)
            Fx.Fired(from, bullet ? (to - from).Normalized() : dir, size, !bullet || d.Sound == "autocannon" && _rng.Next(3) == 0);
        if (bullet)
        {
            bool heavy = size > 1;
            if (d.Effect == "beam")
            {
                Fx.Beam(from, to, new Color(0.45f, 1, 0.82f), 1.1f, 0.45f, 11);
                Fx.Play("beam", to);
                Audio.Shot(d, from);
                return;
            }
            if (heavy || _rng.Next(2) == 0)
                Fx.Tracer(
                    from,
                    to,
                    e.Player % 2 == 0 ? new Color(1, 0.82f, 0.45f) : new Color(1, 0.55f, 0.32f),
                    heavy ? 0.30f : 0.16f,
                    MathF.Max(300, d.Speed)
                );
            if (e.Size > 0 && CanSee(to.ToSim()))
            {
                Fx.Play(d.Effect, to + new Vector3((_rng.NextSingle() - 0.5f) * 2, 0, (_rng.NextSingle() - 0.5f) * 2));
                if (heavy)
                    Audio.Boom("spark_big", to);
            }
        }
        else if (known)
            Shots.Launched(e.Entity, from, origin);
        Audio.Shot(d, from);
    }

    private void Explode(string effect, Vector3 pos, float splash, bool own)
    {
        V2 at = World.Map.Clamp(pos.ToSim(), 0);
        // big explosions show above the unknown land
        if (!CanSee(at) && !own && splash < 20)
            return;
        float ground = World.Map.HeightAt(at),
            scale = Fx.ScaleOf(effect, splash);
        if (effect == "lightning")
            Fx.Lightning(at.To3(MathF.Max(0, ground)));
        if (
            ground < -0.4f
            && pos.Y < 2
            && effect is not ("airburst" or "emp" or "water" or "lightning" or "beam")
            && World.Map.Kind[World.Map.IndexOf(at)] != Ground.Bridge
        )
        {
            Fx.Play("water", pos with { Y = 0 }, Fx.ScaleOf("water", splash));
            Audio.Boom("water", pos);
            scale *= 0.7f;
        }
        Fx.Play(effect, pos + Vector3.Up * 0.4f, scale);
        Audio.Boom(effect, pos);
        if (pos.Y - ground > 6 || splash < 2.5f)
            return;
        Scenery.Burn(at, splash * 0.8f);
        if (splash > 8)
            Scenery.Knock(at, splash * 0.9f, V2.Zero, SoundBoard.Speed);
    }

    /// <summary>Burning magnesium that leads heat-seeking missiles away.</summary>
    private void Flares(SimEvent e)
    {
        Vector3 at = e.From.To3(),
            v = World.Get(e.Entity) is { } jet ? (jet.Pos - jet.PrevPos).To3(jet.Alt - jet.PrevAlt) * World.TicksPerSecond : Vector3.Zero,
            side = v.LengthSquared() > 1 ? v.Cross(Vector3.Up).Normalized() : Vector3.Right;
        for (int i = 0; i < 6; i++)
        {
            float s = i % 2 == 0 ? 1 : -1;
            int k = i / 2;
            Later(k * 0.16, () => Fx.Flare(at + v * (k * 0.16f), v * 0.75f + side * (s * (16 + 5 * k)) + Vector3.Down * 6));
        }
        Audio.At("silenced", at, -2, 0.1f, 0.1f, 900);
    }
}
