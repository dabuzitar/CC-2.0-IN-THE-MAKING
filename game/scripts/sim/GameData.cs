using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meridian.Sim;

/// <summary>
/// Loads every JSON file in the data folder. Each file holds one object or a list of objects,
/// so content can be split over as many files as is comfortable to edit.
/// </summary>
public sealed class GameData
{
    public RulesDef Rules { get; private set; } = new();
    public Dictionary<string, WeaponDef> Weapons { get; } = [];
    public Dictionary<string, EntityDef> Entities { get; } = [];
    public Dictionary<string, StrikeDef> Strikes { get; } = [];
    public Dictionary<string, OperationDef> Operations { get; } = [];
    public Dictionary<string, UpgradeDef> Upgrades { get; } = [];
    public Dictionary<string, CountryDef> Countries { get; } = [];
    public Dictionary<string, EconomyDef> Economies { get; } = [];
    public Dictionary<string, IntelDef> IntelSystems { get; } = [];
    public Dictionary<string, BonusDef> Artilleries { get; } = [];
    public Dictionary<string, DoctrineDef> Doctrines { get; } = [];
    public Dictionary<string, WeatherDef> Weathers { get; } = [];
    public Dictionary<string, BiomeDef> Biomes { get; } = [];
    public Dictionary<string, DifficultyDef> Difficulties { get; } = [];
    public List<BroadcastDef> Broadcasts { get; } = [];

    /// <summary>For every locked unit, building, strike or operation the research project that opens it.</summary>
    public Dictionary<string, UpgradeDef> LockedBy { get; } = [];
    public List<string> Problems { get; } = [];
    public string Root { get; private set; } = "";

    /// <summary>Second folder whose entries replace those with the same id.</summary>
    public string Custom { get; private set; } = "";

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // catches typing mistakes in data files
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static GameData Load(string root, string custom = "")
    {
        var d = new GameData { Root = root, Custom = custom };
        d.LoadInto("weapons", d.Weapons, x => x.Id);
        d.LoadInto("units", d.Entities, x => x.Id);
        d.LoadInto("buildings", d.Entities, x => x.Id);
        d.LoadInto("strikes", d.Strikes, x => x.Id);
        d.LoadInto("operations", d.Operations, x => x.Id);
        d.LoadInto("upgrades", d.Upgrades, x => x.Id);
        d.LoadInto("countries", d.Countries, x => x.Id);
        d.LoadInto("economies", d.Economies, x => x.Id);
        d.LoadInto("intelligence", d.IntelSystems, x => x.Id);
        d.LoadInto("artillery", d.Artilleries, x => x.Id);
        d.LoadInto("doctrines", d.Doctrines, x => x.Id);
        d.LoadInto("weather", d.Weathers, x => x.Id);
        d.LoadInto("biomes", d.Biomes, x => x.Id);
        d.LoadInto("difficulty", d.Difficulties, x => x.Id);
        foreach (var b in d.ReadAll<BroadcastDef>(root, "broadcasts").Concat(d.ReadAll<BroadcastDef>(custom, "broadcasts")))
            d.Broadcasts.Add(b);
        foreach (var r in d.ReadAll<RulesDef>(root, "rules").Concat(d.ReadAll<RulesDef>(custom, "rules")))
            d.Rules = r;
        foreach (var e in d.Entities.Values)
        {
            if (e.Model == "")
                e.Model = e.Id;
            if (e.Loads.Count > 0)
                e.Strikes = [.. e.Loads.Keys];
        }
        foreach (var u in d.Upgrades.Values)
        foreach (string id in u.Unlocks)
            d.LockedBy[id] = u;
        d.Validate();
        return d;
    }

    private void LoadInto<T>(string folder, Dictionary<string, T> target, Func<T, string> id)
    {
        foreach (var item in ReadAll<T>(Root, folder))
        {
            if (id(item) == "")
                Problems.Add($"{folder}: an entry has no id");
            else if (!target.TryAdd(id(item), item))
                Problems.Add($"{folder}: '{id(item)}' is defined twice");
        }
        foreach (var item in ReadAll<T>(Custom, folder))
            if (id(item) != "")
                target[id(item)] = item;
    }

    private IEnumerable<T> ReadAll<T>(string root, string folder)
    {
        if (root == "")
            yield break;
        string dir = Path.Combine(root, folder);
        if (!Directory.Exists(dir))
        {
            if (root == Root)
                Problems.Add($"missing folder data/{folder}");
            yield break;
        }
        foreach (string file in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            List<T> items = [];
            try
            {
                using var doc = JsonDocument.Parse(
                    File.ReadAllText(file),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }
                );
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    items = doc.RootElement.Deserialize<List<T>>(Json) ?? [];
                else if (doc.RootElement.Deserialize<T>(Json) is { } one)
                    items.Add(one);
            }
            catch (JsonException e)
            {
                Problems.Add($"{Path.GetRelativePath(root, file)}: {e.Message}");
            }
            foreach (var item in items)
                yield return item;
        }
    }

    /// <summary>Reports references to things that do not exist, with the name of the file entry.</summary>
    private void Validate()
    {
        void Check(bool ok, string message)
        {
            if (!ok)
                Problems.Add(message);
        }

        foreach (var e in Entities.Values)
        {
            foreach (var m in e.Weapons)
                Check(Weapons.ContainsKey(m.Weapon), $"{e.Id}: unknown weapon '{m.Weapon}'");
            foreach (var s in e.Strikes)
                Check(Strikes.ContainsKey(s), $"{e.Id}: unknown strike '{s}'");
            foreach (var (s, rounds) in e.Loads)
                if (Strikes.TryGetValue(s, out var strike) && Weapons.TryGetValue(strike.Weapon, out var bomb))
                    Check(
                        e.Flight != null && rounds > 0 && bomb.Mass * rounds <= e.Flight.Payload,
                        $"{e.Id}: {rounds} x {bomb.Id} weigh {bomb.Mass * rounds} kg, more than it can lift"
                    );
            Check(e.Move is not (MoveClass.Jet or MoveClass.Wing) || e.Flight != null, $"{e.Id}: an aircraft with wings needs a 'flight' block");
            if (e.Super != null)
                foreach (string s in e.Super.Also.Append(e.Super.Strike))
                    Check(Strikes.ContainsKey(s), $"{e.Id}: unknown strike '{s}'");
            Check(e.Health > 0, $"{e.Id}: health must be above 0");
            Check(!e.IsBuilding || (e.SizeX > 0 && e.SizeY > 0), $"{e.Id}: buildings need sizeX and sizeY");
        }
        foreach (var u in Upgrades.Values)
        {
            foreach (string n in u.Needs)
                Check(Upgrades.ContainsKey(n), $"upgrade {u.Id}: unknown project '{n}'");
            foreach (string x in u.Unlocks)
                Check(Entities.ContainsKey(x) || Strikes.ContainsKey(x) || Operations.ContainsKey(x), $"upgrade {u.Id}: unlocks unknown '{x}'");
        }
        foreach (var s in Strikes.Values)
            Check(Weapons.ContainsKey(s.Weapon), $"strike {s.Id}: unknown weapon '{s.Weapon}'");
        foreach (var o in Operations.Values.Where(o => o.Payload != ""))
            Check(Weapons.ContainsKey(o.Payload) || Entities.ContainsKey(o.Payload), $"operation {o.Id}: unknown payload '{o.Payload}'");
        foreach (var i in IntelSystems.Values)
        foreach (var f in i.Favoured)
            Check(Operations.ContainsKey(f), $"intelligence {i.Id}: unknown operation '{f}'");
        foreach (var c in Countries.Values)
        {
            Check(Doctrines.ContainsKey(c.Doctrine), $"{c.Id}: unknown doctrine '{c.Doctrine}'");
            Check(Artilleries.ContainsKey(c.Artillery), $"{c.Id}: unknown artillery '{c.Artillery}'");
            Check(IntelSystems.ContainsKey(c.Intelligence), $"{c.Id}: unknown intelligence '{c.Intelligence}'");
            Check(Economies.ContainsKey(c.Economy), $"{c.Id}: unknown economy '{c.Economy}'");
            Check(Biomes.ContainsKey(c.Biome), $"{c.Id}: unknown biome '{c.Biome}'");
            Check(Operations.ContainsKey(c.Special), $"{c.Id}: unknown special operation '{c.Special}'");
            foreach (var a in c.Arsenal)
                Check(Entities.ContainsKey(a), $"{c.Id}: unknown unit '{a}'");
        }
    }
}
