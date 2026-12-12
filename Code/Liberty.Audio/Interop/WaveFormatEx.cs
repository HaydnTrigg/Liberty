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
