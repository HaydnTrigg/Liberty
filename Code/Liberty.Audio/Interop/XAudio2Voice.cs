using System;
using Liberty.Platform.Interop;

namespace Liberty.Audio.Interop;

internal unsafe class XAudio2Voice(nint pointer)
{
    private const int GetVoiceDetailsSlot = 0;
    private const int SetEffectParametersSlot = 6;
    private const int SetVolumeSlot = 12;
    private const int SetOutputMatrixSlot = 16;
    private const int DestroyVoiceSlot = 18;

    protected const int DerivedSlot = 19;

    public nint Pointer { get; private set; } = pointer;

    protected void* Method(int slot) => Com.Method(Pointer, slot);

    public VoiceDetails GetVoiceDetails()
    {
        VoiceDetails details;
        ((delegate* unmanaged[Stdcall]<nint, VoiceDetails*, void>)Method(GetVoiceDetailsSlot))(Pointer, &details);
        return details;
    }

    public void SetEffectParameters<T>(uint effectIndex, in T parameters) where T : unmanaged
    {
        fixed (T* values = &parameters)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint, void*, uint, uint, int>)Method(SetEffectParametersSlot))(
                Pointer, effectIndex, values, (uint)sizeof(T), 0);
        }
    }

    public void SetVolume(float volume) =>
        ((delegate* unmanaged[Stdcall]<nint, float, uint, int>)Method(SetVolumeSlot))(Pointer, volume, 0);

    public void SetOutputMatrix(XAudio2Voice destination, uint sourceChannels, uint destinationChannels, ReadOnlySpan<float> levels)
    {
        if (levels.Length < sourceChannels * destinationChannels)
        {
            throw new ArgumentException("a level for each pair of channels", nameof(levels));
        }
        fixed (float* values = levels)
        {
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, float*, uint, int>)Method(SetOutputMatrixSlot))(
                Pointer, destination.Pointer, sourceChannels, destinationChannels, values, 0);
        }
    }

    public void DestroyVoice()
    {
        if (Pointer != 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, void>)Method(DestroyVoiceSlot))(Pointer);
            Pointer = 0;
        }
    }
}
