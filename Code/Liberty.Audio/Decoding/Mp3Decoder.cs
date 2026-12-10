using System;
using System.Collections.Generic;

namespace Liberty.Audio.Decoding;

internal sealed class Mp3Decoder
{
    public const int MaxSamplesPerFrame = 1152 * 2;

    private const int MaxFreeFormatFrameSize = 2304;
    private const int MaxFrameSyncMatches = 10;
    private const int MaxL3FramePayloadBytes = MaxFreeFormatFrameSize;
    private const int MaxBitReservoirBytes = 511;
    private const int ShortBlockType = 2;
    private const int StopBlockType = 3;
    private const int HeaderSize = 4;

    private const int MaxScaleFactorIndex = 44;

    private const int MainDataSlack = 2048;

    private readonly float[][] mdctOverlap = [new float[9 * 32], new float[9 * 32]];
    private readonly float[] qmfState = new float[15 * 2 * 32];
    private int reservoir;
    private int freeFormatBytes;
    private readonly byte[] header = new byte[HeaderSize];
    private readonly byte[] reservoirBuffer = new byte[MaxBitReservoirBytes];

    private BitReader mainBits;
    private readonly byte[] mainData = new byte[MaxBitReservoirBytes + MaxL3FramePayloadBytes + MainDataSlack];
    private readonly GranuleInfo[] granules = [new(), new(), new(), new()];
    private readonly float[] granuleBuffer = new float[2 * 576];
    private readonly float[] scaleFactors = new float[40];
    private readonly float[] synthesis = new float[(18 + 15) * 2 * 32];
    private readonly byte[][] intensityPositions = [new byte[39], new byte[39]];
    private readonly byte[] scaleFactorSizes = new byte[4];
    private readonly byte[] scaleFactorIndices = new byte[40];
    private readonly int[] maxBand = new int[3];

    public struct FrameInfo
    {
        public int FrameBytes;

        public int FrameOffset;

        public int Channels;
        public int SampleRate;
        public int Layer;
        public int BitrateKbps;
    }

    public void Reset()
    {
        header[0] = 0;
    }

    public static short[]? DecodeAll(ReadOnlySpan<byte> data, out int channels, out int sampleRate)
    {
        data = WithoutTag(data);
        Mp3Decoder decoder = new();
        List<short> output = new(data.Length * 12);
        short[] frame = new short[MaxSamplesPerFrame];
        channels = 0;
        sampleRate = 0;
        while (!data.IsEmpty)
        {
            int samples = decoder.DecodeFrame(data, frame, out FrameInfo info);
            if (info.FrameBytes == 0)
            {
                break;
            }
            data = data[info.FrameBytes..];
            if (samples == 0)
            {
                continue;
            }
            if (channels == 0)
            {
                channels = info.Channels;
                sampleRate = info.SampleRate;
            }
            if (info.Channels == channels)
            {
                output.AddRange(frame.AsSpan(0, samples * channels));
            }
        }
        return channels == 0 ? null : output.ToArray();
    }

    public static ReadOnlySpan<byte> WithoutTag(ReadOnlySpan<byte> data) =>
        data.Length >= 128 && data[^128] == 'T' && data[^127] == 'A' && data[^126] == 'G' ? data[..^128] : data;

    public int DecodeFrame(ReadOnlySpan<byte> mp3, Span<short> pcm, out FrameInfo info)
    {
        info = default;
        int offset = 0;
        int frameSize = 0;
        Array.Clear(intensityPositions[0]);
        Array.Clear(intensityPositions[1]);

        if (mp3.Length > 4 && header[0] == 0xFF && Header.Compare(header, mp3))
        {
            frameSize = Header.FrameBytes(mp3, freeFormatBytes) + Header.Padding(mp3);
            if (frameSize != mp3.Length && (frameSize + HeaderSize > mp3.Length || !Header.Compare(mp3, mp3[frameSize..])))
            {
                frameSize = 0;
            }
        }
        if (frameSize == 0)
        {
            ResetState();
            offset = FindFrame(mp3, ref freeFormatBytes, out frameSize);
            if (frameSize == 0 || offset + frameSize > mp3.Length)
            {
                info.FrameBytes = offset;
                return 0;
            }
        }

        ReadOnlySpan<byte> frameHeader = mp3.Slice(offset, HeaderSize);
        frameHeader.CopyTo(header);
        info.FrameBytes = offset + frameSize;
        info.FrameOffset = offset;
        info.Channels = Header.IsMono(header) ? 1 : 2;
        info.SampleRate = Header.SampleRate(header);
        info.Layer = 4 - Header.Layer(header);
        info.BitrateKbps = Header.BitrateKbps(header);
        if (info.Layer != 3)
        {
            return 0;
        }

        byte[] frame = mp3.Slice(offset + HeaderSize, frameSize - HeaderSize).ToArray();
        BitReader frameBits = new(frame, frame.Length);
        if (Header.HasCrc(header))
        {
            frameBits.GetBits(16);
        }

        int mainDataBegin = ReadSideInfo(ref frameBits);
        if (mainDataBegin < 0 || frameBits.Position > frameBits.Limit)
        {
            Reset();
            return 0;
        }
        bool success = RestoreReservoir(frameBits, mainDataBegin);
        if (success)
        {
            int granuleCount = Header.IsMpeg1(header) ? 2 : 1;
            for (int granule = 0; granule < granuleCount; granule++)
            {
                Array.Clear(granuleBuffer);
                DecodeGranule(granule * info.Channels, info.Channels);
                SynthesizeGranule(info.Channels, pcm[(granule * 576 * info.Channels)..]);
            }
        }
        SaveReservoir();
        return success ? Header.FrameSamples(header) : 0;
    }

    private void ResetState()
    {
        Array.Clear(mdctOverlap[0]);
        Array.Clear(mdctOverlap[1]);
        Array.Clear(qmfState);
        reservoir = 0;
        freeFormatBytes = 0;
        Array.Clear(header);
        Array.Clear(reservoirBuffer);
    }

    private static int FindFrame(ReadOnlySpan<byte> mp3, ref int freeFormat, out int frameBytesOut)
    {
        for (int index = 0; index < mp3.Length - HeaderSize; index++)
        {
            ReadOnlySpan<byte> candidate = mp3[index..];
            if (!Header.IsValid(candidate))
            {
                continue;
            }
            int frameBytes = Header.FrameBytes(candidate, freeFormat);
            int frameAndPadding = frameBytes + Header.Padding(candidate);

            for (int distance = HeaderSize; frameBytes == 0 && distance < MaxFreeFormatFrameSize && index + 2 * distance < mp3.Length - HeaderSize; distance++)
            {
                if (Header.Compare(candidate, candidate[distance..]))
                {
                    int size = distance - Header.Padding(candidate);
                    int nextSize = size + Header.Padding(candidate[distance..]);
                    if (index + distance + nextSize + HeaderSize > mp3.Length || !Header.Compare(candidate, candidate[(distance + nextSize)..]))
                    {
                        continue;
                    }
                    frameAndPadding = distance;
                    frameBytes = size;
                    freeFormat = size;
                }
            }
            if ((frameBytes != 0 && index + frameAndPadding <= mp3.Length && MatchFrame(candidate, frameBytes)) ||
                (index == 0 && frameAndPadding == mp3.Length))
            {
                frameBytesOut = frameAndPadding;
                return index;
            }
            freeFormat = 0;
        }
        frameBytesOut = 0;
        return mp3.Length;
    }

    private static bool MatchFrame(ReadOnlySpan<byte> frame, int frameBytes)
    {
        int index = 0;
        for (int matches = 0; matches < MaxFrameSyncMatches; matches++)
        {
            index += Header.FrameBytes(frame[index..], frameBytes) + Header.Padding(frame[index..]);
            if (index + HeaderSize > frame.Length)
            {
                return matches > 0;
            }
            if (Header.IsNullOrTag(frame[index..]))
            {
                return matches > 0;
            }
            if (!Header.Compare(frame, frame[index..]))
            {
                return false;
            }
        }
        return true;
    }

    private int ReadSideInfo(ref BitReader bits)
    {
        uint scfsi = 0;
        int mainDataBegin;
        int part23Sum = 0;
        int granuleCount = Header.IsMono(header) ? 1 : 2;
        int sampleRateIndex = Header.MySampleRate(header);
        sampleRateIndex -= sampleRateIndex != 0 ? 1 : 0;
        bool mpeg1 = Header.IsMpeg1(header);

        if (mpeg1)
        {
            granuleCount *= 2;
            mainDataBegin = (int)bits.GetBits(9);
            scfsi = bits.GetBits(7 + granuleCount);
        }
        else
        {
            mainDataBegin = (int)(bits.GetBits(8 + granuleCount) >> granuleCount);
        }

        int granuleIndex = 0;
        do
        {
            GranuleInfo granule = granules[granuleIndex++];
            if (Header.IsMono(header))
            {
                scfsi <<= 4;
            }
            granule.Part23Length = (int)bits.GetBits(12);
            part23Sum += granule.Part23Length;
            granule.BigValues = (int)bits.GetBits(9);
            if (granule.BigValues > 288)
            {
                return -1;
            }
            granule.GlobalGain = (int)bits.GetBits(8);
            granule.ScaleFactorCompress = (int)bits.GetBits(mpeg1 ? 4 : 9);
            granule.Bands = Mp3Tables.ScaleFactorBandsLong;
            granule.BandsOffset = sampleRateIndex * 23;
            granule.LongBandCount = 22;
            granule.ShortBandCount = 0;
            uint tables;
            if (bits.GetBits(1) != 0)
            {
                granule.BlockType = (int)bits.GetBits(2);
                if (granule.BlockType == 0)
                {
                    return -1;
                }
                granule.MixedBlock = (int)bits.GetBits(1);
                granule.RegionCount[0] = 7;
                granule.RegionCount[1] = 255;
                if (granule.BlockType == ShortBlockType)
                {
                    scfsi &= 0x0F0F;
                    if (granule.MixedBlock == 0)
                    {
                        granule.RegionCount[0] = 8;
                        granule.Bands = Mp3Tables.ScaleFactorBandsShort;
                        granule.BandsOffset = sampleRateIndex * 40;
                        granule.LongBandCount = 0;
                        granule.ShortBandCount = 39;
                    }
                    else
                    {
                        granule.Bands = Mp3Tables.ScaleFactorBandsMixed;
                        granule.BandsOffset = sampleRateIndex * 40;
                        granule.LongBandCount = mpeg1 ? 8 : 6;
                        granule.ShortBandCount = 30;
                    }
                }
                tables = bits.GetBits(10);
                tables <<= 5;
                granule.SubblockGain[0] = (int)bits.GetBits(3);
                granule.SubblockGain[1] = (int)bits.GetBits(3);
                granule.SubblockGain[2] = (int)bits.GetBits(3);
            }
            else
            {
                granule.BlockType = 0;
                granule.MixedBlock = 0;
                tables = bits.GetBits(15);
                granule.RegionCount[0] = (int)bits.GetBits(4);
                granule.RegionCount[1] = (int)bits.GetBits(3);
                granule.RegionCount[2] = 255;
            }
            granule.TableSelect[0] = (int)(tables >> 10);
            granule.TableSelect[1] = (int)((tables >> 5) & 31);
            granule.TableSelect[2] = (int)(tables & 31);
            granule.Preflag = mpeg1 ? (int)bits.GetBits(1) : granule.ScaleFactorCompress >= 500 ? 1 : 0;
            granule.ScaleFactorScale = (int)bits.GetBits(1);
            granule.Count1Table = (int)bits.GetBits(1);
            granule.Scfsi = (int)((scfsi >> 12) & 15);
            scfsi <<= 4;
        }
        while (--granuleCount != 0);

        if (part23Sum + bits.Position > bits.Limit + mainDataBegin * 8)
        {
            return -1;
        }
        return mainDataBegin;
    }

    private bool RestoreReservoir(BitReader frameBits, int mainDataBegin)
    {
        int frameBytes = (frameBits.Limit - frameBits.Position) / 8;
        int bytesHave = Math.Min(reservoir, mainDataBegin);
        Array.Copy(reservoirBuffer, Math.Max(0, reservoir - mainDataBegin), mainData, 0, bytesHave);
        Array.Copy(frameBits.Buffer, frameBits.Position / 8, mainData, bytesHave, frameBytes);
        mainBits = new BitReader(mainData, bytesHave + frameBytes);
        return reservoir >= mainDataBegin;
    }

    private void SaveReservoir()
    {
        int position = (mainBits.Position + 7) / 8;
        int remains = mainBits.Limit / 8 - position;
        if (remains > MaxBitReservoirBytes)
        {
            position += remains - MaxBitReservoirBytes;
            remains = MaxBitReservoirBytes;
        }
        if (remains > 0)
        {
            Array.Copy(mainData, position, reservoirBuffer, 0, remains);
        }
        reservoir = remains;
    }

    private void DecodeGranule(int firstGranule, int channels)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            GranuleInfo granule = granules[firstGranule + channel];
            int limit = mainBits.Position + granule.Part23Length;
            DecodeScaleFactors(intensityPositions[channel], granule, channel);
            Huffman(granuleBuffer, channel * 576, ref mainBits, granule, scaleFactors, limit);
        }

        if (Header.IsIntensityStereo(header))
        {
            IntensityStereo(intensityPositions[1], firstGranule);
        }
        else if (Header.IsMsStereo(header))
        {
            MidSideStereo(granuleBuffer, 0, 576);
        }

        for (int channel = 0; channel < channels; channel++)
        {
            GranuleInfo granule = granules[firstGranule + channel];
            int bufferStart = channel * 576;
            int antialiasBands = 31;
            int longBands = (granule.MixedBlock != 0 ? 2 : 0) << (Header.MySampleRate(header) == 2 ? 1 : 0);
            if (granule.ShortBandCount != 0)
            {
                antialiasBands = longBands - 1;
                Reorder(granuleBuffer, bufferStart + longBands * 18, synthesis, granule.Bands, granule.BandsOffset + granule.LongBandCount);
            }
            Antialias(granuleBuffer, bufferStart, antialiasBands);
            ImdctGranule(granuleBuffer, bufferStart, mdctOverlap[channel], granule.BlockType, longBands);
            ChangeSign(granuleBuffer, bufferStart);
        }
    }

    private void DecodeScaleFactors(byte[] intensity, GranuleInfo granule, int channel)
    {
        int partitionOffset = 28 * ((granule.ShortBandCount != 0 ? 1 : 0) + (granule.LongBandCount == 0 ? 1 : 0));
        int scaleFactorShift = granule.ScaleFactorScale + 1;
        int scfsi = granule.Scfsi;
        bool preflag = granule.Preflag != 0;

        if (Header.IsMpeg1(header))
        {
            int part = Mp3Tables.ScaleFactorCompress[granule.ScaleFactorCompress];
            scaleFactorSizes[1] = scaleFactorSizes[0] = (byte)(part >> 2);
            scaleFactorSizes[3] = scaleFactorSizes[2] = (byte)(part & 3);
        }
        else
        {
            int intensityChannel = Header.IsIntensityStereo(header) && channel != 0 ? 1 : 0;
            int compress = granule.ScaleFactorCompress >> intensityChannel;
            int modulo;
            int table;
            for (table = intensityChannel * 3 * 4; compress >= 0; compress -= modulo, table += 4)
            {
                modulo = 1;
                for (int index = 3; index >= 0; index--)
                {
                    scaleFactorSizes[index] = (byte)(compress / modulo % Mp3Tables.LsfScaleFactorModulo[table + index]);
                    modulo *= Mp3Tables.LsfScaleFactorModulo[table + index];
                }
            }
            partitionOffset += table;
            scfsi = -16;
            if (intensityChannel != 0)
            {
                preflag = false;
            }
        }
        ReadScaleFactors(scaleFactorIndices, intensity, partitionOffset, ref mainBits, scfsi);

        if (granule.ShortBandCount != 0)
        {
            int shift = 3 - scaleFactorShift;
            for (int index = 0; index < granule.ShortBandCount; index += 3)
            {
                scaleFactorIndices[granule.LongBandCount + index + 0] += (byte)(granule.SubblockGain[0] << shift);
                scaleFactorIndices[granule.LongBandCount + index + 1] += (byte)(granule.SubblockGain[1] << shift);
                scaleFactorIndices[granule.LongBandCount + index + 2] += (byte)(granule.SubblockGain[2] << shift);
            }
        }
        else if (preflag)
        {
            for (int index = 0; index < 10; index++)
            {
                scaleFactorIndices[11 + index] += Mp3Tables.PreAmplification[index];
            }
        }

        int gainExponent = granule.GlobalGain - 4 - 210 - (Header.IsMsStereo(header) ? 2 : 0);
        float gain = LdexpQ2(1 << (MaxScaleFactorIndex / 4), MaxScaleFactorIndex - gainExponent);
        int bandCount = granule.LongBandCount + granule.ShortBandCount;
        for (int index = 0; index < bandCount; index++)
        {
            scaleFactors[index] = LdexpQ2(gain, scaleFactorIndices[index] << scaleFactorShift);
        }
    }

    private void ReadScaleFactors(byte[] indices, byte[] intensity, int partitionOffset, ref BitReader bits, int scfsi)
    {
        int position = 0;
        byte[] partitions = Mp3Tables.ScaleFactorPartitions;
        for (int part = 0; part < 4 && partitions[partitionOffset + part] != 0; part++, scfsi *= 2)
        {
            int count = partitions[partitionOffset + part];
            if ((scfsi & 8) != 0)
            {
                Array.Copy(intensity, position, indices, position, count);
            }
            else
            {
                int bitCount = scaleFactorSizes[part];
                if (bitCount == 0)
                {
                    Array.Clear(indices, position, count);
                    Array.Fill(intensity, (byte)(scfsi < 0 ? 255 : 0), position, count);
                }
                else
                {
                    int maxScaleFactor = scfsi < 0 ? (1 << bitCount) - 1 : -1;
                    for (int index = 0; index < count; index++)
                    {
                        int value = (int)bits.GetBits(bitCount);
                        intensity[position + index] = (byte)(value == maxScaleFactor ? -1 : value);
                        indices[position + index] = (byte)value;
                    }
                }
            }
            position += count;
        }
        indices[position] = indices[position + 1] = indices[position + 2] = 0;
    }

    private static float LdexpQ2(float value, int exponent)
    {
        int step;
        do
        {
            step = Math.Min(30 * 4, exponent);
            value *= Mp3Tables.ExponentFractions[step & 3] * (1 << 30 >> (step >> 2));
        }
        while ((exponent -= step) > 0);
        return value;
    }

    private static float Pow43(int x)
    {
        int multiplier = 256;
        if (x < 129)
        {
            return Mp3Tables.Pow43[16 + x];
        }
        if (x < 1024)
        {
            multiplier = 16;
            x <<= 3;
        }
        int sign = 2 * x & 64;
        float fraction = (float)((x & 63) - sign) / ((x & ~63) + sign);
        return Mp3Tables.Pow43[16 + ((x + sign) >> 6)] * (1.0f + fraction * (4.0f / 3 + fraction * (2.0f / 9))) * multiplier;
    }

    private static void Huffman(float[] destination, int destinationIndex, ref BitReader bits, GranuleInfo granule, float[] scale, int limit)
    {
        float one = 0.0f;
        int region = 0;
        int bigValues = granule.BigValues;
        byte[] bands = granule.Bands;
        int band = granule.BandsOffset;
        int scaleIndex = 0;
        byte[] buffer = bits.Buffer;
        int next = bits.Position / 8;
        uint cache = (uint)((((buffer[next] * 256u + buffer[next + 1]) * 256u + buffer[next + 2]) * 256u + buffer[next + 3]) << (bits.Position & 7));
        int shift = (bits.Position & 7) - 8;
        next += 4;
        int pairs;
        short[] tables = Mp3Tables.HuffmanTables;

        while (bigValues > 0)
        {
            int tableNumber = granule.TableSelect[region];
            int regionBands = granule.RegionCount[region++];
            int codebook = Mp3Tables.HuffmanTableIndex[tableNumber];
            int linearBits = Mp3Tables.LinearBits[tableNumber];
            do
            {
                int pairCount = bands[band++] / 2;
                pairs = Math.Min(bigValues, pairCount);
                one = scale[scaleIndex++];
                do
                {
                    int width = 5;
                    int leaf = tables[codebook + (int)(cache >> (32 - width))];
                    while (leaf < 0)
                    {
                        cache <<= width;
                        shift += width;
                        width = leaf & 7;
                        leaf = tables[codebook + (int)(cache >> (32 - width)) - (leaf >> 3)];
                    }
                    cache <<= leaf >> 8;
                    shift += leaf >> 8;

                    for (int half = 0; half < 2; half++, destinationIndex++, leaf >>= 4)
                    {
                        int value = leaf & 0x0F;
                        if (linearBits != 0 && value == 15)
                        {
                            value += (int)(cache >> (32 - linearBits));
                            cache <<= linearBits;
                            shift += linearBits;
                            while (shift >= 0)
                            {
                                cache |= (uint)buffer[next++] << shift;
                                shift -= 8;
                            }
                            destination[destinationIndex] = one * Pow43(value) * ((int)cache < 0 ? -1 : 1);
                        }
                        else
                        {
                            destination[destinationIndex] = Mp3Tables.Pow43[16 + value - 16 * (int)(cache >> 31)] * one;
                        }
                        int signBit = value != 0 ? 1 : 0;
                        cache <<= signBit;
                        shift += signBit;
                    }
                    while (shift >= 0)
                    {
                        cache |= (uint)buffer[next++] << shift;
                        shift -= 8;
                    }
                }
                while (--pairs != 0);
                bigValues -= pairCount;
            }
            while (bigValues > 0 && --regionBands >= 0);
        }

        byte[] count1 = granule.Count1Table != 0 ? Mp3Tables.Count1TableB : Mp3Tables.Count1TableA;
        for (int remaining = 1 - bigValues; ; destinationIndex += 4)
        {
            int leaf = count1[cache >> 28];
            if ((leaf & 8) == 0)
            {
                leaf = count1[(leaf >> 3) + (int)(cache << 4 >> (32 - (leaf & 3)))];
            }
            cache <<= leaf & 7;
            shift += leaf & 7;
            if (next * 8 - 24 + shift > limit)
            {
                break;
            }
            if (--remaining == 0)
            {
                remaining = bands[band++] / 2;
                if (remaining == 0)
                {
                    break;
                }
                one = scale[scaleIndex++];
            }
            Count1Value(destination, destinationIndex + 0, leaf, 0, one, ref cache, ref shift);
            Count1Value(destination, destinationIndex + 1, leaf, 1, one, ref cache, ref shift);
            if (--remaining == 0)
            {
                remaining = bands[band++] / 2;
                if (remaining == 0)
                {
                    break;
                }
                one = scale[scaleIndex++];
            }
            Count1Value(destination, destinationIndex + 2, leaf, 2, one, ref cache, ref shift);
            Count1Value(destination, destinationIndex + 3, leaf, 3, one, ref cache, ref shift);
            while (shift >= 0)
            {
                cache |= (uint)buffer[next++] << shift;
                shift -= 8;
            }
        }

        bits.Position = limit;
    }

    private static void Count1Value(float[] destination, int index, int leaf, int which, float one, ref uint cache, ref int shift)
    {
        if ((leaf & (128 >> which)) != 0)
        {
            destination[index] = (int)cache < 0 ? -one : one;
            cache <<= 1;
            shift += 1;
        }
    }

    private static void MidSideStereo(float[] buffer, int left, int count)
    {
        for (int index = 0; index < count; index++)
        {
            float mid = buffer[left + index];
            float side = buffer[left + 576 + index];
            buffer[left + index] = mid + side;
            buffer[left + 576 + index] = mid - side;
        }
    }

    private void IntensityStereo(byte[] intensity, int firstGranule)
    {
        GranuleInfo granule = granules[firstGranule];
        int bandCount = granule.LongBandCount + granule.ShortBandCount;
        int maxBlocks = granule.ShortBandCount != 0 ? 3 : 1;
        byte[] bands = granule.Bands;
        int bandsOffset = granule.BandsOffset;

        maxBand[0] = maxBand[1] = maxBand[2] = -1;
        int right = 576;
        for (int bandIndex = 0; bandIndex < bandCount; bandIndex++)
        {
            int width = bands[bandsOffset + bandIndex];
            for (int index = 0; index < width; index += 2)
            {
                if (granuleBuffer[right + index] != 0 || granuleBuffer[right + index + 1] != 0)
                {
                    maxBand[bandIndex % 3] = bandIndex;
                    break;
                }
            }
            right += width;
        }
        if (granule.LongBandCount != 0)
        {
            maxBand[0] = maxBand[1] = maxBand[2] = Math.Max(Math.Max(maxBand[0], maxBand[1]), maxBand[2]);
        }
        for (int block = 0; block < maxBlocks; block++)
        {
            int defaultPosition = Header.IsMpeg1(header) ? 3 : 0;
            int top = bandCount - maxBlocks + block;
            int previous = top - maxBlocks;
            intensity[top] = !Header.IsMpeg1(header) || maxBand[block] >= previous ? (byte)defaultPosition : intensity[previous];
        }

        int mpeg2Shift = granules[firstGranule + 1].ScaleFactorCompress & 1;
        bool mpeg1 = Header.IsMpeg1(header);
        bool msStereo = Header.IsMsStereo(header);
        uint maxPosition = mpeg1 ? 7u : 64u;
        int left = 0;
        for (int bandIndex = 0; bands[bandsOffset + bandIndex] != 0; bandIndex++)
        {
            int width = bands[bandsOffset + bandIndex];
            uint position = intensity[bandIndex];
            if (bandIndex > maxBand[bandIndex % 3] && position < maxPosition)
            {
                float leftGain;
                float rightGain;
                float scale = msStereo ? 1.41421356f : 1;
                if (mpeg1)
                {
                    leftGain = Mp3Tables.IntensityPan[2 * position];
                    rightGain = Mp3Tables.IntensityPan[2 * position + 1];
                }
                else
                {
                    leftGain = 1;
                    rightGain = LdexpQ2(1, (int)((position + 1) >> 1 << mpeg2Shift));
                    if ((position & 1) != 0)
                    {
                        leftGain = rightGain;
                        rightGain = 1;
                    }
                }
                leftGain *= scale;
                rightGain *= scale;
                for (int index = 0; index < width; index++)
                {
                    granuleBuffer[left + index + 576] = granuleBuffer[left + index] * rightGain;
                    granuleBuffer[left + index] = granuleBuffer[left + index] * leftGain;
                }
            }
            else if (msStereo)
            {
                MidSideStereo(granuleBuffer, left, width);
            }
            left += width;
        }
    }

    private static void Reorder(float[] buffer, int start, float[] scratch, byte[] bands, int band)
    {
        int source = start;
        int destination = 0;
        for (int width; (width = bands[band]) != 0; band += 3, source += 2 * width)
        {
            for (int index = 0; index < width; index++, source++)
            {
                scratch[destination++] = buffer[source + 0 * width];
                scratch[destination++] = buffer[source + 1 * width];
                scratch[destination++] = buffer[source + 2 * width];
            }
        }
        Array.Copy(scratch, 0, buffer, start, destination);
    }

    private static void Antialias(float[] buffer, int start, int bandCount)
    {
        float[] antialias = Mp3Tables.Antialias;
        for (; bandCount > 0; bandCount--, start += 18)
        {
            for (int index = 0; index < 8; index++)
            {
                float upper = buffer[start + 18 + index];
                float lower = buffer[start + 17 - index];
                buffer[start + 18 + index] = upper * antialias[index] - lower * antialias[8 + index];
                buffer[start + 17 - index] = upper * antialias[8 + index] + lower * antialias[index];
            }
        }
    }

    private static void Dct3x9(Span<float> y)
    {
        float s0 = y[0], s2 = y[2], s4 = y[4], s6 = y[6], s8 = y[8];
        float t0 = s0 + s6 * 0.5f;
        s0 -= s6;
        float t4 = (s4 + s2) * 0.93969262f;
        float t2 = (s8 + s2) * 0.76604444f;
        s6 = (s4 - s8) * 0.17364818f;
        s4 += s8 - s2;

        s2 = s0 - s4 * 0.5f;
        y[4] = s4 + s0;
        s8 = t0 - t2 + s6;
        s0 = t0 - t4 + t2;
        s4 = t0 + t4 - s6;

        float s1 = y[1], s3 = y[3], s5 = y[5], s7 = y[7];

        s3 *= 0.86602540f;
        t0 = (s5 + s1) * 0.98480775f;
        t4 = (s5 - s7) * 0.34202014f;
        t2 = (s1 + s7) * 0.64278761f;
        s1 = (s1 - s5 - s7) * 0.86602540f;

        s5 = t0 - s3 - t2;
        s7 = t4 - s3 - t0;
        s3 = t4 + s3 - t2;

        y[0] = s4 - s7;
        y[1] = s2 + s1;
        y[2] = s0 - s3;
        y[3] = s8 + s5;
        y[5] = s8 - s5;
        y[6] = s0 + s3;
        y[7] = s2 - s1;
        y[8] = s4 + s7;
    }

    private static void Imdct36(float[] buffer, int start, float[] overlap, int overlapStart, float[] window, int windowStart, int bandCount)
    {
        float[] twiddle = Mp3Tables.Twiddle9;
        Span<float> cosines = stackalloc float[9];
        Span<float> sines = stackalloc float[9];
        for (int bandIndex = 0; bandIndex < bandCount; bandIndex++, start += 18, overlapStart += 9)
        {
            cosines[0] = -buffer[start + 0];
            sines[0] = buffer[start + 17];
            for (int index = 0; index < 4; index++)
            {
                sines[8 - 2 * index] = buffer[start + 4 * index + 1] - buffer[start + 4 * index + 2];
                cosines[1 + 2 * index] = buffer[start + 4 * index + 1] + buffer[start + 4 * index + 2];
                sines[7 - 2 * index] = buffer[start + 4 * index + 4] - buffer[start + 4 * index + 3];
                cosines[2 + 2 * index] = -(buffer[start + 4 * index + 3] + buffer[start + 4 * index + 4]);
            }
            Dct3x9(cosines);
            Dct3x9(sines);

            sines[1] = -sines[1];
            sines[3] = -sines[3];
            sines[5] = -sines[5];
            sines[7] = -sines[7];

            for (int index = 0; index < 9; index++)
            {
                float previous = overlap[overlapStart + index];
                float sum = cosines[index] * twiddle[9 + index] + sines[index] * twiddle[0 + index];
                overlap[overlapStart + index] = cosines[index] * twiddle[0 + index] - sines[index] * twiddle[9 + index];
                buffer[start + index] = previous * window[windowStart + 0 + index] - sum * window[windowStart + 9 + index];
                buffer[start + 17 - index] = previous * window[windowStart + 9 + index] + sum * window[windowStart + 0 + index];
            }
        }
    }

    private static void Idct3(float x0, float x1, float x2, Span<float> destination)
    {
        float m1 = x1 * 0.86602540f;
        float a1 = x0 - x2 * 0.5f;
        destination[1] = x0 + x2;
        destination[0] = a1 + m1;
        destination[2] = a1 - m1;
    }

    private static void Imdct12(ReadOnlySpan<float> x, Span<float> destination, Span<float> overlap)
    {
        float[] twiddle = Mp3Tables.Twiddle3;
        Span<float> cosines = stackalloc float[3];
        Span<float> sines = stackalloc float[3];

        Idct3(-x[0], x[6] + x[3], x[12] + x[9], cosines);
        Idct3(x[15], x[12] - x[9], x[6] - x[3], sines);
        sines[1] = -sines[1];

        for (int index = 0; index < 3; index++)
        {
            float previous = overlap[index];
            float sum = cosines[index] * twiddle[3 + index] + sines[index] * twiddle[0 + index];
            overlap[index] = cosines[index] * twiddle[0 + index] - sines[index] * twiddle[3 + index];
            destination[index] = previous * twiddle[2 - index] - sum * twiddle[5 - index];
            destination[5 - index] = previous * twiddle[5 - index] + sum * twiddle[2 - index];
        }
    }

    private static void ImdctShort(float[] buffer, int start, float[] overlap, int overlapStart, int bandCount)
    {
        Span<float> copy = stackalloc float[18];
        for (; bandCount > 0; bandCount--, overlapStart += 9, start += 18)
        {
            buffer.AsSpan(start, 18).CopyTo(copy);
            overlap.AsSpan(overlapStart, 6).CopyTo(buffer.AsSpan(start, 6));
            Imdct12(copy, buffer.AsSpan(start + 6), overlap.AsSpan(overlapStart + 6));
            Imdct12(copy[1..], buffer.AsSpan(start + 12), overlap.AsSpan(overlapStart + 6));
            Imdct12(copy[2..], overlap.AsSpan(overlapStart), overlap.AsSpan(overlapStart + 6));
        }
    }

    private static void ChangeSign(float[] buffer, int start)
    {
        start += 18;
        for (int band = 0; band < 32; band += 2, start += 36)
        {
            for (int index = 1; index < 18; index += 2)
            {
                buffer[start + index] = -buffer[start + index];
            }
        }
    }

    private static void ImdctGranule(float[] buffer, int start, float[] overlap, int blockType, int longBands)
    {
        int overlapStart = 0;
        if (longBands != 0)
        {
            Imdct36(buffer, start, overlap, 0, Mp3Tables.MdctWindow, 0, longBands);
            start += 18 * longBands;
            overlapStart += 9 * longBands;
        }
        if (blockType == ShortBlockType)
        {
            ImdctShort(buffer, start, overlap, overlapStart, 32 - longBands);
        }
        else
        {
            Imdct36(buffer, start, overlap, overlapStart, Mp3Tables.MdctWindow, blockType == StopBlockType ? 18 : 0, 32 - longBands);
        }
    }

    private static void DctII(float[] buffer, int start, int count)
    {
        float[] secants = Mp3Tables.DctSecants;
        Span<float> t = stackalloc float[4 * 8];
        for (int column = 0; column < count; column++)
        {
            int y = start + column;
            for (int index = 0; index < 8; index++)
            {
                float x0 = buffer[y + index * 18];
                float x1 = buffer[y + (15 - index) * 18];
                float x2 = buffer[y + (16 + index) * 18];
                float x3 = buffer[y + (31 - index) * 18];
                float t0 = x0 + x3;
                float t1 = x1 + x2;
                float t2 = (x1 - x2) * secants[3 * index + 0];
                float t3 = (x0 - x3) * secants[3 * index + 1];
                t[index] = t0 + t1;
                t[8 + index] = (t0 - t1) * secants[3 * index + 2];
                t[16 + index] = t3 + t2;
                t[24 + index] = (t3 - t2) * secants[3 * index + 2];
            }
            for (int row = 0; row < 32; row += 8)
            {
                float x0 = t[row + 0], x1 = t[row + 1], x2 = t[row + 2], x3 = t[row + 3];
                float x4 = t[row + 4], x5 = t[row + 5], x6 = t[row + 6], x7 = t[row + 7];
                float xt = x0 - x7; x0 += x7;
                x7 = x1 - x6; x1 += x6;
                x6 = x2 - x5; x2 += x5;
                x5 = x3 - x4; x3 += x4;
                x4 = x0 - x3; x0 += x3;
                x3 = x1 - x2; x1 += x2;
                t[row + 0] = x0 + x1;
                t[row + 4] = (x0 - x1) * 0.70710677f;
                x5 = x5 + x6;
                x6 = (x6 + x7) * 0.70710677f;
                x7 = x7 + xt;
                x3 = (x3 + x4) * 0.70710677f;
                x5 -= x7 * 0.198912367f;
                x7 += x5 * 0.382683432f;
                x5 -= x7 * 0.198912367f;
                x0 = xt - x6; xt += x6;
                t[row + 1] = (xt + x7) * 0.50979561f;
                t[row + 2] = (x4 + x3) * 0.54119611f;
                t[row + 3] = (x0 - x5) * 0.60134488f;
                t[row + 5] = (x0 + x5) * 0.89997619f;
                t[row + 6] = (x4 - x3) * 1.30656302f;
                t[row + 7] = (xt - x7) * 2.56291556f;
            }
            for (int index = 0; index < 7; index++, y += 4 * 18)
            {
                float sum = t[24 + index] + t[24 + index + 1];
                buffer[y + 0 * 18] = t[index];
                buffer[y + 1 * 18] = t[16 + index] + sum;
                buffer[y + 2 * 18] = t[8 + index] + t[8 + index + 1];
                buffer[y + 3 * 18] = t[16 + index + 1] + sum;
            }
            buffer[y + 0 * 18] = t[7];
            buffer[y + 1 * 18] = t[16 + 7] + t[24 + 7];
            buffer[y + 2 * 18] = t[8 + 7];
            buffer[y + 3 * 18] = t[24 + 7];
        }
    }

    private static short ScalePcm(float sample)
    {
        if (sample >= 32766.5)
        {
            return 32767;
        }
        if (sample <= -32767.5)
        {
            return -32768;
        }
        short value = (short)(int)(sample + 0.5f);
        return (short)(value - (value < 0 ? 1 : 0));
    }

    private static short RoundPcm(float sample)
    {
        sample = sample < 32767.0f ? sample : 32767.0f;
        sample = sample > -32768.0f ? sample : -32768.0f;
        return (short)MathF.Round(sample);
    }

    private static void SynthesizePair(Span<short> pcm, int index, int channels, float[] z, int zIndex)
    {
        float a;
        a = (z[zIndex + 14 * 64] - z[zIndex + 0]) * 29;
        a += (z[zIndex + 1 * 64] + z[zIndex + 13 * 64]) * 213;
        a += (z[zIndex + 12 * 64] - z[zIndex + 2 * 64]) * 459;
        a += (z[zIndex + 3 * 64] + z[zIndex + 11 * 64]) * 2037;
        a += (z[zIndex + 10 * 64] - z[zIndex + 4 * 64]) * 5153;
        a += (z[zIndex + 5 * 64] + z[zIndex + 9 * 64]) * 6574;
        a += (z[zIndex + 8 * 64] - z[zIndex + 6 * 64]) * 37489;
        a += z[zIndex + 7 * 64] * 75038;
        pcm[index] = ScalePcm(a);

        zIndex += 2;
        a = z[zIndex + 14 * 64] * 104;
        a += z[zIndex + 12 * 64] * 1567;
        a += z[zIndex + 10 * 64] * 9727;
        a += z[zIndex + 8 * 64] * 64019;
        a += z[zIndex + 6 * 64] * -9975;
        a += z[zIndex + 4 * 64] * -45;
        a += z[zIndex + 2 * 64] * 146;
        a += z[zIndex + 0 * 64] * -5;
        pcm[index + 16 * channels] = ScalePcm(a);
    }

    private static void Synthesize(float[] buffer, int left, Span<short> pcm, int pcmLeft, int channels, float[] lins, int linsStart)
    {
        int right = left + 576 * (channels - 1);
        int pcmRight = pcmLeft + (channels - 1);
        int zlin = linsStart + 15 * 64;
        float[] window = Mp3Tables.SynthesisWindow;
        int windowIndex = 0;

        lins[zlin + 4 * 15] = buffer[left + 18 * 16];
        lins[zlin + 4 * 15 + 1] = buffer[right + 18 * 16];
        lins[zlin + 4 * 15 + 2] = buffer[left + 0];
        lins[zlin + 4 * 15 + 3] = buffer[right + 0];

        lins[zlin + 4 * 31] = buffer[left + 1 + 18 * 16];
        lins[zlin + 4 * 31 + 1] = buffer[right + 1 + 18 * 16];
        lins[zlin + 4 * 31 + 2] = buffer[left + 1];
        lins[zlin + 4 * 31 + 3] = buffer[right + 1];

        SynthesizePair(pcm, pcmRight, channels, lins, linsStart + 4 * 15 + 1);
        SynthesizePair(pcm, pcmRight + 32 * channels, channels, lins, linsStart + 4 * 15 + 64 + 1);
        SynthesizePair(pcm, pcmLeft, channels, lins, linsStart + 4 * 15);
        SynthesizePair(pcm, pcmLeft + 32 * channels, channels, lins, linsStart + 4 * 15 + 64);

        Span<float> a = stackalloc float[4];
        Span<float> b = stackalloc float[4];
        for (int i = 14; i >= 0; i--)
        {
            lins[zlin + 4 * i] = buffer[left + 18 * (31 - i)];
            lins[zlin + 4 * i + 1] = buffer[right + 18 * (31 - i)];
            lins[zlin + 4 * i + 2] = buffer[left + 1 + 18 * (31 - i)];
            lins[zlin + 4 * i + 3] = buffer[right + 1 + 18 * (31 - i)];
            lins[zlin + 4 * (i + 16)] = buffer[left + 1 + 18 * (1 + i)];
            lins[zlin + 4 * (i + 16) + 1] = buffer[right + 1 + 18 * (1 + i)];
            lins[zlin + 4 * (i - 16) + 2] = buffer[left + 18 * (1 + i)];
            lins[zlin + 4 * (i - 16) + 3] = buffer[right + 18 * (1 + i)];

            for (int k = 0; k < 8; k++)
            {
                float w0 = window[windowIndex++];
                float w1 = window[windowIndex++];
                int vz = zlin + 4 * i - k * 64;
                int vy = zlin + 4 * i - (15 - k) * 64;
                for (int j = 0; j < 4; j++)
                {
                    float sumB = lins[vz + j] * w1 + lins[vy + j] * w0;
                    if (k == 0)
                    {
                        b[j] = sumB;
                        a[j] = lins[vz + j] * w0 - lins[vy + j] * w1;
                    }
                    else if ((k & 1) == 0)
                    {
                        b[j] += sumB;
                        a[j] += lins[vz + j] * w0 - lins[vy + j] * w1;
                    }
                    else
                    {
                        b[j] += sumB;
                        a[j] += lins[vy + j] * w1 - lins[vz + j] * w0;
                    }
                }
            }

            pcm[pcmRight + (15 - i) * channels] = RoundPcm(a[1]);
            pcm[pcmRight + (17 + i) * channels] = RoundPcm(b[1]);
            pcm[pcmLeft + (15 - i) * channels] = RoundPcm(a[0]);
            pcm[pcmLeft + (17 + i) * channels] = RoundPcm(b[0]);
            pcm[pcmRight + (47 - i) * channels] = RoundPcm(a[3]);
            pcm[pcmRight + (49 + i) * channels] = RoundPcm(b[3]);
            pcm[pcmLeft + (47 - i) * channels] = RoundPcm(a[2]);
            pcm[pcmLeft + (49 + i) * channels] = RoundPcm(b[2]);
        }
    }

    private void SynthesizeGranule(int channels, Span<short> pcm)
    {
        const int bandCount = 18;
        for (int channel = 0; channel < channels; channel++)
        {
            DctII(granuleBuffer, 576 * channel, bandCount);
        }

        Array.Copy(qmfState, synthesis, 15 * 64);
        Array.Clear(synthesis, 15 * 64, 64 * bandCount);

        for (int band = 0; band < bandCount; band += 2)
        {
            Synthesize(granuleBuffer, band, pcm, 32 * channels * band, channels, synthesis, band * 64);
        }
        if (channels == 1)
        {
            for (int index = 0; index < 15 * 64; index += 2)
            {
                qmfState[index] = synthesis[bandCount * 64 + index];
            }
        }
        else
        {
            Array.Copy(synthesis, bandCount * 64, qmfState, 0, 15 * 64);
        }
    }

    private sealed class GranuleInfo
    {
        public byte[] Bands = Mp3Tables.ScaleFactorBandsLong;
        public int BandsOffset;
        public int Part23Length;
        public int BigValues;
        public int ScaleFactorCompress;
        public int GlobalGain;
        public int BlockType;
        public int MixedBlock;
        public int LongBandCount;
        public int ShortBandCount;
        public readonly int[] TableSelect = new int[3];
        public readonly int[] RegionCount = new int[3];
        public readonly int[] SubblockGain = new int[3];
        public int Preflag;
        public int ScaleFactorScale;
        public int Count1Table;
        public int Scfsi;
    }

    private struct BitReader
    {
        public readonly byte[] Buffer;
        public int Position;
        public readonly int Limit;

        public BitReader(byte[] buffer, int bytes)
        {
            Buffer = buffer;
            Position = 0;
            Limit = bytes * 8;
        }

        public uint GetBits(int count)
        {
            uint cache = 0;
            int skip = Position & 7;
            int shift = count + skip;
            int index = Position >> 3;
            if ((Position += count) > Limit)
            {
                return 0;
            }
            uint next = (uint)(Buffer[index++] & (255 >> skip));
            while ((shift -= 8) > 0)
            {
                cache |= next << shift;
                next = Buffer[index++];
            }
            return cache | (next >> -shift);
        }
    }

    private static class Header
    {
        public static bool IsMono(ReadOnlySpan<byte> h) => (h[3] & 0xC0) == 0xC0;
        public static bool IsMsStereo(ReadOnlySpan<byte> h) => (h[3] & 0xE0) == 0x60;
        public static bool IsFreeFormat(ReadOnlySpan<byte> h) => (h[2] & 0xF0) == 0;
        public static bool HasCrc(ReadOnlySpan<byte> h) => (h[1] & 1) == 0;
        public static bool HasPadding(ReadOnlySpan<byte> h) => (h[2] & 0x2) != 0;
        public static bool IsMpeg1(ReadOnlySpan<byte> h) => (h[1] & 0x8) != 0;
        public static bool IsNotMpeg25(ReadOnlySpan<byte> h) => (h[1] & 0x10) != 0;
        public static bool IsIntensityStereo(ReadOnlySpan<byte> h) => (h[3] & 0x10) != 0;
        public static int Layer(ReadOnlySpan<byte> h) => (h[1] >> 1) & 3;
        public static int BitrateIndex(ReadOnlySpan<byte> h) => h[2] >> 4;
        public static int SampleRateIndex(ReadOnlySpan<byte> h) => (h[2] >> 2) & 3;
        public static int MySampleRate(ReadOnlySpan<byte> h) => SampleRateIndex(h) + (((h[1] >> 3) & 1) + ((h[1] >> 4) & 1)) * 3;
        public static bool IsFrame576(ReadOnlySpan<byte> h) => (h[1] & 14) == 2;
        public static bool IsLayer1(ReadOnlySpan<byte> h) => (h[1] & 6) == 6;

        private static readonly byte[] HalfRates =
        [
            0, 4, 8, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80,
            0, 4, 8, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80,
            0, 16, 24, 28, 32, 40, 48, 56, 64, 72, 80, 88, 96, 112, 128,
            0, 16, 20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160,
            0, 16, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192,
            0, 16, 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208, 224,
        ];

        private static readonly int[] Rates = [44100, 48000, 32000];

        public static bool IsValid(ReadOnlySpan<byte> h) =>
            h[0] == 0xFF &&
            ((h[1] & 0xF0) == 0xF0 || (h[1] & 0xFE) == 0xE2) &&
            Layer(h) != 0 &&
            BitrateIndex(h) != 15 &&
            SampleRateIndex(h) != 3;

        public static bool Compare(ReadOnlySpan<byte> h1, ReadOnlySpan<byte> h2) =>
            IsValid(h2) &&
            ((h1[1] ^ h2[1]) & 0xFE) == 0 &&
            ((h1[2] ^ h2[2]) & 0x0C) == 0 &&
            IsFreeFormat(h1) == IsFreeFormat(h2);

        public static int BitrateKbps(ReadOnlySpan<byte> h) =>
            2 * HalfRates[((IsMpeg1(h) ? 1 : 0) * 3 + Layer(h) - 1) * 15 + BitrateIndex(h)];

        public static int SampleRate(ReadOnlySpan<byte> h) =>
            Rates[SampleRateIndex(h)] >> (IsMpeg1(h) ? 0 : 1) >> (IsNotMpeg25(h) ? 0 : 1);

        public static int FrameSamples(ReadOnlySpan<byte> h) => IsLayer1(h) ? 384 : 1152 >> (IsFrame576(h) ? 1 : 0);

        public static int FrameBytes(ReadOnlySpan<byte> h, int freeFormatSize)
        {
            int frameBytes = FrameSamples(h) * BitrateKbps(h) * 125 / SampleRate(h);
            if (IsLayer1(h))
            {
                frameBytes &= ~3;
            }
            return frameBytes != 0 ? frameBytes : freeFormatSize;
        }

        public static int Padding(ReadOnlySpan<byte> h) => HasPadding(h) ? IsLayer1(h) ? 4 : 1 : 0;

        public static bool IsNullOrTag(ReadOnlySpan<byte> h) =>
            (h[0] == 0 && h[1] == 0 && h[2] == 0 && h[3] == 0) ||
            (h.Length == 128 && h[0] == 'T' && h[1] == 'A' && h[2] == 'G');
    }
}
