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

    public void SetEffectParameters<T>(uint effectIndex, in T parameters, uint operationSet = 0) where T : unmanaged
    {
        fixed (T* values = &parameters)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint, void*, uint, uint, int>)Method(SetEffectParametersSlot))(
                Pointer, effectIndex, values, (uint)sizeof(T), operationSet);
        }
    }

    public void SetVolume(float volume, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, float, uint, int>)Method(SetVolumeSlot))(Pointer, volume, operationSet);

    public void SetOutputMatrix(XAudio2Voice destination, uint sourceChannels, uint destinationChannels, ReadOnlySpan<float> levels,
        uint operationSet = 0)
    {
        if (levels.Length < sourceChannels * destinationChannels)
        {
            throw new ArgumentException("a level for each pair of channels", nameof(levels));
        }
        fixed (float* values = levels)
        {
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, float*, uint, int>)Method(SetOutputMatrixSlot))(
                Pointer, destination.Pointer, sourceChannels, destinationChannels, values, operationSet);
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
