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

    private readonly float[][] _mdctOverlap = [new float[9 * 32], new float[9 * 32]];
    private readonly float[] _qmfState = new float[15 * 2 * 32];
    private int _reservoir;
    private int _freeFormatBytes;
    private readonly byte[] _header = new byte[HeaderSize];
    private readonly byte[] _reservoirBuffer = new byte[MaxBitReservoirBytes];

    private BitReader _mainBits;
    private readonly byte[] _mainData = new byte[MaxBitReservoirBytes + MaxL3FramePayloadBytes + MainDataSlack];
    private readonly GranuleInfo[] _granules = [new(), new(), new(), new()];
    private readonly float[] _granuleBuffer = new float[2 * 576];
    private readonly float[] _scaleFactors = new float[40];
    private readonly float[] _synthesis = new float[(18 + 15) * 2 * 32];
    private readonly byte[][] _intensityPositions = [new byte[39], new byte[39]];
    private readonly byte[] _scaleFactorSizes = new byte[4];
    private readonly byte[] _scaleFactorIndices = new byte[40];
    private readonly int[] _lastRightBandWithValues = new int[3];

    public struct FrameInfo
    {
        public int FrameBytes;

        public int Channels;

        public int SampleRate;

        public int Layer;
    }

    public void Reset()
    {
        _header[0] = 0;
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
        Array.Clear(_intensityPositions[0]);
        Array.Clear(_intensityPositions[1]);

        if (mp3.Length > 4 && _header[0] == 0xFF && Header.Compare(_header, mp3))
        {
            frameSize = Header.FrameBytes(mp3, _freeFormatBytes) + Header.Padding(mp3);
            if (frameSize != mp3.Length && (frameSize + HeaderSize > mp3.Length || !Header.Compare(mp3, mp3[frameSize..])))
            {
                frameSize = 0;
            }
        }
        if (frameSize == 0)
        {
            ResetState();
            offset = FindFrame(mp3, ref _freeFormatBytes, out frameSize);
            if (frameSize == 0 || offset + frameSize > mp3.Length)
            {
                info.FrameBytes = offset;
                return 0;
            }
        }

        ReadOnlySpan<byte> frameHeader = mp3.Slice(offset, HeaderSize);
        frameHeader.CopyTo(_header);
        info.FrameBytes = offset + frameSize;
        info.Channels = Header.IsMono(_header) ? 1 : 2;
        info.SampleRate = Header.SampleRate(_header);
        info.Layer = 4 - Header.Layer(_header);
        if (info.Layer != 3)
        {
            return 0;
        }

        byte[] frame = mp3.Slice(offset + HeaderSize, frameSize - HeaderSize).ToArray();
        BitReader frameBits = new(frame, frame.Length);
        if (Header.HasCrc(_header))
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
            int granuleCount = Header.IsMpeg1(_header) ? 2 : 1;
            for (int granule = 0; granule < granuleCount; granule++)
            {
                Array.Clear(_granuleBuffer);
                DecodeGranule(granule * info.Channels, info.Channels);
                SynthesizeGranule(info.Channels, pcm[(granule * 576 * info.Channels)..]);
            }
        }
        SaveReservoir();
        return success ? Header.FrameSamples(_header) : 0;
    }

    private void ResetState()
    {
        Array.Clear(_mdctOverlap[0]);
        Array.Clear(_mdctOverlap[1]);
        Array.Clear(_qmfState);
        _reservoir = 0;
        _freeFormatBytes = 0;
        Array.Clear(_header);
        Array.Clear(_reservoirBuffer);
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
        uint scaleFactorSelection = 0;
        int mainDataBegin;
        int part23Sum = 0;
        int granuleCount = Header.IsMono(_header) ? 1 : 2;
        int sampleRateIndex = Header.CombinedSampleRateIndex(_header);
        sampleRateIndex -= sampleRateIndex != 0 ? 1 : 0;
        bool mpeg1 = Header.IsMpeg1(_header);

        if (mpeg1)
        {
            granuleCount *= 2;
            mainDataBegin = (int)bits.GetBits(9);
            scaleFactorSelection = bits.GetBits(7 + granuleCount);
        }
        else
        {
            mainDataBegin = (int)(bits.GetBits(8 + granuleCount) >> granuleCount);
        }

        int granuleIndex = 0;
        do
        {
            GranuleInfo granule = _granules[granuleIndex++];
            if (Header.IsMono(_header))
            {
                scaleFactorSelection <<= 4;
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
                granule.MixedBlock = bits.GetBits(1) != 0;
                granule.RegionCount[0] = 7;
                granule.RegionCount[1] = 255;
                if (granule.BlockType == ShortBlockType)
                {
                    scaleFactorSelection &= 0x0F0F;
                    if (!granule.MixedBlock)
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
                granule.MixedBlock = false;
                tables = bits.GetBits(15);
                granule.RegionCount[0] = (int)bits.GetBits(4);
                granule.RegionCount[1] = (int)bits.GetBits(3);
                granule.RegionCount[2] = 255;
            }
            granule.TableSelect[0] = (int)(tables >> 10);
            granule.TableSelect[1] = (int)((tables >> 5) & 31);
            granule.TableSelect[2] = (int)(tables & 31);
            granule.Preflag = mpeg1 ? bits.GetBits(1) != 0 : granule.ScaleFactorCompress >= 500;
            granule.ScaleFactorScale = (int)bits.GetBits(1);
            granule.Count1TableB = bits.GetBits(1) != 0;
            granule.ScaleFactorSelection = (int)((scaleFactorSelection >> 12) & 15);
            scaleFactorSelection <<= 4;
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
        int bytesHave = Math.Min(_reservoir, mainDataBegin);
        Array.Copy(_reservoirBuffer, Math.Max(0, _reservoir - mainDataBegin), _mainData, 0, bytesHave);
        Array.Copy(frameBits.Buffer, frameBits.Position / 8, _mainData, bytesHave, frameBytes);
        _mainBits = new BitReader(_mainData, bytesHave + frameBytes);
        return _reservoir >= mainDataBegin;
    }

    private void SaveReservoir()
    {
        int position = (_mainBits.Position + 7) / 8;
        int remains = _mainBits.Limit / 8 - position;
        if (remains > MaxBitReservoirBytes)
        {
            position += remains - MaxBitReservoirBytes;
            remains = MaxBitReservoirBytes;
        }
        if (remains > 0)
        {
            Array.Copy(_mainData, position, _reservoirBuffer, 0, remains);
        }
        _reservoir = remains;
    }

    private void DecodeGranule(int firstGranule, int channels)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            GranuleInfo granule = _granules[firstGranule + channel];
            int limit = _mainBits.Position + granule.Part23Length;
            DecodeScaleFactors(_intensityPositions[channel], granule, channel);
            Huffman(_granuleBuffer, channel * 576, ref _mainBits, granule, _scaleFactors, limit);
        }

        if (Header.IsIntensityStereo(_header))
        {
            IntensityStereo(_intensityPositions[1], firstGranule);
        }
        else if (Header.IsMidSideStereo(_header))
        {
            MidSideStereo(_granuleBuffer, 0, 576);
        }

        for (int channel = 0; channel < channels; channel++)
        {
            GranuleInfo granule = _granules[firstGranule + channel];
            int bufferStart = channel * 576;
            int antialiasBands = 31;
            int longBands = (granule.MixedBlock ? 2 : 0) << (Header.CombinedSampleRateIndex(_header) == 2 ? 1 : 0);
            if (granule.ShortBandCount != 0)
            {
                antialiasBands = longBands - 1;
                Reorder(_granuleBuffer, bufferStart + longBands * 18, _synthesis, granule.Bands, granule.BandsOffset + granule.LongBandCount);
            }
            Antialias(_granuleBuffer, bufferStart, antialiasBands);
            ImdctGranule(_granuleBuffer, bufferStart, _mdctOverlap[channel], granule.BlockType, longBands);
            ChangeSign(_granuleBuffer, bufferStart);
        }
    }

    private void DecodeScaleFactors(byte[] intensity, GranuleInfo granule, int channel)
    {
        int partitionOffset = 28 * ((granule.ShortBandCount != 0 ? 1 : 0) + (granule.LongBandCount == 0 ? 1 : 0));
        int scaleFactorShift = granule.ScaleFactorScale + 1;
        int scaleFactorSelection = granule.ScaleFactorSelection;
        bool preflag = granule.Preflag;

        if (Header.IsMpeg1(_header))
        {
            int part = Mp3Tables.ScaleFactorCompress[granule.ScaleFactorCompress];
            _scaleFactorSizes[1] = _scaleFactorSizes[0] = (byte)(part >> 2);
            _scaleFactorSizes[3] = _scaleFactorSizes[2] = (byte)(part & 3);
        }
        else
        {
            int intensityChannel = Header.IsIntensityStereo(_header) && channel != 0 ? 1 : 0;
            int compress = granule.ScaleFactorCompress >> intensityChannel;
            int modulo;
            int table;
            for (table = intensityChannel * 3 * 4; compress >= 0; compress -= modulo, table += 4)
            {
                modulo = 1;
                for (int index = 3; index >= 0; index--)
                {
                    _scaleFactorSizes[index] = (byte)(compress / modulo % Mp3Tables.LsfScaleFactorModulo[table + index]);
                    modulo *= Mp3Tables.LsfScaleFactorModulo[table + index];
                }
            }
            partitionOffset += table;
            scaleFactorSelection = -16;
            if (intensityChannel != 0)
            {
                preflag = false;
            }
        }
        ReadScaleFactors(_scaleFactorIndices, intensity, partitionOffset, ref _mainBits, scaleFactorSelection);

        if (granule.ShortBandCount != 0)
        {
            int shift = 3 - scaleFactorShift;
            for (int index = 0; index < granule.ShortBandCount; index += 3)
            {
                _scaleFactorIndices[granule.LongBandCount + index + 0] += (byte)(granule.SubblockGain[0] << shift);
                _scaleFactorIndices[granule.LongBandCount + index + 1] += (byte)(granule.SubblockGain[1] << shift);
                _scaleFactorIndices[granule.LongBandCount + index + 2] += (byte)(granule.SubblockGain[2] << shift);
            }
        }
        else if (preflag)
        {
            for (int index = 0; index < 10; index++)
            {
                _scaleFactorIndices[11 + index] += Mp3Tables.PreAmplification[index];
            }
        }

        int gainExponent = granule.GlobalGain - 4 - 210 - (Header.IsMidSideStereo(_header) ? 2 : 0);
        float gain = ScaleByQuarterPowersOfTwo(1 << (MaxScaleFactorIndex / 4), MaxScaleFactorIndex - gainExponent);
        int bandCount = granule.LongBandCount + granule.ShortBandCount;
        for (int index = 0; index < bandCount; index++)
        {
            _scaleFactors[index] = ScaleByQuarterPowersOfTwo(gain, _scaleFactorIndices[index] << scaleFactorShift);
        }
    }

    private void ReadScaleFactors(byte[] indices, byte[] intensity, int partitionOffset, ref BitReader bits, int scaleFactorSelection)
    {
        int position = 0;
        byte[] partitions = Mp3Tables.ScaleFactorPartitions;
        for (int part = 0; part < 4 && partitions[partitionOffset + part] != 0; part++, scaleFactorSelection *= 2)
        {
            int count = partitions[partitionOffset + part];
            if ((scaleFactorSelection & 8) != 0)
            {
                Array.Copy(intensity, position, indices, position, count);
            }
            else
            {
                int bitCount = _scaleFactorSizes[part];
                if (bitCount == 0)
                {
                    Array.Clear(indices, position, count);
                    Array.Fill(intensity, (byte)(scaleFactorSelection < 0 ? 255 : 0), position, count);
                }
                else
                {
                    int maxScaleFactor = scaleFactorSelection < 0 ? (1 << bitCount) - 1 : -1;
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

    private static float ScaleByQuarterPowersOfTwo(float value, int exponent)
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

    private static float PowerFourThirds(int quantized)
    {
        int multiplier = 256;
        if (quantized < 129)
        {
            return Mp3Tables.PowerFourThirds[16 + quantized];
        }
        if (quantized < 1024)
        {
            multiplier = 16;
            quantized <<= 3;
        }
        int sign = 2 * quantized & 64;
        float fraction = (float)((quantized & 63) - sign) / ((quantized & ~63) + sign);
        return Mp3Tables.PowerFourThirds[16 + ((quantized + sign) >> 6)] * (1.0f + fraction * (4.0f / 3 + fraction * (2.0f / 9))) * multiplier;
    }

    private static void Huffman(float[] destination, int destinationIndex, ref BitReader bits, GranuleInfo granule, float[] scale, int limit)
    {
        float bandScale = 0.0f;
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
                bandScale = scale[scaleIndex++];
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
                            destination[destinationIndex] = bandScale * PowerFourThirds(value) * ((int)cache < 0 ? -1 : 1);
                        }
                        else
                        {
                            destination[destinationIndex] = Mp3Tables.PowerFourThirds[16 + value - 16 * (int)(cache >> 31)] * bandScale;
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

        byte[] count1 = granule.Count1TableB ? Mp3Tables.Count1TableB : Mp3Tables.Count1TableA;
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
                bandScale = scale[scaleIndex++];
            }
            Count1Value(destination, destinationIndex + 0, leaf, 0, bandScale, ref cache, ref shift);
            Count1Value(destination, destinationIndex + 1, leaf, 1, bandScale, ref cache, ref shift);
            if (--remaining == 0)
            {
                remaining = bands[band++] / 2;
                if (remaining == 0)
                {
                    break;
                }
                bandScale = scale[scaleIndex++];
            }
            Count1Value(destination, destinationIndex + 2, leaf, 2, bandScale, ref cache, ref shift);
            Count1Value(destination, destinationIndex + 3, leaf, 3, bandScale, ref cache, ref shift);
            while (shift >= 0)
            {
                cache |= (uint)buffer[next++] << shift;
                shift -= 8;
            }
        }

        bits.Position = limit;
    }

    private static void Count1Value(float[] destination, int index, int leaf, int which, float bandScale, ref uint cache, ref int shift)
    {
        if ((leaf & (128 >> which)) != 0)
        {
            destination[index] = (int)cache < 0 ? -bandScale : bandScale;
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
        GranuleInfo granule = _granules[firstGranule];
        int bandCount = granule.LongBandCount + granule.ShortBandCount;
        int maxBlocks = granule.ShortBandCount != 0 ? 3 : 1;
        byte[] bands = granule.Bands;
        int bandsOffset = granule.BandsOffset;

        _lastRightBandWithValues[0] = _lastRightBandWithValues[1] = _lastRightBandWithValues[2] = -1;
        int right = 576;
        for (int bandIndex = 0; bandIndex < bandCount; bandIndex++)
        {
            int width = bands[bandsOffset + bandIndex];
            for (int index = 0; index < width; index += 2)
            {
                if (_granuleBuffer[right + index] != 0 || _granuleBuffer[right + index + 1] != 0)
                {
                    _lastRightBandWithValues[bandIndex % 3] = bandIndex;
                    break;
                }
            }
            right += width;
        }
        if (granule.LongBandCount != 0)
        {
            _lastRightBandWithValues[0] = _lastRightBandWithValues[1] = _lastRightBandWithValues[2] = Math.Max(Math.Max(_lastRightBandWithValues[0], _lastRightBandWithValues[1]), _lastRightBandWithValues[2]);
        }
        for (int block = 0; block < maxBlocks; block++)
        {
            int defaultPosition = Header.IsMpeg1(_header) ? 3 : 0;
            int top = bandCount - maxBlocks + block;
            int previous = top - maxBlocks;
            intensity[top] = !Header.IsMpeg1(_header) || _lastRightBandWithValues[block] >= previous ? (byte)defaultPosition : intensity[previous];
        }

        int mpeg2Shift = _granules[firstGranule + 1].ScaleFactorCompress & 1;
        bool mpeg1 = Header.IsMpeg1(_header);
        bool midSideStereo = Header.IsMidSideStereo(_header);
        uint maxPosition = mpeg1 ? 7u : 64u;
        int left = 0;
        for (int bandIndex = 0; bands[bandsOffset + bandIndex] != 0; bandIndex++)
        {
            int width = bands[bandsOffset + bandIndex];
            uint position = intensity[bandIndex];
            if (bandIndex > _lastRightBandWithValues[bandIndex % 3] && position < maxPosition)
            {
                float leftGain;
                float rightGain;
                float scale = midSideStereo ? 1.41421356f : 1;
                if (mpeg1)
                {
                    leftGain = Mp3Tables.IntensityPan[2 * position];
                    rightGain = Mp3Tables.IntensityPan[2 * position + 1];
                }
                else
                {
                    leftGain = 1;
                    rightGain = ScaleByQuarterPowersOfTwo(1, (int)((position + 1) >> 1 << mpeg2Shift));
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
                    _granuleBuffer[left + index + 576] = _granuleBuffer[left + index] * rightGain;
                    _granuleBuffer[left + index] = _granuleBuffer[left + index] * leftGain;
                }
            }
            else if (midSideStereo)
            {
                MidSideStereo(_granuleBuffer, left, width);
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

    private static void Dct3x9(Span<float> values)
    {
        float s0 = values[0], s2 = values[2], s4 = values[4], s6 = values[6], s8 = values[8];
        float t0 = s0 + s6 * 0.5f;
        s0 -= s6;
        float t4 = (s4 + s2) * 0.93969262f;
        float t2 = (s8 + s2) * 0.76604444f;
        s6 = (s4 - s8) * 0.17364818f;
        s4 += s8 - s2;

        s2 = s0 - s4 * 0.5f;
        values[4] = s4 + s0;
        s8 = t0 - t2 + s6;
        s0 = t0 - t4 + t2;
        s4 = t0 + t4 - s6;

        float s1 = values[1], s3 = values[3], s5 = values[5], s7 = values[7];

        s3 *= 0.86602540f;
        t0 = (s5 + s1) * 0.98480775f;
        t4 = (s5 - s7) * 0.34202014f;
        t2 = (s1 + s7) * 0.64278761f;
        s1 = (s1 - s5 - s7) * 0.86602540f;

        s5 = t0 - s3 - t2;
        s7 = t4 - s3 - t0;
        s3 = t4 + s3 - t2;

        values[0] = s4 - s7;
        values[1] = s2 + s1;
        values[2] = s0 - s3;
        values[3] = s8 + s5;
        values[5] = s8 - s5;
        values[6] = s0 + s3;
        values[7] = s2 - s1;
        values[8] = s4 + s7;
    }

    private static void Imdct36(float[] buffer, int start, float[] overlap, int overlapStart, float[] window, int windowStart, int bandCount)
    {
        float[] twiddle = Mp3Tables.Twiddle9;
        Span<float> cosines = new float[9];
        Span<float> sines = new float[9];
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
        float oddTerm = x1 * 0.86602540f;
        float evenTerm = x0 - x2 * 0.5f;
        destination[1] = x0 + x2;
        destination[0] = evenTerm + oddTerm;
        destination[2] = evenTerm - oddTerm;
    }

    private static void Imdct12(ReadOnlySpan<float> source, Span<float> destination, Span<float> overlap)
    {
        float[] twiddle = Mp3Tables.Twiddle3;
        Span<float> cosines = new float[3];
        Span<float> sines = new float[3];

        Idct3(-source[0], source[6] + source[3], source[12] + source[9], cosines);
        Idct3(source[15], source[12] - source[9], source[6] - source[3], sines);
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
        Span<float> copy = new float[18];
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
        Span<float> stage = new float[4 * 8];
        for (int column = 0; column < count; column++)
        {
            int position = start + column;
            for (int index = 0; index < 8; index++)
            {
                float x0 = buffer[position + index * 18];
                float x1 = buffer[position + (15 - index) * 18];
                float x2 = buffer[position + (16 + index) * 18];
                float x3 = buffer[position + (31 - index) * 18];
                float t0 = x0 + x3;
                float t1 = x1 + x2;
                float t2 = (x1 - x2) * secants[3 * index + 0];
                float t3 = (x0 - x3) * secants[3 * index + 1];
                stage[index] = t0 + t1;
                stage[8 + index] = (t0 - t1) * secants[3 * index + 2];
                stage[16 + index] = t3 + t2;
                stage[24 + index] = (t3 - t2) * secants[3 * index + 2];
            }
            for (int row = 0; row < 32; row += 8)
            {
                float x0 = stage[row + 0], x1 = stage[row + 1], x2 = stage[row + 2], x3 = stage[row + 3];
                float x4 = stage[row + 4], x5 = stage[row + 5], x6 = stage[row + 6], x7 = stage[row + 7];
                float xt = x0 - x7; x0 += x7;
                x7 = x1 - x6; x1 += x6;
                x6 = x2 - x5; x2 += x5;
                x5 = x3 - x4; x3 += x4;
                x4 = x0 - x3; x0 += x3;
                x3 = x1 - x2; x1 += x2;
                stage[row + 0] = x0 + x1;
                stage[row + 4] = (x0 - x1) * 0.70710677f;
                x5 = x5 + x6;
                x6 = (x6 + x7) * 0.70710677f;
                x7 = x7 + xt;
                x3 = (x3 + x4) * 0.70710677f;
                x5 -= x7 * 0.198912367f;
                x7 += x5 * 0.382683432f;
                x5 -= x7 * 0.198912367f;
                x0 = xt - x6; xt += x6;
                stage[row + 1] = (xt + x7) * 0.50979561f;
                stage[row + 2] = (x4 + x3) * 0.54119611f;
                stage[row + 3] = (x0 - x5) * 0.60134488f;
                stage[row + 5] = (x0 + x5) * 0.89997619f;
                stage[row + 6] = (x4 - x3) * 1.30656302f;
                stage[row + 7] = (xt - x7) * 2.56291556f;
            }
            for (int index = 0; index < 7; index++, position += 4 * 18)
            {
                float sum = stage[24 + index] + stage[24 + index + 1];
                buffer[position + 0 * 18] = stage[index];
                buffer[position + 1 * 18] = stage[16 + index] + sum;
                buffer[position + 2 * 18] = stage[8 + index] + stage[8 + index + 1];
                buffer[position + 3 * 18] = stage[16 + index + 1] + sum;
            }
            buffer[position + 0 * 18] = stage[7];
            buffer[position + 1 * 18] = stage[16 + 7] + stage[24 + 7];
            buffer[position + 2 * 18] = stage[8 + 7];
            buffer[position + 3 * 18] = stage[24 + 7];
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

    private static void SynthesizePair(Span<short> pcm, int index, int channels, float[] synthesis, int synthesisIndex)
    {
        float sample;
        sample = (synthesis[synthesisIndex + 14 * 64] - synthesis[synthesisIndex + 0]) * 29;
        sample += (synthesis[synthesisIndex + 1 * 64] + synthesis[synthesisIndex + 13 * 64]) * 213;
        sample += (synthesis[synthesisIndex + 12 * 64] - synthesis[synthesisIndex + 2 * 64]) * 459;
        sample += (synthesis[synthesisIndex + 3 * 64] + synthesis[synthesisIndex + 11 * 64]) * 2037;
        sample += (synthesis[synthesisIndex + 10 * 64] - synthesis[synthesisIndex + 4 * 64]) * 5153;
        sample += (synthesis[synthesisIndex + 5 * 64] + synthesis[synthesisIndex + 9 * 64]) * 6574;
        sample += (synthesis[synthesisIndex + 8 * 64] - synthesis[synthesisIndex + 6 * 64]) * 37489;
        sample += synthesis[synthesisIndex + 7 * 64] * 75038;
        pcm[index] = ScalePcm(sample);

        synthesisIndex += 2;
        sample = synthesis[synthesisIndex + 14 * 64] * 104;
        sample += synthesis[synthesisIndex + 12 * 64] * 1567;
        sample += synthesis[synthesisIndex + 10 * 64] * 9727;
        sample += synthesis[synthesisIndex + 8 * 64] * 64019;
        sample += synthesis[synthesisIndex + 6 * 64] * -9975;
        sample += synthesis[synthesisIndex + 4 * 64] * -45;
        sample += synthesis[synthesisIndex + 2 * 64] * 146;
        sample += synthesis[synthesisIndex + 0 * 64] * -5;
        pcm[index + 16 * channels] = ScalePcm(sample);
    }

    private static void Synthesize(float[] buffer, int left, Span<short> pcm, int pcmLeft, int channels, float[] synthesis, int synthesisStart)
    {
        int right = left + 576 * (channels - 1);
        int pcmRight = pcmLeft + (channels - 1);
        int inputStart = synthesisStart + 15 * 64;
        float[] window = Mp3Tables.SynthesisWindow;
        int windowIndex = 0;

        synthesis[inputStart + 4 * 15] = buffer[left + 18 * 16];
        synthesis[inputStart + 4 * 15 + 1] = buffer[right + 18 * 16];
        synthesis[inputStart + 4 * 15 + 2] = buffer[left + 0];
        synthesis[inputStart + 4 * 15 + 3] = buffer[right + 0];

        synthesis[inputStart + 4 * 31] = buffer[left + 1 + 18 * 16];
        synthesis[inputStart + 4 * 31 + 1] = buffer[right + 1 + 18 * 16];
        synthesis[inputStart + 4 * 31 + 2] = buffer[left + 1];
        synthesis[inputStart + 4 * 31 + 3] = buffer[right + 1];

        SynthesizePair(pcm, pcmRight, channels, synthesis, synthesisStart + 4 * 15 + 1);
        SynthesizePair(pcm, pcmRight + 32 * channels, channels, synthesis, synthesisStart + 4 * 15 + 64 + 1);
        SynthesizePair(pcm, pcmLeft, channels, synthesis, synthesisStart + 4 * 15);
        SynthesizePair(pcm, pcmLeft + 32 * channels, channels, synthesis, synthesisStart + 4 * 15 + 64);

        Span<float> differences = new float[4];
        Span<float> sums = new float[4];
        for (int pairIndex = 14; pairIndex >= 0; pairIndex--)
        {
            synthesis[inputStart + 4 * pairIndex] = buffer[left + 18 * (31 - pairIndex)];
            synthesis[inputStart + 4 * pairIndex + 1] = buffer[right + 18 * (31 - pairIndex)];
            synthesis[inputStart + 4 * pairIndex + 2] = buffer[left + 1 + 18 * (31 - pairIndex)];
            synthesis[inputStart + 4 * pairIndex + 3] = buffer[right + 1 + 18 * (31 - pairIndex)];
            synthesis[inputStart + 4 * (pairIndex + 16)] = buffer[left + 1 + 18 * (1 + pairIndex)];
            synthesis[inputStart + 4 * (pairIndex + 16) + 1] = buffer[right + 1 + 18 * (1 + pairIndex)];
            synthesis[inputStart + 4 * (pairIndex - 16) + 2] = buffer[left + 18 * (1 + pairIndex)];
            synthesis[inputStart + 4 * (pairIndex - 16) + 3] = buffer[right + 18 * (1 + pairIndex)];

            for (int tap = 0; tap < 8; tap++)
            {
                float firstWeight = window[windowIndex++];
                float secondWeight = window[windowIndex++];
                int nearRow = inputStart + 4 * pairIndex - tap * 64;
                int farRow = inputStart + 4 * pairIndex - (15 - tap) * 64;
                for (int lane = 0; lane < 4; lane++)
                {
                    float sumB = synthesis[nearRow + lane] * secondWeight + synthesis[farRow + lane] * firstWeight;
                    if (tap == 0)
                    {
                        sums[lane] = sumB;
                        differences[lane] = synthesis[nearRow + lane] * firstWeight - synthesis[farRow + lane] * secondWeight;
                    }
                    else if ((tap & 1) == 0)
                    {
                        sums[lane] += sumB;
                        differences[lane] += synthesis[nearRow + lane] * firstWeight - synthesis[farRow + lane] * secondWeight;
                    }
                    else
                    {
                        sums[lane] += sumB;
                        differences[lane] += synthesis[farRow + lane] * secondWeight - synthesis[nearRow + lane] * firstWeight;
                    }
                }
            }

            pcm[pcmRight + (15 - pairIndex) * channels] = RoundPcm(differences[1]);
            pcm[pcmRight + (17 + pairIndex) * channels] = RoundPcm(sums[1]);
            pcm[pcmLeft + (15 - pairIndex) * channels] = RoundPcm(differences[0]);
            pcm[pcmLeft + (17 + pairIndex) * channels] = RoundPcm(sums[0]);
            pcm[pcmRight + (47 - pairIndex) * channels] = RoundPcm(differences[3]);
            pcm[pcmRight + (49 + pairIndex) * channels] = RoundPcm(sums[3]);
            pcm[pcmLeft + (47 - pairIndex) * channels] = RoundPcm(differences[2]);
            pcm[pcmLeft + (49 + pairIndex) * channels] = RoundPcm(sums[2]);
        }
    }

    private void SynthesizeGranule(int channels, Span<short> pcm)
    {
        const int BandCount = 18;
        for (int channel = 0; channel < channels; channel++)
        {
            DctII(_granuleBuffer, 576 * channel, BandCount);
        }

        Array.Copy(_qmfState, _synthesis, 15 * 64);
        Array.Clear(_synthesis, 15 * 64, 64 * BandCount);

        for (int band = 0; band < BandCount; band += 2)
        {
            Synthesize(_granuleBuffer, band, pcm, 32 * channels * band, channels, _synthesis, band * 64);
        }
        if (channels == 1)
        {
            for (int index = 0; index < 15 * 64; index += 2)
            {
                _qmfState[index] = _synthesis[BandCount * 64 + index];
            }
        }
        else
        {
            Array.Copy(_synthesis, BandCount * 64, _qmfState, 0, 15 * 64);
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
        public bool MixedBlock;
        public int LongBandCount;
        public int ShortBandCount;
        public readonly int[] TableSelect = new int[3];
        public readonly int[] RegionCount = new int[3];
        public readonly int[] SubblockGain = new int[3];
        public bool Preflag;
        public int ScaleFactorScale;
        public bool Count1TableB;
        public int ScaleFactorSelection;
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
        public static bool IsMono(ReadOnlySpan<byte> header) => (header[3] & 0xC0) == 0xC0;

        public static bool IsMidSideStereo(ReadOnlySpan<byte> header) => (header[3] & 0xE0) == 0x60;

        public static bool IsFreeFormat(ReadOnlySpan<byte> header) => (header[2] & 0xF0) == 0;

        public static bool HasCrc(ReadOnlySpan<byte> header) => (header[1] & 1) == 0;

        public static bool HasPadding(ReadOnlySpan<byte> header) => (header[2] & 0x2) != 0;

        public static bool IsMpeg1(ReadOnlySpan<byte> header) => (header[1] & 0x8) != 0;

        public static bool IsNotMpeg25(ReadOnlySpan<byte> header) => (header[1] & 0x10) != 0;

        public static bool IsIntensityStereo(ReadOnlySpan<byte> header) => (header[3] & 0x10) != 0;

        public static int Layer(ReadOnlySpan<byte> header) => (header[1] >> 1) & 3;

        public static int BitrateIndex(ReadOnlySpan<byte> header) => header[2] >> 4;

        public static int SampleRateIndex(ReadOnlySpan<byte> header) => (header[2] >> 2) & 3;

        public static int CombinedSampleRateIndex(ReadOnlySpan<byte> header) => SampleRateIndex(header) + (((header[1] >> 3) & 1) + ((header[1] >> 4) & 1)) * 3;

        public static bool IsFrame576(ReadOnlySpan<byte> header) => (header[1] & 14) == 2;

        public static bool IsLayer1(ReadOnlySpan<byte> header) => (header[1] & 6) == 6;

        private static readonly byte[] s_halfRates =
        [
            0, 4, 8, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80,
            0, 4, 8, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80,
            0, 16, 24, 28, 32, 40, 48, 56, 64, 72, 80, 88, 96, 112, 128,
            0, 16, 20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160,
            0, 16, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192,
            0, 16, 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208, 224,
        ];

        private static readonly int[] s_rates = [44100, 48000, 32000];

        public static bool IsValid(ReadOnlySpan<byte> header) =>
            header[0] == 0xFF &&
            ((header[1] & 0xF0) == 0xF0 || (header[1] & 0xFE) == 0xE2) &&
            Layer(header) != 0 &&
            BitrateIndex(header) != 15 &&
            SampleRateIndex(header) != 3;

        public static bool Compare(ReadOnlySpan<byte> header, ReadOnlySpan<byte> other) =>
            IsValid(other) &&
            ((header[1] ^ other[1]) & 0xFE) == 0 &&
            ((header[2] ^ other[2]) & 0x0C) == 0 &&
            IsFreeFormat(header) == IsFreeFormat(other);

        public static int BitrateKbps(ReadOnlySpan<byte> header) =>
            2 * s_halfRates[((IsMpeg1(header) ? 1 : 0) * 3 + Layer(header) - 1) * 15 + BitrateIndex(header)];

        public static int SampleRate(ReadOnlySpan<byte> header) =>
            s_rates[SampleRateIndex(header)] >> (IsMpeg1(header) ? 0 : 1) >> (IsNotMpeg25(header) ? 0 : 1);

        public static int FrameSamples(ReadOnlySpan<byte> header) => IsLayer1(header) ? 384 : 1152 >> (IsFrame576(header) ? 1 : 0);

        public static int FrameBytes(ReadOnlySpan<byte> header, int freeFormatSize)
        {
            int frameBytes = FrameSamples(header) * BitrateKbps(header) * 125 / SampleRate(header);
            if (IsLayer1(header))
            {
                frameBytes &= ~3;
            }
            return frameBytes != 0 ? frameBytes : freeFormatSize;
        }

        public static int Padding(ReadOnlySpan<byte> header) => HasPadding(header) ? IsLayer1(header) ? 4 : 1 : 0;

        public static bool IsNullOrTag(ReadOnlySpan<byte> header) =>
            (header[0] == 0 && header[1] == 0 && header[2] == 0 && header[3] == 0) ||
            (header.Length == 128 && header[0] == 'T' && header[1] == 'A' && header[2] == 'G');
    }
}
