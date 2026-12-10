using System.Collections.Generic;
using Liberty.Engine.Thorn;
using Liberty.Files.Ini;

namespace Liberty.Rendering.Alchemy;

internal static class FxEasing
{
    public const uint Step = 0;

    public const uint Linear = 1;

    public const uint In = 2;

    public const uint Out = 3;

    public const uint Smooth = 4;

    public const uint InRising = 5;

    public const uint InFalling = 6;
}

internal interface IFxTimedKey
{
    float Time { get; }
}

internal static class FxKeys
{
    public static int Insert<TKey>(List<TKey> keys, TKey key) where TKey : IFxTimedKey
    {
        int index = 0;
        while (index < keys.Count && !(key.Time < keys[index].Time))
        {
            index++;
        }
        keys.Insert(index, key);
        return index;
    }
}

internal static class FxColors
{
    public const float ByteToChannel = 0.0039215689f;

    public static uint Mix(uint from, uint to, float fraction)
    {
        int scaled = CRuntime.Truncate(fraction * 255.0f);
        int red0 = (int)(from >> 16) & 0xFF;
        int green0 = (int)(from >> 8) & 0xFF;
        int blue0 = (int)from & 0xFF;
        int red1 = (int)(to >> 16) & 0xFF;
        int green1 = (int)(to >> 8) & 0xFF;
        int blue1 = (int)to & 0xFF;
        int red = red0 + (((red1 - red0) * scaled) >> 8);
        int green = green0 + (((green1 - green0) * scaled) >> 8);
        int blue = blue0 + (((blue1 - blue0) * scaled) >> 8);
        return (uint)(((red << 16) & 0xFF0000) | ((green << 8) & 0xFF00) | (blue & 0xFF));
    }

    public static uint MixSmooth(uint from, uint to, float fraction)
    {
        float scaled = (fraction * -2.0f + 3.0f) * fraction * fraction * 255.0f;
        ushort weight = (ushort)CRuntime.Round(scaled);
        ushort inverse = (ushort)(0xFF - weight);
        uint result = 0;
        for (int shift = 0; shift <= 16; shift += 8)
        {
            uint a = (from >> shift) & 0xFF;
            uint b = (to >> shift) & 0xFF;
            uint channel = (uint)(((ushort)(b * weight) >> 8) + ((ushort)(a * inverse) >> 8));
            if (channel > 0xFF)
            {
                channel = 0xFF;
            }
            result |= channel << shift;
        }
        return result;
    }

    public static uint ChannelToByte(float channel) => (uint)CNumbers.LegacyFtol(channel * 255.0f);

    public static uint Pack(float red, float green, float blue) =>
        (ChannelToByte(red) << 16) | (ChannelToByte(green) << 8) | ChannelToByte(blue);

    public static (float Red, float Green, float Blue) Unpack(uint color) =>
        (((color >> 16) & 0xFF) * ByteToChannel, ((color >> 8) & 0xFF) * ByteToChannel, (color & 0xFF) * ByteToChannel);
}

internal abstract class FxLeafRamp<TValue>
{
    protected readonly record struct Key(float Time, TValue Value) : IFxTimedKey;

    protected readonly List<Key> keys = [];

    private float inverseLength;
    private int segment;

    public uint Easing { get; set; } = FxEasing.Smooth;

    public int KeyCount => keys.Count;

    public void Clear() => keys.Clear();

    protected int AddValue(float time, TValue value)
    {
        int index = FxKeys.Insert(keys, new Key(time, value));
        ResetSegment();
        return index;
    }

    protected bool Find(float time, out int lower, out float fraction, out TValue value)
    {
        int last = keys.Count - 1;
        lower = 0;
        fraction = 0.0f;
        if (time <= keys[0].Time)
        {
            value = keys[0].Value;
            return false;
        }
        if (time >= keys[last].Time)
        {
            value = keys[last].Value;
            return false;
        }
        if (time < keys[segment].Time)
        {
            segment--;
            while (time < keys[segment].Time)
            {
                segment--;
            }
            UpdateLength();
        }
        else if (keys[segment + 1].Time < time)
        {
            segment++;
            while (keys[segment + 1].Time < time)
            {
                segment++;
            }
            UpdateLength();
        }
        lower = segment;
        fraction = (time - keys[segment].Time) * inverseLength;
        value = keys[segment].Value;
        return true;
    }

    private void ResetSegment()
    {
        segment = 0;
        inverseLength = 0.0f;
        if (keys.Count > 1)
        {
            float length = keys[1].Time - keys[0].Time;
            if (length != 0.0f)
            {
                inverseLength = 1.0f / length;
            }
        }
    }

    private void UpdateLength()
    {
        float length = keys[segment + 1].Time - keys[segment].Time;
        inverseLength = length != 0.0f ? 1.0f / length : 0.0f;
    }
}

internal sealed class FxRampSingle : FxLeafRamp<float>, IFxScalarCurve
{
    public int AddKey(float time, float value) => AddValue(time, value);

    public float Sample(float time)
    {
        if (keys.Count == 0)
        {
            return 0.0f;
        }
        if (!Find(time, out int lower, out float fraction, out float value))
        {
            return value;
        }
        return Ease(keys[lower].Value, keys[lower + 1].Value, fraction);
    }

    private float Ease(float from, float to, float fraction)
    {
        float eased;
        switch (Easing)
        {
            case FxEasing.Step:
                return from;
            case FxEasing.In:
                return (to - from) * (fraction * fraction) + from;
            case FxEasing.Out:
                return (1.0f - (1.0f - fraction) * (1.0f - fraction)) * (to - from) + from;
            case FxEasing.Smooth:
                return (to - from) * ((fraction * -2.0f + 3.0f) * fraction * fraction) + from;
            case FxEasing.InRising:
                eased = from < to ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
                return eased * (to - from) + from;
            case FxEasing.InFalling:
                eased = to < from ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
                return eased * (to - from) + from;
        }
        return (to - from) * fraction + from;
    }
}

internal sealed class FxRampColor : FxLeafRamp<uint>
{
    public int AddKey(float time, float red, float green, float blue) => AddValue(time, FxColors.Pack(red, green, blue));

    public (float Red, float Green, float Blue) Sample(float time) => FxColors.Unpack(SamplePacked(time));

    public uint SamplePacked(float time)
    {
        if (keys.Count == 0)
        {
            return 0;
        }
        if (!Find(time, out int lower, out float fraction, out uint color))
        {
            return color;
        }
        return Ease(keys[lower].Value, keys[lower + 1].Value, fraction);
    }

    private uint Ease(uint from, uint to, float fraction) => Easing switch
    {
        FxEasing.Step => from,
        FxEasing.In => FxColors.Mix(from, to, fraction * fraction),
        FxEasing.Out => FxColors.Mix(from, to, 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        FxEasing.Smooth => FxColors.MixSmooth(from, to, fraction),
        FxEasing.InRising => FxColors.Mix(from, to, from < to ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        FxEasing.InFalling => FxColors.Mix(from, to, to < from ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        _ => FxColors.Mix(from, to, fraction),
    };
}
