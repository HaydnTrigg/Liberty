
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ContentData_cpp;

public static partial class Globals
{
    public static void LoadContentData()
    {
        ReadDataIni("audio\\voices_space_male.ini", ReadVoices);
        ReadDataIni("audio\\voices_space_female.ini", ReadVoices);
        ReadDataIni("audio\\voices_recognizable.ini", ReadVoices);

        LoadEmpathy("missions\\empathy.ini");

        ReadDataIni("missions\\voice_properties.ini", LoadVoiceProperties);
        ReadDataIni("missions\\formations.ini", ReadFormations);
        ReadDataIni("missions\\pilots_population.ini", ReadPilots);
        ReadDataIni("missions\\pilots_story.ini", ReadPilots);
        ReadDataIni("missions\\npcships.ini", ReadNpcShipArchs);
        ReadDataIni("missions\\npcships_test.ini", ReadNpcShipArchs);
        ReadDataIni("missions\\faction_prop.ini", LoadFactionProps);
        ReadDataIni("equipment\\commodities_per_faction.ini", LoadFactionGoods);
        ReadDataIni("missions\\shipclasses.ini", LoadShipClasses);
        ReadDataIni("ships\\shiparch.ini", LoadShipProperties);
        ReadDataIni("missions\\lootprops.ini", ReadLoot);

        LoadGcsExclusions("scripts\\GCS\\GCSExcl.ini");

        ReadDataIni("missions\\PTough.ini", ReadToughnessScale);
        ReadDataIni("missions\\RankDiff.ini", LoadRankDiffs);
        ReadDataIni("missions\\news.ini", LoadNews);
    }

    public static void ClearContentData()
    {
        ClearRankDiffs();
        ClearBaseInfos();
        ClearSystemInfos();
        ClearShipClasses();
        ClearEmpathy();
        ClearFactionProps();
        ClearNpcShipArchs();
        ClearPilots();
        ClearFormations();
    }
}

internal static partial class ContentData_cpp
{
    internal static void ReadDataIni(string? file, global::System.Action<INI_Reader>? reader)
    {
        INI_Reader ini = new();
        OpenDataIni(file, ini);
        reader!(ini);
        ini.close();
    }

    internal static void ReadVoices(INI_Reader ini)
    {
        LoadVoiceLineLengths(ini);
        ini.reset();
        LoadVoiceProperties(ini);
    }

    internal static void ReadFormations(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("Formation"))
            {
                ReadFormation(ini);
            }
        }
    }

    internal static void ReadPilots(INI_Reader ini)
    {
        LoadPilots(ini);
    }

    internal static void ReadNpcShipArchs(INI_Reader ini)
    {
        LoadNpcShipArchs(ini, ContentModule.Current.g_npc_ship_archs);
    }

    internal static void ReadLoot(INI_Reader ini)
    {
        ReadLootProps(ini);
        ini.reset();
        ReadPhantomLoot(ini);
    }
}
