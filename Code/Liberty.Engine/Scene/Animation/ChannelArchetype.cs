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

    private uint frames;
    private float captureRate;
    private uint type;
    private byte[] data = [];

    private int frameSize;

    private float duration;

    internal float Duration => duration;

    internal uint DataType => type;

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

    internal GenResult Load(FileSystem? files)
    {
        if (files == null)
        {
            return GenResult.InvalidParameters;
        }

        nint handle = files.OpenChild(SceneFiles.Describe("Header", implementation: "DOS"));
        if (handle == FileSystem.InvalidHandle)
        {
            return GenResult.FileError;
        }

        Span<byte> header = stackalloc byte[HeaderSize];
        bool read = files.Read(handle, header, out uint count);

        files.CloseHandle(handle);

        if (!read || count != HeaderSize)
        {
            return GenResult.FileError;
        }

        frames = BinaryPrimitives.ReadUInt32LittleEndian(header);
        captureRate = BinaryPrimitives.ReadSingleLittleEndian(header[4..]);
        type = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);

        frameSize = GetFileFrameSize(type);

        if (captureRate < 0.0)
        {
            frameSize += 4;
        }

        handle = files.OpenChild(SceneFiles.Describe("Frames", implementation: "DOS"));
        if (handle == FileSystem.InvalidHandle)
        {
            return GenResult.FileError;
        }

        uint size = files.GetSize(handle, out _);

        if (type != Event && size != (ulong)frameSize * frames)
        {
            files.CloseHandle(handle);
            return GenResult.Generic;
        }

        data = [];

        byte[] raw = new byte[size];
        read = files.Read(handle, raw, out count);

        files.CloseHandle(handle);

        if (!IsPacked)
        {
            data = raw;
        }

        if (!read || count != size)
        {
            return GenResult.FileError;
        }

        if (IsPacked)
        {
            if (!Unpack(raw))
            {
                return GenResult.Generic;
            }
        }

        if (captureRate < 0.0f)
        {
            duration = frames != 0 ? GetFrameTime(frames - 1) : 0.0f;
        }
        else
        {
            duration = (frames - 1) * captureRate;
        }

        return GenResult.Ok;
    }

    private bool IsPacked => (type & Packed) != 0;

    private bool Unpack(byte[] packed)
    {
        if ((type & (Float | Event)) != 0)
        {
            Log.Fatal("Cannot uncompress data other than vectors and quaternions");
            return false;
        }

        bool timed = captureRate < 0.0;

        bool vectorStored = (type & VectorType) != 0;
        bool vectorNone = (type & VectorNone) != 0;
        bool hasVector = vectorStored || vectorNone;

        if (vectorStored && vectorNone)
        {
            Log.Fatal("Inconsistent specification for vector data");
            return false;
        }

        bool quaternionStored = (type & QuaternionType) != 0;
        bool quaternionNone = (type & QuaternionNone) != 0;
        bool quaternion3S = (type & Quaternion3S) != 0;
        bool quaternion3SAngle = (type & Quaternion3SAngle) != 0;
        bool quaternion4S = (type & Quaternion4S) != 0;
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

        float[] plain = new float[frames * floats];

        type &= ~Packed;
        if (hasVector)
        {
            type |= VectorType;
        }
        if (hasQuaternion)
        {
            type |= QuaternionType;
        }

        frameSize = GetFrameSize(type);
        if (timed)
        {
            frameSize += 4;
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

        for (uint frame = 0; frame < frames; frame++)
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
                float m = z * z + y * y + x * x;

                if (m < 1.0f)
                {
                    w = (float)Math.Sqrt(1.0f - m);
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
                float m = z * z + y * y + x * x;

                if (m > 0.0f)
                {
                    m = (float)Math.Sqrt(m);

                    float sine = (float)Math.Sin(MathConstants.Pi * m * 0.5);
                    float scale = sine / m;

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

        data = MemoryMarshal.AsBytes(plain.AsSpan()).ToArray();
        return true;
    }

    private float GetFrameTime(uint frame)
    {
        if (captureRate >= 0.0f)
        {
            return frame * captureRate;
        }
        return BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan((int)(frameSize * frame)));
    }

    private ReadOnlySpan<float> GetFrameData(uint frame)
    {
        int offset = (int)(frameSize * frame) + (captureRate < 0.0 ? 4 : 0);
        return MemoryMarshal.Cast<byte, float>(data.AsSpan(offset, GetFrameSize(type)));
    }

    private uint FindFrame(float time)
    {
        if (captureRate > 0.0f)
        {
            uint last = frames - 1;
            uint next = (uint)(time / captureRate) + 1;
            return next < last ? next : last;
        }

        uint low = 0;
        uint high = frames - 1;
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

    public GenResult GetDataPair(float time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio) =>
        GetTimedDataPair(time, out baseValue, out nextValue, out _, out _, out ratio);

    internal GenResult GetTimedDataPair(float time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float baseTime,
        out float nextTime, out float ratio)
    {
        baseValue = nextValue = default;
        baseTime = nextTime = ratio = 0.0f;

        if (!(time >= 0.0 && time <= duration))
        {
            return GenResult.InvalidParameters;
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
        return GenResult.Ok;
    }

    internal GenResult GetDataAtExtreme(bool end, out ReadOnlySpan<float> value)
    {
        int position = end ? (int)frames - 1 : 0;
        if (position < 0)
        {
            value = default;
            return GenResult.Generic;
        }
        value = GetFrameData((uint)position);
        return GenResult.Ok;
    }

    internal GenResult GetEventsAtTime(float time, Span<AnimationEvent> output, out uint count)
    {
        GenResult result = GenResult.Generic;
        count = 0;

        if (type == Event)
        {
            result = GenResult.Ok;

            for (uint frame = 0; frame < frames; frame++)
            {
                if (time == GetFrameTime(frame))
                {
                    if (count < output.Length)
                    {
                        output[(int)count] = new AnimationEvent(time, this, GetEventDataOffset(frame));
                    }
                    else
                    {
                        result = GenResult.Generic;
                    }
                    count++;
                }
            }
        }
        return result;
    }

    internal GenResult GetEvents(float t0, float t1, Span<AnimationEvent> output, out uint count)
    {
        GenResult result = GenResult.Generic;
        count = 0;

        if (type != Event)
        {
            return result;
        }

        result = GenResult.InvalidParameters;

        float end = duration + EventTimeTolerance;

        if (t0 >= -EventTimeTolerance && t0 <= end && t1 >= -EventTimeTolerance && t1 <= end && t0 != t1)
        {
            int first;
            int last;
            int step;

            if (t0 < t1)
            {
                step = 1;
                first = last = -1;

                for (int frame = 0; frame < (int)frames; frame++)
                {
                    float time = GetFrameTime((uint)frame);

                    if (time <= t0)
                    {
                        first = frame;
                    }

                    if (time < t1)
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
                first = last = (int)frames;

                for (int frame = (int)frames - 1; frame >= 0; frame--)
                {
                    float time = GetFrameTime((uint)frame);

                    if (time >= t0)
                    {
                        first = frame;
                    }

                    if (time > t1)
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

            result = GenResult.Ok;
        }
        return result;
    }

    internal uint ReadEventType(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset));

    internal ReadOnlySpan<byte> EventData(int offset) => data.AsSpan(offset);

    private int GetEventDataOffset(uint frame)
    {
        int offset = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan((int)(frameSize * frame) + (captureRate < 0.0 ? 4 : 0)));
        return (int)(frameSize * frames) + offset;
    }
}
