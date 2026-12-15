using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class VoiceLines
{
    public static void SendNpcComm(ObjectId sender, ObjectId receiver, global::System.ReadOnlySpan<uint> lines, uint voice, StringId name, Costume? costume, StringId text, float delay, bool global)
    {
        SpaceObjects.SendComm(sender, receiver, voice, costume, name, lines, text, delay, global);
    }

    public static float GetLength(uint voice, uint line)
    {
        VoiceLineLength key = new(voice, line, 0.0f);
        List<VoiceLineLength> voiceLines = ContentModule.Current._voiceLines;
        int low = 0;
        int high = voiceLines.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (VoiceLineLess(voiceLines[middle], key))
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        if (low != voiceLines.Count && voiceLines[low].Line == line && voiceLines[low].Voice == voice)
        {
            return voiceLines[low].Length;
        }
        return -1.0f;
    }

    public static void LoadLengths(IniFileReader ini)
    {
        uint voice = 0;

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Voice"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        GameApi.GetVoiceId(ref voice, ini.GetValueString());
                    }
                }
            }
            else if (ini.IsHeader("Sound"))
            {
                uint line = 0;
                double duration = -1.0;

                while (ini.ReadValue())
                {
                    if (ini.IsValue("msg"))
                    {
                        line = GameApi.GetNicknameId(ini.GetValueString());
                    }
                    else if (ini.IsValue("duration"))
                    {
                        duration = ini.GetValueFloat(0);
                    }
                }
                if (duration != -1.0)
                {
                    ContentModule.Current._voiceLines.Add(new VoiceLineLength(voice, line, (float)duration));
                }
            }
        }

        ContentModule.Current._voiceLines.SortAsVisualCpp(VoiceLineLess);
    }

    public static void Census(CensusWriter census)
    {
        List<VoiceLineLength> voiceLines = ContentModule.Current._voiceLines;
        using CensusScope scope = new(census, "voice_line");
        census.Integer("count", (long)voiceLines.Count);
        for (int voiceLineIndex = 0; voiceLineIndex < voiceLines.Count; voiceLineIndex++)
        {
            using CensusScope element = new(census, $"[{(uint)voiceLineIndex}]");
            census.Hex("voice", voiceLines[voiceLineIndex].Voice);
            census.Hex("line", voiceLines[voiceLineIndex].Line);
            census.Real("length", voiceLines[voiceLineIndex].Length);
        }
    }

    internal static bool VoiceLineLess(VoiceLineLength first, VoiceLineLength second)
    {
        if (first.Voice != second.Voice)
        {
            return first.Voice < second.Voice;
        }
        return first.Line < second.Line;
    }
}
