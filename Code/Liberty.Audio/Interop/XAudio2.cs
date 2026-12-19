using System;
using Liberty.Platform.Interop;

namespace Liberty.Audio.Interop;

internal sealed unsafe class XAudio2(nint pointer) : ComObject(pointer), IComObject<XAudio2>
{
    public static Guid Iid => new("2b02e3cf-2e0b-4ec3-be45-1b2a3fe7210d");

    public static XAudio2 Wrap(nint pointer) => new(pointer);

    private const int MaxSends = 2;

    private const int CreateSourceVoiceSlot = 5;
    private const int CreateSubmixVoiceSlot = 6;
    private const int CreateMasteringVoiceSlot = 7;

    public SourceVoice? CreateSourceVoice(in WaveFormatEx format, float maxFrequencyRatio, ReadOnlySpan<XAudio2Voice> sends)
    {
        if (sends.Length > MaxSends)
        {
            throw new ArgumentException("at most 2 sends", nameof(sends));
        }
        SendDescriptor* descriptors = stackalloc SendDescriptor[MaxSends];
        for (int index = 0; index < sends.Length; index++)
        {
            descriptors[index] = new SendDescriptor { OutputVoice = sends[index].Pointer };
        }
        VoiceSends sendList = new() { SendCount = (uint)sends.Length, Sends = descriptors };
        nint created = 0;
        int result;
        fixed (WaveFormatEx* formatPointer = &format)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, nint*, WaveFormatEx*, uint, float, void*, VoiceSends*, EffectChain*, int>)
                Method(CreateSourceVoiceSlot))(Pointer, &created, formatPointer, 0, maxFrequencyRatio, null, &sendList, null);
        }
        return HResult.Check(result, $"CreateSourceVoice({format.Channels} channels, {format.SamplesPerSecond} Hz, {format.BitsPerSample} bits)") && created != 0
            ? new SourceVoice(created) : null;
    }

    public XAudio2Voice? CreateSubmixVoice(uint inputChannels, uint inputSampleRate, ComObject effect, uint effectOutputChannels)
    {
        EffectDescriptor descriptor = new() { Effect = effect.Pointer, InitialState = 1, OutputChannels = effectOutputChannels };
        EffectChain chain = new() { EffectCount = 1, EffectDescriptors = &descriptor };
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, uint, uint, uint, uint, VoiceSends*, EffectChain*, int>)
            Method(CreateSubmixVoiceSlot))(Pointer, &created, inputChannels, inputSampleRate, 0, 0, null, &chain);
        return HResult.Check(result, "CreateSubmixVoice") && created != 0 ? new XAudio2Voice(created) : null;
    }

    public MasteringVoice? CreateMasteringVoice(uint inputChannels, uint inputSampleRate, int streamCategory)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, uint, uint, uint, char*, EffectChain*, int, int>)
            Method(CreateMasteringVoiceSlot))(Pointer, &created, inputChannels, inputSampleRate, 0, null, null, streamCategory);
        return HResult.Check(result, "CreateMasteringVoice") && created != 0 ? new MasteringVoice(created) : null;
    }
}
