using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct VoiceState
{
    public nint CurrentBufferContext;
    public uint BuffersQueued;
    public ulong SamplesPlayed;
}
