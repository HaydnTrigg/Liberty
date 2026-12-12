using System;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client;

public static class ClientCensus
{
    public static bool Write(string? path)
    {
        CensusWriter? census = CensusWriter.Create(path!);
        if (census == null)
        {
            return false;
        }

        CommonCensus.Write(census);

        ClientConfig.WriteCensus(census);
        PerformanceOptions.WriteCensus(census);
        Font.CensusFonts(census);
        ArchetypeClient.IniSound.WriteCensus(census);
        Sound.WriteConfigCensus(census);
        VoiceProfile.WriteCensus(census);
        EffectTypes.WriteCensus(census);
        VisualEffectArchetype.WriteCensus(census);
        EffectArchetype.WriteCensus(census);
        EffectSystem.WriteCensus(census);
        DebrisType.WriteCensus(census);
        GraphLibrary.WriteCensus(census);
        ClientArchetypeCensus.Write(census);
        Intro.WriteCensus(census);
        Mouse.CensusCursors(census);
        ButtonIcons.WriteCensus(census);
        UIScroll.WriteCensus(census);
        UIPage.WriteCensus(census);
        KeyMap.WriteCensus(census);
        NeuroNetPreferences.WriteCensus(census);
        Rollover.WriteCensus(census);
        InfocardMap.WriteCensus(census);
        KnowledgeMap.WriteCensus(census);
        NeuroNetHelp.WriteCensus(census);
        JumpEffect.WriteCensus(census);
        GateTunnel.WriteCensus(census);
        LightAnimations.CensusAnimations(census);
        Hud.WriteCensus(census);

        return census.Close();
    }

    public static void WriteShapeMap(CensusWriter census, string? key, ShapeMap shapes)
    {
        using CensusScope scope = new(census, key!);
        census.Integer("count", shapes.Count);
        foreach ((string name, Shape shape) in shapes)
        {
            using CensusScope element = new(census, name!);
            census.Real("u0", shape.U0);
            census.Real("v0", shape.V0);
            census.Real("u1", shape.U1);
            census.Real("v1", shape.V1);
            census.Integer("width", shape.Width);
            census.Integer("height", shape.Height);
        }
    }

    public static string? DataPath(string? path)
    {
        string directory = global::Liberty.Files.FileSystems.DataFolder.Files?.GetFileName() ?? "";
        if (path == null || directory.Length == 0 || !path.StartsWith(directory, StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }
        return path.Substring(directory.Length).TrimStart('\\', '/');
    }
}
