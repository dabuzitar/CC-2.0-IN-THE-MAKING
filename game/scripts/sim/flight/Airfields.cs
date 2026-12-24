using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Air bases and aircraft carriers: stands, taxiways, the runway, and who may use it next.</summary>
public sealed class Airfields(World w)
{
    /// <summary>
    /// Where things are on one field, measured from its middle: forward along the runway and sideways from it.
    /// The model pipeline/models/recipes/airbase.py is built to the same measurements.
    /// </summary>
    public readonly record struct Plan(Vector2 Pos, Vector2 Forward, Vector2 Side, float Half, float Runway, float Taxiway, float Stands, float Alt, bool Ship)
    {
        public Vector2 Point(float along, float across) => Pos + Forward * along + Side * across;

        /// <summary>Where an aircraft lines up, and where the runway ends.</summary>
        public Vector2 Start => Point(-Half, Runway);
        public Vector2 Finish => Point(Half, Runway);

        /// <summary>Where the wheels should touch down.</summary>
        public Vector2 Touch => Point(Ship ? -Half * 0.55f : -Half + 34, Runway);
    }

    /// <summary>Half the length of the runway of an air base, and the lines of runway, taxiway and stands beside its middle.</summary>
    private const float HalfRunway = 184,
        RunwayLine = -58,
        TaxiLine = -20,
        StandLine = 16,
        FirstStand = -160,
        StandWidth = 37;

    /// <summary>Where paved links lead from the runway of an air base to its taxiway.</summary>
    private static readonly float[] Links = [44, 112, 170];

    /// <summary>The next link in front of an aircraft that has landed.</summary>
    public static float NextLink(float along) => Links.FirstOrDefault(x => x > along + 14, Links[^1]);

    public static Plan Of(Entity b)
    {
        Vector2 f = b.Forward,
            s = new(-f.Y, f.X);
        float r = b.Def.Radius;
        return b.Def.IsBuilding
            ? new Plan(b.Pos, f, s, HalfRunway, RunwayLine, TaxiLine, StandLine, b.Alt + 0.3f, false)
            : new Plan(b.Pos, f, s, r * 1.7f, r * -0.375f, r * -0.05f, r * 0.28f, b.Def.Height * 0.52f, true);
    }

    public static Vector2 SlotPos(Entity b, int slot)
    {
        var p = Of(b);
        return p.Ship
            ? p.Point(-p.Half * 0.86f + p.Half * 1.72f * (slot + 0.5f) / b.Slots!.Length, p.Stands)
            : p.Point(FirstStand + StandWidth * slot, p.Stands);
    }

    /// <summary>Middle of the stand, or of both stands, that this aircraft holds.</summary>
    public static Vector2 StandOf(Entity jet, Entity b)
    {
        int slot = jet.Air!.Slot,
            last = b.Def.IsBuilding ? Math.Min(slot + jet.Def.Stands, b.Slots!.Length) - 1 : slot;
        return (SlotPos(b, slot) + SlotPos(b, last)) / 2;
    }

    /// <summary>Round pad at the end of the apron, for helicopters.</summary>
    public static Vector2 Helipad(Entity b) => Of(b).Point(HalfRunway - 22, StandLine);

    // ----- parking --------------------------------------------------------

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
        jet.Alt = jet.PrevAlt = Of(b).Alt;
    }

    public void Release(Entity jet)
    {
        if (jet.Air is not { BaseId: not 0 } a || w.Get(a.BaseId) is not { Slots: { } slots })
            return;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] == jet.Id)
                slots[i] = 0;
    }

    /// <summary>Everything on the ground is lost with its base; what flies has to find another one.</summary>
    public void OnBaseLost(Entity b)
    {
        foreach (int id in b.Slots!)
        {
            if (w.Get(id) is not { } jet)
                continue;
            jet.Air!.BaseId = 0;
            if (!jet.Flying)
                w.Kill(jet, quiet: true);
        }
    }

    // ----- traffic control ------------------------------------------------

    /// <summary>Seconds between two aircraft that use the runway.</summary>
    private const float Gap = 5.5f;

    /// <summary>May an aircraft roll onto the runway now? Not while another one is about to land or still on it.</summary>
    public bool ClearToEnter(Entity b, Entity jet)
    {
        if (w.Tick < b.RunwayFreeAt || w.Tick < b.DisabledUntil)
            return false;
        foreach (int id in b.Slots!)
            if (
                id != jet.Id
                && w.Get(id) is { Air: { } a } o
                && (a.Phase == AirPhase.Landing || (a.Phase == AirPhase.Approach && a.Path is { Left: < 1500 } && o.Flying))
            )
                return false;
        return true;
    }

    /// <summary>Two aircraft take off as a pair, then the runway needs a moment.</summary>
    public void Enter(Entity b)
    {
        b.RunwayPair = !b.RunwayPair;
        b.RunwayFreeAt = w.Tick + (int)((b.RunwayPair && b.Def.IsBuilding ? 1.6f : 4.2f) * World.TicksPerSecond);
    }

    /// <summary>Is there room between the others that are already on their way down?</summary>
    public bool ClearToApproach(Entity b, Entity jet, float left, float speed)
    {
        float mine = left / speed;
        foreach (int id in b.Slots!)
        {
            if (id == jet.Id || w.Get(id) is not { Air: { } a } o)
                continue;
            float theirs =
                a.Phase == AirPhase.Landing ? 3
                : a.Phase == AirPhase.Approach && a.Path != null ? a.Path.Left / MathF.Max(o.Speed, 60)
                : -100;
            if (MathF.Abs(theirs - mine) < Gap)
                return false;
        }
        return true;
    }
}
