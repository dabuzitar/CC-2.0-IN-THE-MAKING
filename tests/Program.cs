using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Meridian.Ai;
using Meridian.Sim;

// Runs the rules of the game without any window. Usage (from the project folder):
//   dotnet run -c Release --project tests -- check
//   dotnet run -c Release --project tests -- match averica rusovia hard hard medium 1
//   dotnet run -c Release --project tests -- ladder 24
//   dotnet run -c Release --project tests -- countries
//   dotnet run -c Release --project tests -- idle                 (how long does a player have who does nothing?)
//   dotnet run -c Release --project tests -- sides                (are both starting places equally good?)
//   dotnet run -c Release --project tests -- mirror doctrine      (or artillery, economy, intelligence, special, arsenal)
//   dotnet run -c Release --project tests -- launches             (when do the big missiles fly?)
//   dotnet run -c Release --project tests -- strikes              (what does every strike do to an undefended base?)
//   dotnet run -c Release --project tests -- march [units]        (does an army drive straight, smoothly and without pushing?)
//   dotnet run -c Release --project tests -- guard                (does a secured area hold? posts, intruders, return, jets in turns)
//   dotnet run -c Release --project tests -- sky [rounds] [jets|missiles] [tech]  (what gets through the air defence of a base, with or without research?)
//   dotnet run -c Release --project tests -- operations           (what changes after every special operation?)
//   dotnet run -c Release --project tests -- flight [unit] [file] (do aircraft obey the laws of flight? writes the track of one unit to a file)
//   dotnet run -c Release --project tests -- arena [unit]         (what each unit is worth for its price)

// stay in the background: half of the processor at low priority
Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) };

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../game/data"));
if (!Directory.Exists(root))
    root = Path.GetFullPath("game/data");
var data = GameData.Load(root);
foreach (var p in data.Problems)
    Console.WriteLine("DATA PROBLEM  " + p);
Console.WriteLine($"{data.Countries.Count} countries, {data.Entities.Count} units and buildings, {data.Weapons.Count} weapons, {data.Problems.Count} problems");

string Arg(int i, string other) => args.Length > i ? args[i] : other;
switch (Arg(0, "check"))
{
    case "check":
        return data.Problems.Count == 0 && data.Countries.Count > 0 ? 0 : 1;
    case "match":
        Single();
        return 0;
    case "maps":
        Maps();
        return 0;
    case "ships":
        return Ships();
    case "ladder":
        return Ladder(int.Parse(Arg(1, "24")));
    case "countries":
        return Countries(int.Parse(Arg(1, "1")));
    case "arena":
        return Arena(Arg(1, ""));
    case "sides":
        return Sides(int.Parse(Arg(1, "240")), int.Parse(Arg(2, "9000")));
    case "sky":
        return Sky(int.Parse(Arg(1, "8")), Arg(2, ""), Arg(3, "") == "tech");
    case "idle":
        return Idle(int.Parse(Arg(1, "6")));
    case "launches":
        return Launches(int.Parse(Arg(1, "8")));
    case "flight":
        return Flight(Arg(1, ""), Arg(2, ""), Arg(3, ""), Arg(4, "medium"));
    case "strikes":
        return Strikes();
    case "march":
        return March(int.Parse(Arg(1, "60")));
    case "guard":
        return GuardTest();
    case "operations":
        return Operations();
    case "mirror":
        return Mirror(Arg(1, "doctrine"), int.Parse(Arg(2, "5")), Arg(3, ""));
    default:
        Console.WriteLine("unknown test");
        return 2;
}

MatchSettings Settings(string a, string b, string da, string db, string size, int seed, string? place = null, string weather = "clear") =>
    new()
    {
        Location = place ?? a,
        MapSize = size,
        Seed = seed,
        Weather = weather,
        Players = [new PlayerSetup { Country = a, Difficulty = da }, new PlayerSetup { Country = b, Difficulty = db }],
    };

void Single()
{
    var s = Settings(
        Arg(1, "averica"),
        Arg(2, "rusovia"),
        Arg(3, "medium"),
        Arg(4, "medium"),
        Arg(5, "medium"),
        int.Parse(Arg(6, "1")),
        args.Length > 7 ? args[7] : null
    );
    var clock = Stopwatch.StartNew();
    var w = Match.Create(data, s);
    Console.WriteLine(
        $"map {w.Map.Layout} {w.Map.W}x{w.Map.H}, {w.Map.Fields.Count} fields, {w.Map.OilWells.Count} wells, {w.Map.Zones.Count} zones, {w.Map.CityBuildings.Count} city buildings, {w.City.People.Length} people, made in {clock.ElapsedMilliseconds} ms"
    );
    clock.Restart();
    int maxTick = 20 * 60 * 40;
    double worst = 0;
    var step = new Stopwatch();
    var notices = new Dictionary<string, int>();
    var firsts = new List<string>[] { [], [] };
    var known = new HashSet<string>();
    void First(int player, string what)
    {
        if (known.Add(player + what))
            firsts[player].Add($"{w.Time / 60:0.0} {what}");
    }
    while (!w.Over && w.Tick < maxTick)
    {
        if (w.Tick % 40 == 0)
            foreach (var p in w.Players.Take(2))
            {
                if (p.Rank > 1)
                    First(p.Id, "RANK " + p.Rank);
                foreach (string u in p.Upgrades)
                    First(p.Id, "(" + u + ")");
                foreach (var e in w.Of(p.Id))
                    if (
                        e.Site == null
                        && (e.Def.Role is Role.Airbase or Role.MissileComplex or Role.NuclearSilo or Role.SatelliteUplink or Role.Research || e.Def.IsAir)
                    )
                        First(p.Id, e.Def.Id);
            }
        step.Restart();
        w.Step();
        worst = Math.Max(worst, step.Elapsed.TotalMilliseconds);
        foreach (var e in w.Events)
            if (e.Kind == SimEventKind.Notice)
            {
                string k = e.Id is "cannot_build" or "not_available" ? e.Id + "[" + e.Text + "]" : e.Id;
                notices[k] = notices.GetValueOrDefault(k) + 1;
            }
        w.Events.Clear();
        if (w.Tick % 6000 == 0)
            Report(w);
    }
    Report(w);
    for (int i = 0; i < 2; i++)
        Console.WriteLine($"{w.Players[i].Country.Name} first: " + string.Join(", ", firsts[i]));
    Console.WriteLine(
        $"winner team {w.WinnerTeam} after {w.Time / 60:0.0} min; {clock.Elapsed.TotalSeconds:0.0} s real time, {w.Tick / clock.Elapsed.TotalSeconds:0} steps/s, slowest step {worst:0.0} ms"
    );
    Console.WriteLine("notices: " + string.Join(", ", notices.OrderByDescending(n => n.Value).Select(n => n.Key + " " + n.Value)));
    foreach (var p in w.Fighters)
    {
        var t = p.Stats;
        Console.WriteLine(
            $"{p.Name}: built {t.UnitsBuilt} units {t.BuildingsBuilt} buildings, lost {t.UnitsLost}/{t.BuildingsLost}, killed {t.UnitsKilled}/{t.BuildingsKilled}, strikes {t.StrikesFlown}, missiles {t.MissilesLaunched}, stopped {t.MissilesStopped}, civilians {t.CiviliansHarmed}, earned {t.MoneyEarned:0}, opinion {p.Opinion:0}, rank {p.Rank}, upgrades {p.Upgrades.Count}"
        );
    }
}

/// What the map generator makes: one line for every landscape and size.
void Maps()
{
    string[] places = ["averica", "polavia", "japora", "indara", "aegyra", "brazura", "chilena_alta", "norveig", "rusovia", "danmere", "thaimara"];
    if (args.Length > 1 && args[1] != "all")
        places = [args[1]];
    string[] sizes = args.Length > 2 && args[2] != "all" ? [args[2]] : ["small", "medium", "large"];
    int players = int.Parse(Arg(3, "2"));
    string pictures = Arg(4, "");
    int seeds = int.Parse(Arg(5, "1")); // more than one: only shows the maps with something wrong
    var jobs = places
        .Where(data.Countries.ContainsKey)
        .SelectMany(p => sizes.SelectMany(s => Enumerable.Range(int.Parse(Arg(6, "77")), seeds).Select(k => (p, s, k))))
        .ToList();
    var lines = new ConcurrentBag<string>();
    Parallel.ForEach(jobs, parallel, j =>
    {
        var clock = Stopwatch.StartNew();
        var m = MapGenerator.Create(data.Countries[j.p], data.Biomes[data.Countries[j.p].Biome], j.s, players, j.k);
        if (seeds > 1 && m.Flaw == "" && LooseEnds(m).Count == 0)
            return;
        if (pictures != "")
            Paint(m, Path.Combine(pictures, $"{j.p}_{j.s}_{players}_{j.k}.ppm"));
        lines.Add(
            $"{j.p, -13} {j.s, -7} seed {j.k} {m.Layout, -8} {m.W}x{m.H}, bases {Vector2.Distance(m.Starts[0], m.Starts[1]):0} m apart, trees {m.Props.Count(p => p.Kind == 0)}, bushes {m.Props.Count(p => p.Kind == 1)}, rocks {m.Props.Count(p => p.Kind == 2)}, houses {m.CityBuildings.Count}, zones {m.Zones.Count} ({string.Join(" ", m.Zones.Select(z => $"{z.Extent:0}"))}), roads {m.Roads.Count}, bridges {m.Bridges.Count}, heights {m.Heights.Min():0} to {m.Heights.Max():0} m, {clock.ElapsedMilliseconds} ms, attempts {m.Attempts}{(m.Flaw == "" ? "" : ", WRONG: " + m.Flaw)}{(LooseEnds(m) is { Count: > 0 } ends ? ", ROADS THAT END NOWHERE: " + string.Join(" ", ends.Select(e => $"{e.X:0},{e.Y:0}")) : "")}"
        );
    });
    foreach (string l in lines.OrderBy(l => l))
        Console.WriteLine(l);
}

/// Country roads have to end at another road, in a town, at a bridge or at the gate of a base.
List<Vector2> LooseEnds(GameMap m)
{
    var loose = new List<Vector2>();
    for (int i = 0; i < m.Roads.Count; i++)
        foreach (var end in new[] { m.Roads[i].A, m.Roads[i].B })
        {
            bool joined = m.Starts.Any(s => Vector2.Distance(s, end) < 60);
            for (int k = 0; k < m.Roads.Count && !joined; k++)
                joined = k != i && Geo.SegmentDistance(end, m.Roads[k].A, m.Roads[k].B) < 5;
            joined |= m.Zones.Any(z => z.IsRoute && Vector2.Distance(z.Pos, end) < 30);
            for (int a = 0; a < 48 && !joined; a++)
            {
                Vector2 p = m.Clamp(end + Geo.Dir(a * MathF.PI / 8) * (5 + a / 16 * 4));
                // its own surface counts as a road as well, so only streets beside it prove a town
                joined =
                    m.Kind[m.IndexOf(p)] is Ground.Urban or Ground.Bridge
                    || m.Kind[m.IndexOf(p)] == Ground.Road && !m.Roads.Any(r => Geo.SegmentDistance(m.Center(m.IndexOf(p)), r.A, r.B) < 9.5f);
            }
            if (!joined)
                loose.Add(end);
        }
    return loose;
}

// Every class of ship sails from its own harbour to the enemy's, and back below the bridge in the middle.
/// <summary>A plan of a map as a picture: water, land, roads, houses, woods, bases, harbours, fields and wells.</summary>
void Paint(GameMap m, string file)
{
    var rgb = new byte[m.W * m.H * 3];
    void Dot(int x, int y, int r, int g, int b)
    {
        if (!m.Inside(x, y))
            return;
        int i = m.Index(x, y) * 3;
        (rgb[i], rgb[i + 1], rgb[i + 2]) = ((byte)r, (byte)g, (byte)b);
    }
    for (int i = 0; i < m.W * m.H; i++)
    {
        int light = (int)Math.Clamp(m.HeightAt(m.Center(i)) * 5, -40, 90);
        var (r, g, b) = m.Kind[i] switch
        {
            Ground.Water => (24, 70, 120),
            Ground.Shallow => (70, 140, 170),
            Ground.Beach => (214, 196, 140),
            Ground.Cliff => (90, 80, 76),
            Ground.Road => (60, 60, 64),
            Ground.Bridge => (230, 90, 60),
            Ground.Urban => (170, 165, 160),
            _ => (80 + light, 120 + light, 60 + light / 2),
        };
        Dot(i % m.W, i / m.W, r, g, b);
    }
    foreach (var t in m.Props.Where(t => t.Kind == 0))
        Dot((int)(t.Pos.X / GameMap.Cell), (int)(t.Pos.Y / GameMap.Cell), 30, 70, 30);
    void Disc(Vector2 at, int size, int r, int g, int b)
    {
        for (int y = -size; y <= size; y++)
        for (int x = -size; x <= size; x++)
            if (x * x + y * y <= size * size)
                Dot((int)(at.X / GameMap.Cell) + x, (int)(at.Y / GameMap.Cell) + y, r, g, b);
    }
    foreach (var s in m.Starts)
        Disc(s, 8, 255, 40, 40);
    foreach (var h in m.Harbours)
        Disc(h, 5, 255, 255, 255);
    foreach (var f in m.Fields)
        Disc(f.Pos, 2, 255, 220, 0);
    foreach (var o in m.OilWells)
        Disc(o, 2, 10, 10, 10);
    using var file2 = File.Create(file);
    file2.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {m.W} {m.H} 255\n"));
    file2.Write(rgb);
}

// An army crosses the land, drives into a town and comes back. How straight is its way, how often do vehicles touch each other,
// how much do they slide sideways, and how sharply do they turn?
int March(int count)
{
    var lines = new ConcurrentBag<string>();
    string[] mix =
    [
        "tank_citadel",
        "tank_granit",
        "ifv_tracked",
        "ifv_wheeled",
        "scout_car",
        "inf_rifle",
        "inf_rifle",
        "inf_guided",
        "aa_wheeled",
        "howitzer_tracked",
        "tank_civet",
        "heavy_rampart",
        "inf_rifle",
        "rockets_light",
        "apc",
    ];
    Parallel.ForEach(new[] { "averica", "japora", "aegyra", "polavia" }, new ParallelOptions { MaxDegreeOfParallelism = 4 }, place =>
    {
        var settings = Settings(place, "rusovia", "easy", "easy", "medium", 3, place);
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        Vector2 home = w.Map.Starts[0],
            out_ = Geo.Normalize(new Vector2(w.Map.SizeX, w.Map.SizeY) / 2 - home);
        var town = w.Map.Zones.Where(z => z.IsCity).OrderBy(z => Vector2.Distance(z.Pos, home)).First();
        var army = new List<Entity>();
        for (int i = 0; i < count; i++)
        {
            var def = data.Entities[mix[i % mix.Length]];
            var spot = w.Movement.FreeSpotNear(home + out_ * 210 + Geo.Dir(i * 2.4f) * MathF.Sqrt(i) * 9, def.Move, 0);
            var e = w.Create(def, 0, spot, Geo.Angle(out_));
            e.Health = e.MaxHealth = 1e9f;
            army.Add(e);
        }
        w.Step();
        Vector2 far = w.Map.Center(w.Map.NearestPassable(home + out_ * 2300, MoveClass.Tracked));
        foreach (var (name, goal) in new[] { ("across the land", far), ("into the town", town.Pos), ("home", home + out_ * 200) })
        {
            w.Commands.Enqueue(new Command(CommandKind.Move, 0) { Units = [.. army.Select(e => e.Id)], Pos = goal });
            var from = army.ToDictionary(e => e.Id, e => e.Pos);
            var way = army.ToDictionary(e => e.Id, _ => 0f);
            var pace = army.ToDictionary(e => e.Id, e => e.Speed);
            var last = army.ToDictionary(e => e.Id, e => (e.Pos, e.Facing));
            double slide = 0,
                turned = 0,
                sharp = 0,
                moved = 0,
                touch = 0,
                brake = 0,
                still = 0,
                samples = 0;
            float start = w.Time,
                most = 0;
            var there = new List<float>();
            var arrived = new Dictionary<int, float>();
            var clock = new Stopwatch();
            while (w.Time < start + 300 && there.Count < army.Count)
            {
                clock.Start();
                w.Step();
                clock.Stop();
                w.Events.Clear();
                there.Clear();
                foreach (var e in army)
                {
                    var (pos, facing) = last[e.Id];
                    Vector2 step = e.Pos - pos;
                    float len = step.Length();
                    way[e.Id] += len;
                    if (e.Order.Kind == OrderKind.Idle)
                    {
                        there.Add(w.Time - start);
                        arrived.TryAdd(e.Id, w.Time - start);
                    }
                    else
                    {
                        samples++;
                        if (len < 0.02f)
                            still++;
                    }
                    if (e.Def.Kind != EntityKind.Infantry)
                    {
                        moved += len;
                        slide += MathF.Abs(step.X * e.Forward.Y - step.Y * e.Forward.X);
                        float turn = MathF.Abs(Geo.Wrap(e.Facing - facing));
                        turned += turn;
                        float side = turn * len * 400; // sideways acceleration in m/s2
                        if (side > 6)
                            sharp++;
                        most = MathF.Max(most, side);
                        if (pace[e.Id] - e.Speed > 0.55f)
                            brake++;
                    }
                    pace[e.Id] = e.Speed;
                    last[e.Id] = (e.Pos, e.Facing);
                }
                if (w.Tick % 10 == 0)
                    for (int i = 0; i < army.Count; i++)
                    for (int k = i + 1; k < army.Count; k++)
                        if (Vector2.Distance(army[i].Pos, army[k].Pos) < (army[i].Def.Radius + army[k].Def.Radius) * 0.72f)
                            touch += 0.5;
            }
            foreach (var e in army.Where(e => e.Order.Kind != OrderKind.Idle).Take(Arg(2, "") == "who" ? 6 : 0))
                lines.Add(
                    $"{place, -8} {name, -16}   missing {e.Def.Id} at {e.Pos.X:0},{e.Pos.Y:0}, {Vector2.Distance(e.Pos, e.Goal):0.0} m left, speed {e.Speed:0.0}, turning {e.Yaw:0.00}, "
                        + $"aside {e.Sidestep:0.00}, headway {(e.Headway > 99 ? 99 : e.Headway):0.0}, {(e.Reverse ? "reverse, " : "")}{(e.HasGoal ? "" : "no goal, ")}{(e.Field != null ? "shared way" : e.Path != null ? $"corner {e.PathStep} of {e.Path.Count}" : "no way")}, stuck {e.StuckTicks}"
                );
            if (Arg(2, "") == "who" && army.FirstOrDefault(e => e.Order.Kind != OrderKind.Idle) is { } lost)
                for (int i = 0; i < 120; i++)
                {
                    w.Step();
                    if (i % 4 == 0)
                        lines.Add(
                            $"{place, -8} {name, -16}   track {i, 4} {lost.Def.Id} at {lost.Pos.X:0.0},{lost.Pos.Y:0.0} faces {lost.Facing:0.00} speed {lost.Speed:0.0} yaw {lost.Yaw:0.00} aims {lost.Aim.X:0},{lost.Aim.Y:0} tick {lost.AimTick - w.Tick}"
                        );
                }
            float took = w.Time - start,
                shortest = army.Average(e => Vector2.Distance(from[e.Id], e.Pos));
            lines.Add(
                $"{place, -8} {name, -16} {there.Count, 3}/{army.Count} there after {took, 4:0} s (half of them {arrived.Values.Order().ElementAtOrDefault(army.Count / 2):0} s), way {way.Values.Average() / shortest:0.00}x as long as a straight line, "
                    + $"slides {slide / moved * 100, 4:0.0}%, turns {turned / moved * 57.3 * 100, 5:0} deg per 100 m, {sharp / 20, 5:0.0} s above 6 m/s2 (most {most:0}), "
                    + $"touching {touch, 5:0} s, stands still {still / Math.Max(samples, 1) * 100, 4:0.0}%, {clock.Elapsed.TotalMilliseconds / (took * 20):0.000} ms per step"
            );
        }
    });
    foreach (string l in lines.OrderBy(l => l))
        Console.WriteLine(l);
    return 0;
}

// A mixed group secures a circle between the bases. Three times an enemy group comes from another side.
int GuardTest()
{
    int faults = 0;
    var lines = new ConcurrentBag<string>();
    Parallel.ForEach(new[] { "averica", "japora", "polavia", "brazura" }, new ParallelOptions { MaxDegreeOfParallelism = 4 }, place =>
    {
        var settings = Settings(place, "rusovia", "easy", "easy", "medium", 3, place);
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        Vector2 home = w.Map.Starts[0],
            out_ = Geo.Normalize(new Vector2(w.Map.SizeX, w.Map.SizeY) / 2 - home);
        w.Create(data.Entities["power"], 0, home - out_ * 120, 0);
        w.Create(data.Entities["radar"], 0, home - out_ * 190, 0);
        var field = w.Create(data.Entities["airbase"], 0, home + new Vector2(20, 260), 0);
        Vector2 spot = w.Map.Center(w.Map.NearestPassable(home + out_ * 700, MoveClass.Tracked));
        var group = new List<Entity>();
        foreach (
            var (id, n) in new[]
            {
                ("inf_rifle", 8),
                ("inf_guided", 3),
                ("tank_citadel", 4),
                ("ifv_tracked", 2),
                ("aa_tracked", 2),
                ("howitzer_tracked", 2),
                ("heli_dragonfly", 1),
                ("jet_stormcrow", 3),
                ("inf_engineer", 1),
            }
        )
            for (int i = 0; i < n; i++)
            {
                var def = data.Entities[id];
                var e = w.Create(def, 0, def.NeedsAirbase ? field.Pos : w.Movement.FreeSpotNear(home + out_ * 200 + Geo.Dir(group.Count) * 30, def.Move, 0), 0);
                if (def.NeedsAirbase)
                    w.Air.Fields.Assign(e, field);
                group.Add(e);
            }
        w.Step();
        w.Commands.Enqueue(
            new Command(CommandKind.Secure, 0)
            {
                Units = [.. group.Select(e => e.Id)],
                Pos = spot,
                Number = 0,
            }
        );
        int flying = 0,
            steps = 0;
        void Run(float seconds)
        {
            for (float end = w.Time + seconds; w.Time < end; steps++)
            {
                w.Step();
                w.Events.Clear();
                flying += group.Count(e => e.Alive && e.Air != null && e.Flying);
            }
        }
        Run(150);
        var a = w.Guards.All.FirstOrDefault();
        if (a == null)
        {
            lines.Add($"{place}: NO AREA");
            Interlocked.Increment(ref faults);
            return;
        }
        string AtPost()
        {
            var ground = group.Where(e => e.Alive && e.Air == null && !e.Def.IsAir).ToList();
            int there = ground.Count(e => Vector2.Distance(e.Pos, a.Posts.GetValueOrDefault(e.Id)) < 12),
                inside = ground.Count(e => Vector2.Distance(e.Pos, a.Pos) < a.Radius);
            if (there < ground.Count * 0.85f)
                Interlocked.Increment(ref faults);
            return $"{there}/{ground.Count} at their posts ({inside} inside the circle)";
        }
        lines.Add($"{place, -8} 0  radius {a.Radius:0} m, after 150 s {AtPost()}, jets in the air {flying / (float)steps:0.0} on average");
        for (int wave = 1; wave <= 3; wave++)
        {
            Vector2 side = Geo.Dir(Geo.Angle(out_) + wave * 2.1f);
            var foes = new List<Entity>();
            foreach (var (id, n) in new[] { ("inf_rifle", 4), ("tank_granit", 2), ("scout_car", 1) })
                for (int i = 0; i < n; i++)
                {
                    var def = data.Entities[id];
                    foes.Add(w.Create(def, 1, w.Movement.FreeSpotNear(w.Map.Clamp(a.Pos + side * 520 + Geo.Dir(foes.Count) * 15, 30), def.Move, 0), 0));
                }
            w.Step();
            w.Commands.Enqueue(new Command(CommandKind.AttackMove, 1) { Units = [.. foes.Select(e => e.Id)], Pos = a.Pos });
            float from = w.Time;
            while (w.Time < from + 200 && foes.Any(e => e.Alive))
                Run(1);
            int dead = foes.Count(e => !e.Alive),
                left = group.Count(e => e.Alive);
            float took = w.Time - from;
            Run(60);
            if (dead < foes.Count)
                Interlocked.Increment(ref faults);
            lines.Add($"{place, -8} {wave}  {dead}/{foes.Count} intruders dead after {took:0} s, {left}/{group.Count} guards alive, a minute later {AtPost()}");
        }
    });
    foreach (string l in lines.Order())
        Console.WriteLine(l);
    Console.WriteLine($"{faults} faults");
    return faults == 0 ? 0 : 1;
}

int Ships()
{
    var lines = new ConcurrentBag<string>();
    int faults = 0;
    Parallel.ForEach(new[] { "small", "medium", "large" }, parallel, size =>
    {
        // the place that is asked for, or one with a strait; ships must arrive on any map
        var settings = Settings("japora", "rusovia", "easy", "easy", size, 5, Arg(1, "japora"));
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        foreach (var def in data.Entities.Values.Where(d => d.IsNaval && d.Speed > 0 && !d.IsBuilding))
        {
            var ship = w.Create(def, 0, w.Movement.FreeSpotNear(w.Map.Harbours[0], def.Move, 0), 0);
            ship.Health = ship.MaxHealth = 1e9f;
            Vector2 start = ship.Pos;
            string line = $"{size, -7} {def.Id, -18}";
            foreach (Vector2 goal in new[] { w.Map.Harbours[1], start })
            {
                w.Commands.Enqueue(new Command(CommandKind.Move, 0) { Units = [ship.Id], Pos = goal });
                float from = w.Time,
                    way = Vector2.Distance(ship.Pos, goal);
                while (w.Time < from + 1500 && (w.Time < from + 3 || ship.Order != Order.Idle))
                {
                    w.Step();
                    w.Events.Clear();
                }
                float left = Vector2.Distance(ship.Pos, goal);
                line += $"  {way:0} m in {w.Time - from:0} s, {left:0} m short";
                if (left > 120)
                    Interlocked.Increment(ref faults);
            }
            lines.Add(line);
            ship.Health = 0;
        }
    });
    foreach (string l in lines.OrderBy(l => l))
        Console.WriteLine(l);
    Console.WriteLine($"{faults} ships did not arrive");
    return faults == 0 ? 0 : 1;
}

void Report(World w)
{
    foreach (var p in w.Fighters)
    {
        var mine = w.Of(p.Id).ToList();
        var i = p.Income;
        Console.WriteLine(
            $"{w.Time / 60, 5:0.0} {p.Name, -9} ${p.Money, -6:0} +{i.Total, -5:0}/min (mat {i.Materials:0} oil {i.Oil:0} city {i.Cities:0} trade {i.Trade:0}) pow {p.PowerMade}/{p.PowerUsed} op {p.Opinion:0} int {string.Join("/", p.Intel.Select(x => x.ToString("0")))} | "
                + string.Join(" ", mine.GroupBy(e => e.Def.Role).OrderBy(g => g.Key).Select(g => $"{g.Key}{(g.Count() > 1 ? "x" + g.Count() : "")}"))
        );
    }
}

(int Winner, float Minutes, string Error, float Score) Play(MatchSettings s, float limitMinutes)
{
    try
    {
        var w = Match.Create(data, s);
        int max = (int)(20 * 60 * limitMinutes);
        while (!w.Over && w.Tick < max)
        {
            w.Step();
            w.Events.Clear();
        }
        float Strength(int id) => w.Of(id).Sum(e => e.Def.Cost * e.HealthShare) + w.Players[id].Money * 0.5f;
        float a = Strength(0),
            b = Strength(1);
        int winner =
            w.Over
                ? (
                    w.WinnerTeam == 1 ? 0
                    : w.WinnerTeam == 2 ? 1
                    : -1
                )
            : a > b * 1.6f ? 0
            : b > a * 1.6f ? 1
            : -1;
        return (winner, w.Time / 60, "", a / MathF.Max(1, a + b));
    }
    catch (Exception e)
    {
        return (-1, 0, e.GetType().Name + ": " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim(), 0.5f);
    }
}

int Ladder(int n)
{
    // the same country on both sides, sides swapped every other game, so only the difficulty decides
    string[] names = ["averica", "rusovia", "sinovia", "germavia", "turkara", "brazura", "indara", "aegyra", "japora", "polavia", "naijara", "ukravia"];
    int failed = 0;
    foreach (var (strong, weak) in new[] { ("medium", "easy"), ("hard", "medium"), ("hard", "easy") })
    {
        var results = new ConcurrentBag<(int Winner, float Minutes, string Error, float Score)>();
        int wins = 0,
            losses = 0;
        Parallel.For(0, n, parallel, i =>
        {
            bool swap = i % 2 == 1;
            string c = names[i / 2 % names.Length];
            var r = Play(Settings(c, c, swap ? weak : strong, swap ? strong : weak, i % 3 == 0 ? "small" : "medium", 100 + i), 45);
            results.Add(r);
            if (r.Winner >= 0)
            {
                if (r.Winner == 0 != swap)
                    Interlocked.Increment(ref wins);
                else
                    Interlocked.Increment(ref losses);
            }
        });
        foreach (var e in results.Where(r => r.Error != "").Select(r => r.Error).Distinct())
        {
            Console.WriteLine("ERROR " + e);
            failed++;
        }
        Console.WriteLine(
            $"{strong} against {weak}: {wins} won, {losses} lost, {n - wins - losses} undecided, average length {results.Average(r => r.Minutes):0.0} min"
        );
        if (wins < n * 0.75)
            failed++;
    }
    return failed == 0 ? 0 : 1;
}

int Countries(int rounds)
{
    // every country plays both sides against a middle power
    string[] rivals = ["polavia", "irakesh", "chilena_alta"];
    var ids = data.Countries.Keys.OrderBy(x => x).ToList();
    var score = new ConcurrentDictionary<string, List<float>>();
    var errors = new ConcurrentBag<string>();
    var minutes = new ConcurrentBag<float>();
    int undecided = 0,
        firstSide = 0,
        secondSide = 0;
    var jobs = ids.SelectMany(id => Enumerable.Range(0, rounds * 2).Select(k => (id, k))).ToList();
    Parallel.ForEach(jobs, parallel, job =>
    {
        string rival = rivals[(job.k / 2 + job.id.Length) % rivals.Length];
        bool swap = job.k % 2 == 1;
        var s = Settings(swap ? rival : job.id, swap ? job.id : rival, "medium", "medium", "small", 500 + job.k * 7 + job.id.Length, job.id);
        var r = Play(s, 40);
        if (r.Error != "")
            errors.Add(job.id + ": " + r.Error);
        minutes.Add(r.Minutes);
        if (r.Winner < 0)
            Interlocked.Increment(ref undecided);
        else if (r.Winner == 0)
            Interlocked.Increment(ref firstSide);
        else
            Interlocked.Increment(ref secondSide);
        float v =
            r.Winner < 0 ? 0.5f
            : r.Winner == (swap ? 1 : 0) ? 1
            : 0;
        lock (score)
        {
            if (!score.TryGetValue(job.id, out var l))
                score[job.id] = l = [];
            l.Add(v);
        }
    });
    foreach (var e in errors.Distinct())
        Console.WriteLine("ERROR " + e);
    foreach (var g in ids.GroupBy(id => data.Countries[id].Power).OrderBy(g => g.Key))
        Console.WriteLine($"power {g.Key}: {g.Count()} countries, win share {g.Average(id => score[id].Average()):0.00}");
    void By(string what, Func<CountryDef, string> key)
    {
        Console.WriteLine(
            what
                + ": "
                + string.Join(
                    ", ",
                    ids.GroupBy(id => key(data.Countries[id]))
                        .OrderByDescending(g => g.Average(id => score[id].Average()))
                        .Select(g => $"{g.Key} {g.Average(id => score[id].Average()):0.00} ({g.Count()})")
                )
        );
    }
    By("doctrine", c => c.Doctrine);
    By("artillery", c => c.Artillery);
    By("economy", c => c.Economy);
    By("intelligence", c => c.Intelligence);
    By("special", c => c.Special);
    Console.WriteLine(
        $"{jobs.Count} matches, {errors.Count} errors, {undecided} undecided, first side won {firstSide}, second side {secondSide}, average {minutes.Average():0.0} min, longest {minutes.Max():0.0} min"
    );
    return errors.IsEmpty ? 0 : 1;
}

/// How long does a player have who does nothing at all? Shows the first shot at the base and the defeat, per level and map size.
int Idle(int matches)
{
    foreach (string level in new[] { "easy", "medium", "hard" })
    foreach (string size in new[] { "small", "medium", "large" })
    {
        var hits = new ConcurrentBag<float>();
        var ends = new ConcurrentBag<float>();
        Parallel.For(0, matches, parallel, i =>
        {
            string[] foes = ["rusovia", "sinovia", "averica", "polavia", "brazura", "turkara"];
            var s = Settings("averica", foes[i % foes.Length], "medium", level, size, 300 + i, i % 2 == 0 ? "averica" : foes[i % foes.Length]);
            s.Players[0].Computer = false;
            var w = Match.Create(data, s);
            float first = 0;
            while (!w.Over && w.Tick < 20 * 60 * 40)
            {
                w.Step();
                w.Events.Clear();
                if (first == 0 && w.Entities.Any(e => e.Owner == 0 && e.Health < e.MaxHealth * 0.97f))
                    first = w.Time / 60;
            }
            hits.Add(first == 0 ? 40 : first);
            ends.Add(w.Time / 60);
        });
        Console.WriteLine(
            $"{level, -7} {size, -7} first shots after {hits.Min():0.0} to {hits.Max():0.0} min (usually {hits.OrderBy(x => x).ElementAt(hits.Count / 2):0.0}), defeated after {ends.Min():0.0} to {ends.Max():0.0} min"
        );
    }
    return 0;
}

/// A new aircraft on its stand, ready to fly. Null when the base is full.
Entity? Station(World w, EntityDef d, Entity field)
{
    if (Airfields.FreeStand(field, d) < 0)
        return null;
    var jet = w.Create(d, field.Owner, field.Pos, field.Facing);
    w.Air.Fields.Park(jet, field);
    return jet;
}

/// Sends every aircraft from its stand to a target far away and back, and watches whether it obeys the laws of flight.
/// With one aircraft and a file name the whole track is written down; a strike and a map size can follow.
int Flight(string only, string file, string strike, string size)
{
    int faults = 0;
    Console.WriteLine("figures at 110 m with half fuel and no load");
    Console.WriteLine(
        $"{"", -20} {"stall", 6} {"dry", 6} {"burner", 7} {"Mach", 5} {"7 g circle", 11} {"holds", 6} {"climbs", 7} {"take-off", 9} {"run, full load", 15}"
    );
    foreach (var d in data.Entities.Values.Where(d => d.Flight != null).OrderBy(d => d.Kind).ThenBy(d => d.Id))
    {
        var f = d.Flight!;
        float load = MathF.Min(7, f.MaxG),
            top = FlightModel.TopSpeed(f, f.Mass, true),
            heavy = f.Mass + d.Loads.Select(l => data.Weapons[data.Strikes[l.Key].Weapon].Mass * l.Value).DefaultIfEmpty(0).Max(),
            v = d.Speed,
            pressure = 0.5f * 1.21f * v * v * f.Wing,
            lift = f.Mass * 9.81f / pressure,
            climb = (FlightModel.ThrustAt(f, v, true) - pressure * (FlightModel.DragAt(f, v / 340) + f.Induced * lift * lift)) * v / (f.Mass * 9.81f);
        Console.WriteLine(
            $"{d.Id, -20} {FlightModel.StallSpeed(f, f.Mass), 4:0}   {FlightModel.TopSpeed(f, f.Mass, false), 4:0}   {top, 5:0}   {top / 340, 5:0.00} {FlightModel.TurnRadius(v, load), 7:0} m   {FlightModel.SustainedLoad(f, f.Mass, v, true), 4:0.0} g {climb, 4:0} m/s {FlightModel.TakeOffRun(f, f.Mass), 6:0} m {FlightModel.TakeOffRun(f, heavy), 10:0} m"
        );
    }
    Console.WriteLine("one strike each, 3 aircraft, on a building in the enemy base");
    var lines = new ConcurrentDictionary<string, string>();
    var track = new List<string>();
    Parallel.ForEach(data.Entities.Values.Where(d => d.NeedsAirbase && (only == "" || d.Id == only)), parallel, d =>
    {
        var settings = Settings("averica", "rusovia", "medium", "medium", size, 5, "polavia");
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        foreach (var p in w.Players.Take(2))
        {
            p.Money = 90000;
            foreach (string u in data.Upgrades.Keys)
                p.Upgrades.Add(u);
        }
        var field = w.Create(data.Entities["airbase"], 0, w.Players[0].Home + new Vector2(0, 190), 0);
        var target = w.Create(data.Entities[strike == "sea" ? "ship_corvette" : "factory"], 1, w.Players[1].Home + new Vector2(90, 90), 0);
        var jets = new List<Entity>();
        for (int i = 0; i < 3 && Station(w, d, field) is { } jet; i++)
            jets.Add(jet);
        w.Step();
        string load =
            strike != ""
                ? strike
                : d.Loads.Keys.First(k =>
                    data.Strikes[k].Pattern is StrikePattern.Point or StrikePattern.Spread
                    && data.Weapons[data.Strikes[k].Weapon].Projectile == ProjectileKind.Bomb
                );
        w.Commands.Enqueue(
            new Command(CommandKind.Strike, 0)
            {
                Id = load,
                Units = [.. jets.Select(j => j.Id)],
                Pos = target.Pos,
                Pos2 = target.Pos + new Vector2(200, 0),
                Target = data.Strikes[load].Pattern == StrikePattern.Line ? 0 : target.Id,
            }
        );
        float slowest = 999,
            fastest = 0,
            hardest = 0,
            steepest = 0,
            lowest = 999,
            jump = 0,
            off = 0,
            hit = 0,
            mach = 0,
            nearest = 1e9f,
            stall = FlightModel.StallSpeed(d.Flight!, d.Flight!.Mass, true);
        int tick = 0;
        var said = new Dictionary<int, AirPhase>();
        var log = new List<string>();
        for (; tick < 20 * 420; tick++)
        {
            w.Step();
            foreach (var e in w.Events)
                if (e.Kind == SimEventKind.SonicBoom && mach == 0)
                    mach = w.Time;
            w.Events.Clear();
            if (hit == 0 && target.Health < target.MaxHealth - 1)
                hit = w.Time;
            foreach (var j in jets.Where(j => !j.Alive && said.TryAdd(-j.Id, AirPhase.Parked)))
                log.Add(
                    $"LOST {w.Time:0} {j.Air!.Phase} {j.Air.Leg} at {j.Alt:0} m, {j.Speed:0} m/s, {Vector2.Distance(j.Pos, field.Pos):0} m from home, hit by {w.Get(j.LastHitBy)?.Def.Id ?? "?"} {(w.Tick - j.LastHitTick) / 20f:0.0} s before"
                );
            foreach (var j in jets.Where(j => j.Alive))
            {
                var f = j.Flight!;
                if (said.GetValueOrDefault(j.Id, AirPhase.Parked) != j.Air!.Phase)
                {
                    said[j.Id] = j.Air.Phase;
                    if (j == jets[0])
                        log.Add($"{j.Air.Phase} {w.Time:0}");
                }
                if (file != "")
                    lock (track)
                        track.Add(
                            FormattableString.Invariant(
                                $"{jets.IndexOf(j)};{w.Time:0.00};{j.Pos.X:0.0};{j.Pos.Y:0.0};{j.Alt:0.0};{w.Map.SurfaceAt(w.Map.Clamp(j.Pos)):0.0};{j.Speed:0.0};{f.Bank:0.000};{f.Climb:0.000};{f.Load:0.00};{f.Throttle:0.00};{(f.Burner ? 1 : 0)};{j.Air.Phase};{j.Air.Leg}"
                            )
                        );
                float moved = Vector2.Distance(j.Pos, j.PrevPos);
                jump = MathF.Max(jump, moved - j.Speed / 20);
                if (!j.Flying)
                    continue;
                if (off == 0)
                    off = w.Time;
                if (j.Air.Phase != AirPhase.TakeOff && j.Air.Phase != AirPhase.Landing)
                    slowest = MathF.Min(slowest, j.Speed);
                fastest = MathF.Max(fastest, j.Speed);
                hardest = MathF.Max(hardest, f.Load);
                steepest = MathF.Max(steepest, MathF.Abs(f.Bank) * 57.3f);
                if (j.Air.Phase == AirPhase.Flying)
                    lowest = MathF.Min(lowest, j.Alt - MathF.Max(0, w.Map.SurfaceAt(w.Map.Clamp(j.Pos))));
                nearest = MathF.Min(nearest, Vector2.Distance(j.Pos, target.Pos));
            }
            if (tick > 400 && jets.All(j => !j.Alive || j.Air!.Phase == AirPhase.Parked))
                break;
        }
        int back = jets.Count(j => j.Alive && j.Air!.Phase == AirPhase.Parked);
        bool good = back == jets.Count && slowest > stall * 0.98f && lowest > 12 && jump < 0.6f && hit > 0;
        if (!good)
            Interlocked.Increment(ref faults);
        lines[d.Id] =
            $"{(good ? "   " : "!! ")}{d.Id, -20} {load, -10} first hit {hit, 4:0} s, all home after {w.Time, 4:0} s, {back}/{jets.Count} back, speed {slowest:0}..{fastest:0} m/s (falls below {stall:0}), {hardest:0.0} g, bank {steepest:0}°, lowest {lowest:0} m, target {target.HealthShare * 100:0}%, Mach 1 {(mach > 0 ? $"after {mach:0} s" : "never")}, jump {jump:0.0} | {string.Join(", ", log)}";
    });
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);
    if (file != "")
        File.WriteAllLines(file, track);
    if (only != "")
        return faults == 0 ? 0 : 1;

    Console.WriteLine("helicopters and drones: 1500 m to a place, then two minutes there");
    foreach (var d in data.Entities.Values.Where(d => d.IsAir && !d.NeedsAirbase).OrderBy(d => d.Id))
    {
        var settings = Settings("averica", "rusovia", "medium", "medium", "medium", 5, "polavia");
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        var u = w.Create(d, 0, w.Players[0].Home, 0);
        Vector2 goal = w.Players[0].Home + Geo.Normalize(new Vector2(w.Map.SizeX, w.Map.SizeY) / 2 - w.Players[0].Home) * 1500;
        w.Step();
        w.Commands.Enqueue(new Command(CommandKind.Move, 0) { Units = [u.Id], Pos = goal });
        float there = 0,
            slowest = 999,
            far = 0,
            lean = 0,
            over = 0;
        for (int t = 0; t < 20 * 200 && u.Alive; t++)
        {
            w.Step();
            w.Events.Clear();
            float dist = Vector2.Distance(u.Pos, goal);
            if (there == 0 && dist < (d.Move == MoveClass.Wing ? 450 : 60))
                there = w.Time;
            lean = MathF.Max(lean, MathF.Max(MathF.Abs(u.Flight!.Bank), MathF.Abs(u.Flight.Nose)) * 57.3f);
            if (there == 0 || w.Time < there + 25)
            {
                if (there > 0)
                    over = MathF.Max(over, dist);
                continue;
            }
            slowest = MathF.Min(slowest, u.Speed);
            far = MathF.Max(far, dist);
        }
        bool wing = d.Move == MoveClass.Wing,
            good = u.Alive && there > 0 && (wing ? slowest > FlightModel.StallSpeed(d.Flight!, d.Flight!.Mass) && far < 460 && lean < 65 : far < 20);
        if (!good)
            faults++;
        Console.WriteLine(
            $"{(good ? "   " : "!! ")}{d.Id, -18} there after {there:0} s, flies past by {over:0} m, then {(wing ? $"circles within {far:0} m, never slower than {slowest:0} m/s" : $"stands within {far:0} m")}, leans up to {lean:0}°"
        );
    }
    Console.WriteLine($"{faults} faults");
    return faults == 0 ? 0 : 1;
}

/// A plain attack order for every aircraft, with the weapons that it always carries, against a building without air defence.
void PlainAttacks()
{
    var lines = new ConcurrentDictionary<string, string>();
    Parallel.ForEach(data.Entities.Values.Where(d => d.NeedsAirbase), parallel, d =>
    {
        var settings = Settings("averica", "rusovia", "medium", "medium", "small", 5, "averica");
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        var field = w.Create(data.Entities["airbase"], 0, w.Players[0].Home + new Vector2(0, 190), 0);
        var target = w.Create(data.Entities["factory"], 1, w.Players[1].Home + new Vector2(90, 90), 0);
        var jets = new List<Entity>();
        for (int i = 0; i < 2 && Station(w, d, field) is { } jet; i++)
            jets.Add(jet);
        w.Step();
        w.Commands.Enqueue(new Command(CommandKind.Attack, 0) { Units = [.. jets.Select(j => j.Id)], Target = target.Id });
        var hits = new List<string>();
        float least = 1;
        for (int t = 0; t < 20 * 200; t++)
        {
            w.Step();
            least = MathF.Min(least, target.Alive ? target.HealthShare : 0);
            foreach (var e in w.Events.Where(e => e.Kind == SimEventKind.Explosion && e.Player == 0))
                hits.Add($"{Vector2.Distance(new(e.From.X, e.From.Z), target.Pos):0}");
            w.Events.Clear();
        }
        lines[d.Id] =
            $"   attack      {d.Id, -20} x{jets.Count}  target down to {least * 100, 3:0}%, hits at a distance of {string.Join(" ", hits.Take(14))} m";
    });
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);
}

/// Every strike with every carrier against the same small base without air defence: it must fly, arrive and do harm.
int Strikes()
{
    PlainAttacks();
    var jobs = data
        .Strikes.Values.SelectMany(s =>
            data.Entities.Values.Where(d => s.Method == StrikeMethod.Silo ? d.Super?.Fits(s.Id) == true : d.Strikes.Contains(s.Id))
                .Select(d => (Strike: s, Carrier: d))
        )
        .ToList();
    var lines = new ConcurrentDictionary<string, string>();
    int useless = 0;
    Parallel.ForEach(jobs, parallel, job =>
    {
        var (s, d) = job;
        // ships are attacked where ships are
        var settings = Settings("averica", "rusovia", "medium", "medium", "small", 5, s.Id == "sea" ? "japora" : "averica");
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        foreach (var p in w.Players.Take(2))
        {
            p.Money = 90000;
            foreach (string u in data.Upgrades.Keys)
                p.Upgrades.Add(u);
        }
        Vector2 home = w.Players[1].Home + (w.Players[0].Home - w.Players[1].Home) * 0.16f;
        var foes = new List<Entity>();
        foreach (
            var (id, x, y) in new[]
            {
                ("factory", 0, 0),
                ("power", 84, 6),
                ("barracks", -80, 10),
                ("radar", 8, 76),
                ("sam_site", 66, 74),
                ("tank_granit", 26, -56),
                ("tank_granit", 38, -56),
                ("inf_rifle", -26, -50),
                ("inf_rifle", -34, -52),
                ("gun_truck", -12, -56),
            }
        )
            foes.Add(w.Create(data.Entities[id], 1, home + new Vector2(x, y), 0));
        foreach (var f in foes.Where(f => f.Def.Id == "sam_site"))
            f.DisabledUntil = int.MaxValue;
        if (s.Id == "sea")
            foes.Add(w.Create(data.Entities["ship_corvette"], 1, w.Map.Harbours.MinBy(h => Vector2.Distance(h, w.Players[1].Home)), 0));
        var mine = new List<Entity>();
        Vector2 start = w.Players[0].Home;
        if (d.NeedsAirbase)
        {
            var field = w.Create(data.Entities["airbase"], 0, start + new Vector2(0, 190), 0);
            for (int i = 0; i < 3 && Station(w, d, field) is { } jet; i++)
                mine.Add(jet);
        }
        else
            mine.Add(w.Create(d, 0, start + new Vector2(90, 90), 0));
        if (mine[0].Super != null)
            mine[0].Super!.Charge = 1;
        w.Step();
        float before = foes.Sum(f => f.Health);
        float arrives = 0;
        // the player points at one thing; strikes on an area or along a line take the middle of the base
        var aim = foes.First(f =>
            f.Def.Id
            == s.Id switch
            {
                "sea" => "ship_corvette",
                "radar_hunt" => "radar",
                _ => "factory",
            }
        );
        w.Commands.Enqueue(
            new Command(CommandKind.Strike, 0)
            {
                Id = s.Id,
                Units = [.. mine.Select(m => m.Id)],
                Pos = aim.Pos,
                Pos2 = aim.Pos + new Vector2(200, 0),
                Target = s.Pattern is StrikePattern.Point or StrikePattern.Spread ? aim.Id : 0,
            }
        );
        float least = before,
            left = 1;
        for (int t = 0; t < 20 * 150; t++)
        {
            w.Step();
            w.Events.Clear();
            float now = foes.Sum(f => f.Alive ? f.Health : 0);
            if (now < before - 1 && arrives == 0)
                arrives = w.Time;
            least = MathF.Min(least, now);
            left = MathF.Min(left, aim.Alive ? aim.HealthShare : 0);
        }
        float share = 100 * (before - least) / before;
        if (share < 3)
            Interlocked.Increment(ref useless);
        lines[s.Id + d.Id] =
            $"{(share < 3 ? "!! " : "   ")}{s.Id, -11} {d.Id, -20} x{mine.Count}  hits after {arrives, 4:0} s, target down to {left * 100, 3:0}%, {share, 3:0}% of the base, destroyed: {string.Join(" ", foes.Where(f => !f.Alive).Select(f => f.Def.Id).GroupBy(x => x).Select(g => g.Count() > 1 ? g.Count() + "x" + g.Key : g.Key))}";
    });
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);
    Console.WriteLine($"{jobs.Count} combinations, {useless} without effect");
    return useless == 0 ? 0 : 1;
}

/// Runs the same quiet minute with and without every special operation and shows what is different afterwards.
int Operations()
{
    int useless = 0;
    var lines = new ConcurrentDictionary<string, string>();
    Parallel.ForEach(data.Operations.Values, parallel, o =>
    {
        string army = o.Special ? data.Countries.Values.First(c => c.Special == o.Id).Id : "averica";
        var (with, without) = (Quiet(army, o, true), Quiet(army, o, false));
        var changes = with
            .Keys.Where(k => MathF.Abs(with[k] - without[k]) > MathF.Max(0.4f, MathF.Abs(without[k]) * 0.002f))
            .Select(k => $"{k} {without[k]:0} -> {with[k]:0}")
            .ToList();
        // the price alone is no effect
        bool works = changes.Any(c => !c.StartsWith("own money")) || with["own money"] > without["own money"];
        if (!works)
            Interlocked.Increment(ref useless);
        lines[o.Id] = $"{(works ? "   " : "!! ")}{o.Id, -22} {string.Join(", ", changes)}";
    });
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);
    Console.WriteLine($"{data.Operations.Count} operations, {useless} without effect");
    return useless == 0 ? 0 : 1;

    Dictionary<string, float> Quiet(string army, OperationDef o, bool run)
    {
        var settings = Settings(army, "polavia", "medium", "medium", "small", 5, "averica");
        foreach (var p in settings.Players)
            p.Computer = false;
        var w = Match.Create(data, settings);
        var (me, foe) = (w.Players[0], w.Players[1]);
        foreach (var p in w.Players.Take(2))
        {
            p.Money = 20000;
            foreach (string u in data.Upgrades.Keys)
                p.Upgrades.Add(u);
        }
        me.Rank = data.Rules.RankNames.Length;
        string[] town =
        [
            "power",
            "power",
            "power",
            "logistics",
            "barracks",
            "factory",
            "radar",
            "intel_centre",
            "satellite_uplink",
            "trade",
            "research",
            "airbase",
            "gun_post",
            "interceptor_site",
        ];
        foreach (var p in w.Players.Take(2))
            for (int i = 0; i < town.Length; i++)
                w.Create(data.Entities[town[i]], p.Id, p.Home + Geo.Dir(i * MathF.Tau / town.Length) * (town[i] == "airbase" ? 300 : 170), 0);
        Vector2 there = foe.Home + Geo.Normalize(me.Home - foe.Home) * 90,
            here = me.Home + Geo.Normalize(foe.Home - me.Home) * 90;
        for (int i = 0; i < 6; i++)
        {
            w.Create(data.Entities[i < 3 ? "tank_granit" : "gun_truck"], 1, there + Geo.Dir(i) * 24, 0);
            w.Create(data.Entities["tank_granit"], 0, here + Geo.Dir(i) * 24, 0);
        }
        w.Step();
        foreach (var e in w.Of(0))
            e.Health *= 0.5f;
        foe.Intel[0] = 60;
        me.Intel[1] = 20;
        bool own = o.Effect is OperationEffect.Smoke or OperationEffect.RepairAll;
        Vector2 at =
            own ? here
            : o.Effect == OperationEffect.Sabotage ? w.Of(1).First(e => e.Def.Role == Role.Factory).Pos
            : there;
        if (run)
            w.Commands.Enqueue(
                new Command(CommandKind.Operation, 0)
                {
                    Id = o.Id,
                    Pos = at,
                    Pos2 = there + new Vector2(260, 0),
                }
            );
        var sums = new Dictionary<string, float>();
        void Most(string key, float value) => sums[key] = MathF.Max(sums.GetValueOrDefault(key), value);
        for (int t = 0; t < 20 * 60; t++)
        {
            w.Step();
            w.Events.Clear();
            if (t % 10 != 0)
                continue;
            Most("enemies seen", w.Of(1).Count(e => w.Vision.CanSee(0, e)));
            Most("enemy machines switched off", w.Of(1).Count(e => e.DisabledUntil > w.Tick));
            Most("enemy radar jammed", foe.RadarJammedUntil > w.Tick ? 1 : 0);
            Most("enemy satellites blind", foe.SatelliteJamUntil > w.Tick ? 1 : 0);
            Most("enemy without power", foe.Blackout ? 1 : 0);
            Most("scan", me.ScanUntil > w.Tick ? 1 : 0);
            Most("counter-intelligence", me.CounterIntelUntil > w.Tick ? 1 : 0);
            Most("trade deal", me.DealUntil > w.Tick ? 1 : 0);
            Most("production boost", me.OverdriveUntil > w.Tick ? 1 : 0);
            Most("units boosted", w.Of(0).Count(e => e.BoostUntil > w.Tick));
            Most("buildings fortified", w.Of(0).Count(e => e.FortifiedUntil > w.Tick));
            Most("units in smoke", w.Of(0).Count(e => e.SmokeUntil > w.Tick));
            Most("own units", w.Of(0).Count(e => !e.Def.IsBuilding));
        }
        sums["own money"] = me.Money;
        sums["enemy money"] = foe.Money;
        sums["intelligence"] = me.Intel[1];
        sums["enemy intelligence"] = foe.Intel[0];
        sums["own health"] = w.Of(0).Sum(e => e.Health);
        sums["enemy health"] = w.Of(1).Sum(e => e.Health);
        sums["enemy units"] = w.Of(1).Count(e => !e.Def.IsBuilding);
        return sums;
    }
}

/// When the computer players own and fire their first missile complex or silo.
int Launches(int matches)
{
    foreach (string level in new[] { "medium", "hard" })
    {
        var lines = new ConcurrentBag<(float Built, float Fired, float End, int Count, int Stopped)>();
        int silos = 0,
            lost = 0;
        // seconds: loading, loading without electricity, loaded and waiting
        var spent = new long[3];
        Parallel.For(0, matches, parallel, i =>
        {
            string[] foes = ["rusovia", "sinovia", "polavia", "britavia", "indara", "turkara"];
            var w = Match.Create(
                data,
                Settings(
                    "averica",
                    foes[i % foes.Length],
                    level,
                    level,
                    i % 2 == 0 ? "medium" : "large",
                    700 + i,
                    i % 3 == 0 ? "averica" : foes[i % foes.Length]
                )
            );
            float built = 0,
                fired = 0;
            var known = new Dictionary<int, bool>();
            while (!w.Over && w.Tick < 20 * 60 * 40)
            {
                w.Step();
                w.Events.Clear();
                if (w.Tick % 20 != 0)
                    continue;
                if (built == 0 && w.Entities.Any(e => e.Def.Super != null && e.Site == null))
                    built = w.Time / 60;
                foreach (var e in w.Entities.Where(e => e.Alive && e.Super != null && e.Site == null))
                {
                    known.TryAdd(e.Id, false);
                    known[e.Id] |= e.Super!.Ready;
                    Interlocked.Increment(
                        ref spent[
                            e.Super.Ready ? 2
                            : w.Players[e.Owner].Blackout ? 1
                            : 0
                        ]
                    );
                }
                if (fired == 0 && w.Projectiles.Any(p => p.Def.Id.StartsWith("silo_")))
                    fired = w.Time / 60;
            }
            Interlocked.Add(ref silos, known.Count);
            Interlocked.Add(ref lost, known.Count(k => !k.Value && w.Get(k.Key) is not { Alive: true }));
            lines.Add((built, fired, w.Time / 60, w.Players.Take(2).Sum(p => p.Stats.MissilesLaunched), w.Players.Take(2).Sum(p => p.Stats.MissilesStopped)));
        });
        string Middle(IEnumerable<float> all)
        {
            var known = all.Where(x => x > 0).OrderBy(x => x).ToList();
            return known.Count == 0 ? "never" : $"{known[0]:0.0}..{known[^1]:0.0} (usually {known[known.Count / 2]:0.0}) in {known.Count} of {matches}";
        }
        Console.WriteLine(
            $"{level, -7} first silo {Middle(lines.Select(l => l.Built))}; first launch {Middle(lines.Select(l => l.Fired))}; end {lines.Average(l => l.End):0.0} min; {lines.Average(l => l.Count):0.0} missiles a match, {lines.Average(l => l.Stopped):0.0} stopped"
        );
        float all = MathF.Max(1, spent.Sum());
        Console.WriteLine(
            $"        {silos} silos, {lost} destroyed before they were loaded; time spent loading {spent[0] / all:P0}, without electricity {spent[1] / all:P0}, loaded and waiting {spent[2] / all:P0}"
        );
    }
    return 0;
}

/// The same country against itself: both starting places must win about equally often on every kind of map.
int Sides(int matches, int seed)
{
    var ids = data.Countries.Keys.OrderBy(x => x).ToList();
    var wins = new ConcurrentDictionary<string, int[]>();
    Parallel.For(0, matches, parallel, i =>
    {
        string army = ids[i * 37 % ids.Count],
            place = ids[(i * 53 + 11) % ids.Count];
        var s = Settings(army, army, "medium", "medium", "small", seed + i, place);
        var r = Play(s, 40);
        var count = wins.GetOrAdd(MapGenerator.Create(data.Countries[place], data.Biomes[data.Countries[place].Biome], "small", 2, seed + i).Layout, _ =>
            new int[3]
        );
        Interlocked.Increment(ref count[r.Winner < 0 ? 2 : r.Winner]);
    });
    foreach (var (layout, c) in wins.OrderBy(k => k.Key))
        Console.WriteLine($"{layout, -8} first {c[0], 3}, second {c[1], 3}, undecided {c[2]}");
    int one = wins.Values.Sum(c => c[0]),
        two = wins.Values.Sum(c => c[1]);
    double sigma = Math.Abs(one - two) / Math.Sqrt(Math.Max(1, one + two));
    Console.WriteLine($"together first {one}, second {two}: {(sigma < 2.5 ? "fair" : "NOT FAIR")} ({sigma:0.0} times the usual chance difference)");
    return sigma < 2.5 ? 0 : 1;
}

/// Both sides are the same middle power and only one system differs, so the result shows how strong that system is by itself.
int Mirror(string what, int pairs, string only)
{
    string[] bases = ["polavia", "chilena_alta", "thaimara", "hellenor", "irakesh"],
        places = ["polavia", "chilena_alta", "danmere", "thaimara", "hellenor", "irakesh", "kenyora", "japora"];
    bases = [.. bases.Where(data.Countries.ContainsKey)];
    places = [.. places.Where(data.Countries.ContainsKey)];
    var (all, usual) = what switch
    {
        "doctrine" => (data.Doctrines.Keys.ToList(), "combined_arms"),
        "artillery" => (data.Artilleries.Keys.ToList(), "old_guns"),
        "economy" => (data.Economies.Keys.ToList(), "farm_belt"),
        "intelligence" => (data.IntelSystems.Keys.ToList(), "allied_sharing"),
        "special" => (data.Countries.Values.Select(c => c.Special).Distinct().ToList(), "sp_airlift"),
        _ => (data.Countries.Values.Where(c => c.Power >= 4).OrderByDescending(c => c.Power).ThenBy(c => c.Id).Select(c => c.Id).ToList(), "polavia"),
    };
    CountryDef Copy(string from, string system, string name)
    {
        var c = System.Text.Json.JsonSerializer.Deserialize<CountryDef>(
            System.Text.Json.JsonSerializer.Serialize(data.Countries[from], GameData.Json),
            GameData.Json
        )!;
        c.Id = name;
        switch (what)
        {
            case "doctrine":
                c.Doctrine = system;
                break;
            case "artillery":
                c.Artillery = system;
                break;
            case "economy":
                c.Economy = system;
                break;
            case "intelligence":
                c.Intelligence = system;
                break;
            case "special":
                c.Special = system;
                break;
            default:
                c.Arsenal = data.Countries[system].Arsenal;
                c.Signature = data.Countries[system].Signature;
                break;
        }
        return data.Countries[name] = c;
    }
    if (only != "")
        all = [.. only.Split(',')];
    foreach (string b in bases)
    {
        Copy(b, usual, "0" + b);
        foreach (string x in all)
            Copy(b, x, x + "/" + b);
    }
    var jobs = all.SelectMany(x => Enumerable.Range(0, pairs * 2).Select(k => (x, k))).ToList();
    var wins = new ConcurrentDictionary<string, List<(float Win, float Share)>>();
    var errors = new ConcurrentBag<string>();
    Parallel.ForEach(jobs, parallel, job =>
    {
        string b = bases[job.k / 2 % bases.Length],
            mine = job.x + "/" + b,
            other = "0" + b;
        bool swap = job.k % 2 == 1;
        var r = Play(Settings(swap ? other : mine, swap ? mine : other, "medium", "medium", "small", 900 + job.k / 2, places[job.k / 2 % places.Length]), 40);
        if (r.Error != "")
            errors.Add(job.x + ": " + r.Error);
        float v =
            r.Winner < 0 ? 0.5f
            : r.Winner == (swap ? 1 : 0) ? 1
            : 0;
        lock (wins)
        {
            if (!wins.TryGetValue(job.x, out var l))
                wins[job.x] = l = [];
            l.Add((v, swap ? 1 - r.Score : r.Score));
        }
    });
    foreach (var e in errors.Distinct())
        Console.WriteLine("ERROR " + e);
    Console.WriteLine(
        $"{what} against {usual}: "
            + string.Join(", ", wins.OrderByDescending(w => w.Value.Average(v => v.Win)).Select(w => $"{w.Key} {w.Value.Average(v => v.Win):0.00}"))
            + $"  ({pairs * 2} matches each)"
    );
    return errors.IsEmpty ? 0 : 1;
}

/// The same mixed army on both sides. One side adds one kind of unit, the other side adds more of the mix for the same money.
/// 0.50 means a fair price, more means the unit is a bargain.
int Arena(string only)
{
    string[] mix =
    [
        "inf_rifle",
        "tank_ironwood",
        "inf_rocket",
        "inf_rifle",
        "ifv_wheeled",
        "inf_rocket",
        "inf_rifle",
        "howitzer_wheeled",
        "tank_ironwood",
        "inf_rifle",
        "inf_rocket",
        "aa_wheeled",
        "inf_aa",
    ];
    var seeds = Enumerable.Range(1, 60).Where(i => Match.Create(data, Fight(i)).Map.Layout == "plain").Take(8).ToArray();
    MatchSettings Fight(int seed) =>
        new()
        {
            Location = "polavia",
            MapSize = "small",
            Seed = seed,
            Players = [new PlayerSetup { Country = "polavia", Computer = false }, new PlayerSetup { Country = "polavia", Computer = false }],
        };
    var units = data
        .Entities.Values.Where(d =>
            !d.IsBuilding
            && !d.IsNaval
            && d.Weapons.Length > 0
            && !d.Expendable
            && d.Id != "launcher_ballistic"
            && d.Id != "launcher_cruise"
            && (only == "" || d.Id == only)
        )
        .OrderBy(d => d.Role)
        .ThenBy(d => d.Id)
        .ToList();
    var jobs = units.SelectMany(u => Enumerable.Range(0, seeds.Length * 2).Select(k => (u, k))).ToList();
    var result = new ConcurrentDictionary<string, List<float>>();
    Parallel.ForEach(jobs, parallel, job =>
    {
        int side = job.k % 2;
        var w = Match.Create(data, Fight(seeds[job.k / 2]));
        Vector2 middle = new(w.Map.SizeX / 2, w.Map.SizeY / 2),
            across = Vector2.Normalize(w.Players[1].Home - w.Players[0].Home);
        var armies = new List<Entity>[] { [], [] };
        var rng = new Random(job.k);
        void Join(int p, string id)
        {
            var d = data.Entities[id];
            float back =
                d.Role is Role.Artillery or Role.RocketArtillery or Role.Sam or Role.AntiAir ? 330
                : d.IsAir ? 330
                : 110;
            Vector2 at =
                middle - across * (p == 0 ? 1 : -1) * (back + rng.NextSingle() * 30) + new Vector2(-across.Y, across.X) * (rng.NextSingle() - 0.5f) * 170;
            if (d.NeedsAirbase)
            {
                armies[p].Add(Station(w, d, w.Of(p).First(b => b.Slots != null)) ?? Station(w, d, Base(p))!);
                return;
            }
            armies[p].Add(w.Create(d, p, w.Map.Center(w.Map.NearestPassable(at, d.Move, 40)), 0));
        }
        Entity Base(int p) =>
            w.Create(data.Entities["airbase"], p, middle - across * (p == 0 ? 1 : -1) * 900 + new Vector2(rng.Next(-300, 300), rng.Next(-300, 300)), 0);
        for (int p = 0; p < 2; p++)
        {
            Base(p);
            foreach (string id in mix)
                Join(p, id);
        }
        int n = Math.Max(1, (int)MathF.Round(4200f / job.u.Cost)),
            paid = 0;
        for (int i = 0; i < n; i++)
            Join(side, job.u.Id);
        for (int i = 0; paid < n * job.u.Cost; i++)
        {
            var d = data.Entities[mix[i % mix.Length]];
            if (d.Role == Role.AntiAirInfantry || d.Role == Role.AntiAir)
                continue;
            Join(1 - side, d.Id);
            paid += d.Cost;
        }
        w.Step();
        for (int t = 0; t < 20 * 100; t++)
        {
            if (t % 60 == 0)
                for (int p = 0; p < 2; p++)
                {
                    var foes = armies[1 - p].Where(e => e.Alive && !e.IsAirborne).ToList();
                    if (foes.Count == 0)
                        continue;
                    var idle = armies[p].Where(e => e.Alive && e.Order.Kind == OrderKind.Idle && (e.Air == null || AirSystem.Ready(e))).ToList();
                    foreach (var e in idle)
                    {
                        var prey = foes[rng.Next(foes.Count)];
                        if (e.Air != null)
                            w.Commands.Enqueue(new Command(CommandKind.Attack, p) { Units = [e.Id], Target = prey.Id });
                        else
                            w.Commands.Enqueue(new Command(CommandKind.AttackMove, p) { Units = [e.Id], Pos = prey.Pos });
                    }
                }
            w.Step();
            w.Events.Clear();
            if (armies.Any(a => a.All(e => !e.Alive || e.Def.IsAir)))
                break;
        }
        // how much of the other side was destroyed for every loss of our own
        float Lost(int p) => armies[p].Sum(e => e.Def.Cost * (e.Alive ? 0.65f * (1 - e.HealthShare) : 1)) + 300;
        float a = Lost(1 - side),
            b2 = Lost(side);
        lock (result)
        {
            if (!result.TryGetValue(job.u.Id, out var l))
                result[job.u.Id] = l = [];
            l.Add(a / MathF.Max(1, a + b2));
        }
    });
    foreach (var g in units.GroupBy(u => u.Role))
        Console.WriteLine($"{g.Key, -18} " + string.Join("   ", g.Select(u => $"{u.Id} {result[u.Id].Average():0.00}")));
    return 0;
}

// Air raids and missile attacks on a defended base: who comes home, and how far out are missiles stopped?
int Sky(int rounds, string part, bool tech)
{
    // a base with radar, three missile sites, an interceptor site, guns and a mobile battery; nobody gives it orders
    (World W, Entity Target) Defended(int seed, bool radar = true)
    {
        var w = Match.Create(
            data,
            new MatchSettings
            {
                Location = "polavia",
                MapSize = "medium",
                Seed = seed,
                StartMoney = 100000,
                Players = [new PlayerSetup { Country = "averica", Computer = false }, new PlayerSetup { Country = "rusovia", Computer = false }],
            }
        );
        Vector2 home = w.Players[1].Home,
            front = Vector2.Normalize(w.Players[0].Home - home),
            side = new(-front.Y, front.X);
        Entity Put(string id, float ahead, float across) => w.Create(data.Entities[id], 1, home + front * ahead + side * across, 0);
        for (int i = 0; i < 3; i++)
            Put("reactor", -190, i * 130 - 130);
        if (radar)
            Put("radar", -80, 90);
        Put("sam_site", 180, 130);
        Put("sam_site", 180, -130);
        Put("sam_site", -60, 220);
        Put("interceptor_site", 120, 0);
        Put("gun_post", 210, 50);
        Put("gun_post", 210, -50);
        Put("sam_long", 250, 0);
        Put("aa_tracked", 140, 70);
        if (tech)
            foreach (string id in new[] { "fast_radar", "missile_shield" })
                w.Production.Learn(w.Players[1], data.Upgrades[id]);
        return (w, Put("factory", 50, -110));
    }
    var raids = data.Entities.Values.Where(d => part != "missiles" && d.NeedsAirbase && d.Weapons.Any(x => data.Weapons[x.Weapon].HitsGround)).ToList();
    var lines = new ConcurrentDictionary<string, string>();
    Parallel.ForEach(raids, parallel, d =>
    {
        int sent = 0,
            home = 0;
        float harm = 0;
        var fell = new List<float>();
        int released = 0,
            stopped = 0;
        for (int r = 0; r < rounds; r++)
        {
            var (w, target) = Defended(r + 1);
            var field = w.Create(data.Entities["airbase"], 0, w.Players[0].Home + new Vector2(0, 190), 0);
            var jets = new List<Entity>();
            for (int i = 0; i < 4 && Station(w, d, field) is { } jet; i++)
                jets.Add(jet);
            w.Step();
            w.Commands.Enqueue(new Command(CommandKind.Attack, 0) { Units = [.. jets.Select(j => j.Id)], Target = target.Id });
            for (int t = 0; t < 20 * 240; t++)
            {
                w.Step();
                foreach (var e in w.Events)
                    if (e.Kind == SimEventKind.Death && jets.Any(j => j.Id == e.Entity))
                        fell.Add(Vector2.Distance(new(e.From.X, e.From.Z), target.Pos));
                    else if (e.Kind == SimEventKind.Shot && data.Weapons[e.Id].Projectile != ProjectileKind.Bullet && jets.Any(j => j.Id == e.Entity))
                        released++;
                    else if (e.Kind == SimEventKind.Intercept && e.Size > 0)
                        stopped++;
                w.Events.Clear();
                if (t > 200 && jets.All(j => !j.Alive || j.Air!.Phase == AirPhase.Parked))
                    break;
            }
            sent += jets.Count;
            home += jets.Count(j => j.Alive);
            harm += target.Alive ? 1 - target.HealthShare : 1;
        }
        lines[d.Id] =
            $"{d.Id, -20} {(d.Stealth ? "stealth" : ""), -8} {home * 100 / Math.Max(1, sent), 3}% come home, {released / (float)rounds, 4:0.0} rounds released, {stopped / (float)rounds, 4:0.0} stopped, target destroyed to {harm / rounds * 100, 3:0}%, shot down {(fell.Count > 0 ? fell.Average() : 0), 5:0} m from the target (nearest quarter {(fell.Count > 0 ? fell.Order().ElementAt(fell.Count / 4) : 0):0})";
    });
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);

    lines.Clear();
    if (part == "jets")
        return 0;
    Parallel.ForEach(
        new[] { "cruise_missile", "ballistic_missile", "silo_missile", "silo_nuclear", "silo_hydrogen", "silo_glider", "missile_standoff" }.SelectMany(m =>
            new[] { (m, true), (m, false) }
        ),
        parallel,
        job =>
        {
            int sent = 0,
                stopped = 0;
            var far = new List<float>();
            for (int r = 0; r < rounds; r++)
            {
                var (w, target) = Defended(r + 1, job.Item2);
                Vector2 at = w.Players[0].Home;
                var def = data.Weapons[job.m];
                for (int t = 0; t < 20 * 100; t++)
                {
                    if (t % 160 == 0 && t < 800)
                    {
                        w.Shots.Launch(def, 0, 0, new Vector3(at.X, 40, at.Y), target, target.Pos, 0);
                        sent++;
                    }
                    w.Step();
                    foreach (var e in w.Events)
                        if (e.Kind == SimEventKind.Intercept && e.Size > 0)
                        {
                            stopped++;
                            far.Add(Vector2.Distance(new(e.To.X, e.To.Z), target.Pos));
                        }
                    w.Events.Clear();
                }
            }
            lines[job.ToString()] =
                $"{job.m, -20} {(job.Item2 ? "with radar" : "no radar"), -11} {stopped * 100 / sent, 3}% stopped, on average {(far.Count > 0 ? far.Average() : 0):0} m before the target";
        }
    );
    foreach (var l in lines.OrderBy(l => l.Key))
        Console.WriteLine(l.Value);
    return 0;
}
