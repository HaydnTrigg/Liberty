
namespace Liberty.Game.Content;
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
                    s_generic_scripts[segment][gender][posture].clear();
                }
            }
        }
    }

    public static void LoadGenericScripts(string? file)
    {
        using INI_Reader ini = new();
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
                    gender = CRuntime.StrICmp(ini.get_value_string(), "male") != 0 ? 1 : 0;
                }
                else if (ini.is_value("set_posture"))
                {
                    posture = CRuntime.StrICmp(ini.get_value_string(), "stand") != 0 ? 1 : 0;
                }
                else if (ini.is_value("set_segment"))
                {
                    segment = FindScriptSegment(ini.get_value_string());
                }
                else if (ini.is_value("script") && gender < 2 && posture < 2 && segment < SCRIPT_SEGMENT_COUNT)
                {
                    s_generic_scripts[segment][gender][posture].push_back(ini.get_value_string());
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
        StdVector<string> scripts = s_generic_scripts[segment][gender != 1 ? 1 : 0][posture != 0 ? 1 : 0];

        StdVector<string>.Iterator script;
        StdMap<uint, StdVector<string>>.Iterator exclusions = s_gcs_exclusions.find(voice);
        if (exclusions != s_gcs_exclusions.end())
        {
            StdVector<StdVector<string>.Iterator> candidates = new();
            candidates.reserve(scripts.size());
            for (StdVector<string>.Iterator it = scripts.begin(); it != scripts.end(); ++it)
            {
                if (!IsExcluded(it.Value, exclusions.Value.second))
                {
                    candidates.push_back(it);
                }
            }

            StdVector<StdVector<string>.Iterator>.Iterator candidate = RandomElement(ref candidates);
            script = candidate != candidates.end() ? candidate.Value : scripts.end();
        }
        else
        {
            script = RandomElement(ref scripts);
        }

        return script != scripts.end() ? script.Value : null;
    }

    public static void LoadGcsExclusions(string? file)
    {
        s_gcs_exclusions.clear();

        using INI_Reader ini = new();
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

            StdMap<uint, StdVector<string>>.Iterator exclusions = s_gcs_exclusions.end();
            while (ini.read_value())
            {
                if (ini.is_value("voice"))
                {
                    uint voice = 0;
                    Pub.GetVoiceID(ref voice, ini.get_value_string());
                    exclusions = s_gcs_exclusions.insert(new StdPair<uint, StdVector<string>>(voice, new StdVector<string>())).first;
                }
                else if (ini.is_value("script") && exclusions != s_gcs_exclusions.end())
                {
                    exclusions.Value.second.push_back(ini.get_value_string());
                }
            }
        }
    }

    public static StdVector<string> CensusGenericScripts(int segment, int gender, int posture)
    {
        return s_generic_scripts[segment][gender][posture];
    }

    public static StdMap<uint, StdVector<string>> CensusGcsExclusions()
    {
        return s_gcs_exclusions;
    }
}

internal static partial class GenericScripts_cpp
{
    internal static string?[] SCRIPT_SEGMENT_NAMES = new string?[SCRIPT_SEGMENT_COUNT]
    {
        "FIDGET", "A01aG", "A02aG", "A02cG", "A02dG", "A02eB", "A03aG", "A04aG", "C01aR", "D01aN", "D01bG", "D01cG",
        "D01dG", "D01fG", "D01fGm", "D01hG", "D01kG", "D01kGm", "D02aP", "D02aPm", "D02bP", "D02dP", "D02eP", "D03aN",
        "D04aG", "D04bB", "D05aP", "D05bP", "D06aG", "D07aG", "D07bG", "F01aB", "F01bB", "F01dG", "F01eG", "F01fG",
        "F01jG", "F02aP", "F03aR", "F03bR", "F03cR", "F03dR", "F04aG", "F04dG", "F04fG", "F04gP", "F05aG", "F05bG",
        "F05cG", "F06aP", "F07aP", "F07bP", "F07cP", "F08dR", "F08bR", "F08cR", "F09bP", "F10aR", "F10bR", "F10bRm",
        "W01cG", "W01bB", "W02aF", "W03bB", "W04bP", "W04cP",
    };
    internal static StdVector<string>[][][] s_generic_scripts =
        Arrays.New(SCRIPT_SEGMENT_COUNT, () => Arrays.New(2, () => Arrays.New(2, () => new StdVector<string>())));
    internal static StdMap<uint, StdVector<string>> s_gcs_exclusions = new();

    internal static int FindScriptSegment(string? name)
    {
        for (int i = 0; i < SCRIPT_SEGMENT_COUNT; i++)
        {
            if (CRuntime.StrICmp(SCRIPT_SEGMENT_NAMES[i], name) == 0)
            {
                return i;
            }
        }
        return SCRIPT_SEGMENT_COUNT;
    }

    internal static bool IsExcluded(string script, StdVector<string> excluded)
    {
        foreach (string exclusion in excluded)
        {
            if (CRuntime.StrICmp(script, exclusion) == 0)
            {
                return true;
            }
        }
        return false;
    }
}
