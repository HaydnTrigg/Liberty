using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct VoiceSends
{
    public uint SendCount;
    public SendDescriptor* Sends;
}
