using System;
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

    public const uint DefaultChannels = 0;

    public const uint DefaultSampleRate = 0;

    public const int GameEffectsCategory = 6;

    public const int MaxAudioChannels = 64;

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int XAudio2Create(XAudio2** xaudio2, uint flags, uint processor);

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int CreateAudioReverb(void** effect);
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct XAudio2 : IComInterface
{
    public void** Vtable;

    public static Guid Iid => new("2b02e3cf-2e0b-4ec3-be45-1b2a3fe7210d");

    private const int CreateSourceVoiceSlot = 5;
    private const int CreateSubmixVoiceSlot = 6;
    private const int CreateMasteringVoiceSlot = 7;

    public int CreateSourceVoice(SourceVoice** voice, WaveFormatEx* format, uint flags, float maxFrequencyRatio,
        void* callback, VoiceSends* sends, EffectChain* effects)
    {
        fixed (XAudio2* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2*, SourceVoice**, WaveFormatEx*, uint, float, void*, VoiceSends*, EffectChain*, int>)
                Com.Method(self, CreateSourceVoiceSlot))(self, voice, format, flags, maxFrequencyRatio, callback, sends, effects);
        }
    }

    public int CreateSubmixVoice(XAudio2Voice** voice, uint inputChannels, uint inputSampleRate, uint flags,
        uint processingStage, VoiceSends* sends, EffectChain* effects)
    {
        fixed (XAudio2* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2*, XAudio2Voice**, uint, uint, uint, uint, VoiceSends*, EffectChain*, int>)
                Com.Method(self, CreateSubmixVoiceSlot))(self, voice, inputChannels, inputSampleRate, flags, processingStage, sends, effects);
        }
    }

    public int CreateMasteringVoice(MasteringVoice** voice, uint inputChannels, uint inputSampleRate, uint flags,
        char* deviceId, EffectChain* effects, int streamCategory)
    {
        fixed (XAudio2* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2*, MasteringVoice**, uint, uint, uint, char*, EffectChain*, int, int>)
                Com.Method(self, CreateMasteringVoiceSlot))(self, voice, inputChannels, inputSampleRate, flags, deviceId, effects, streamCategory);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct XAudio2Voice
{
    public void** Vtable;

    private const int GetVoiceDetailsSlot = 0;
    private const int SetEffectParametersSlot = 6;
    private const int SetVolumeSlot = 12;
    private const int SetOutputMatrixSlot = 16;
    private const int GetOutputMatrixSlot = 17;
    private const int DestroyVoiceSlot = 18;

    public const int DerivedSlot = 19;

    public void GetVoiceDetails(VoiceDetails* details)
    {
        fixed (XAudio2Voice* self = &this)
        {
            ((delegate* unmanaged[Stdcall]<XAudio2Voice*, VoiceDetails*, void>)Com.Method(self, GetVoiceDetailsSlot))(self, details);
        }
    }

    public int SetEffectParameters(uint effectIndex, void* parameters, uint parametersByteSize, uint operationSet = 0)
    {
        fixed (XAudio2Voice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2Voice*, uint, void*, uint, uint, int>)Com.Method(self, SetEffectParametersSlot))(
                self, effectIndex, parameters, parametersByteSize, operationSet);
        }
    }

    public int SetVolume(float volume, uint operationSet = 0)
    {
        fixed (XAudio2Voice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2Voice*, float, uint, int>)Com.Method(self, SetVolumeSlot))(self, volume, operationSet);
        }
    }

    public int SetOutputMatrix(XAudio2Voice* destination, uint sourceChannels, uint destinationChannels, float* levels, uint operationSet = 0)
    {
        fixed (XAudio2Voice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<XAudio2Voice*, XAudio2Voice*, uint, uint, float*, uint, int>)Com.Method(self, SetOutputMatrixSlot))(
                self, destination, sourceChannels, destinationChannels, levels, operationSet);
        }
    }

    public void GetOutputMatrix(XAudio2Voice* destination, uint sourceChannels, uint destinationChannels, float* levels)
    {
        fixed (XAudio2Voice* self = &this)
        {
            ((delegate* unmanaged[Stdcall]<XAudio2Voice*, XAudio2Voice*, uint, uint, float*, void>)Com.Method(self, GetOutputMatrixSlot))(
                self, destination, sourceChannels, destinationChannels, levels);
        }
    }

    public void DestroyVoice()
    {
        fixed (XAudio2Voice* self = &this)
        {
            ((delegate* unmanaged[Stdcall]<XAudio2Voice*, void>)Com.Method(self, DestroyVoiceSlot))(self);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SourceVoice
{
    public void** Vtable;

    private const int StartSlot = XAudio2Voice.DerivedSlot;
    private const int StopSlot = XAudio2Voice.DerivedSlot + 1;
    private const int SubmitSourceBufferSlot = XAudio2Voice.DerivedSlot + 2;
    private const int FlushSourceBuffersSlot = XAudio2Voice.DerivedSlot + 3;
    private const int GetStateSlot = XAudio2Voice.DerivedSlot + 6;
    private const int SetFrequencyRatioSlot = XAudio2Voice.DerivedSlot + 7;

    public XAudio2Voice* Voice
    {
        get
        {
            fixed (SourceVoice* self = &this)
            {
                return (XAudio2Voice*)self;
            }
        }
    }

    public int Start(uint flags = 0, uint operationSet = 0)
    {
        fixed (SourceVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceVoice*, uint, uint, int>)Com.Method(self, StartSlot))(self, flags, operationSet);
        }
    }

    public int Stop(uint flags = 0, uint operationSet = 0)
    {
        fixed (SourceVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceVoice*, uint, uint, int>)Com.Method(self, StopSlot))(self, flags, operationSet);
        }
    }

    public int SubmitSourceBuffer(XAudio2Buffer* buffer)
    {
        fixed (SourceVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceVoice*, XAudio2Buffer*, void*, int>)Com.Method(self, SubmitSourceBufferSlot))(self, buffer, null);
        }
    }

    public int FlushSourceBuffers()
    {
        fixed (SourceVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceVoice*, int>)Com.Method(self, FlushSourceBuffersSlot))(self);
        }
    }

    public void GetState(VoiceState* state, uint flags)
    {
        fixed (SourceVoice* self = &this)
        {
            ((delegate* unmanaged[Stdcall]<SourceVoice*, VoiceState*, uint, void>)Com.Method(self, GetStateSlot))(self, state, flags);
        }
    }

    public int SetFrequencyRatio(float ratio, uint operationSet = 0)
    {
        fixed (SourceVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceVoice*, float, uint, int>)Com.Method(self, SetFrequencyRatioSlot))(self, ratio, operationSet);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MasteringVoice
{
    public void** Vtable;

    private const int GetChannelMaskSlot = XAudio2Voice.DerivedSlot;

    public XAudio2Voice* Voice
    {
        get
        {
            fixed (MasteringVoice* self = &this)
            {
                return (XAudio2Voice*)self;
            }
        }
    }

    public int GetChannelMask(uint* mask)
    {
        fixed (MasteringVoice* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<MasteringVoice*, uint*, int>)Com.Method(self, GetChannelMaskSlot))(self, mask);
        }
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
internal unsafe struct SendDescriptor
{
    public uint Flags;
    public XAudio2Voice* OutputVoice;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct VoiceSends
{
    public uint SendCount;
    public SendDescriptor* Sends;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct EffectDescriptor
{
    public void* Effect;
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
internal unsafe struct VoiceState
{
    public void* CurrentBufferContext;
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
