using System;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Decoding;

internal sealed record DecodedSound(int Channels, int BitsPerSample, int SamplesPerSecond, byte[] Samples)
{
    public int FrameBytes => Channels * BitsPerSample / 8;
}

internal static class SoundDecoder
{
    public static DecodedSound? Decode(byte[] file, out string? failure)
    {
        failure = null;
        WaveFile? wave = WaveFile.Parse(file);
        if (wave == null)
        {
            failure = "not a wave file";
            return null;
        }
        if (wave.FormatTag == WaveFile.PcmFormat)
        {
            return new DecodedSound(wave.Channels, wave.BitsPerSample, wave.SamplesPerSecond, wave.Data(file).ToArray());
        }
        if (wave.FormatTag != WaveFile.Mp3Format)
        {
            failure = $"format 0x{wave.FormatTag:X} is not PCM or MPEG Layer III";
            return null;
        }

        short[]? samples = Mp3Decoder.DecodeAll(wave.Data(file), out int channels, out int rate);
        if (samples == null)
        {
            failure = "no MPEG Layer III frame";
            return null;
        }
        ReadOnlySpan<short> pcm = samples;
        int frames = pcm.Length / channels;
        int trim = wave.TrimSamples ?? -1;
        if (trim > 0 && trim < frames)
        {
            pcm = pcm[(trim * channels)..];
            frames -= trim;
        }
        int length = wave.FactSamples ?? -1;
        if (length > 0 && frames > length)
        {
            pcm = pcm[..(length * channels)];
        }
        return new DecodedSound(channels, 16, rate, MemoryMarshal.AsBytes(pcm).ToArray());
    }
}
