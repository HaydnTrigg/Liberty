using System.Collections.Generic;

namespace Liberty.Game.Content;

public class VoiceInfo
{
    public VoiceInfo()
    {
        Voice = 0;
        Flags = VoiceFlags.None;
    }

    public uint Voice;
    public VoiceFlags Flags;
    public SortedDictionary<uint, uint> Lines = new();

    public int GetLineCount(uint line)
    {
        return Lines.TryGetValue(line, out uint count) ? (int)count : 0;
    }

    public bool Has(VoiceFlags flags)
    {
        return (this.Flags & flags) == flags;
    }
}
