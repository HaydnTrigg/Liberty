using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SendDescriptor
{
    public uint Flags;
    public nint OutputVoice;
}
