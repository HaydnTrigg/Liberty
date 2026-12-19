using System;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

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
internal struct VoiceState
{
    public nint CurrentBufferContext;
    public uint BuffersQueued;
    public ulong SamplesPlayed;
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
internal unsafe struct VoiceSends
{
    public uint SendCount;
    public SendDescriptor* Sends;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SendDescriptor
{
    public uint Flags;
    public nint OutputVoice;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct EffectChain
{
    public uint EffectCount;
    public EffectDescriptor* EffectDescriptors;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct EffectDescriptor
{
    public nint Effect;
    public int InitialState;
    public uint OutputChannels;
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
