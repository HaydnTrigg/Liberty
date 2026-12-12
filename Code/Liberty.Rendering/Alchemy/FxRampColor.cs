namespace Liberty.Rendering.Alchemy;

internal sealed class FxRampColor : FxLeafRamp<uint>
{
    public void AddKey(float time, float red, float green, float blue) => AddValue(time, FxColors.Pack(red, green, blue));

    public (float Red, float Green, float Blue) Sample(float time) => FxColors.Unpack(SamplePacked(time));

    public uint SamplePacked(float time)
    {
        if (Keys.Count == 0)
        {
            return 0;
        }
        if (!Find(time, out int lower, out float fraction, out uint color))
        {
            return color;
        }
        return Ease(Keys[lower].Value, Keys[lower + 1].Value, fraction);
    }

    private uint Ease(uint start, uint end, float fraction) => Easing switch
    {
        FxEasing.Step => start,
        FxEasing.EaseIn => FxColors.Mix(start, end, fraction * fraction),
        FxEasing.EaseOut => FxColors.Mix(start, end, 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        FxEasing.Smooth => FxColors.MixSmooth(start, end, fraction),
        FxEasing.InRising => FxColors.Mix(start, end, start < end ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        FxEasing.InFalling => FxColors.Mix(start, end, end < start ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction)),
        _ => FxColors.Mix(start, end, fraction),
    };
}
