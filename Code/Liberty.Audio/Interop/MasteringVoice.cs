namespace Liberty.Audio.Interop;

internal sealed unsafe class MasteringVoice(nint pointer) : XAudio2Voice(pointer)
{
    private const int GetChannelMaskSlot = DerivedSlot;

    public uint GetChannelMask()
    {
        uint mask = 0;
        ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Method(GetChannelMaskSlot))(Pointer, &mask);
        return mask;
    }
}
