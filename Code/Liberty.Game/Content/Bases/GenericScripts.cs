using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content.Bases;

public static class GenericScripts
{
    internal const int GenderCount = 2;
    internal const int PostureCount = 2;

    public static void Clear()
    {
        for (int segment = 0; segment < (int)ScriptSegment.Count; segment++)
        {
            for (int gender = 0; gender < GenderCount; gender++)
            {
                for (int posture = 0; posture < PostureCount; posture++)
                {
                    ContentModule.Current._genericScripts[segment][gender][posture].Clear();
                }
            }
        }
    }

    public static void Load(string? file)
    {
        IniFileReader ini = new();
        if (!ContentData.OpenIni(file, ini))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("GenericScripts"))
            {
                continue;
            }

            int gender = GenderCount;
            int posture = PostureCount;
            ScriptSegment segment = ScriptSegment.Count;

            while (ini.ReadValue())
            {
                if (ini.IsValue("set_gender"))
                {
                    gender = !string.Equals(ini.GetValueString(), "male", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                else if (ini.IsValue("set_posture"))
                {
                    posture = !string.Equals(ini.GetValueString(), "stand", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                else if (ini.IsValue("set_segment"))
                {
                    segment = FindScriptSegment(ini.GetValueString());
                }
                else if (ini.IsValue("script") && gender < GenderCount && posture < PostureCount && segment < ScriptSegment.Count)
                {
                    ContentModule.Current._genericScripts[(int)segment][gender][posture].Add(ini.GetValueString());
                }
            }
        }
    }

    public static string? GetPosture(Gender gender, Posture posture)
    {
        return Get(ScriptSegment.Fidget, gender, posture, 0);
    }

    public static string? Get(ScriptSegment segment, Gender gender, Posture posture, uint voice)
    {
        ContentModule module = ContentModule.Current;
        List<string> scripts = module._genericScripts[(int)segment][gender != Gender.Male ? 1 : 0][posture != Posture.Stand ? 1 : 0];
        if (module._gcsExclusions.TryGetValue(voice, out List<string>? excluded))
        {
            scripts = scripts.FindAll(script => !IsExcluded(script, excluded));
        }

        int index = GameRandom.ElementIndex(scripts);
        return index >= 0 ? scripts[index] : null;
    }

    public static void LoadGcsExclusions(string? file)
    {
        SortedDictionary<uint, List<string>> gcsExclusions = ContentModule.Current._gcsExclusions;
        gcsExclusions.Clear();

        IniFileReader ini = new();
        if (!ContentData.OpenIni(file, ini))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("GCS_Exclusions"))
            {
                continue;
            }

            List<string>? exclusions = null;
            while (ini.ReadValue())
            {
                if (ini.IsValue("voice"))
                {
                    uint voice = 0;
                    GameApi.GetVoiceId(ref voice, ini.GetValueString());
                    if (!gcsExclusions.TryGetValue(voice, out exclusions))
                    {
                        exclusions = new List<string>();
                        gcsExclusions.Add(voice, exclusions);
                    }
                }
                else if (ini.IsValue("script") && exclusions != null)
                {
                    exclusions.Add(ini.GetValueString());
                }
            }
        }
    }

    public static List<string> Census(int segment, int gender, int posture)
    {
        return ContentModule.Current._genericScripts[segment][gender][posture];
    }

    public static SortedDictionary<uint, List<string>> CensusGcsExclusions()
    {
        return ContentModule.Current._gcsExclusions;
    }

    internal static readonly ImmutableArray<string?> s_scriptSegmentNames =
    [
        "FIDGET", "A01aG", "A02aG", "A02cG", "A02dG", "A02eB", "A03aG", "A04aG", "C01aR", "D01aN", "D01bG", "D01cG",
        "D01dG", "D01fG", "D01fGm", "D01hG", "D01kG", "D01kGm", "D02aP", "D02aPm", "D02bP", "D02dP", "D02eP", "D03aN",
        "D04aG", "D04bB", "D05aP", "D05bP", "D06aG", "D07aG", "D07bG", "F01aB", "F01bB", "F01dG", "F01eG", "F01fG",
        "F01jG", "F02aP", "F03aR", "F03bR", "F03cR", "F03dR", "F04aG", "F04dG", "F04fG", "F04gP", "F05aG", "F05bG",
        "F05cG", "F06aP", "F07aP", "F07bP", "F07cP", "F08dR", "F08bR", "F08cR", "F09bP", "F10aR", "F10bR", "F10bRm",
        "W01cG", "W01bB", "W02aF", "W03bB", "W04bP", "W04cP",
    ];

    internal static ScriptSegment FindScriptSegment(string? name)
    {
        for (int segmentIndex = 0; segmentIndex < (int)ScriptSegment.Count; segmentIndex++)
        {
            if (string.Equals(s_scriptSegmentNames[segmentIndex], name, StringComparison.OrdinalIgnoreCase))
            {
                return (ScriptSegment)segmentIndex;
            }
        }
        return ScriptSegment.Count;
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
