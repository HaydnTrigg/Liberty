
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.VoiceLines_cpp;

public static partial class Globals
{
    public static void SendNpcComm(uint sender, uint receiver, global::System.ReadOnlySpan<uint> lines, uint voice, uint name, Costume? costume, uint text, float delay, bool global)
    {
        Pub.SpaceObj.SendComm(sender, receiver, voice, costume, name, lines, text, delay, global);
    }

    public static float GetVoiceLineLength(uint voice, uint line)
    {
        VoiceLineLength key = new(voice, line, 0.0f);
        List<VoiceLineLength> voice_lines = ContentModule.Current.voice_lines;
        int low = 0;
        int high = voice_lines.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (VoiceLineLess(voice_lines[middle], key))
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        if (low != voice_lines.Count && voice_lines[low].line == line && voice_lines[low].voice == voice)
        {
            return voice_lines[low].length;
        }
        return -1.0f;
    }

    public static void LoadVoiceLineLengths(INI_Reader ini)
    {
        uint voice = 0;

        while (ini.read_header())
        {
            if (ini.is_header("Voice"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        Pub.GetVoiceID(ref voice, ini.get_value_string());
                    }
                }
            }
            else if (ini.is_header("Sound"))
            {
                uint line = 0;
                double duration = -1.0;

                while (ini.read_value())
                {
                    if (ini.is_value("msg"))
                    {
                        line = Pub.GetNicknameId(ini.get_value_string());
                    }
                    else if (ini.is_value("duration"))
                    {
                        duration = ini.get_value_float(0);
                    }
                }
                if (duration != -1.0)
                {
                    ContentModule.Current.voice_lines.Add(new VoiceLineLength(voice, line, (float)duration));
                }
            }
        }

        ContentModule.Current.voice_lines.SortAsVisualCpp(VoiceLineLess);
    }

    public static void CensusVoiceLines(CensusWriter census)
    {
        List<VoiceLineLength> voice_lines = ContentModule.Current.voice_lines;
        using CensusScope scope = new(census, "voice_line");
        census.integer("count", (long)voice_lines.Count);
        for (int i = 0; i < voice_lines.Count; i++)
        {
            using CensusScope element = new(census, $"[{(uint)i}]");
            census.hex("voice", voice_lines[i].voice);
            census.hex("line", voice_lines[i].line);
            census.real("length", voice_lines[i].length);
        }
    }
}

internal static partial class VoiceLines_cpp
{
    internal readonly record struct VoiceLineLength(uint voice, uint line, float length);

    internal static bool VoiceLineLess(VoiceLineLength a, VoiceLineLength b)
    {
        if (a.voice != b.voice)
        {
            return a.voice < b.voice;
        }
        return a.line < b.line;
    }
}

public sealed partial class ContentModule
{
    internal readonly List<VoiceLineLength> voice_lines = new();
}
