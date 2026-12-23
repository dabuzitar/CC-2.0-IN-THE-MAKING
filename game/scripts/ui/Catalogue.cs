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
    public readonly string Id = id, Name = name, Text = text, Page = page;
    public readonly Section Section = section;
    public readonly Texture2D? Icon = icon;
    public abstract ItemState State();
    public abstract void Click(bool many);
    public virtual void RightClick() { }
    /// <summary>Short facts under the description.</summary>
    public virtual string Facts() => "";
}

/// <summary>Builds the list of items for the player's country, sorted into sections and pages.</summary>
public sealed class Catalogue
{
    public readonly List<Item> Items = [];
    private readonly BattleScene _s;
    private readonly Commander _c;
    private World W => _s.World;
    private Player P => _s.Player;

    public static readonly string[] OffencePages = ["Bases", "Infantry", "Vehicles", "Aircraft", "Ships", "Strikes", "Operations", "Research"];

    public Catalogue(BattleScene scene, Commander commander)
    {
        _s = scene;
        _c = commander;
        var d = W.Data;
        foreach (var e in d.Entities.Values.Where(e => e.Role is not (Role.None or Role.SwarmDrone) && P.Arsenal.Contains(e.Id) && W.Allowed(e.Group) && !W.Players[W.NeutralId].Arsenal.Contains(e.Id)).OrderBy(Rank))
        {
            if (e.IsNaval && !W.Map.HasSea || e.Role is Role.Shipyard or Role.CoastalBattery && !W.Map.HasSea) continue;
            if (e.IsBuilding && e.Cost <= 0) continue;
            string page = e.IsBuilding ? "Bases" : e.Kind switch { EntityKind.Infantry => "Infantry", EntityKind.Vehicle => "Vehicles", EntityKind.Ship or EntityKind.Submarine => "Ships", _ => "Aircraft" };
            Items.Add(new EntityItem(this, e, page));
        }
        foreach (var o in d.Operations.Values.Where(o => (!o.Special || P.Country.Special == o.Id) && W.Allowed(o.Group)).OrderBy(o => o.Special ? 0 : o.Rank))
            Items.Add(new OperationItem(this, o));
        foreach (var s in d.Strikes.Values.Where(s => W.Allowed(s.Group) && P.Arsenal.Any(id => d.Entities[id].Strikes.Contains(s.Id) && W.Allowed(d.Entities[id].Group) && (!d.Entities[id].IsNaval || W.Map.HasSea) || d.Entities[id].Super?.Strike == s.Id)))
            Items.Add(new StrikeItem(this, s));
        foreach (var u in d.Upgrades.Values) if (u.Id != "ship_steel" || W.Map.HasSea) Items.Add(new UpgradeItem(this, u));
    }

    private static int Rank(EntityDef e) => (e.IsBuilding ? 0 : 1000) + Array.IndexOf(Enum.GetValues<Role>(), e.Role) * 10 + (e.Cost > 1500 ? 1 : 0);

    public static string PageName(Item i) => i switch { OperationItem => "Operations", StrikeItem => "Strikes", UpgradeItem => "Research", _ => i.Page };

    // ----- the kinds of item ---------------------------------------------------------

    public sealed class EntityItem(Catalogue k, EntityDef def, string page) : Item(def.Id, k.P.NameOf(def), def.Description, def.Section, page, Look.Icon(def.Id))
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
                if (Def.IsBuilding) { if (b.Site != null && b.Def == Def) { count++; progress = MathF.Max(progress, b.Site.Progress); } continue; }
                if (b.Factory == null) continue;
                for (int i = 0; i < b.Factory.Queue.Count; i++) if (b.Factory.Queue[i].Def == Def) { count++; if (i == 0) progress = MathF.Max(progress, b.Factory.Queue[i].Progress); else if (progress < 0) progress = 0; }
            }
            return new ItemState(why == "", locked, why, progress, count, p.CostOf(Def), k._c.Placing == Def);
        }

        public override void Click(bool many)
        {
            if (Def.IsBuilding)
            {
                string why = k.W.Production.WhyNot(k.P, Def);
                if (why != "") { k.W.Notice(k.P.Id, why == "Not enough money" ? "no_money" : "not_available", k.P.Home, why); return; }
                k._c.StartPlacing(Def);
                return;
            }
            int from = k._c.Units.FirstOrDefault(e => e.Owner == k.P.Id && e.Factory != null && e.Def.Produces.Contains(Def.Role))?.Id ?? 0;
            for (int i = 0; i < (many ? 5 : 1); i++) k._s.Order(new Command(CommandKind.Train, k.P.Id) { Id = Def.Id, Target = from });
        }

        public override void RightClick()
        {
            foreach (var b in k.W.Of(k.P.Id).Where(b => b.Factory != null).OrderByDescending(b => b.Factory!.Queue.Count))
            {
                int i = b.Factory!.Queue.FindLastIndex(q => q.Def == Def);
                if (i < 0) continue;
                k._s.Order(new Command(CommandKind.CancelTrain, k.P.Id) { Target = b.Id, Number = i });
                return;
            }
        }

        public override string Facts()
        {
            var p = k.P;
            var f = new List<string> { $"{p.BuildTimeOf(Def):0} s to build" };
            if (Def.Power > 0) f.Add($"+{Def.Power} power"); else if (Def.Power < 0) f.Add($"{Def.Power} power");
            if (Def.Health > 0) f.Add($"health {Def.Health * p.Bonus(Def, "health"):0}");
            if (Def.Speed > 0) f.Add($"speed {Def.Speed * p.Bonus(Def, "speed"):0}");
            foreach (var m in Def.Weapons.Take(2)) { var wd = k.W.Data.Weapons[m.Weapon]; f.Add($"{wd.Name}, range {wd.Range * p.Bonus(Def, "range"):0}"); }
            if (Def.AircraftSlots > 0) f.Add($"{Def.AircraftSlots} aircraft stands");
            return string.Join("   ·   ", f);
        }
    }

    public sealed class OperationItem(Catalogue k, OperationDef def) : Item(def.Id, def.Name, def.Description, def.Section, "Operations", Look.Icon("glyph_" + System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(def.Effect.ToString())))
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
            if (why != "") { k.W.Notice(k.P.Id, why == "Not enough money" ? "no_money" : "not_available", k.P.Home, why); return; }
            k._c.StartOperation(Def);
        }

        public override string Facts() => $"Ready again after {k.W.Strategic.CooldownOf(k.P, Def):0} s" + (Def.Special ? "   ·   Special operation of your country" : "") + (Def.Rank > 1 ? $"   ·   Command rank {Def.Rank}" : "");
    }

    public sealed class StrikeItem(Catalogue k, StrikeDef def) : Item(def.Id, def.Name, def.Description, Section.Offence, "Strikes", Look.Icon("glyph_" + def.Id))
    {
        public readonly StrikeDef Def = def;

        public override ItemState State()
        {
            int able = k.W.Strategic.Carriers(k.P, Def).Count();
            bool owns = able > 0 || k.W.Of(k.P.Id).Any(e => e.Def.Strikes.Contains(Def.Id) || e.Def.Super?.Strike == Def.Id);
            float progress = -1;
            if (Def.Method == StrikeMethod.Silo && able == 0) foreach (var e in k.W.Of(k.P.Id)) if (e.Super is { } sup && e.Def.Super!.Strike == Def.Id && e.Site == null) progress = MathF.Max(progress, sup.Charge);
            string need = "Needs " + string.Join(" or ", k.P.Arsenal.Select(id => k.W.Data.Entities[id]).Where(e => e.Strikes.Contains(Def.Id) || e.Super?.Strike == Def.Id).Take(3).Select(k.P.NameOf));
            return new ItemState(able > 0, !owns, able > 0 ? "" : owns ? "Nothing is ready yet" : need, progress, able, 0, k._c.Plan.Strike == Def);
        }

        public override void Click(bool many) => k._c.StartStrike(Def);
        public override string Facts() => "Best against: " + Def.BestAgainst;
    }

    public sealed class UpgradeItem(Catalogue k, UpgradeDef def) : Item(def.Id, def.Name, def.Description, def.Section, "Research", Look.Icon("glyph_" + def.Id))
    {
        public readonly UpgradeDef Def = def;

        public override ItemState State()
        {
            var p = k.P;
            if (p.Has(Def.Id)) return new ItemState(false, false, "Finished", -1, 0, 0, true);
            if (p.Researching == Def.Id) return new ItemState(true, false, "In progress", p.ResearchProgress, 0, Def.Cost, true);
            string why = !k.W.Owns(p.Id, Role.Research) ? "Needs a Research Institute" : p.Researching != null ? "Another project is running" : p.Money < Def.Cost ? "Not enough money" : "";
            return new ItemState(why == "", why.StartsWith("Needs"), why, -1, 0, Def.Cost, false);
        }

        public override void Click(bool many) => k._s.Order(new Command(CommandKind.Research, k.P.Id) { Id = Def.Id });
        public override string Facts() => $"Takes {Def.Time:0} s in the Research Institute";
    }
}
