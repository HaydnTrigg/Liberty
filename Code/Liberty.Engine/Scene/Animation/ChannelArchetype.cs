using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class ChannelArchetype
{
    public const uint Float = 1;

    public const uint VectorType = 2;

    public const uint QuaternionType = 4;

    public const uint Event = 8;

    private const uint VectorNone = 0x10;

    private const uint QuaternionNone = 0x20;

    private const uint Quaternion3S = 0x40;

    private const uint Quaternion3SAngle = 0x80;

    private const uint Quaternion4S = 0x100;

    private const uint Packed = VectorNone | QuaternionNone | Quaternion3S | Quaternion3SAngle | Quaternion4S;

    private const float Fraction16 = 1.0f / 32767.0f;

    private const float EventTimeTolerance = 1.0e-7f;

    private const int HeaderSize = 12;

    private uint _frames;
    private float _captureRate;
    private uint _type;
    private byte[] _data = [];

    private int _frameSize;

    private float _duration;

    internal float Duration => _duration;

    internal uint DataType => _type;

    internal static int GetFrameSize(uint dataType)
    {
        int result = 0;
        if ((dataType & Float) != 0)
        {
            result += 4;
        }
        if ((dataType & VectorType) != 0)
        {
            result += 12;
        }
        if ((dataType & QuaternionType) != 0)
        {
            result += 16;
        }
        if ((dataType & Event) != 0)
        {
            result = 4;
        }
        return result;
    }

    private static int GetFileFrameSize(uint dataType)
    {
        int result = GetFrameSize(dataType);
        if ((dataType & Quaternion3S) != 0)
        {
            result += 3 * 2;
        }
        if ((dataType & Quaternion3SAngle) != 0)
        {
            result += 3 * 2;
        }
        if ((dataType & Quaternion4S) != 0)
        {
            result += 4 * 2;
        }
        return result;
    }

    internal void Load(FileSystem? files)
    {
        if (files == null)
        {
            return;
        }

        nint handle = files.OpenChild(SceneFiles.Describe("Header", implementation: "DOS"));
        if (handle == FileSystem.InvalidHandle)
        {
            return;
        }

        Span<byte> header = new byte[HeaderSize];
        bool read = files.Read(handle, header, out uint count);

        files.CloseHandle(handle);

        if (!read || count != HeaderSize)
        {
            return;
        }

        _frames = BinaryPrimitives.ReadUInt32LittleEndian(header);
        _captureRate = BinaryPrimitives.ReadSingleLittleEndian(header[4..]);
        _type = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);

        _frameSize = GetFileFrameSize(_type);

        if (_captureRate < 0.0)
        {
            _frameSize += 4;
        }

        handle = files.OpenChild(SceneFiles.Describe("Frames", implementation: "DOS"));
        if (handle == FileSystem.InvalidHandle)
        {
            return;
        }

        uint size = files.GetSize(handle, out _);

        if (_type != Event && size != (ulong)_frameSize * _frames)
        {
            files.CloseHandle(handle);
            return;
        }

        _data = [];

        byte[] raw = new byte[size];
        read = files.Read(handle, raw, out count);

        files.CloseHandle(handle);

        if (!IsPacked)
        {
            _data = raw;
        }

        if (!read || count != size)
        {
            return;
        }

        if (IsPacked)
        {
            if (!Unpack(raw))
            {
                return;
            }
        }

        if (_captureRate < 0.0f)
        {
            _duration = _frames != 0 ? GetFrameTime(_frames - 1) : 0.0f;
        }
        else
        {
            _duration = (_frames - 1) * _captureRate;
        }
    }

    private bool IsPacked => (_type & Packed) != 0;

    private bool Unpack(byte[] packed)
    {
        if ((_type & (Float | Event)) != 0)
        {
            Log.Fatal("Cannot uncompress data other than vectors and quaternions");
            return false;
        }

        bool timed = _captureRate < 0.0;

        bool vectorStored = (_type & VectorType) != 0;
        bool vectorNone = (_type & VectorNone) != 0;
        bool hasVector = vectorStored || vectorNone;

        if (vectorStored && vectorNone)
        {
            Log.Fatal("Inconsistent specification for vector data");
            return false;
        }

        bool quaternionStored = (_type & QuaternionType) != 0;
        bool quaternionNone = (_type & QuaternionNone) != 0;
        bool quaternion3S = (_type & Quaternion3S) != 0;
        bool quaternion3SAngle = (_type & Quaternion3SAngle) != 0;
        bool quaternion4S = (_type & Quaternion4S) != 0;
        bool hasQuaternion = quaternionStored || quaternionNone || quaternion3S || quaternion3SAngle || quaternion4S;

        if ((quaternionStored ? 1 : 0) + (quaternionNone ? 1 : 0) + (quaternion3S ? 1 : 0) + (quaternion3SAngle ? 1 : 0) +
            (quaternion4S ? 1 : 0) > 1)
        {
            Log.Fatal("Inconsistent specification for quaternion data");
            return false;
        }

        int floats = timed ? 1 : 0;
        if (hasVector)
        {
            floats += 3;
        }
        if (hasQuaternion)
        {
            floats += 4;
        }

        float[] plain = new float[_frames * floats];

        _type &= ~Packed;
        if (hasVector)
        {
            _type |= VectorType;
        }
        if (hasQuaternion)
        {
            _type |= QuaternionType;
        }

        _frameSize = GetFrameSize(_type);
        if (timed)
        {
            _frameSize += 4;
        }

        int source = 0;
        int destination = 0;

        float NextFloat()
        {
            float value = BinaryPrimitives.ReadSingleLittleEndian(packed.AsSpan(source));
            source += 4;
            return value;
        }

        float NextFraction()
        {
            short value = BinaryPrimitives.ReadInt16LittleEndian(packed.AsSpan(source));
            source += 2;
            return value * Fraction16;
        }

        for (uint frame = 0; frame < _frames; frame++)
        {
            if (timed)
            {
                plain[destination++] = NextFloat();
            }

            if (vectorStored)
            {
                plain[destination++] = NextFloat();
                plain[destination++] = NextFloat();
                plain[destination++] = NextFloat();
            }
            else if (vectorNone)
            {
                plain[destination++] = 0.0f;
                plain[destination++] = 0.0f;
                plain[destination++] = 0.0f;
            }

            if (quaternionStored)
            {
                plain[destination++] = NextFloat();
                plain[destination++] = NextFloat();
                plain[destination++] = NextFloat();
                plain[destination++] = NextFloat();
            }
            else if (quaternionNone)
            {
                plain[destination++] = 1.0f;
                plain[destination++] = 0.0f;
                plain[destination++] = 0.0f;
                plain[destination++] = 0.0f;
            }
            else if (quaternion3S)
            {
                float x = NextFraction();
                float y = NextFraction();
                float z = NextFraction();

                float w = 0.0f;
                float lengthSquared = z * z + y * y + x * x;

                if (lengthSquared < 1.0f)
                {
                    w = (float)Math.Sqrt(1.0f - lengthSquared);
                }

                plain[destination++] = w;
                plain[destination++] = x;
                plain[destination++] = y;
                plain[destination++] = z;
            }
            else if (quaternion3SAngle)
            {
                float x = NextFraction();
                float y = NextFraction();
                float z = NextFraction();

                float w;
                float length = z * z + y * y + x * x;

                if (length > 0.0f)
                {
                    length = (float)Math.Sqrt(length);

                    float sine = (float)Math.Sin(MathConstants.Pi * length * 0.5);
                    float scale = sine / length;

                    w = (float)Math.Sqrt(1.0 - sine * sine);

                    x *= scale;
                    y *= scale;
                    z *= scale;
                }
                else
                {
                    w = 1.0f;
                }

                plain[destination++] = w;
                plain[destination++] = x;
                plain[destination++] = y;
                plain[destination++] = z;
            }
            else if (quaternion4S)
            {
                float w = NextFraction();
                float x = NextFraction();
                float y = NextFraction();
                float z = NextFraction();

                float scale = (3.0f - (z * z + y * y + x * x + w * w)) * 0.5f;

                plain[destination++] = scale * w;
                plain[destination++] = scale * x;
                plain[destination++] = scale * y;
                plain[destination++] = scale * z;
            }
        }

        _data = MemoryMarshal.AsBytes(plain.AsSpan()).ToArray();
        return true;
    }

    private float GetFrameTime(uint frame)
    {
        if (_captureRate >= 0.0f)
        {
            return frame * _captureRate;
        }
        return BinaryPrimitives.ReadSingleLittleEndian(_data.AsSpan((int)(_frameSize * frame)));
    }

    private ReadOnlySpan<float> GetFrameData(uint frame)
    {
        int offset = (int)(_frameSize * frame) + (_captureRate < 0.0 ? 4 : 0);
        return MemoryMarshal.Cast<byte, float>(_data.AsSpan(offset, GetFrameSize(_type)));
    }

    private uint FindFrame(float time)
    {
        if (_captureRate > 0.0f)
        {
            uint last = _frames - 1;
            uint next = (uint)(time / _captureRate) + 1;
            return next < last ? next : last;
        }

        uint low = 0;
        uint high = _frames - 1;
        uint middle = high / 2;

        while (low < high)
        {
            if (GetFrameTime(middle) <= time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }

            middle = (low + high) / 2;
        }
        return middle;
    }

    public GeneralResult GetDataPair(float time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) =>
        GetTimedDataPair(time, out baseValue, out nextValue, out _, out _, out ratio);

    internal GeneralResult GetTimedDataPair(float time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float baseTime,
        out float nextTime, out float ratio)
    {
        baseValue = nextValue = default;
        baseTime = nextTime = ratio = 0.0f;

        if (!(time >= 0.0 && time <= _duration))
        {
            return GeneralResult.InvalidParameters;
        }

        uint frame = FindFrame(time);

        float frameTime = GetFrameTime(frame);

        if (!(frameTime > time))
        {
            baseValue = nextValue = GetFrameData(frame);
            baseTime = nextTime = frameTime;
            ratio = 0.0f;
        }
        else
        {
            baseTime = GetFrameTime(frame - 1);
            nextTime = frameTime;

            ratio = (time - baseTime) / (frameTime - baseTime);

            baseValue = GetFrameData(frame - 1);
            nextValue = GetFrameData(frame);
        }
        return GeneralResult.Ok;
    }

    internal GeneralResult GetDataAtExtreme(bool end, out ReadOnlySpan<float> value)
    {
        int position = end ? (int)_frames - 1 : 0;
        if (position < 0)
        {
            value = default;
            return GeneralResult.Generic;
        }
        value = GetFrameData((uint)position);
        return GeneralResult.Ok;
    }

    internal GeneralResult GetEventsAtTime(float time, Span<AnimationEvent> output, out uint count)
    {
        GeneralResult result = GeneralResult.Generic;
        count = 0;

        if (_type == Event)
        {
            result = GeneralResult.Ok;

            for (uint frame = 0; frame < _frames; frame++)
            {
                if (time == GetFrameTime(frame))
                {
                    if (count < output.Length)
                    {
                        output[(int)count] = new AnimationEvent(time, this, GetEventDataOffset(frame));
                    }
                    else
                    {
                        result = GeneralResult.Generic;
                    }
                    count++;
                }
            }
        }
        return result;
    }

    internal GeneralResult GetEvents(float startTime, float endTime, Span<AnimationEvent> output, out uint count)
    {
        GeneralResult result = GeneralResult.Generic;
        count = 0;

        if (_type != Event)
        {
            return result;
        }

        result = GeneralResult.InvalidParameters;

        float end = _duration + EventTimeTolerance;

        if (startTime >= -EventTimeTolerance && startTime <= end && endTime >= -EventTimeTolerance && endTime <= end && startTime != endTime)
        {
            int first;
            int last;
            int step;

            if (startTime < endTime)
            {
                step = 1;
                first = last = -1;

                for (int frame = 0; frame < (int)_frames; frame++)
                {
                    float time = GetFrameTime((uint)frame);

                    if (time <= startTime)
                    {
                        first = frame;
                    }

                    if (time < endTime)
                    {
                        last = frame;
                    }
                    else
                    {
                        break;
                    }
                }

                first++;
                last++;
            }
            else
            {
                step = -1;
                first = last = (int)_frames;

                for (int frame = (int)_frames - 1; frame >= 0; frame--)
                {
                    float time = GetFrameTime((uint)frame);

                    if (time >= startTime)
                    {
                        first = frame;
                    }

                    if (time > endTime)
                    {
                        last = frame;
                    }
                    else
                    {
                        break;
                    }
                }

                first--;
                last--;
            }

            for (int frame = first; frame != last; frame += step, count++)
            {
                if (count < output.Length)
                {
                    output[(int)count] = new AnimationEvent(GetFrameTime((uint)frame), this, GetEventDataOffset((uint)frame));
                }
            }

            result = GeneralResult.Ok;
        }
        return result;
    }

    internal uint ReadEventType(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(offset));

    private int GetEventDataOffset(uint frame)
    {
        int offset = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan((int)(_frameSize * frame) + (_captureRate < 0.0 ? 4 : 0)));
        return (int)(_frameSize * _frames) + offset;
    }
}
