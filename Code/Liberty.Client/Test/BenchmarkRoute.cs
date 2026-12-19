using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using static Liberty.Client.Test.Autopilot;
using Liberty.Files.Ini;

namespace Liberty.Client.Test;

public static class BenchmarkRoute
{
    public static readonly TestRoute Route = new() { Name = "benchmark", SkipsMenu = true, Start = Start, Update = Update };

    private const int StartingShips = 50;
    private const int LargeEvery = 5;
    private const int Unlimited = 0;
    private const int AveragedSeconds = 10;
    private const double SlowestSecond = 3000.0;
    private const double SpawnMilliseconds = 150.0;
    private const int Seed = 1;
    private const float NearestPoint = 1000.0f, FarthestPoint = 3500.0f, LeashDistance = FarthestPoint + 1000.0f, WaypointRange = 300.0f;
    private const int Waypoints = 8;
    private const float Hostile = -1.0f, Neutral = 0.0f;
    private const string None = "-";
    private const string FighterGraph = "FIGHTER";

    private sealed record Entry(string Ship, string Loadout, string Pilot, string Job, string StateGraph, string Faction)
    {

        public string Line => $"{Ship,-20} {Loadout,-40} {Pilot,-36} {Job,-22} {StateGraph,-10} {Faction}";
    }

    private sealed record Living(ObjectId Id, int Vibe, NpcShip Ship, Entry Entry, int Index);

    private sealed record Combatant(uint NpcShip, ReputationGroupId Faction, string FactionNickname, IdString Job);

    private sealed record NpcShipNames(string Nickname, string Ship, string Loadout, string Pilot, string StateGraph);

    private sealed class ZoneEncounters(Dictionary<uint, Encounter> encounters, List<Combatant> found) : StarSystems.ZoneEnumerator
    {
        public override void Zone(uint id, IniReader ini)
        {
            Encounter? encounter = null;
            WeightedVector<ReputationGroupId> factions = [];
            while (ini.ReadValue())
            {
                if (encounter != null && ini.IsValue("faction"))
                {
                    factions.Add((Reputation.GetId(ini.GetString(0)), ini.GetFloat(1)));
                    continue;
                }
                Collect(encounter, factions, found);
                encounter = null;
                if (ini.IsValue("encounter") && encounters.TryGetValue(NicknameId.Create(ini.GetString(0)), out Encounter? known))
                {
                    encounter = known.Clone();
                    encounter.SetDifficulty(FloatToInt(ini.GetFloat(1)));
                    factions = [];
                }
            }
            Collect(encounter, factions, found);
        }
    }

    private static readonly List<Entry> s_zoneShips = [], s_largeShips = [];
    private static readonly List<Living> s_living = [];
    private static readonly Queue<(double Milliseconds, int Frames)> s_recent = new();
    private static readonly HashSet<ObjectId> s_attackers = [];
    private static readonly global::System.Random s_random = new(Seed);
    private static readonly global::System.Random s_wander = new(Seed + 1);
    private static readonly HashSet<ObjectId> s_returning = [];
    private static int s_target, s_mostNpcs, s_frames, s_recentFrames, s_second, s_mostShips;
    private static double s_lastTime, s_secondTime, s_spawnTime, s_spawnSeconds;
    private static int s_spawnIndex, s_hits, s_destroyed, s_spawned, s_replacements, s_playerVibe;
    private static double s_recentTotal, s_slowestSecond;
    private static long s_secondStart, s_spawnTicks;
    private static Vector s_center;
    private static SystemInfo? s_system;

    private static void Start()
    {
        s_mostNpcs = Setting("LIBERTY_TEST_MAX_SHIPS", Unlimited);
        s_target = Setting("LIBERTY_TEST_MIN_SHIPS", StartingShips);
        s_target = s_mostNpcs == Unlimited ? s_target : global::System.Math.Min(s_target, s_mostNpcs);
        double spawnMilliseconds = double.TryParse(global::System.Environment.GetEnvironmentVariable("LIBERTY_TEST_SPAWN_MS"),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double spawn) && spawn >= 0.0 ? spawn : SpawnMilliseconds;
        s_spawnSeconds = spawnMilliseconds / 1000.0;
        s_slowestSecond = double.TryParse(global::System.Environment.GetEnvironmentVariable("LIBERTY_TEST_STOP_MS"),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double stop) && stop > 0.0 ? stop : SlowestSecond;
        global::Liberty.Game.TestHooks.MunitionHit += (attacker, _, _) =>
        {
            s_hits++;
            s_attackers.Add(attacker);
        };
    }

    private static void Update()
    {
        if (s_system == null)
        {
            Begin();
            return;
        }
        double elapsed = FrameTiming.TotalTime - s_lastTime;
        s_lastTime = FrameTiming.TotalTime;
        s_spawnTime += elapsed;
        long spawnStart = global::System.Diagnostics.Stopwatch.GetTimestamp();
        if (s_spawnSeconds <= 0.0)
        {
            Tick();
        }
        for (; s_spawnSeconds > 0.0 && s_spawnTime >= s_spawnSeconds; s_spawnTime -= s_spawnSeconds)
        {
            Tick();
        }
        s_spawnTicks += global::System.Diagnostics.Stopwatch.GetTimestamp() - spawnStart;
        s_frames++;
        s_secondTime += elapsed;
        if (s_secondTime < 1.0)
        {
            return;
        }
        s_secondTime -= 1.0;
        long now = global::System.Diagnostics.Stopwatch.GetTimestamp();
        double milliseconds = (now - s_secondStart - s_spawnTicks) * 1000.0 / global::System.Diagnostics.Stopwatch.Frequency;
        int frames = s_frames;
        s_frames = 0;
        s_spawnTicks = 0;
        s_secondStart = now;
        s_recent.Enqueue((milliseconds, frames));
        s_recentTotal += milliseconds;
        s_recentFrames += frames;
        if (s_recent.Count > AveragedSeconds)
        {
            (double oldMilliseconds, int oldFrames) = s_recent.Dequeue();
            s_recentTotal -= oldMilliseconds;
            s_recentFrames -= oldFrames;
        }
        double average = s_recentTotal / s_recent.Count;
        double averageFrame = s_recentTotal / global::System.Math.Max(1, s_recentFrames);
        Prune();
        int ships = s_living.Count + 1;
        s_mostShips = global::System.Math.Max(s_mostShips, ships);
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
            $"second {++s_second}: {ships} ships ({s_living.Count} NPCs + the player) in {milliseconds:F1} ms, {frames} frames, {s_recent.Count}-second average {average:F1} ms ({averageFrame:F2} ms a frame); {s_hits} hits by {s_attackers.Count} ships, {s_destroyed} destroyed; {s_spawned} spawned ({s_replacements} replacements); {Status()}"));
        TestDriver.ShowInTitle(string.Create(CultureInfo.InvariantCulture, $"{ships} ships - {average:F0} ms - {average / ships:F2} ms/ship/s"));
        s_hits = s_destroyed = s_spawned = s_replacements = 0;
        s_attackers.Clear();
        if (s_recent.Count == AveragedSeconds && average > s_slowestSecond)
        {
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"result: at most {s_mostShips} ships simulated ({s_mostShips - 1} NPCs + the player); the {AveragedSeconds}-second average reached {average:F1} ms per game second ({averageFrame:F2} ms a frame), past the limit of {s_slowestSecond:F1} ms a game second"));
            TestDriver.Finish(true, null);
        }
    }

    private static void Begin()
    {
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        PlayerControls.SetThrottle(0.0f);
        ObjectId player = PlayerObject().GetId();
        SystemId systemId = SystemId.None;
        SpaceObjects.GetSystem(player, ref systemId);
        s_system = SystemInfo.Get(systemId);
        string? center = global::System.Environment.GetEnvironmentVariable("LIBERTY_TEST_TARGET");
        if (s_system == null || !SpaceObjects.GetReputation(player, ref s_playerVibe) || string.IsNullOrEmpty(center) ||
            !SpaceObjects.GetLocation(ObjectId.FromNickname(center), ref s_center))
        {
            TestDriver.Finish(false, "the player's ship has no system or reputation, or LIBERTY_TEST_TARGET is not in its system");
            return;
        }
        string? written = global::System.Environment.GetEnvironmentVariable("LIBERTY_TEST_WRITE_SHIPS");
        if (!string.IsNullOrEmpty(written))
        {
            WriteShipList(written);
            return;
        }
        Protect();
        if (!ReadShipList("LIBERTY_TEST_SHIPS", s_zoneShips) || !ReadShipList("LIBERTY_TEST_LARGE_SHIPS", s_largeShips))
        {
            return;
        }
        TestDriver.Report($"ship lists: {s_zoneShips.Count} zone-encounter ships for four spawns in five, {s_largeShips.Count} others for every fifth, all wandering a sphere of {NearestPoint:F0} to {FarthestPoint:F0} m around {center}");
        Tick();
        s_spawned = s_replacements = 0;
        s_secondStart = global::System.Diagnostics.Stopwatch.GetTimestamp();
        s_lastTime = FrameTiming.TotalTime;
    }

    private static void Tick()
    {
        Prune();
        int growth = s_mostNpcs == Unlimited || s_target < s_mostNpcs ? 1 : 0;
        s_target += growth;
        int needed = s_target - s_living.Count;
        for (int ship = 0; ship < needed; ship++)
        {
            if (!Spawn())
            {
                return;
            }
        }
        s_spawned += global::System.Math.Max(needed, 0);
        s_replacements += global::System.Math.Max(needed - growth, 0);
        s_returning.RemoveWhere(id => !s_living.Exists(living => living.Id == id));
        foreach (Living living in s_living)
        {
            Vector position = default;
            SpaceObjects.GetLocation(living.Id, ref position);
            if ((position - s_center).Magnitude() > LeashDistance)
            {
                if (s_returning.Add(living.Id))
                {
                    Return(living);
                }
            }
            else if (living.Ship.DirectivesDone())
            {
                s_returning.Remove(living.Id);
                Wander(living);
            }
        }
    }

    private static void Prune()
    {
        s_destroyed += s_living.RemoveAll(living => !SpaceObjects.ExistsAndAlive(living.Id));
    }

    private static bool ReadShipList(string variable, List<Entry> entries)
    {
        string? file = global::System.Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            TestDriver.Finish(false, $"no ship list {variable} ({file})");
            return false;
        }
        string[] lines = File.ReadAllLines(file);
        for (int index = 0; index < lines.Length; index++)
        {
            string[] fields = lines[index].Split('#')[0].Split((char[]?)null, global::System.StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0)
            {
                continue;
            }
            Entry? entry = fields.Length == 6 ? new Entry(fields[0], fields[1], fields[2], fields[3], fields[4], fields[5]) : null;
            if (entry == null || Archetype.GetShip(ShipId(entry)) == null || Loadout.Get(Loadout.GetId(entry.Loadout)) == null ||
                Reputation.GetId(entry.Faction) == ReputationGroupId.None)
            {
                TestDriver.Finish(false, $"{file} line {index + 1}: not a known ship, loadout, pilot, job, state graph and faction");
                return false;
            }
            entries.Add(entry);
        }
        if (entries.Count == 0)
        {
            TestDriver.Finish(false, $"{file} names no ships");
        }
        return entries.Count != 0;
    }

    private static ArchetypeId ShipId(Entry entry)
    {
        ArchetypeId ship = ArchetypeId.None;
        GameApi.GetShipId(ref ship, entry.Ship);
        return ship;
    }

    private static IdString Optional(string nickname) => nickname == None ? new IdString() : new IdString(nickname);

    private static void WriteShipList(string zoneFile)
    {
        List<Entry> zone = ZoneEncounterShips();
        List<Entry> large = [];
        string? largeFile = global::System.Environment.GetEnvironmentVariable("LIBERTY_TEST_WRITE_LARGE_SHIPS");
        if (string.IsNullOrEmpty(largeFile) || !ReadShipList("LIBERTY_TEST_SHIPS", large))
        {
            TestDriver.Finish(false, "no LIBERTY_TEST_WRITE_LARGE_SHIPS or large ship list to write");
            return;
        }
        HashSet<(string, string)> known = [];
        foreach (Entry entry in zone)
        {
            known.Add((entry.Ship.ToLowerInvariant(), entry.Loadout.ToLowerInvariant()));
        }
        large = large.FindAll(entry => known.Add((entry.Ship.ToLowerInvariant(), entry.Loadout.ToLowerInvariant())));
        WriteShips(zoneFile, zone,
        [
            "# The benchmark's zone-encounter ships: every faction and NPC ship the zone encounters spawn, one per ship and",
            "# loadout. Four of every five spawns come from here, in this order and then again from the top. One ship a line:",
            "# ship archetype, loadout, pilot, pilot job, state graph and faction, by nickname (- for no job). After # the",
            "# ship's and faction's names. Made by Benchmark --write-ships.",
        ]);
        WriteShips(largeFile, large,
        [
            "# The benchmark's other ships: every large ship loadout not among the zone-encounter ships, story ships",
            "# included. Every fifth spawn comes from here, in this order and then again from the top. One ship a line, as in",
            "# Ships.txt. Made by Benchmark --write-ships.",
        ]);
        TestDriver.Report($"ship lists written: {zone.Count} from the zone encounters, {large.Count} other large ships, each shuffled with seed {Seed}");
        TestDriver.Finish(true, null);
    }

    private static void WriteShips(string file, List<Entry> entries, List<string> lines)
    {
        for (int index = entries.Count - 1; index > 0; index--)
        {
            int other = s_random.Next(index + 1);
            (entries[index], entries[other]) = (entries[other], entries[index]);
        }
        foreach (Entry entry in entries)
        {
            lines.Add($"{entry.Line}  # {Text(Archetype.GetShip(ShipId(entry))?.IdsName ?? StringId.None)}, {Text(Reputation.GetName(Reputation.GetId(entry.Faction)))}");
        }
        File.WriteAllText(file, string.Join('\n', lines) + "\n");
    }

    private static List<Entry> ZoneEncounterShips()
    {
        Dictionary<uint, NpcShipNames> names = ReadNpcShipNames();
        Dictionary<uint, string> jobs = ReadJobNames();
        List<Combatant> found = [];
        foreach (SystemId system in SystemInfo.GetAll().Keys)
        {
            StarSystems.EnumerateZones(system, new ZoneEncounters(ReadEncounters(system), found));
        }
        List<Entry> entries = [];
        HashSet<(string, string)> shipsAndLoadouts = [];
        foreach (Combatant combatant in found)
        {
            if (names.TryGetValue(combatant.NpcShip, out NpcShipNames? ship))
            {
                entries.Add(new Entry(ship.Ship, ship.Loadout, ship.Pilot, jobs.GetValueOrDefault(combatant.Job.Id, None), ship.StateGraph, combatant.FactionNickname));
            }
        }
        entries.Sort((first, second) => string.CompareOrdinal(first.Line, second.Line));
        return entries.FindAll(entry => shipsAndLoadouts.Add((entry.Ship.ToLowerInvariant(), entry.Loadout.ToLowerInvariant())));
    }

    private static Dictionary<uint, NpcShipNames> ReadNpcShipNames()
    {
        Dictionary<uint, NpcShipNames> names = [];
        foreach (string file in ContentData.NpcShipFiles)
        {
            ReadSections(file, "NPCShipArch", values =>
                names.TryAdd(NicknameId.Create(values.GetValueOrDefault("nickname")), new NpcShipNames(values.GetValueOrDefault("nickname", None),
                    values.GetValueOrDefault("ship_archetype", None), values.GetValueOrDefault("loadout", None),
                    values.GetValueOrDefault("pilot", None), values.GetValueOrDefault("state_graph", None))));
        }
        return names;
    }

    private static Dictionary<uint, string> ReadJobNames()
    {
        Dictionary<uint, string> jobs = [];
        foreach (string file in ContentData.PilotFiles)
        {
            ReadSections(file, "JobBlock", values => jobs.TryAdd(NicknameId.Create(values.GetValueOrDefault("nickname")), values.GetValueOrDefault("nickname", None)));
        }
        return jobs;
    }

    private static void ReadSections(string file, string header, global::System.Action<Dictionary<string, string>> read)
    {
        IniReader ini = new();
        if (!ContentData.OpenIni(file, ini))
        {
            return;
        }
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader(header))
            {
                continue;
            }
            Dictionary<string, string> values = new(global::System.StringComparer.OrdinalIgnoreCase);
            while (ini.ReadValue())
            {
                values.TryAdd(ini.Name, ini.GetString(0));
            }
            read(values);
        }
    }

    private static Dictionary<uint, Encounter> ReadEncounters(SystemId system)
    {
        Dictionary<uint, Encounter> encounters = [];
        IniReader ini = new();
        GameApi.BuildSystemReader(ini, system);
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("EncounterParameters") || !ini.ReadValue())
            {
                continue;
            }
            uint nickname = NicknameId.Create(ini.Value);
            IniReader file = new();
            if (ini.ReadValue() && ContentData.OpenIni(ini.Value, file))
            {
                encounters[nickname] = new Encounter(file, system);
            }
        }
        return encounters;
    }

    private static void Collect(Encounter? encounter, WeightedVector<ReputationGroupId> factions, List<Combatant> found)
    {
        if (encounter == null)
        {
            return;
        }
        if (encounter.Factions.Count == 0)
        {
            encounter.Factions.CopyFrom(factions);
        }
        List<NpcShipArchetype> archetypes = [];
        foreach (EncounterFormation formation in encounter.Formations)
        {
            encounter.UpdateFactions(formation);
            foreach ((ReputationGroupId faction, float _) in formation.Factions)
            {
                string factionNickname = "";
                Reputation.GetNickname(ref factionNickname, faction);
                foreach (FormationShip ship in formation.Ships)
                {
                    if (ship.NpcShipArchetype.Id != 0)
                    {
                        found.Add(new Combatant(ship.NpcShipArchetype.Id, faction, factionNickname, ship.Pilot));
                        continue;
                    }
                    Factions.FindNpcShipArchetypes(faction, ship.Classes, archetypes);
                    foreach (NpcShipArchetype archetype in archetypes)
                    {
                        found.Add(new Combatant(archetype.Nickname.GetId(), faction, factionNickname, ship.Pilot));
                    }
                }
            }
        }
        encounter.Delete();
    }

    private static int Setting(string name, int fallback) =>
        int.TryParse(global::System.Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture,
            out int value) && value >= 0 ? value : fallback;

    private static float Random(float lowest, float highest) => lowest + (float)s_random.NextDouble() * (highest - lowest);

    private static bool Spawn()
    {
        int index = s_spawnIndex++;
        Entry entry = index % LargeEvery == LargeEvery - 1 ? s_largeShips[index / LargeEvery % s_largeShips.Count] :
            s_zoneShips[(index - (index + 1) / LargeEvery) % s_zoneShips.Count];
        ReputationGroupId faction = Reputation.GetId(entry.Faction);
        NpcShipInfo info = new();
        info.ShipArchetype = ShipId(entry);
        info.Loadout = Loadout.GetId(entry.Loadout);
        info.Nickname = entry.Loadout;
        ShipClasses.Get(info.ShipArchetype, info.Members);
        info.StateGraph = StateGraphs.GetStateGraph(entry.StateGraph, StateGraphs.GraphType.Leader);
        info.Pilot = Optional(entry.Pilot);
        Pilots.Apply(in info.Pilot, Optional(entry.Job), info.Personality);
        NpcReputationInfo reputation = new();
        NpcNames.PickGender(faction, reputation);
        if (NpcNames.Create(faction, new NpcNameInfo(), reputation, true))
        {
            NpcShipInfo.PickLooks(faction, reputation.Gender, info);
        }
        reputation.Affiliation = faction;
        info.Controller = ContentModule.Current.SpacePopController;
        NpcReputation.Create(reputation, ref info.Reputation.Object);
        info.Position = SpherePoint(s_random);
        Require(s_system).CreateShip(info, ObjectId.None, out NpcShip? created);
        info.Delete();
        int vibe = -1;
        if (created == null || !SpaceObjects.GetReputation(created.Id, ref vibe))
        {
            TestDriver.Finish(false, $"{entry.Ship} with {entry.Loadout} of {entry.Faction} was not made");
            return false;
        }
        foreach (int other in (List<int>)[s_playerVibe, .. s_living.ConvertAll(living => living.Vibe)])
        {
            float wanted = other == s_playerVibe ? Neutral : Hostile;
            Reputations.SetAttitude(vibe, other, wanted);
            Reputations.SetAttitude(other, vibe, wanted);
            float attitude = 0.0f, back = 0.0f;
            if (!Reputations.GetAttitude(vibe, other, ref attitude) || !Reputations.GetAttitude(other, vibe, ref back) || attitude != wanted || back != wanted)
            {
                TestDriver.Finish(false, $"{entry.Ship} does not have attitude {wanted} to vibe {other} ({attitude}, {back})");
                return false;
            }
        }
        SpaceObjects.EquipmentInfo uncloak = new() { Type = EquipmentRequest.EquipmentCloak, Activate = false };
        SpaceObjects.ActivateEquipment(created.Id, uncloak);
        Living living = new(created.Id, vibe, created, entry, index + 1);
        s_living.Add(living);
        Wander(living);
        TestDriver.Report($"spawn {index + 1}: {Text(Archetype.GetShip(ShipId(entry))?.IdsName ?? StringId.None)} ({entry.Ship}, loadout {entry.Loadout}, {entry.StateGraph}) from {Text(Reputation.GetName(faction))} ({entry.Faction})");
        return true;
    }

    private static Vector SpherePoint(global::System.Random random)
    {
        Vector direction;
        do
        {
            direction = new Vector((float)random.NextDouble() * 2.0f - 1.0f, (float)random.NextDouble() * 2.0f - 1.0f, (float)random.NextDouble() * 2.0f - 1.0f);
        }
        while (direction.MagnitudeSquared() is > 1.0f or < 0.0001f);
        double nearest = NearestPoint * (double)NearestPoint * NearestPoint, farthest = FarthestPoint * (double)FarthestPoint * FarthestPoint;
        float radius = (float)global::System.Math.Cbrt(nearest + random.NextDouble() * (farthest - nearest));
        return s_center + direction / direction.Magnitude() * radius;
    }

    private static void Return(Living living)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective back, ShipAi.DirectivePriority.HoldFire);
        back.SetTarget(SpherePoint(s_wander), WaypointRange, -1.0f, ObjectId.None, true, false);
        back.Operation.KeepMoving = true;
        living.Ship.SetDirectives([back], ShipAi.DirectivePriority.HoldFire);
    }

    private static void Wander(Living living)
    {
        DirectiveList lap = [];
        for (int point = 0; point < Waypoints; point++)
        {
            NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective waypoint, ShipAi.DirectivePriority.MayFight);
            waypoint.SetTarget(SpherePoint(s_wander), WaypointRange, -1.0f, ObjectId.None, true, false);
            waypoint.Operation.KeepMoving = true;
            lap.Add(waypoint);
        }
        living.Ship.SetDirectives(lap, ShipAi.DirectivePriority.MayFight);
    }

    private static string Status()
    {
        int targeting = 0;
        foreach (ObjectId ship in (List<ObjectId>)[PlayerObject().GetId(), .. s_living.ConvertAll(living => living.Id)])
        {
            ObjectId target = ObjectId.None;
            SpaceObjects.GetTarget(ship, ref target);
            targeting += target.IsValid ? 1 : 0;
        }
        float hull = 0.0f;
        SpaceObjects.GetRelativeHealth(PlayerObject().GetId(), ref hull);
        string status = string.Create(CultureInfo.InvariantCulture, $"{targeting} with a target, player hull {hull * 100.0f:F1}%");
        float farthest = 0.0f;
        foreach (Living living in s_living)
        {
            Vector position = default;
            SpaceObjects.GetLocation(living.Id, ref position);
            farthest = global::System.Math.Max(farthest, (position - s_center).Magnitude());
        }
        return string.Create(CultureInfo.InvariantCulture, $"{status}; farthest ship {farthest:F0} m from the hole, {s_returning.Count} returning");
    }

    private static string Text(StringId id) => RichText.TryFindString(id, out string text) ? text : $"#{(uint)id}";
}
