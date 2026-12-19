using System;
using System.Collections.Immutable;
using System.IO;
using Liberty.Files;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public static class ContentData
{
    public static readonly ImmutableArray<string> PilotFiles = ["missions\\pilots_population.ini", "missions\\pilots_story.ini"];

    public static readonly ImmutableArray<string> NpcShipFiles = ["missions\\npcships.ini", "missions\\npcships_test.ini"];

    public static void Load()
    {
        ReadIni("audio\\voices_space_male.ini", ReadVoices);
        ReadIni("audio\\voices_space_female.ini", ReadVoices);
        ReadIni("audio\\voices_recognizable.ini", ReadVoices);

        Empathy.Load("missions\\empathy.ini");

        ReadIni("missions\\voice_properties.ini", VoiceProperties.Load);
        ReadIni("missions\\formations.ini", ReadFormations);
        foreach (string file in PilotFiles)
        {
            ReadIni(file, ReadPilots);
        }
        foreach (string file in NpcShipFiles)
        {
            ReadIni(file, ReadNpcShipArchetypes);
        }
        ReadIni("missions\\faction_prop.ini", FactionProperties.Load);
        ReadIni("equipment\\commodities_per_faction.ini", FactionProperties.LoadGoods);
        ReadIni("missions\\shipclasses.ini", ShipClasses.Load);
        ReadIni("ships\\shiparch.ini", ShipClasses.LoadProperties);
        ReadIni("missions\\lootprops.ini", ReadLoot);

        GenericScripts.LoadGcsExclusions("scripts\\GCS\\GCSExcl.ini");

        ReadIni("missions\\PTough.ini", ContentPlayerStats.ReadToughnessScale);
        ReadIni("missions\\RankDiff.ini", MissionDifficulty.LoadRankDifficulties);
        ReadIni("missions\\news.ini", News.Load);
    }

    public static void Clear()
    {
        MissionDifficulty.ClearRankDifficulties();
        BaseInfo.ClearAll();
        SystemInfo.ClearAll();
        ShipClasses.Clear();
        Empathy.Clear();
        FactionProperties.Clear();
        NpcShipArchetype.ClearAll();
        Pilots.Clear();
        Formation.ClearAll();
    }

    private static void ReadIni(string file, Action<IniFileReader> reader)
    {
        IniFileReader ini = new();
        OpenIni(file, ini);
        reader(ini);
        ini.Close();
    }

    private static void ReadVoices(IniFileReader ini)
    {
        VoiceLines.LoadLengths(ini);
        ini.Reset();
        VoiceProperties.Load(ini);
    }

    private static void ReadFormations(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Formation"))
            {
                Formation.Read(ini);
            }
        }
    }

    private static void ReadPilots(IniFileReader ini)
    {
        Pilots.Load(ini);
    }

    private static void ReadNpcShipArchetypes(IniFileReader ini)
    {
        NpcShipArchetype.LoadAll(ini, ContentModule.Current._npcShipArchetypes);
    }

    private static void ReadLoot(IniFileReader ini)
    {
        LootProperties.ReadAll(ini);
        ini.Reset();
        PhantomLoot.ReadAll(ini);
    }

    public static bool OpenIni(string? file, IniFileReader ini)
    {
        return ini.Open(Path.Join(DataFolder.Root, file));
    }
}
