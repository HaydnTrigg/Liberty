using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct XAudio2Buffer
{
    public uint Flags;
    public uint AudioBytes;
    public byte* AudioData;
    public uint PlayBegin;
    public uint PlayLength;
    public uint LoopBegin;
    public uint LoopLength;
    public uint LoopCount;
    public void* Context;
}
