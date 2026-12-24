using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>
/// The super weapons on the right side: what we have, when it is ready, and one click to use it.
/// Below them, in red, everything we know about the super weapons of the enemy.
/// </summary>
public partial class SuperBar : VBoxContainer
{
    private readonly record struct Status(float Charge, string Text, bool Ready);

    private sealed record Weapon(string Key, string Photo, string Name, bool Mine, string Tip, Func<Status> Now, Action Use);

    private BattleScene _s = null!;
    private Commander _c = null!;
    private Action _research = null!;
    private readonly List<(Weapon Weapon, SuperCard Card)> _cards = [];
    private string _shown = "";
    private double _wait;
    private World W => _s.World;
    private Player P => _s.Player;

    public void Setup(BattleScene scene, Commander commander, Action research)
    {
        (_s, _c, _research) = (scene, commander, research);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 5);
    }

    public override void _Process(double delta)
    {
        // the strike planner needs the room
        Visible = !(_c.Tool == Tool.Strike && _c.Plan.Only == 0);
        if ((_wait -= delta) > 0)
            return;
        _wait = 0.2;
        var weapons = Collect();
        string now = string.Join("|", weapons.Select(w => w.Key + w.Name));
        if (now != _shown || _cards.Count != weapons.Count)
        {
            _shown = now;
            Rebuild(weapons);
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            var state = weapons[i].Now();
            var card = _cards[i].Card;
            (card.Charge, card.State, card.Ready, card.Active) = (
                state.Charge,
                state.Text,
                state.Ready,
                _c.Tool == Tool.Strike && _c.Plan.Only != 0 && weapons[i].Key == "e" + _c.Plan.Only
            );
            card.QueueRedraw();
        }
    }

    private void Rebuild(List<Weapon> weapons)
    {
        this.Empty();
        _cards.Clear();
        if (weapons.Any(w => w.Mine))
            AddChild(Title("SUPER WEAPONS", Look.Accent));
        bool foe = false;
        foreach (var weapon in weapons)
        {
            if (!weapon.Mine && !foe)
            {
                foe = true;
                AddChild(Title("ENEMY SUPER WEAPONS", Look.Bad));
            }
            var card = new SuperCard
            {
                CustomMinimumSize = new Vector2(300, 64),
                Photo = W.Data.Operations.TryGetValue(weapon.Photo, out var o) ? Catalogue.PhotoOf(o) : Look.Photo(weapon.Photo, P.Country),
                Title = weapon.Name,
                Enemy = !weapon.Mine,
                TooltipText = weapon.Tip,
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            };
            card.Clicked = () =>
            {
                _s.Audio.Ui("click", -6);
                weapon.Use();
            };
            AddChild(card);
            _cards.Add((weapon, card));
        }
        if (MoreToFind())
        {
            var more = Look.Button("RESEARCH MORE SUPER WEAPONS", _research, 13);
            more.CustomMinimumSize = new Vector2(300, 28);
            more.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            AddChild(more);
        }
    }

    private static Label Title(string text, Color color)
    {
        var l = Look.Label(text, 13, color, true, HorizontalAlignment.Right);
        l.AddThemeConstantOverride("outline_size", 5);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.7f));
        return l;
    }

    private IEnumerable<string> Super(UpgradeDef u) =>
        u.Unlocks.Where(id =>
            W.Data.Operations.ContainsKey(id)
            || W.Data.Entities.TryGetValue(id, out var e) && (e.Super != null || e.Role == Role.Secret) && P.Arsenal.Contains(id)
            || id is "hydrogen" or "hypersonic" or "tac_nuke"
        );

    private bool MoreToFind() => W.Data.Upgrades.Values.Any(u => W.Allowed(u.Group) && !P.Has(u.Id) && W.Production.Useful(P, u) && Super(u).Any());

    private List<Weapon> Collect()
    {
        var list = new List<Weapon>();
        foreach (var e in W.Of(P.Id).Where(e => e.Super != null))
            list.Add(
                new Weapon(
                    "e" + e.Id,
                    e.Def.Id,
                    P.NameOf(e.Def),
                    true,
                    "Click here or on the building, choose the missile, then click the target. Right-click cancels.",
                    () => State(e),
                    () =>
                    {
                        _c.Select([e.Id]);
                        if (e.Site == null && _c.Stock(e).Ready)
                            _c.AimWith(e);
                        else
                            _s.Rig.JumpTo(e.Pos, false);
                    }
                )
            );
        if (
            W.Data.Strikes.TryGetValue("tac_nuke", out var bomb)
            && W.Allowed(bomb.Group)
            && P.Knows(W.Data, bomb.Id)
            && P.Arsenal.Any(id => W.Data.Entities[id].Strikes.Contains(bomb.Id))
        )
            list.Add(
                new Weapon(
                    "s" + bomb.Id,
                    bomb.Id,
                    bomb.Name,
                    true,
                    bomb.Description,
                    () =>
                    {
                        string why = W.Strategic.WhyNot(P, bomb);
                        int able = W.Strategic.Carriers(P, bomb).Count();
                        int left = P.StrikeReadyAt.GetValueOrDefault(bomb.Id) - W.Tick;
                        return new Status(
                            left > 0 ? 1 - left / (bomb.Cooldown * World.TicksPerSecond) : 1,
                            why != "" ? why
                                : able == 0 ? "No aircraft is ready"
                                : $"READY: {able} aircraft",
                            why == "" && able > 0
                        );
                    },
                    () => _c.StartStrike(bomb)
                )
            );
        foreach (
            var o in W.Data.Operations.Values.Where(o =>
                o.Id != SkyBar.Scan && W.Allowed(o.Group) && (W.Data.LockedBy.ContainsKey(o.Id) ? P.Knows(W.Data, o.Id) : o.Id == P.Country.Special)
            )
        )
            list.Add(
                new Weapon(
                    "o" + o.Id,
                    o.Id,
                    o.Name,
                    true,
                    o.Description,
                    () =>
                    {
                        string why = W.Strategic.WhyNot(P, o);
                        int left = P.OperationReadyAt.GetValueOrDefault(o.Id) - W.Tick;
                        return new Status(
                            why.StartsWith("Needs") ? -1
                                : left > 0 ? 1 - left / (W.Strategic.CooldownOf(P, o) * World.TicksPerSecond)
                                : 1,
                            why != "" ? why : $"READY  ·  ${W.Strategic.CostOf(P, o)}",
                            why == ""
                        );
                    },
                    () =>
                    {
                        string why = W.Strategic.WhyNot(P, o);
                        if (why == "")
                            _c.StartOperation(o);
                        else if (!why.StartsWith("Needs") || !Shortcut.Take(_s, _c, o.Id))
                            W.Notice(P.Id, "not_available", P.Home, why);
                    }
                )
            );
        // what could be built right now
        foreach (
            var d in W.Data.Entities.Values.Where(d =>
                d.Super != null && P.Arsenal.Contains(d.Id) && W.Allowed(d.Group) && P.Knows(W.Data, d.Id) && !W.Of(P.Id).Any(e => e.Def == d)
            )
        )
            list.Add(
                new Weapon(
                    "b" + d.Id,
                    d.Id,
                    P.NameOf(d),
                    true,
                    d.Description,
                    () =>
                    {
                        string why = W.Production.WhyNot(P, d);
                        return new Status(-1, why == "" ? $"Click to build it: ${P.CostOf(d)}" : why, false);
                    },
                    () =>
                    {
                        string why = W.Production.WhyNot(P, d);
                        if (why == "")
                            _c.StartPlacing(d);
                        else if (!why.StartsWith("Needs") || !Shortcut.Take(_s, _c, d.Id))
                            W.Notice(P.Id, why == "Not enough money" ? "no_money" : "not_available", P.Home, why);
                    }
                )
            );
        list = [.. list.Take(7)];
        foreach (var t in Targets.Known(_s).Where(t => t.Def.Super != null).Take(3))
            list.Add(
                new Weapon(
                    "x" + t.Entity,
                    t.Def.Id,
                    W.Players[t.Owner].NameOf(t.Def),
                    false,
                    "Click to look at it. Destroy it before it is ready.",
                    () =>
                        W.Get(t.Entity) is { Super: not null } e && (_s.Units.Shown(e) || W.Vision.SatelliteDetail(P.Id, e) >= 3)
                            ? State(e)
                            : new Status(-1, "State unknown", false),
                    () =>
                    {
                        if (W.Vision.SatellitesWork(P.Id) && !_s.SatelliteView)
                            _s.SetSatellite(true);
                        _s.Rig.JumpTo(t.Pos, false);
                    }
                )
            );
        return list;
    }

    private Status State(Entity e)
    {
        var owner = W.Players[e.Owner];
        if (e.Site != null)
            return new Status(e.Site.Progress, $"Under construction, {(int)(e.Site.Progress * 100)}%", false);
        if (W.Tick < e.DisabledUntil)
            return new Status(e.Super!.Charge, "Switched off by an attack", false);
        if (e.Owner == P.Id)
        {
            var (text, ready) = _c.Stock(e);
            return new Status(e.Super!.Charge, ready ? text.ToUpperInvariant() : text, ready);
        }
        if (e.Super!.Ready)
            return new Status(1, "READY TO LAUNCH", true);
        float left = (1 - e.Super.Charge) * e.Def.Super!.ChargeSeconds / MathF.Max(0.1f, owner.Bonus("strategic.charge"));
        return new Status(
            e.Super.Charge,
            owner.Blackout ? "Stopped: no electricity"
                : e.Super.Charge >= W.Data.Strikes[e.Def.Super.Strike].Charge ? "One missile is loaded"
                : $"Full in {Look.Clock(left)}",
            false
        );
    }
}

/// <summary>One super weapon: photograph, name, clock.</summary>
public partial class SuperCard : Control
{
    public Texture2D? Photo;
    public string Title = "",
        State = "";
    public float Charge = -1;
    public bool Ready,
        Enemy,
        Active;
    public Action? Clicked;
    private bool _over;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => _over = true;
        MouseExited += () => _over = false;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } m)
            return;
        AcceptEvent();
        if (!m.Pressed)
            Clicked?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (Ready || Active || _over)
            QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        var main =
            Enemy ? Look.Bad
            : Ready ? Look.Accent
            : new Color(0.55f, 0.66f, 0.74f);
        float beat = Ready ? 0.5f + 0.5f * MathF.Sin(Time.GetTicksMsec() * 0.006f) : 0;
        DrawRect(new Rect2(Vector2.Zero, s), new Color(0.02f, 0.035f, 0.05f, 0.86f));
        if (Ready || _over || Active)
            DrawRect(new Rect2(Vector2.Zero, s), new Color(main, 0.08f + 0.14f * beat + (_over ? 0.08f : 0) + (Active ? 0.12f : 0)));
        var frame = new Rect2(0, 0, 96, s.Y);
        if (Photo != null)
        {
            Vector2 t = Photo.GetSize();
            float k = MathF.Max(frame.Size.X / t.X, frame.Size.Y / t.Y);
            Vector2 part = frame.Size / k;
            float light = Ready || Enemy ? 1 : 0.9f;
            DrawTextureRectRegion(Photo, frame, new Rect2((t - part) / 2, part), new Color(light, light, light));
        }
        if (Charge is >= 0 and < 1)
            DrawRect(new Rect2(0, 0, 96, s.Y * (1 - Charge)), new Color(0, 0, 0, 0.36f));
        DrawLine(new Vector2(96, 0), new Vector2(96, s.Y), new Color(0, 0, 0, 0.8f), 2);
        int size = 16;
        while (size > 11 && Look.Bold.GetStringSize(Title, HorizontalAlignment.Left, -1, size).X > s.X - 112)
            size--;
        DrawString(Look.Bold, new Vector2(105, 24), Title, HorizontalAlignment.Left, s.X - 110, size, Enemy ? Look.Bad.Lightened(0.35f) : Look.Text);
        DrawString(
            Look.Bold,
            new Vector2(105, 44),
            State,
            HorizontalAlignment.Left,
            s.X - 110,
            13,
            Ready ? (Enemy ? Look.Bad : Look.Accent).Lightened(0.25f * beat) : Look.Dim
        );
        if (Charge >= 0)
        {
            DrawRect(new Rect2(105, s.Y - 11, s.X - 115, 5), new Color(0, 0, 0, 0.7f));
            DrawRect(new Rect2(105, s.Y - 11, (s.X - 115) * Math.Clamp(Charge, 0, 1), 5), main);
        }
        DrawRect(
            new Rect2(Vector2.Zero, s).Grow(-0.5f),
            Ready || _over || Active ? new Color(main, 0.75f + 0.25f * beat) : new Color(0.17f, 0.25f, 0.31f),
            false,
            Ready || Active ? 2 : 1
        );
    }
}
