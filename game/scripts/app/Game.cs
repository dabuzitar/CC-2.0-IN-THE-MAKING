using System;
using System.Threading.Tasks;
using Godot;
using Meridian.Audio;
using Meridian.Sim;
using Meridian.Ui;
using Meridian.View;

namespace Meridian.App;

/// <summary>The order of screens: first start, main menu, match setup, loading, battle.</summary>
public partial class Game : Node
{
    public GameData Data = null!;
    public Music Music = null!;
    private Node? _screen;
    public Node? Screen => _screen;
    private MatchSettings? _last;
    private DetailKeeper? _keeper;

    public override async void _Ready()
    {
        try
        {
            Launcher.Repair();
            AddChild(Music = new Music());
            Launcher.ApplyAll(GetWindow());
            Data = await Task.Run(Content.LoadData);
            foreach (string p in Data.Problems)
                GD.PushError("Data: " + p);
            var s = Settings.Now;
            if (s.AutoLevel == 0 || s.Computer != Hardware.Fingerprint)
            {
                var first = Show(new FirstStart());
                await first.Run(Data);
                Launcher.ApplyAll(GetWindow());
            }
            if (Launcher.SwitchRenderer(GetTree()))
                return;
            Menu();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
        }
    }

    private T Show<T>(T screen)
        where T : Node
    {
        _keeper = null;
        _screen?.QueueFree();
        _screen = screen;
        AddChild(screen);
        return screen;
    }

    private AudioStreamPlayer? _click;

    /// <summary>Interface sounds outside a battle.</summary>
    public void Click(string name)
    {
        if (_click == null)
            AddChild(_click = new AudioStreamPlayer { Bus = "Interface", VolumeDb = -6 });
        if (Content.Sound(name) is not { } s)
            return;
        _click.Stream = s;
        _click.Play();
    }

    public void Menu()
    {
        Launcher.Loading(false);
        Music.Play("menu");
        Show(new MainMenu()).Setup(this);
    }

    public void Skirmish()
    {
        Music.Play("menu");
        Show(new SetupScreen()).Setup(this);
    }

    public async void Battle(MatchSettings settings)
    {
        try
        {
            _last = settings;
            Launcher.Loading(true);
            settings.Broadcasts = Settings.Now.Broadcasts;
            var loading = Show(new LoadingScreen());
            loading.Setup(Data, settings);
            Music.Play("");
            double from = Time.GetTicksMsec();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var world = await Task.Run(() => Ai.Match.Create(Data, settings));
            // long enough to read who is fighting whom
            while (Time.GetTicksMsec() - from < 1800)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            // built within one picture, so the loading screen stays visible until the battlefield is ready
            var root = Show(new Node());
            var scene = new BattleScene();
            root.AddChild(scene);
            scene.Setup(world, 0, Settings.Now.Quality);
            var hud = new Hud();
            var layer = new CanvasLayer();
            root.AddChild(layer);
            layer.AddChild(hud);
            hud.Setup(scene, Leave);
            Launcher.ApplyAll(GetWindow());
            root.AddChild(_keeper = new DetailKeeper());
            Music.Play("battle");
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            Menu();
        }
    }

    private void Leave(string where)
    {
        if (where == "again" && _last != null)
        {
            _last.Seed++;
            Battle(_last);
        }
        else
            Menu();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            GetTree().Quit();
    }
}

/// <summary>Watches the frame rate in battle and lowers the sharpness of the picture a little when the computer cannot keep up.</summary>
public partial class DetailKeeper : Node
{
    private double _slow,
        _fast,
        _time;
    private int _step;
    private const int Steps = 4;

    public override void _Process(double delta)
    {
        double before = _time;
        if ((_time += delta) < 4)
            return;
        if (before < 4)
            Launcher.Loading(false);
        if (!Settings.Now.AdaptDetail)
            return;
        // a short hiccup does not count, only a lasting slow-down
        _slow = delta > 1 / 38.0 ? _slow + delta : Math.Max(0, _slow - delta * 2);
        _fast = delta < 1 / 57.0 ? _fast + delta : 0;
        if (_slow > 2.5 && _step < Steps)
        {
            _step++;
            Set();
        }
        else if (_fast > 25 && _step > 0)
        {
            _step--;
            Set();
        }
    }

    private void Set()
    {
        _slow = _fast = 0;
        GetViewport().Scaling3DScale = Settings.Now.Quality.RenderScale * (1 - 0.11f * _step);
    }
}
