using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Audio.Interop;

internal static unsafe partial class XAudio2Library
{
    private const string Dll = "xaudio2_9.dll";

    public const uint DefaultProcessor = 1;

    public const uint EndOfStream = 0x0040;

    public const uint VoiceNoSamplesPlayed = 0x0100;

    public const uint LoopInfinite = 255;

    public const uint DefaultSampleRate = 0;

    public const int GameEffectsCategory = 6;

    public const int MaxAudioChannels = 64;

    public static int Create(uint flags, uint processor, out XAudio2? engine)
    {
        nint created = 0;
        int result = XAudio2Create(&created, flags, processor);
        engine = Com.Wrap<XAudio2>(created);
        return result;
    }

    public static int CreateReverb(out Unknown? effect)
    {
        nint created = 0;
        int result = CreateAudioReverb(&created);
        effect = Com.Wrap<Unknown>(created);
        return result;
    }

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int XAudio2Create(nint* xaudio2, uint flags, uint processor);

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CreateAudioReverb(nint* effect);
}

internal sealed unsafe class XAudio2(nint pointer) : ComObject(pointer), IComObject<XAudio2>
{
    public static Guid Iid => new("2b02e3cf-2e0b-4ec3-be45-1b2a3fe7210d");

    public static XAudio2 Wrap(nint pointer) => new(pointer);

    private const int CreateSourceVoiceSlot = 5;
    private const int CreateSubmixVoiceSlot = 6;
    private const int CreateMasteringVoiceSlot = 7;

    public int CreateSourceVoice(in WaveFormatEx format, uint flags, float maxFrequencyRatio, ReadOnlySpan<XAudio2Voice> sends,
        out SourceVoice? voice)
    {
        if (sends.Length > 2)
        {
            throw new ArgumentException("at most 2 sends", nameof(sends));
        }
        SendDescriptor* descriptors = stackalloc SendDescriptor[2];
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
                Method(CreateSourceVoiceSlot))(Pointer, &created, formatPointer, flags, maxFrequencyRatio, null, &sendList, null);
        }
        voice = created != 0 ? new SourceVoice(created) : null;
        return result;
    }

    public int CreateSubmixVoice(uint inputChannels, uint inputSampleRate, ComObject effect, uint effectOutputChannels,
        out XAudio2Voice? voice)
    {
        EffectDescriptor descriptor = new() { Effect = effect.Pointer, InitialState = 1, OutputChannels = effectOutputChannels };
        EffectChain chain = new() { EffectCount = 1, EffectDescriptors = &descriptor };
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, uint, uint, uint, uint, VoiceSends*, EffectChain*, int>)
            Method(CreateSubmixVoiceSlot))(Pointer, &created, inputChannels, inputSampleRate, 0, 0, null, &chain);
        voice = created != 0 ? new XAudio2Voice(created) : null;
        return result;
    }

    public int CreateMasteringVoice(uint inputChannels, uint inputSampleRate, uint flags, int streamCategory, out MasteringVoice? voice)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, uint, uint, uint, char*, EffectChain*, int, int>)
            Method(CreateMasteringVoiceSlot))(Pointer, &created, inputChannels, inputSampleRate, flags, null, null, streamCategory);
        voice = created != 0 ? new MasteringVoice(created) : null;
        return result;
    }
}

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

internal sealed unsafe class SourceVoice(nint pointer) : XAudio2Voice(pointer)
{
    private const int StartSlot = DerivedSlot;
    private const int StopSlot = DerivedSlot + 1;
    private const int SubmitSourceBufferSlot = DerivedSlot + 2;
    private const int FlushSourceBuffersSlot = DerivedSlot + 3;
    private const int GetStateSlot = DerivedSlot + 6;
    private const int SetFrequencyRatioSlot = DerivedSlot + 7;

    private const int InvalidArgument = unchecked((int)0x80070057);

    public void Start(uint flags = 0, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Method(StartSlot))(Pointer, flags, operationSet);

    public void Stop(uint flags = 0, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Method(StopSlot))(Pointer, flags, operationSet);

    public int SubmitSourceBuffer<T>(T[] data, uint bytes, uint flags, uint playBegin, uint loopBegin, uint loopLength, uint loopCount)
        where T : unmanaged
    {
        if (bytes > (ulong)data.Length * (ulong)sizeof(T))
        {
            return InvalidArgument;
        }
        XAudio2Buffer buffer = new()
        {
            Flags = flags,
            AudioBytes = bytes,
            AudioData = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(data)),
            PlayBegin = playBegin,
            LoopBegin = loopBegin,
            LoopLength = loopLength,
            LoopCount = loopCount,
        };
        return ((delegate* unmanaged[Stdcall]<nint, XAudio2Buffer*, void*, int>)Method(SubmitSourceBufferSlot))(Pointer, &buffer, null);
    }

    public void FlushSourceBuffers() =>
        ((delegate* unmanaged[Stdcall]<nint, int>)Method(FlushSourceBuffersSlot))(Pointer);

    public VoiceState GetState(uint flags)
    {
        VoiceState state;
        ((delegate* unmanaged[Stdcall]<nint, VoiceState*, uint, void>)Method(GetStateSlot))(Pointer, &state, flags);
        return state;
    }

    public void SetFrequencyRatio(float ratio, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, float, uint, int>)Method(SetFrequencyRatioSlot))(Pointer, ratio, operationSet);
}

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

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct WaveFormatEx
{
    public ushort FormatTag;
    public ushort Channels;
    public uint SamplesPerSecond;
    public uint AverageBytesPerSecond;
    public ushort BlockAlign;
    public ushort BitsPerSample;
    public ushort ExtraSize;

    public const ushort Pcm = 1;

    public const ushort Extensible = 0xFFFE;

    public static WaveFormatEx ForPcm(int channels, int samplesPerSecond, int bitsPerSample)
    {
        int blockAlign = channels * bitsPerSample / 8;
        return new WaveFormatEx
        {
            FormatTag = Pcm,
            Channels = (ushort)channels,
            SamplesPerSecond = (uint)samplesPerSecond,
            AverageBytesPerSecond = (uint)(samplesPerSecond * blockAlign),
            BlockAlign = (ushort)blockAlign,
            BitsPerSample = (ushort)bitsPerSample,
        };
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct WaveFormatExtensible
{
    public WaveFormatEx Format;
    public ushort ValidBitsPerSample;
    public uint ChannelMask;
    public Guid SubFormat;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SendDescriptor
{
    public uint Flags;
    public nint OutputVoice;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct VoiceSends
{
    public uint SendCount;
    public SendDescriptor* Sends;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct EffectDescriptor
{
    public nint Effect;
    public int InitialState;
    public uint OutputChannels;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct EffectChain
{
    public uint EffectCount;
    public EffectDescriptor* EffectDescriptors;
}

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

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct VoiceDetails
{
    public uint CreationFlags;
    public uint ActiveFlags;
    public uint InputChannels;
    public uint InputSampleRate;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct VoiceState
{
    public nint CurrentBufferContext;
    public uint BuffersQueued;
    public ulong SamplesPlayed;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct ReverbParameters
{
    public float WetDryMix;
    public uint ReflectionsDelay;
    public byte ReverbDelay;
    public byte RearDelay;
    public byte SideDelay;
    public byte PositionLeft;
    public byte PositionRight;
    public byte PositionMatrixLeft;
    public byte PositionMatrixRight;
    public byte EarlyDiffusion;
    public byte LateDiffusion;
    public byte LowEqGain;
    public byte LowEqCutoff;
    public byte HighEqGain;
    public byte HighEqCutoff;
    public float RoomFilterFrequency;
    public float RoomFilterMain;
    public float RoomFilterHighFrequency;
    public float ReflectionsGain;
    public float ReverbGain;
    public float DecayTime;
    public float Density;
    public float RoomSize;
    public int DisableLateField;
}
