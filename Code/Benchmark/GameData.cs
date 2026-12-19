using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Benchmark;

internal sealed record IniBlock(string Name, Dictionary<string, List<string[]>> Entries)
{
    public string? First(string key) => Entries.TryGetValue(key, out List<string[]>? lines) && lines[0].Length > 0 ? lines[0][0] : null;

    public List<string[]> All(string key) => Entries.TryGetValue(key, out List<string[]>? lines) ? lines : [];
}

internal static class GameData
{
    private static readonly HashSet<string> s_largeTypes = ["TRANSPORT", "GUNBOAT", "CRUISER", "CAPITAL", "MINING"];
    private const string NoPilot = "-";
    private const string CombatJob = "job_gunboat_a";
    private static readonly HashSet<string> s_leftOut = new(StringComparer.OrdinalIgnoreCase) { "large_transport_m03" };
    private const string DefaultGraph = "TRANSPORT";
    private const string DefaultPilot = "transport_default";
    private static readonly Dictionary<string, string> s_groupByPrefix = new(StringComparer.OrdinalIgnoreCase)
    {
        ["li"] = "li_n_grp", ["br"] = "br_n_grp", ["ku"] = "ku_n_grp", ["rh"] = "rh_n_grp", ["no"] = "fc_n_grp", ["or"] = "fc_or_grp",
    };
    private const string OtherGroup = "gd_im_grp";

    public static List<IniBlock> ReadIni(string path)
    {
        List<IniBlock> blocks = [];
        IniReader reader = new();
        if (!reader.Open(path))
        {
            return blocks;
        }
        while (reader.ReadHeader())
        {
            IniBlock block = new(reader.Header, new Dictionary<string, List<string[]>>(StringComparer.OrdinalIgnoreCase));
            blocks.Add(block);
            while (reader.ReadValue())
            {
                string[] values = new string[reader.ParameterCount];
                for (uint index = 0; index < values.Length; index++)
                {
                    values[index] = reader.GetString(index);
                }
                if (!block.Entries.TryGetValue(reader.Name, out List<string[]>? lines))
                {
                    block.Entries[reader.Name] = lines = [];
                }
                lines.Add(values);
            }
        }
        return blocks;
    }

    private static bool Is(IniBlock block, string name) => string.Equals(block.Name, name, StringComparison.OrdinalIgnoreCase);

    public static float[]? Position(string data, string system, string nickname)
    {
        string universe = Path.Combine(data, "UNIVERSE");
        string? file = ReadIni(Path.Combine(universe, "universe.ini"))
            .FirstOrDefault(block => Is(block, "system") && string.Equals(block.First("nickname"), system, StringComparison.OrdinalIgnoreCase))?.First("file");
        IniReader reader = new();
        if (file == null || !reader.Open(Path.Combine(universe, file)))
        {
            return null;
        }
        while (reader.ReadHeader())
        {
            if (!reader.IsHeader("object") && !reader.IsHeader("zone"))
            {
                continue;
            }
            string? name = null;
            float[]? position = null;
            while (reader.ReadValue())
            {
                if (reader.IsValue("nickname"))
                {
                    name ??= reader.GetString(0);
                }
                else if (reader.IsValue("pos") && position == null)
                {
                    position = [reader.GetFloat(0), reader.GetFloat(1), reader.GetFloat(2)];
                }
            }
            if (position != null && string.Equals(name, nickname, StringComparison.OrdinalIgnoreCase))
            {
                return position;
            }
        }
        return null;
    }

    private static string[] Lines(string text)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        return lines.Length > 0 && lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    private static string Key(string line) => line.Split('=', 2)[0].Trim().ToLowerInvariant();

    public static byte[] MakeSave(string template, string data, List<(string Key, string Value)> values)
    {
        string initialWorld = Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(data, "initialworld.ini")));
        string world = initialWorld[initialWorld.IndexOf("[Group]", StringComparison.Ordinal)..];
        IEnumerable<string> groups = Lines(world).Where(line => Key(line) == "nickname").Select(line => line.Split('=', 2)[1].Trim());
        string[] templateLines = Lines(Encoding.Latin1.GetString(File.ReadAllBytes(template)));
        HashSet<string> keys = templateLines.Select(Key).ToHashSet();
        List<string> lines = [];
        bool housesWritten = false;
        foreach (string templateLine in templateLines)
        {
            string line = templateLine;
            string key = Key(line);
            if (key == "house")
            {
                if (!housesWritten)
                {
                    lines.AddRange(groups.Select(group => $"house = 0, {group}"));
                    housesWritten = true;
                }
                continue;
            }
            int given = values.FindIndex(value => value.Key == key);
            if (given >= 0)
            {
                line = $"{line.Split('=', 2)[0].TrimEnd()} = {values[given].Value}";
            }
            lines.Add(line);
            if (key == "system")
            {
                lines.AddRange(values.Where(value => !keys.Contains(value.Key)).Select(value => $"{value.Key} = {value.Value}"));
            }
        }
        return Encoding.Latin1.GetBytes(string.Join("\r\n", lines) + "\r\n\r\n" + world + "\r\n");
    }

    private static string? Some(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static string? Lookup(Dictionary<string, string> table, string key) => table.TryGetValue(key, out string? value) ? Some(value) : null;

    private static string? GroupByPrefix(string ship) => Lookup(s_groupByPrefix, ship.Length > 2 ? ship[..2] : ship);

    private static int Depth(string path) => path.Count(character => character == Path.DirectorySeparatorChar);

    public static List<string> LargeShips(string data)
    {
        Dictionary<string, string> types = new(StringComparer.OrdinalIgnoreCase);
        foreach (IniBlock block in ReadIni(Path.Combine(data, "SHIPS", "shiparch.ini")).Where(block => Is(block, "ship")))
        {
            types[block.First("nickname") ?? ""] = block.First("type") ?? "";
        }
        bool IsLarge(string? ship) => ship != null && types.TryGetValue(ship, out string? type) && s_largeTypes.Contains(type);

        Dictionary<string, string> flown = new(StringComparer.OrdinalIgnoreCase);
        foreach (IniBlock block in ReadIni(Path.Combine(data, "MISSIONS", "faction_prop.ini")).Where(block => Is(block, "factionprops")))
        {
            foreach (string[] ship in block.All("npc_ship"))
            {
                flown[ship[0]] = block.First("affiliation") ?? "";
            }
        }

        List<string?[]> found = [];
        Dictionary<string, string> affiliations = new(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> missions = Directory.EnumerateFiles(Path.Combine(data, "MISSIONS"), "*.ini", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
            .OrderBy(Depth).ThenBy(path => path, StringComparer.Ordinal);
        foreach (string path in missions)
        {
            foreach (IniBlock block in ReadIni(path))
            {
                if (Is(block, "npc") && block.First("npc_ship_arch") is string arch)
                {
                    affiliations.TryAdd(arch, block.First("affiliation") ?? "");
                }
                else if (Is(block, "npcshiparch") && IsLarge(block.First("ship_archetype")))
                {
                    found.Add(Array.ConvertAll(["nickname", "ship_archetype", "loadout", "pilot", "state_graph"],
                        key => block.Entries.ContainsKey(key) ? block.First(key) ?? "" : NoPilot));
                }
            }
        }

        List<string?[]> ships = [];
        Dictionary<(string, string), string?[]> byLoadout = [];
        void Add(string ship, string loadout, string? pilot, string? graph, string? faction)
        {
            (string, string) key = (ship.ToLowerInvariant(), loadout.ToLowerInvariant());
            if (!byLoadout.TryGetValue(key, out string?[]? known))
            {
                byLoadout[key] = known = [ship, loadout, pilot, graph, faction];
                ships.Add(known);
            }
            known[4] ??= faction;
        }
        foreach (string?[] entry in found)
        {
            string nickname = entry[0]!, ship = entry[1]!;
            Add(ship, entry[2]!, entry[3], entry[4], Lookup(flown, nickname) ?? GroupByPrefix(ship) ?? Lookup(affiliations, nickname));
        }

        Dictionary<string, string?[]> templates = new(StringComparer.OrdinalIgnoreCase);
        foreach (string?[] ship in ships)
        {
            templates.TryAdd(ship[0]!, [ship[2], ship[3], ship[4]]);
            templates[ship[0]!][2] ??= ship[4];
        }
        foreach (string path in Directory.GetFiles(Path.Combine(data, "SHIPS"), "loadouts*.ini").Order(StringComparer.Ordinal))
        {
            foreach (IniBlock block in ReadIni(path))
            {
                string ship = block.First("archetype") ?? "";
                if (Is(block, "loadout") && IsLarge(ship))
                {
                    string?[] template = templates.GetValueOrDefault(ship) ?? [DefaultPilot, DefaultGraph, null];
                    string loadout = block.First("nickname") ?? "";
                    if (!byLoadout.ContainsKey((ship.ToLowerInvariant(), loadout.ToLowerInvariant())))
                    {
                        Add(ship, loadout, template[0], template[1], template[2]);
                    }
                }
            }
        }

        return [.. ships.Where(ship => !s_leftOut.Contains(ship[0]!))
            .Select(ship => $"{ship[0]} {ship[1]} {ship[2]} {CombatJob} {ship[3]} {ship[4] ?? GroupByPrefix(ship[0]!) ?? OtherGroup}")];
    }
}
