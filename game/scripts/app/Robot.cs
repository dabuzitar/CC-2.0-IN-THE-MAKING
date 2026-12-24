using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meridian.Sim;
using Meridian.Ui;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.App;

/// <summary>
/// Tests the real game the way a person plays it: moves a mouse, clicks buttons and units, presses keys and
/// takes pictures. Steps are separated by ";", for example
///   tool=play go=battle a=averica b=rusovia do="wait:2;unit:builder;item:power;ground:home+30,10;shot"
/// </summary>
public sealed class Robot(Node host, Dictionary<string, string> args)
{
    private SubViewport _view = null!;
    private Game _game = null!;
    private Vector2 _mouse;
    private int _shots;
    private AudioEffectRecord? _recorder;

    private string A(string k, string other) => args.GetValueOrDefault(k, other);

    private BattleScene? Scene => Find<BattleScene>(_view);
    private Hud? Hud => Find<Hud>(_view);

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    public async Task Run()
    {
        _view = new SubViewport
        {
            Size = new Vector2I(int.Parse(A("w", "1920")), int.Parse(A("h", "1080"))),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = true,
            AudioListenerEnable3D = true, // like the main window; without it no sound that has a place could be recorded
        };
        if (args.TryGetValue("ui", out string? ui))
        {
            // the interface as large as in a real window of this size
            Vector2 size = _view.Size;
            _view.Size2DOverride = (Vector2I)(size / MathF.Min(size.X / 1920, size.Y / 1080) / F(ui)).Round();
            _view.Size2DOverrideStretch = true;
        }
        host.AddChild(_view);
        _view.NotifyMouseEntered(); // otherwise mouse movements without a button are not passed on
        RenderingServer.ViewportSetMeasureRenderTime(_view.GetViewportRid(), true);
        Settings.Now.AutoLevel = int.Parse(A("level", "4"));
        Settings.Now.Computer = Hardware.Fingerprint;
        if (A("go", "") == "first")
            Settings.Now.AutoLevel = 0;
        if (args.TryGetValue("mouse", out string? scheme))
            Settings.Now.Mouse = Enum.Parse<MouseScheme>(scheme, true);
        Settings.Now.Music = F(A("music", "0.45"));
        Settings.Now.Effects = F(A("effects", "0.9"));
        _view.AddChild(_game = new Game());
        while (_game.Data == null || _game.Screen == null)
            await Frame();
        if (A("go", "") == "setup")
            _game.Skirmish();
        if (A("go", "") == "battle")
        {
            var set = new MatchSettings
            {
                Location = A("place", A("b", "rusovia")),
                MapSize = A("size", "medium"),
                Weather = A("weather", "clear"),
                Time = A("time", "day"),
                Seed = int.Parse(A("seed", "1")),
                StartMoney = int.Parse(A("money", "10000")),
                Players =
                [
                    new PlayerSetup
                    {
                        Country = A("a", "averica"),
                        Computer = A("auto", "0") == "1",
                        Difficulty = "hard",
                        Team = 1,
                    },
                    new PlayerSetup
                    {
                        Country = A("b", "rusovia"),
                        Difficulty = A("diff", "medium"),
                        Team = 2,
                    },
                ],
            };
            foreach (string g in A("off", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                set.Disabled.Add(Enum.Parse<RuleGroup>(g, true));
            foreach (var who in set.Players)
                if (!_game.Data.Countries.ContainsKey(who.Country))
                {
                    GD.PrintErr("unknown country " + who.Country);
                    return;
                }
            _game.Battle(set);
            ulong start = Time.GetTicksMsec();
            while (Hud == null)
            {
                await Frame();
                if (Time.GetTicksMsec() - start > 25000)
                {
                    GD.PrintErr("the battle did not start");
                    return;
                }
            }
            if (A("all", "0") == "1")
                Scene!.SetSeeAll(true);
        }
        foreach (string step in A("do", "shot").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] f = step.Trim().Split(':');
            try
            {
                await Do(f);
            }
            catch (Exception e)
            {
                GD.PrintErr($"step '{step}' failed: {e.Message}");
            }
        }
    }

    private async Task Frame(int n = 1)
    {
        for (int i = 0; i < n; i++)
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private async Task Do(string[] f)
    {
        string a = f.Length > 1 ? f[1] : "",
            b = f.Length > 2 ? f[2] : "";
        switch (f[0])
        {
            case "wait":
            {
                double until = Time.GetTicksMsec() + F(a) * 1000;
                while (Time.GetTicksMsec() < until)
                    await Frame();
                break;
            }
            case "until":
                while (!Reached(a))
                    await Frame();
                break;
            case "skip":
                Skip(F(a) * 60);
                await Frame(3);
                break;
            case "speed":
                Scene!.Speed = F(a);
                break;
            case "look":
                Scene!.Rig.JumpTo(Place(a), true);
                if (b != "")
                    Scene.Rig.SetDistance(F(b));
                if (f.Length > 3)
                    Scene.Rig.SetYaw(Mathf.DegToRad(F(f[3])));
                await Frame(3);
                break;
            case "press":
                await Press(a);
                break;
            case "item":
                await Item(a, b);
                break;
            case "unit":
                await OnUnit(Scene!.Me, a, b);
                break;
            case "enemy":
                await OnUnit(-1, a, b);
                break;
            case "ground":
                await OnGround(a, b);
                break;
            case "at":
                await Click(new Vector2(F(a.Split(',')[0]), F(a.Split(',')[1])), b);
                break;
            case "over":
                Move(new Vector2(F(a.Split(',')[0]), F(a.Split(',')[1])));
                await Frame(3);
                break;
            case "box":
                await Box([.. a.Split(',').Select(F)], b == "right" ? MouseButton.Right : MouseButton.Left);
                break;
            case "key":
                await Key(a, b);
                break;
            case "wheel":
                for (int i = 0; i < Math.Abs(F(a)); i++)
                {
                    Button(F(a) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true, "");
                    await Frame(2);
                }
                break;
            case "money":
                Scene!.Player.Money = F(a);
                break;
            case "rank":
                Scene!.Player.Rank = int.Parse(a);
                break;
            case "exp":
                Scene!.World.Politics.GiveExperience(Scene.Player, F(a));
                await Frame(3);
                break;
            case "intel":
                Scene!.Player.Intel[1] = F(a);
                break;
            // charge:<share> fills all our silos
            case "charge":
                foreach (var e in Scene!.World.Entities)
                    if (e.Super != null && e.Owner == Scene.Me)
                        e.Super.Charge = F(a);
                await Frame(2);
                break;
            case "know":
                foreach (string u in Scene!.World.Data.Upgrades.Keys)
                    if (a == "" || a == u)
                        Scene.Player.Upgrades.Add(u);
                await Frame(2);
                break;
            // strike:<id>:<place>[:number of aircraft[:end of the row]]
            case "strike":
            {
                var d = Scene!.World.Data.Strikes[a];
                Scene.Player.Upgrades.UnionWith(Scene.World.Data.Upgrades.Keys);
                var able = Scene.World.Strategic.Carriers(Scene.Player, d).Take(f.Length > 3 ? int.Parse(f[3]) : 1).Select(e => e.Id).ToArray();
                string why = able.Length > 0 ? "" : ", " + Scene.World.Strategic.WhyNot(Scene.Player, d);
                GD.Print($"strike {a}: {able.Length} carriers{why}");
                Scene.Order(
                    new Command(CommandKind.Strike, Scene.Me)
                    {
                        Id = a,
                        Units = able,
                        Pos = Place(b),
                        Pos2 = f.Length > 4 ? Place(f[4]) : Place(b),
                    }
                );
                await Frame(2);
                break;
            }
            // ride:<unit id>[:zoom[:turn in degrees]], ride:bomb, ride:off
            case "ride":
                Ride(a, b == "" ? 1 : F(b), f.Length > 3 ? F(f[3]) : 0);
                await Frame(2);
                break;
            // bare:on hides the interface
            case "bare":
                Hud!.Visible = a == "off";
                await Frame(2);
                break;
            // film:<number of pictures>:<seconds between them>
            case "film":
                for (int i = 0; i < int.Parse(a); i++)
                {
                    await Do(["shot"]);
                    double next = Scene!.Clock + F(b);
                    while (Scene.Clock < next)
                        await Frame();
                }
                break;
            case "op":
            {
                Scene!.Order(
                    new Command(CommandKind.Operation, Scene.Me)
                    {
                        Id = a,
                        Pos = Place(b),
                        Pos2 = f.Length > 3 ? Place(f[3]) : Place(b),
                    }
                );
                await Frame(2);
                break;
            }
            case "spawn":
            {
                var (w, d) = (Scene!.World, Scene.World.Data.Entities[a]);
                for (int i = 0; i < (f.Length > 3 ? int.Parse(f[3]) : 1); i++)
                {
                    var made = w.Create(d, Scene.Me, Place(b) + new V2(i % 4 * 6, i / 4 * 6), 0);
                    if (d.NeedsAirbase && w.Air.Fields.BaseWithRoom(Scene.Me, made.Pos, d) is { } home)
                        w.Air.Fields.Park(made, home);
                }
                await Frame(2);
                break;
            }
            case "foe":
            {
                var d = Scene!.World.Data.Entities[a];
                int foe = Scene.World.Fighters.First(q => q.Id != Scene.Me).Id;
                for (int i = 0; i < (f.Length > 3 ? int.Parse(f[3]) : 1); i++)
                    Scene.World.Create(d, foe, Place(b) + new V2(i % 4 * 6, i / 4 * 6), 0);
                await Frame(2);
                break;
            }
            case "see":
                Scene!.SetSeeAll(true);
                await Frame(2);
                break;
            case "fx":
            {
                V2 at = Place(b);
                Scene!.Fx.Play(a, at.To3(Scene.World.Map.SurfaceAt(at) + 1), f.Length > 3 ? F(f[3]) : 1);
                break;
            }
            // fly:<weapon>:<from>:<to>[:height of the start] sends any weapon on its way
            case "fly":
            {
                // weapon : from : to : height : "foe" when the enemy fires it
                V2 at = Place(b),
                    to = Place(f[3]);
                var (weapon, map) = (Scene!.World.Data.Weapons[a], Scene.World.Map);
                int owner = f.Length > 5 && f[5] == "foe" ? Scene.World.Fighters.First(q => q.Id != Scene.Me).Id : Scene.Me;
                Scene.World.Shots.Launch(
                    weapon,
                    owner,
                    0,
                    new System.Numerics.Vector3(at.X, map.SurfaceAt(at) + (f.Length > 4 ? F(f[4]) : 3), at.Y),
                    null,
                    to,
                    weapon.Power
                );
                break;
            }
            case "nuke":
            {
                V2 at = Place(a);
                Scene!.World.Shots.Detonate(Scene.World.Data.Weapons["silo_nuclear"], at, Scene.World.Map.SurfaceAt(at), Scene.Me, 0, null, 400);
                break;
            }
            case "hurt":
                foreach (var e in Scene!.World.Entities.Where(e => e.Def.Id == a || a == "all").ToList())
                    if (F(b) > 0)
                        e.Health = e.MaxHealth * F(b);
                    else
                        Scene.World.Kill(e);
                await Frame(2);
                break;
            case "event":
                Scene!.World.Notice(Scene.Me, a, Scene.Player.Home, b);
                await Frame(2);
                break;
            case "tv":
                Scene!.World.Politics.Show(Scene.Player, a, true);
                await Frame(2);
                break;
            case "end":
                Hud!.EndScreen(a == "won");
                await Frame(2);
                break;
            case "open":
                Find<SetupScreen>(_view)?.Open(a);
                await Frame(3);
                break;
            case "info":
                Info();
                break;
            case "shot":
                await Frame(2);
                _view.GetTexture().GetImage().SavePng($"{A("out", "play")}_{++_shots}.png");
                GD.Print($"picture {_shots}");
                break;
            case "hear":
                Hear(a != "stop");
                break;
            default:
                GD.PrintErr("unknown step " + f[0]);
                break;
        }
    }

    /// <summary>Writes everything the loudspeakers would play into a file, also in silent runs.</summary>
    private void Hear(bool start)
    {
        if (start)
        {
            _recorder = new AudioEffectRecord();
            AudioServer.AddBusEffect(0, _recorder);
            _recorder.SetRecordingActive(true);
        }
        else if (_recorder != null)
        {
            _recorder.SetRecordingActive(false);
            _recorder.GetRecording().SaveToWav($"{A("out", "play")}.wav");
            GD.Print("sound saved");
        }
    }

    private bool Reached(string what)
    {
        var w = Scene!.World;
        if (w.Over)
            return true;
        if (what.StartsWith("built="))
            return w.Of(Scene.Me).Any(e => e.Def.Id == what[6..] && e.Site == null);
        if (what.StartsWith("time="))
            return w.Time >= F(what[5..]);
        // leg=RunIn, phase=Landing: until the aircraft that is followed, or the first own one, gets there
        if (what.StartsWith("leg="))
            return Followed()?.Air is { } l && l.Leg.ToString() == what[4..];
        if (what.StartsWith("phase="))
            return Followed()?.Air is { } p && p.Phase.ToString() == what[6..];
        if (what.StartsWith("mach="))
            return Followed() is { } m && m.Speed / Atmosphere.Sound(m.Alt) >= F(what[5..]);
        if (what.StartsWith("near="))
            return Followed() is { } n && V2.Distance(n.Pos, Place(what[5..].Split('/')[0])) < F(what[5..].Split('/')[1]);
        if (what == "bomb")
            return w.Projectiles.Any(q => q.Alive && q.Owner == Scene.Me && q.Def.Projectile is ProjectileKind.Bomb or ProjectileKind.Cruise);
        if (what == "live")
            return Find<LivePicture>(_view) is { Visible: true };
        return true;
    }

    private int _followed;

    private Entity? Followed() => Scene!.World.Get(_followed) ?? Scene.World.Of(Scene.Me).FirstOrDefault(e => e.Air is { Phase: not AirPhase.Parked });

    private void Ride(string what, float zoom, float turn)
    {
        var s = Scene!;
        if (what == "off")
        {
            s.Rig.Leave(true);
            return;
        }
        if (what == "bomb")
        {
            if (s.World.Projectiles.Find(q => q.Alive && q.Owner == s.Me && q.Def.Projectile != ProjectileKind.Bullet) is { } bomb)
                s.Rig.Board(Rides.With(s, bomb));
        }
        else if (s.World.Entities.FirstOrDefault(e => e.Def.Id == what && Rides.Possible(e)) is { } e)
        {
            _followed = e.Id;
            s.Rig.Board(Rides.With(s, e));
        }
        else
            throw new Exception("nothing to follow");
        s.Rig.Zoom(MathF.Log(zoom) / MathF.Log(0.87f));
        s.Rig.Turn(Mathf.DegToRad(turn));
    }

    private void Skip(float seconds)
    {
        var w = Scene!.World;
        float until = w.Time + seconds;
        while (w.Time < until && !w.Over)
        {
            w.Events.Clear();
            w.Step();
        }
        Scene.Resync();
    }

    private void Info()
    {
        var (w, p) = (Scene!.World, Scene.Player);
        GD.Print(
            $"info: {w.Time:0} s, money {p.Money:0}, income {p.Income.Total:0}/min, power {p.PowerUsed}/{p.PowerMade}, units {w.Production.UnitsOf(p)}, selected {string.Join(",", Find<Commander>(_view)!.Units.Select(e => e.Def.Id).Take(12))}, tool {Find<Commander>(_view)!.Tool}, frames {Engine.GetFramesPerSecond()}, rules {Scene.StepMs:0.00} ms, drawing {Scene.DrawMs:0.00} ms, graphics card {RenderingServer.ViewportGetMeasuredRenderTimeGpu(_view.GetViewportRid()):0.00} ms"
        );
        GD.Print("info: own " + string.Join(", ", w.Of(p.Id).GroupBy(e => e.Def.Id + (e.Site != null ? "(site)" : "")).Select(g => $"{g.Count()} {g.Key}")));
        GD.Print(
            "info: orders "
                + string.Join(", ", w.Of(p.Id).Where(e => !e.Def.IsBuilding).GroupBy(e => $"{e.Def.Id}:{e.Order.Kind}").Select(g => $"{g.Count()} {g.Key}"))
        );
    }

    private V2 Place(string s)
    {
        var w = Scene!.World;
        V2 more = default;
        int plus = s.IndexOf('+');
        if (plus > 0)
        {
            var o = s[(plus + 1)..].Split(',');
            more = new V2(F(o[0]), F(o[1]));
            s = s[..plus];
        }
        return more
            + (
                s switch
                {
                    "home" => Scene.Player.Home,
                    "foe" => w.Players[1].Home,
                    "mid" => new V2(w.Map.SizeX, w.Map.SizeY) / 2,
                    "city" => w.Map.Zones.Where(z => z.IsCity).OrderBy(z => V2.Distance(z.Pos, Scene.Player.Home)).First().Pos,
                    "route" => w.Map.Zones.First(z => z.IsRoute).Pos,
                    "field" => w.Map.Fields.OrderBy(x => V2.Distance(x.Pos, Scene.Player.Home)).First().Pos,
                    "well" => w.Map.OilWells.OrderBy(x => V2.Distance(x, Scene.Player.Home)).First(),
                    // open water nearest to the own base
                    "sea" => Enumerable
                        .Range(0, w.Map.W * w.Map.H)
                        .Select(i => w.Map.Center(i))
                        .Where(p =>
                            Enumerable.Range(0, 8).All(k => w.Map.Passable(p + 34 * new V2(MathF.Cos(k * 0.785f), MathF.Sin(k * 0.785f)), MoveClass.Ship))
                        )
                        .OrderBy(p => V2.Distance(p, Scene.Player.Home))
                        .First(),
                    _ when s.StartsWith("way") => V2.Lerp(Scene.Player.Home, w.Fighters.First(q => q.Id != Scene.Me).Home, F(s[3..])),
                    // so many metres in front of the aircraft that is followed
                    _ when s.StartsWith("ahead=") && Followed() is { } jet => jet.Pos + jet.Forward * F(s[6..]),
                    _ when s.StartsWith("own=") => w.Of(Scene.Me).First(e => e.Def.Id == s[4..]).Pos,
                    _ => new V2(F(s.Split(',')[0]), F(s.Split(',')[1])),
                }
            );
    }

    // ----- a virtual mouse and keyboard -------------------------------------------------------------

    private void Move(Vector2 to)
    {
        _view.PushInput(
            new InputEventMouseMotion
            {
                Position = to,
                GlobalPosition = to,
                Relative = to - _mouse,
            },
            true
        );
        _mouse = to;
    }

    private void Button(MouseButton button, bool down, string keys) =>
        _view.PushInput(
            new InputEventMouseButton
            {
                ButtonIndex = button,
                Pressed = down,
                Position = _mouse,
                GlobalPosition = _mouse,
                ShiftPressed = keys.Contains("shift"),
                CtrlPressed = keys.Contains("ctrl"),
            },
            true
        );

    private async Task Click(Vector2 at, string how)
    {
        Move(at);
        await Frame(2);
        var b = how.Contains("right") ? MouseButton.Right : MouseButton.Left;
        for (int i = 0; i < (how.Contains("double") ? 2 : 1); i++)
        {
            Button(b, true, how);
            await Frame(1);
            Button(b, false, how);
            await Frame(1);
        }
        await Frame(3);
    }

    private async Task Box(float[] p, MouseButton button)
    {
        Move(new Vector2(p[0], p[1]));
        await Frame(1);
        Button(button, true, "");
        for (int i = 1; i <= 5; i++)
        {
            Move(new Vector2(p[0], p[1]).Lerp(new Vector2(p[2], p[3]), i / 5f));
            await Frame(1);
        }
        Button(button, false, "");
        await Frame(3);
    }

    private async Task Key(string name, string keys)
    {
        var key = Enum.Parse<Key>(name, true);
        foreach (bool down in new[] { true, false })
        {
            _view.PushInput(
                new InputEventKey
                {
                    Keycode = key,
                    Pressed = down,
                    ShiftPressed = keys.Contains("shift"),
                    CtrlPressed = keys.Contains("ctrl"),
                },
                true
            );
            await Frame(1);
        }
        await Frame(3);
    }

    private async Task Press(string text)
    {
        var b = All<Button>(_view).FirstOrDefault(x => x.IsVisibleInTree() && x.Text.Trim().StartsWith(text, StringComparison.OrdinalIgnoreCase))
            ?? throw new Exception("no such button");
        if (b.Disabled)
            GD.Print($"note: button '{text}' is switched off");
        await Click(b.GetGlobalRect().GetCenter(), "left");
    }

    private async Task Item(string id, string how)
    {
        var hud = Hud!;
        if (hud.ButtonOf(id) == null)
        {
            var item = hud.Items.FirstOrDefault(i => i.Id == id) ?? throw new Exception("this country has no " + id);
            hud.Open(item.Section, Catalogue.PageName(item));
            await Frame(2);
        }
        var b = hud.ButtonOf(id) ?? throw new Exception("button not shown");
        if (how == "over")
        {
            Move(b.GetGlobalRect().GetCenter());
            await Frame(4);
            return;
        }
        await Click(b.GetGlobalRect().GetCenter(), how);
    }

    private async Task OnUnit(int owner, string id, string how)
    {
        var s = Scene!;
        var e = s.World.Entities.FirstOrDefault(x =>
            x.Alive
            && !x.Contained
            && (owner < 0 ? s.World.Hostile(s.Me, x.Owner) : x.Owner == owner)
            && (x.Def.Id == id || x.Def.Role.ToString().Equals(id, StringComparison.OrdinalIgnoreCase))
        ) ?? throw new Exception("no such unit");
        if (how.Contains("go"))
        {
            s.Rig.JumpTo(e.Pos, true);
            await Frame(3);
        }
        if (!new Projector(s.Rig.Camera).To(e.Center.To3(), out var at))
            throw new Exception("not on the screen");
        await Click(at, how);
    }

    private async Task OnGround(string place, string how)
    {
        var s = Scene!;
        V2 p = Place(place);
        if (!new Projector(s.Rig.Camera).To(p.To3(MathF.Max(0, s.World.Map.SurfaceAt(p))), out var at))
            throw new Exception("not on the screen");
        if (how == "over")
        {
            Move(at);
            await Frame(4);
            return;
        }
        await Click(at, how);
    }

    private static T? Find<T>(Node n)
        where T : Node => All<T>(n).FirstOrDefault();

    private static IEnumerable<T> All<T>(Node n)
        where T : Node
    {
        foreach (var c in n.GetChildren())
        {
            if (c.IsQueuedForDeletion())
                continue;
            if (c is T t)
                yield return t;
            foreach (var x in All<T>(c))
                yield return x;
        }
    }
}
