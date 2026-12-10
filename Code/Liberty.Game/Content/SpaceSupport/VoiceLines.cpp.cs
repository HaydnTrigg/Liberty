
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VoiceLines_cpp;

public static partial class Globals
{
    public static int SendNpcComm(SystemInfo? arg0, uint sender, uint receiver, ref uint lines, int count, uint voice, uint name, in Costume costume, uint text, float delay, bool flag)
    {
        return Pub.SpaceObj.SendComm(sender, receiver, voice, in costume, name, ref lines, count, text, delay, flag);
    }

    public static float GetVoiceLineLength(uint voice, uint line)
    {
        VoiceLineLength key = new() { voice = voice, line = line, length = 0.0f };
        StdVector<VoiceLineLength>.Iterator it =
            Std.lower_bound(voice_lines.begin(), voice_lines.end(), key, VoiceLineLess);

        if (it != voice_lines.end() && it.Value.line == line && it.Value.voice == voice)
        {
            return it.Value.length;
        }
        return -1.0f;
    }

    public static int LoadVoiceLineLengths(INI_Reader ini)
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
                    VoiceLineLength entry = new() { voice = voice, line = line, length = (float)duration };

                    voice_lines.push_back(entry);
                }
            }
        }

        Std.sort(voice_lines.begin(), voice_lines.end(), VoiceLineLess);
        return voice_lines.size();
    }

    public static void CensusVoiceLines(CensusWriter census)
    {
        using CensusScope scope = new(census, "voice_line");
        census.integer("count", (long)voice_lines.size());
        for (int i = 0; i < voice_lines.size(); i++)
        {
            using CensusScope element = new(census, "[%u]", (uint)i);
            census.hex("voice", voice_lines[i].voice);
            census.hex("line", voice_lines[i].line);
            census.real("length", voice_lines[i].length);
        }
    }
}

internal static partial class VoiceLines_cpp
{
    public partial class VoiceLineLength
    {
        public uint voice;
        public uint line;
        public float length;
    }

    internal static bool VoiceLineLess(VoiceLineLength a, VoiceLineLength b)
    {
        if (a.voice != b.voice)
        {
            return a.voice < b.voice;
        }
        return a.line < b.line;
    }

    internal static StdVector<VoiceLineLength> voice_lines = new(() => new VoiceLineLength());
}
