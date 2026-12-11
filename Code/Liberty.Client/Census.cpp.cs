using System;

namespace Liberty.Client;
using static Liberty.Client.Census_cpp;

public static partial class Globals
{
    public static bool Lancer_WriteCensus(string? path)
    {
        CensusWriter? census = CensusWriter.Create(path!);
        if (census == null)
        {
            return false;
        }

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

        return census.Close();
    }

    public static void CensusShapeMap(CensusWriter census, string? key, ShapeMap shapes)
    {
        using CensusScope scope = new(census, key!);
        census.integer("count", shapes.Count);
        foreach ((string name, Shape shape) in shapes)
        {
            using CensusScope element = new(census, name!);
            census.real("u0", shape.u0);
            census.real("v0", shape.v0);
            census.real("u1", shape.u1);
            census.real("v1", shape.v1);
            census.integer("width", shape.width);
            census.integer("height", shape.height);
        }
    }

    public static string? CensusDataPath(string? path)
    {
        string directory = global::Liberty.Files.FileSystems.DataFolder.Files?.GetFileName() ?? "";
        if (path == null || directory.Length == 0 || !path.StartsWith(directory, StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }
        return path.Substring(directory.Length).TrimStart('\\', '/');
    }
}

internal static partial class Census_cpp
{
}
