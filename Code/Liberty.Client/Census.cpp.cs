
namespace Liberty.Client;
using static Liberty.Client.Census_cpp;

public static partial class Globals
{
    public static bool Lancer_WriteCensus(string? path)
    {
        CFile? file = CFile.fopen(path, "w");
        if (file == null)
        {
            return false;
        }

        CensusWriter census = new(file);
        CensusCommon(census);

        CensusConfig(census);
        CensusPerfOptions(census);
        CensusFonts(census);
        CensusSounds(census);
        CensusSoundConfig(census);
        CensusVoices(census);
        CensusEffectTypes(census);
        CensusVisEffects(census);
        CensusEffects(census);
        CensusEffectShapes(census);
        CensusDebris(census);
        CensusGraphs(census);
        CensusCliArchetypes(census);
        CensusIntro(census);
        CensusCursors(census);
        CensusButtons(census);
        CensusScrollShapes(census);
        CensusPages(census);
        CensusKeyMap(census);
        CensusPreferences(census);
        CensusRollover(census);
        CensusInfocardMap(census);
        CensusKnowledgeMap(census);
        CensusMissionSolars(census);
        CensusJumpEffect(census);
        CensusGateTunnels(census);
        CensusLightAnimations(census);
        CensusHUD(census);

        bool written = census.ok();
        return CFile.fclose(file) == 0 && written;
    }

    public static void CensusShapeMap(CensusWriter census, string? key, ShapeMap shapes)
    {
        using CensusScope scope = new(census, "%s", key);
        census.integer("count", shapes.size());
        foreach (ref var entry in shapes)
        {
            string name = entry.first;
            Shape shape = entry.second;
            using CensusScope element = new(census, "%s", name);
            census.real("u0", shape.u0);
            census.real("v0", shape.v0);
            census.real("u1", shape.u1);
            census.real("v1", shape.v1);
            census.integer("width", shape.width);
            census.integer("height", shape.height);
            census.real("scale_x", shape.scale_x);
            census.real("scale_y", shape.scale_y);
            census.real("offset_x", shape.offset_x);
            census.real("offset_y", shape.offset_y);
        }
    }

    public static string? CensusDataPath(string? path)
    {
        string directory = "";
        if (DALib.Data != null)
        {
            directory = Text.Fit(DALib.Data.GetFileName(), CRuntime.MAX_PATH - 1);
        }
        int length = directory.Length;
        int start = 0;
        if (length != 0 && CRuntime.StrICmp(path, directory, length) == 0)
        {
            start += length;
            while (CRuntime.CharAt(path!, start) == '\\' || CRuntime.CharAt(path!, start) == '/')
            {
                start++;
            }
        }
        return path?.Substring(start);
    }
}

internal static partial class Census_cpp
{
}
