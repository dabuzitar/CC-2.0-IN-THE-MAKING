using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>World opinion, command rank, veterans, and the TV interviews in which leaders answer for the war.</summary>
public sealed class PoliticsSystem(World w)
{
    public const int AnswerSeconds = 30;
    private const int PauseSeconds = 75;
    private readonly Dictionary<int, int> _nextShow = [];
    private readonly Dictionary<int, int> _harmedSinceShow = [];
    private readonly HashSet<string> _shown = [];

    public void Step()
    {
        if (w.Tick % 20 != 0)
            return;
        foreach (var p in w.Fighters)
        {
            if (p.Defeated)
                continue;
            float drift = p.Opinion < 60 ? w.Data.Rules.OpinionRecoveryPerMinute / 60 : 0;
            p.Opinion = Math.Clamp(p.Opinion + drift, 0, 100);
            p.Morale += (1 - p.Morale) * 0.01f;

            if (p.OpenBroadcast != null && w.Tick > p.BroadcastDeadline)
                Answer(p, -1);
            if (p.OpenBroadcast != null)
                continue;
            if (p.Opinion < 22)
                Show(p, "sanctions");
            else if (w.Economy.Route is { Owner: >= 0 } r && w.Players[r.Owner].Team != p.Team && w.Time > 240)
                Show(p, "blockade");
            else if (w.Time > 300 && p.Stats.BuildingsLost > 5 && p.Stats.BuildingsLost > p.Stats.BuildingsKilled * 2)
                Show(p, "losing");
            else if (w.Time > 300 && p.Stats.BuildingsKilled > 6 && p.Stats.BuildingsKilled > p.Stats.BuildingsLost * 2)
                Show(p, "winning");
        }
    }

    // ----- rank and veterans ----------------------------------------------

    public void GiveExperience(Player p, float amount)
    {
        p.Experience += amount * p.Bonus("command.experience");
        var steps = w.Data.Rules.RankThresholds;
        int rank = 1;
        for (int i = 1; i < steps.Length; i++)
            if (p.Experience >= steps[i])
                rank = i + 1;
        if (rank <= p.Rank)
            return;
        p.Rank = rank;
        w.Notice(p.Id, "rank_up", p.Home, RankName(rank));
    }

    public string RankName(int rank)
    {
        var names = w.Data.Rules.RankNames;
        return names.Length == 0 ? "Rank " + rank : names[Math.Clamp(rank - 1, 0, names.Length - 1)];
    }

    /// <summary>0..1 on the way to the next rank.</summary>
    public float RankProgress(Player p)
    {
        var steps = w.Data.Rules.RankThresholds;
        if (p.Rank >= steps.Length)
            return 1;
        return Math.Clamp((p.Experience - steps[p.Rank - 1]) / Math.Max(1, steps[p.Rank] - steps[p.Rank - 1]), 0, 1);
    }

    /// <summary>Destroying valuable targets makes a crew more experienced.</summary>
    public void Promote(Entity e, float victimCost)
    {
        if (e.Rank >= 3 || e.Def.Expendable)
            return;
        e.Experience += victimCost / MathF.Max(150, e.Def.Cost);
        if (e.Experience < w.Data.Rules.VeterancyThresholds[e.Rank])
            return;
        e.Rank++;
        w.ApplyBonuses(e, w.Players[e.Owner]);
        e.Health = MathF.Min(e.MaxHealth, e.Health + e.MaxHealth * 0.25f);
        w.Notice(e.Owner, "veteran", e.Pos, e.Def.Name);
    }

    // ----- alarms ---------------------------------------------------------

    public void OnAttacked(Entity e)
    {
        var p = w.Players[e.Owner];
        if (w.Tick - p.LastAlarmTick < 240 && Vector2.Distance(p.LastAlarmPos, e.Pos) < 220 || w.Tick - p.LastAlarmTick < 100)
            return;
        p.LastAlarmTick = w.Tick;
        p.LastAlarmPos = e.Pos;
        w.Notice(
            p.Id,
            e.Def.IsBuilding ? "base_attacked"
                : e.Convoy != null ? "convoy_attacked"
                : e.Harvest != null ? "truck_attacked"
                : "unit_attacked",
            e.Pos,
            e.Def.Name
        );
    }

    public void OnNuclear(int player, Vector2 pos, float weight = 1)
    {
        if (player < 0 || w.Players[player].IsNeutral)
            return;
        var p = w.Players[player];
        p.Opinion = MathF.Max(0, p.Opinion - w.Data.Rules.OpinionNuclear * weight);
        if (weight > 0.7f)
            Show(p, "nuclear_used", true);
    }

    public void OnCivilians(Player p, int harmed, Vector2 pos)
    {
        int sum = _harmedSinceShow[p.Id] = _harmedSinceShow.GetValueOrDefault(p.Id) + harmed;
        if (sum < 120)
            return;
        if (Show(p, "civilian_losses"))
            _harmedSinceShow[p.Id] = 0;
    }

    public void OnZone(Zone z, int old)
    {
        if (z.Owner >= 0 && !w.Players[z.Owner].IsNeutral)
            GiveExperience(w.Players[z.Owner], w.Data.Rules.ExperiencePerZone);
        if (z.IsCity && z.Owner >= 0)
            Show(w.Players[z.Owner], "city_taken");
    }

    // ----- television -----------------------------------------------------

    public bool Show(Player p, string trigger, bool urgent = false)
    {
        if (!w.Settings.Broadcasts || p.OpenBroadcast != null || (!urgent && w.Tick < _nextShow.GetValueOrDefault(p.Id)))
            return false;
        var fitting = w.Data.Broadcasts.Where(b => b.Trigger == trigger).ToList();
        var fresh = fitting.Where(b => !_shown.Contains(p.Id + b.Id)).ToList();
        if (fitting.Count == 0 || (fresh.Count == 0 && !urgent))
            return false;
        var show = w.Rng.Pick(fresh.Count > 0 ? fresh : fitting);
        _shown.Add(p.Id + show.Id);
        _nextShow[p.Id] = w.Tick + PauseSeconds * World.TicksPerSecond;
        p.OpenBroadcast = show;
        p.BroadcastDeadline = w.Tick + AnswerSeconds * World.TicksPerSecond;
        w.Events.Add(new SimEvent(SimEventKind.Broadcast, p.Id, 0, default, default, show.Id, 0));
        if (p.IsComputer)
            Answer(p, w.Rng.Range(0, show.Options.Length));
        return true;
    }

    /// <param name="option">Index of the chosen answer, or -1 when the leader stays silent.</param>
    public void Answer(Player p, int option)
    {
        if (p.OpenBroadcast is not { } show)
            return;
        p.OpenBroadcast = null;
        if (option < 0 || option >= show.Options.Length)
        {
            p.Opinion = MathF.Max(0, p.Opinion - 3);
            w.Events.Add(new SimEvent(SimEventKind.BroadcastReply, p.Id, 0, default, default, show.Id, -1, "No comment. The studio notes the silence."));
            return;
        }
        var o = show.Options[option];
        if (o.Money < 0 && p.Money < -o.Money)
        {
            p.Opinion = MathF.Max(0, p.Opinion - 4);
        }
        else
        {
            p.Money += o.Money;
            p.Opinion = Math.Clamp(p.Opinion + o.Opinion, 0, 100);
            p.Morale = Math.Clamp(p.Morale + o.Morale, 0.7f, 1.35f);
            if (o.Intel != 0)
                w.Vision.AddIntel(p, o.Intel);
        }
        w.Events.Add(new SimEvent(SimEventKind.BroadcastReply, p.Id, 0, default, default, show.Id, option, o.Reply));
    }
}
