using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct EffectChain
{
    public uint EffectCount;
    public EffectDescriptor* EffectDescriptors;
}
