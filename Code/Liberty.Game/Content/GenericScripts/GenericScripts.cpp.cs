
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System;
using System.Collections.Immutable;
using static Liberty.Game.Content.GenericScripts_cpp;

public static partial class Globals
{
    public static void ClearGenericScripts()
    {
        for (int segment = 0; segment < SCRIPT_SEGMENT_COUNT; segment++)
        {
            for (int gender = 0; gender < 2; gender++)
            {
                for (int posture = 0; posture < 2; posture++)
                {
                    ContentModule.Current.s_generic_scripts[segment][gender][posture].Clear();
                }
            }
        }
    }

    public static void LoadGenericScripts(string? file)
    {
        INI_Reader ini = new();
        if (!OpenDataIni(file, ini))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("GenericScripts"))
            {
                continue;
            }

            int gender = 2;
            int posture = 2;
            int segment = SCRIPT_SEGMENT_COUNT;

            while (ini.read_value())
            {
                if (ini.is_value("set_gender"))
                {
                    gender = !string.Equals(ini.get_value_string(), "male", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                else if (ini.is_value("set_posture"))
                {
                    posture = !string.Equals(ini.get_value_string(), "stand", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                else if (ini.is_value("set_segment"))
                {
                    segment = FindScriptSegment(ini.get_value_string());
                }
                else if (ini.is_value("script") && gender < 2 && posture < 2 && segment < SCRIPT_SEGMENT_COUNT)
                {
                    ContentModule.Current.s_generic_scripts[segment][gender][posture].Add(ini.get_value_string()!);
                }
            }
        }
    }

    public static string? GetPosture(int gender, uint posture)
    {
        return GetGenericScript(SEGMENT_FIDGET, gender, posture, 0);
    }

    public static string? GetGenericScript(int segment, int gender, uint posture, uint voice)
    {
        ContentModule module = ContentModule.Current;
        List<string> scripts = module.s_generic_scripts[segment][gender != 1 ? 1 : 0][posture != 0 ? 1 : 0];
        if (module.s_gcs_exclusions.TryGetValue(voice, out List<string>? excluded))
        {
            scripts = scripts.FindAll(script => !IsExcluded(script, excluded));
        }

        int index = RandomElementIndex(scripts);
        return index >= 0 ? scripts[index] : null;
    }

    public static void LoadGcsExclusions(string? file)
    {
        SortedDictionary<uint, List<string>> gcs_exclusions = ContentModule.Current.s_gcs_exclusions;
        gcs_exclusions.Clear();

        INI_Reader ini = new();
        if (!OpenDataIni(file, ini))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("GCS_Exclusions"))
            {
                continue;
            }

            List<string>? exclusions = null;
            while (ini.read_value())
            {
                if (ini.is_value("voice"))
                {
                    uint voice = 0;
                    Pub.GetVoiceID(ref voice, ini.get_value_string());
                    if (!gcs_exclusions.TryGetValue(voice, out exclusions))
                    {
                        exclusions = new List<string>();
                        gcs_exclusions.Add(voice, exclusions);
                    }
                }
                else if (ini.is_value("script") && exclusions != null)
                {
                    exclusions.Add(ini.get_value_string()!);
                }
            }
        }
    }

    public static List<string> CensusGenericScripts(int segment, int gender, int posture)
    {
        return ContentModule.Current.s_generic_scripts[segment][gender][posture];
    }

    public static SortedDictionary<uint, List<string>> CensusGcsExclusions()
    {
        return ContentModule.Current.s_gcs_exclusions;
    }
}

internal static partial class GenericScripts_cpp
{
    internal static readonly ImmutableArray<string?> SCRIPT_SEGMENT_NAMES =
    [
        "FIDGET", "A01aG", "A02aG", "A02cG", "A02dG", "A02eB", "A03aG", "A04aG", "C01aR", "D01aN", "D01bG", "D01cG",
        "D01dG", "D01fG", "D01fGm", "D01hG", "D01kG", "D01kGm", "D02aP", "D02aPm", "D02bP", "D02dP", "D02eP", "D03aN",
        "D04aG", "D04bB", "D05aP", "D05bP", "D06aG", "D07aG", "D07bG", "F01aB", "F01bB", "F01dG", "F01eG", "F01fG",
        "F01jG", "F02aP", "F03aR", "F03bR", "F03cR", "F03dR", "F04aG", "F04dG", "F04fG", "F04gP", "F05aG", "F05bG",
        "F05cG", "F06aP", "F07aP", "F07bP", "F07cP", "F08dR", "F08bR", "F08cR", "F09bP", "F10aR", "F10bR", "F10bRm",
        "W01cG", "W01bB", "W02aF", "W03bB", "W04bP", "W04cP",
    ];

    internal static int FindScriptSegment(string? name)
    {
        for (int i = 0; i < SCRIPT_SEGMENT_COUNT; i++)
        {
            if (string.Equals(SCRIPT_SEGMENT_NAMES[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return SCRIPT_SEGMENT_COUNT;
    }

    internal static bool IsExcluded(string script, List<string> excluded)
    {
        foreach (string exclusion in excluded)
        {
            if (string.Equals(script, exclusion, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}

public sealed partial class ContentModule
{
    internal readonly List<string>[][][] s_generic_scripts =
        Arrays.New(SCRIPT_SEGMENT_COUNT, () => Arrays.New(2, () => Arrays.New(2, () => new List<string>())));
    internal readonly SortedDictionary<uint, List<string>> s_gcs_exclusions = new();
}
