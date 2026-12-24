using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>What a button of the command bar currently shows.</summary>
public readonly record struct ItemState(bool Ready, bool Locked, string Why, float Progress, int Count, int Cost, bool Active);

/// <summary>One thing the player can buy or start: a unit, a building, an operation, a strike or an upgrade.</summary>
public abstract class Item(string id, string name, string text, Section section, string page, Texture2D? icon)
{
    public readonly string Id = id,
        Name = name,
        Text = text,
        Page = page;
    public readonly Section Section = section;
    public readonly Texture2D? Icon = icon;
    public abstract ItemState State();
    public abstract void Click(bool many);

    public virtual void RightClick() { }

    /// <summary>Short facts under the description.</summary>
    public virtual string Facts() => "";

    /// <summary>What it is good against, in plain words.</summary>
    public virtual string Good() => "";
}

/// <summary>Builds the list of items for the player's country, sorted into sections and pages.</summary>
public sealed class Catalogue
{
    public readonly List<Item> Items = [];
    private readonly BattleScene _s;
    private readonly Commander _c;
    private World W => _s.World;
    private Player P => _s.Player;

    public static readonly string[] OffencePages = ["Bases", "Infantry", "Vehicles", "Aircraft", "Ships", "Strikes", "Operations"];

    public Catalogue(BattleScene scene, Commander commander)
    {
        _s = scene;
        _c = commander;
        var d = W.Data;
        foreach (
            var e in d
                .Entities.Values.Where(e =>
                    e.Role is not (Role.None or Role.SwarmDrone)
                    && P.Arsenal.Contains(e.Id)
                    && W.Allowed(e.Group)
                    && !W.Players[W.NeutralId].Arsenal.Contains(e.Id)
                )
                .OrderBy(Rank)
        )
        {
            if (e.IsNaval && !W.Map.HasSea || e.Role is Role.Shipyard or Role.CoastalBattery && !W.Map.HasSea)
                continue;
            if (e.IsBuilding && e.Cost <= 0)
                continue;
            string page = e.IsBuilding
                ? "Bases"
                : e.Kind switch
                {
                    EntityKind.Infantry => "Infantry",
                    EntityKind.Vehicle => "Vehicles",
                    EntityKind.Ship or EntityKind.Submarine => "Ships",
                    _ => "Aircraft",
                };
            Items.Add(new EntityItem(this, e, page));
        }
        foreach (var o in d.Operations.Values.Where(o => (!o.Special || P.Country.Special == o.Id) && W.Allowed(o.Group)).OrderBy(o => o.Special ? 0 : o.Rank))
            Items.Add(new OperationItem(this, o));
        foreach (
            var s in d.Strikes.Values.Where(s =>
                W.Allowed(s.Group)
                && P.Arsenal.Any(id =>
                    d.Entities[id].Strikes.Contains(s.Id) && W.Allowed(d.Entities[id].Group) && (!d.Entities[id].IsNaval || W.Map.HasSea)
                    || d.Entities[id].Super is { } sup && sup.Fits(s.Id)
                )
            )
        )
            Items.Add(new StrikeItem(this, s));
    }

    private static int Rank(EntityDef e) => (e.IsBuilding ? 0 : 1000) + Array.IndexOf(Enum.GetValues<Role>(), e.Role) * 10 + (e.Cost > 1500 ? 1 : 0);

    public static string PageName(Item i) =>
        i switch
        {
            OperationItem => "Operations",
            StrikeItem => "Strikes",
            _ => i.Page,
        };

    // ----- the kinds of item ---------------------------------------------------------

    public sealed class EntityItem(Catalogue k, EntityDef def, string page)
        : Item(def.Id, k.P.NameOf(def), def.Description, def.Section, page, Look.Photo(def.Id, k.P.Country))
    {
        public readonly EntityDef Def = def;

        public override ItemState State()
        {
            var (w, p) = (k.W, k.P);
            string why = w.Production.WhyNot(p, Def);
            bool locked = why != "" && why != "Not enough money" && why != "No free aircraft stand" && why != "Unit limit reached";
            int count = 0;
            float progress = -1;
            foreach (var b in w.Of(p.Id))
            {
                if (Def.IsBuilding)
                {
                    if (b.Site != null && b.Def == Def)
                    {
                        count++;
                        progress = MathF.Max(progress, b.Site.Progress);
                    }
                    continue;
                }
                if (b.Factory == null)
                    continue;
                for (int i = 0; i < b.Factory.Queue.Count; i++)
                    if (b.Factory.Queue[i].Def == Def)
                    {
                        count++;
                        if (i == 0)
                            progress = MathF.Max(progress, b.Factory.Queue[i].Progress);
                        else if (progress < 0)
                            progress = 0;
                    }
            }
            return new ItemState(why == "", locked, why, progress, count, p.CostOf(Def), k._c.Placing == Def);
        }

        public override void Click(bool many)
        {
            if (State().Locked && Shortcut.Take(k._s, k._c, Def.Id))
                return;
            if (Def.IsBuilding)
            {
                string why = k.W.Production.WhyNot(k.P, Def);
                if (why != "")
                {
                    k.W.Notice(k.P.Id, why == "Not enough money" ? "no_money" : "not_available", k.P.Home, why);
                    return;
                }
                k._c.StartPlacing(Def);
                return;
            }
            int from = k._c.Units.FirstOrDefault(e => e.Owner == k.P.Id && e.Factory != null && e.Def.Produces.Contains(Def.Role))?.Id ?? 0;
            for (int i = 0; i < (many ? 5 : 1); i++)
                k._s.Order(new Command(CommandKind.Train, k.P.Id) { Id = Def.Id, Target = from });
        }

        public override void RightClick()
        {
            foreach (var b in k.W.Of(k.P.Id).Where(b => b.Factory != null).OrderByDescending(b => b.Factory!.Queue.Count))
            {
                int i = b.Factory!.Queue.FindLastIndex(q => q.Def == Def);
                if (i < 0)
                    continue;
                k._s.Order(new Command(CommandKind.CancelTrain, k.P.Id) { Target = b.Id, Number = i });
                return;
            }
        }

        public override string Facts()
        {
            var p = k.P;
            var f = new List<string> { $"{p.BuildTimeOf(Def):0} s to build" };
            if (Explain.Electricity(Def) is { Length: > 0 } power)
                f.Add(power);
            if (Def.Health > 0)
                f.Add($"health {Def.Health * p.Bonus(Def, "health"):0}");
            if (Def.Speed > 0)
                f.Add($"speed {Def.Speed * p.Bonus(Def, "speed"):0}");
            foreach (var m in Def.Weapons.Take(2))
            {
                var wd = k.W.Data.Weapons[m.Weapon];
                f.Add($"{wd.Name}, range {wd.Range * p.Bonus(Def, "range"):0}");
            }
            if (Def.AircraftSlots > 0)
                f.Add($"{Def.AircraftSlots} aircraft stands");
            return string.Join("   ·   ", f);
        }

        public override string Good() => Explain.Strong(k.W.Data, Def);
    }

    /// <summary>Its own photograph, or the one that all operations of this kind share.</summary>
    public static Texture2D? PhotoOf(OperationDef o)
    {
        string kind = KindOf(o);
        return App.Content.Photo(o.Id) ?? App.Content.Photo(kind) ?? Look.Icon("glyph_" + kind[3..]);
    }

    /// <summary>Name of the shared photograph, for example "op_paradrop".</summary>
    public static string KindOf(OperationDef o) => "op_" + System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(o.Effect.ToString());

    public sealed class OperationItem(Catalogue k, OperationDef def) : Item(def.Id, def.Name, def.Description, def.Section, "Operations", PhotoOf(def))
    {
        public readonly OperationDef Def = def;

        public override ItemState State()
        {
            string why = k.W.Strategic.WhyNot(k.P, Def);
            int left = k.P.OperationReadyAt.GetValueOrDefault(Def.Id) - k.W.Tick;
            float progress = left > 0 ? 1 - left / (k.W.Strategic.CooldownOf(k.P, Def) * World.TicksPerSecond) : -1;
            return new ItemState(why == "", why.StartsWith("Needs"), why, progress, 0, k.W.Strategic.CostOf(k.P, Def), k._c.Operation == Def);
        }

        public override void Click(bool many)
        {
            string why = k.W.Strategic.WhyNot(k.P, Def);
            if (why == "")
                k._c.StartOperation(Def);
            else if (!why.StartsWith("Needs") || !Shortcut.Take(k._s, k._c, Def.Id))
                k.W.Notice(k.P.Id, why == "Not enough money" ? "no_money" : "not_available", k.P.Home, why);
        }

        public override string Facts() =>
            $"Ready again after {k.W.Strategic.CooldownOf(k.P, Def):0} s"
            + (Def.Special ? "   ·   Special operation of your country" : "")
            + (Def.Rank > 1 ? $"   ·   Command rank {Def.Rank}" : "");
    }

    public sealed class StrikeItem(Catalogue k, StrikeDef def) : Item(def.Id, def.Name, def.Description, Section.Offence, "Strikes", Look.Photo(def.Id))
    {
        public readonly StrikeDef Def = def;

        public override ItemState State()
        {
            string why = k.W.Strategic.WhyNot(k.P, Def);
            int price = k.W.Strategic.LeastPrice(k.P, Def);
            if (why.StartsWith("Needs"))
                return new ItemState(false, true, why, -1, 0, price, false);
            int able = k.W.Strategic.Carriers(k.P, Def).Count();
            bool owns = able > 0 || k.W.Of(k.P.Id).Any(e => e.Def.Strikes.Contains(Def.Id) || e.Def.Super != null && e.Def.Super.Fits(Def.Id));
            float progress = -1;
            int left = k.P.StrikeReadyAt.GetValueOrDefault(Def.Id) - k.W.Tick;
            if (left > 0)
                progress = 1 - left / (Def.Cooldown * World.TicksPerSecond);
            else if (Def.Method == StrikeMethod.Silo && able == 0)
                foreach (var e in k.W.Of(k.P.Id))
                    if (e.Super is { } sup && e.Def.Super!.Fits(Def.Id) && e.Site == null)
                        progress = MathF.Max(progress, sup.Charge / Def.Charge);
            string need =
                "Needs "
                + string.Join(
                    " or ",
                    k.P.Arsenal.Select(id => k.W.Data.Entities[id])
                        .Where(e => e.Strikes.Contains(Def.Id) || e.Super != null && e.Super.Fits(Def.Id))
                        .Take(3)
                        .Select(k.P.NameOf)
                );
            return new ItemState(
                able > 0 && why == "",
                !owns,
                able == 0
                    ? owns
                        ? "Nothing is ready yet"
                        : need
                    : why,
                progress,
                able,
                price,
                k._c.Plan.Strike == Def
            );
        }

        public override void Click(bool many)
        {
            if (!State().Locked || !Shortcut.Take(k._s, k._c, Def.Id))
                k._c.StartStrike(Def);
        }

        public override string Facts() =>
            Def.Method == StrikeMethod.Aircraft && Def.Cost > 0 ? $"${Def.Cost} for each {(Def.Label.EndsWith('s') ? "round" : "bomb")}" : "";

        public override string Good() => "Best against: " + char.ToLowerInvariant(Def.BestAgainst[0]) + Def.BestAgainst[1..];
    }
}
