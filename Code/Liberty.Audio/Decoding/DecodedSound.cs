namespace Liberty.Audio.Decoding;

internal sealed record DecodedSound(int Channels, int BitsPerSample, int SamplesPerSecond, byte[] Samples)
{
    public int FrameBytes => Channels * BitsPerSample / 8;
}
