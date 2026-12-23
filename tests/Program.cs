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

// stay in the background: half of the processor at low priority
Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) };

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../game/data"));
if (!Directory.Exists(root)) root = Path.GetFullPath("game/data");
var data = GameData.Load(root);
foreach (var p in data.Problems) Console.WriteLine("DATA PROBLEM  " + p);
Console.WriteLine($"{data.Countries.Count} countries, {data.Entities.Count} units and buildings, {data.Weapons.Count} weapons, {data.Problems.Count} problems");

string Arg(int i, string other) => args.Length > i ? args[i] : other;
switch (Arg(0, "check"))
{
    case "check": return data.Problems.Count == 0 && data.Countries.Count > 0 ? 0 : 1;
    case "match": Single(); return 0;
    case "ladder": return Ladder(int.Parse(Arg(1, "24")));
    case "countries": return Countries(int.Parse(Arg(1, "1")));
    default: Console.WriteLine("unknown test"); return 2;
}

MatchSettings Settings(string a, string b, string da, string db, string size, int seed, string? place = null, string weather = "clear") => new()
{
    Location = place ?? a, MapSize = size, Seed = seed, Weather = weather,
    Players = [new PlayerSetup { Country = a, Difficulty = da }, new PlayerSetup { Country = b, Difficulty = db }]
};

void Single()
{
    var s = Settings(Arg(1, "averica"), Arg(2, "rusovia"), Arg(3, "medium"), Arg(4, "medium"), Arg(5, "medium"), int.Parse(Arg(6, "1")), args.Length > 7 ? args[7] : null);
    var clock = Stopwatch.StartNew();
    var w = Match.Create(data, s);
    Console.WriteLine($"map {w.Map.Layout} {w.Map.W}x{w.Map.H}, {w.Map.Fields.Count} fields, {w.Map.OilWells.Count} wells, {w.Map.Zones.Count} zones, {w.Map.CityBuildings.Count} city buildings, {w.City.People.Length} people, made in {clock.ElapsedMilliseconds} ms");
    clock.Restart();
    int maxTick = 20 * 60 * 40;
    double worst = 0;
    var step = new Stopwatch();
    var notices = new Dictionary<string, int>();
    while (!w.Over && w.Tick < maxTick)
    {
        step.Restart();
        w.Step();
        worst = Math.Max(worst, step.Elapsed.TotalMilliseconds);
        foreach (var e in w.Events) if (e.Kind == SimEventKind.Notice) notices[e.Id] = notices.GetValueOrDefault(e.Id) + 1;
        w.Events.Clear();
        if (w.Tick % 1200 == 0) Report(w);
    }
    Report(w);
    Console.WriteLine($"winner team {w.WinnerTeam} after {w.Time / 60:0.0} min; {clock.Elapsed.TotalSeconds:0.0} s real time, {w.Tick / clock.Elapsed.TotalSeconds:0} steps/s, slowest step {worst:0.0} ms");
    Console.WriteLine("notices: " + string.Join(", ", notices.OrderByDescending(n => n.Value).Select(n => n.Key + " " + n.Value)));
    foreach (var p in w.Fighters)
    {
        var t = p.Stats;
        Console.WriteLine($"{p.Name}: built {t.UnitsBuilt} units {t.BuildingsBuilt} buildings, lost {t.UnitsLost}/{t.BuildingsLost}, killed {t.UnitsKilled}/{t.BuildingsKilled}, strikes {t.StrikesFlown}, missiles {t.MissilesLaunched}, stopped {t.MissilesStopped}, civilians {t.CiviliansHarmed}, earned {t.MoneyEarned:0}, opinion {p.Opinion:0}, rank {p.Rank}, upgrades {p.Upgrades.Count}");
    }
}

void Report(World w)
{
    foreach (var p in w.Fighters)
    {
        var mine = w.Of(p.Id).ToList();
        var i = p.Income;
        Console.WriteLine($"{w.Time / 60,5:0.0} {p.Name,-9} ${p.Money,-6:0} +{i.Total,-5:0}/min (mat {i.Materials:0} oil {i.Oil:0} city {i.Cities:0} trade {i.Trade:0}) pow {p.PowerMade}/{p.PowerUsed} op {p.Opinion:0} int {string.Join("/", p.Intel.Select(x => x.ToString("0")))} | "
            + string.Join(" ", mine.GroupBy(e => e.Def.Role).OrderBy(g => g.Key).Select(g => $"{g.Key}{(g.Count() > 1 ? "x" + g.Count() : "")}")));
    }
}

(int Winner, float Minutes, string Error, float Score) Play(MatchSettings s, float limitMinutes)
{
    try
    {
        var w = Match.Create(data, s);
        int max = (int)(20 * 60 * limitMinutes);
        while (!w.Over && w.Tick < max) { w.Step(); w.Events.Clear(); }
        float Strength(int id) => w.Of(id).Sum(e => e.Def.Cost * e.HealthShare) + w.Players[id].Money * 0.5f;
        float a = Strength(0), b = Strength(1);
        int winner = w.Over ? (w.WinnerTeam == 1 ? 0 : w.WinnerTeam == 2 ? 1 : -1) : a > b * 1.6f ? 0 : b > a * 1.6f ? 1 : -1;
        return (winner, w.Time / 60, "", a / MathF.Max(1, a + b));
    }
    catch (Exception e) { return (-1, 0, e.GetType().Name + ": " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim(), 0.5f); }
}

int Ladder(int n)
{
    // the same country on both sides, sides swapped every other game, so only the difficulty decides
    string[] names = ["averica", "rusovia", "sinovia", "germavia", "turkara", "brazura", "indara", "aegyra", "japora", "polavia", "naijara", "ukravia"];
    int failed = 0;
    foreach (var (strong, weak) in new[] { ("medium", "easy"), ("hard", "medium"), ("hard", "easy") })
    {
        var results = new ConcurrentBag<(int Winner, float Minutes, string Error, float Score)>();
        int wins = 0, losses = 0;
        Parallel.For(0, n, parallel, i =>
        {
            bool swap = i % 2 == 1;
            string c = names[i / 2 % names.Length];
            var r = Play(Settings(c, c, swap ? weak : strong, swap ? strong : weak, i % 3 == 0 ? "small" : "medium", 100 + i), 45);
            results.Add(r);
            if (r.Winner >= 0) { if (r.Winner == 0 != swap) Interlocked.Increment(ref wins); else Interlocked.Increment(ref losses); }
        });
        foreach (var e in results.Where(r => r.Error != "").Select(r => r.Error).Distinct()) { Console.WriteLine("ERROR " + e); failed++; }
        Console.WriteLine($"{strong} against {weak}: {wins} won, {losses} lost, {n - wins - losses} undecided, average length {results.Average(r => r.Minutes):0.0} min");
        if (wins < n * 0.75) failed++;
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
    int undecided = 0;
    var jobs = ids.SelectMany(id => Enumerable.Range(0, rounds * 2).Select(k => (id, k))).ToList();
    Parallel.ForEach(jobs, parallel, job =>
    {
        string rival = rivals[(job.k / 2 + job.id.Length) % rivals.Length];
        bool swap = job.k % 2 == 1;
        var s = Settings(swap ? rival : job.id, swap ? job.id : rival, "medium", "medium", "small", 500 + job.k * 7 + job.id.Length, job.id);
        var r = Play(s, 40);
        if (r.Error != "") errors.Add(job.id + ": " + r.Error);
        minutes.Add(r.Minutes);
        if (r.Winner < 0) Interlocked.Increment(ref undecided);
        float v = r.Winner < 0 ? 0.5f : r.Winner == (swap ? 1 : 0) ? 1 : 0;
        lock (score) { if (!score.TryGetValue(job.id, out var l)) score[job.id] = l = []; l.Add(v); }
    });
    foreach (var e in errors.Distinct()) Console.WriteLine("ERROR " + e);
    foreach (var g in ids.GroupBy(id => data.Countries[id].Power).OrderBy(g => g.Key))
        Console.WriteLine($"power {g.Key}: {g.Count()} countries, win share {g.Average(id => score[id].Average()):0.00}");
    void By(string what, Func<CountryDef, string> key)
    {
        Console.WriteLine(what + ": " + string.Join(", ", ids.GroupBy(id => key(data.Countries[id])).OrderByDescending(g => g.Average(id => score[id].Average())).Select(g => $"{g.Key} {g.Average(id => score[id].Average()):0.00} ({g.Count()})")));
    }
    By("doctrine", c => c.Doctrine); By("artillery", c => c.Artillery); By("economy", c => c.Economy); By("intelligence", c => c.Intelligence); By("special", c => c.Special);
    Console.WriteLine($"{jobs.Count} matches, {errors.Count} errors, {undecided} undecided, average {minutes.Average():0.0} min, longest {minutes.Max():0.0} min");
    return errors.IsEmpty ? 0 : 1;
}
