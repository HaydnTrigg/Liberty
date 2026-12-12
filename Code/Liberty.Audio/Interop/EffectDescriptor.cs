using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct EffectDescriptor
{
    public nint Effect;
    public int InitialState;
    public uint OutputChannels;
}
