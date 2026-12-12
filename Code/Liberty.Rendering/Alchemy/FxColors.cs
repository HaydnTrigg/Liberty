using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal static class FxColors
{
    public const float ByteToChannel = 0.0039215689f;

    public static uint Mix(uint start, uint end, float fraction)
    {
        int scaled = FloatConversion.DoubleToInt(fraction * 255.0f);
        int startRed = (int)(start >> 16) & 0xFF;
        int startGreen = (int)(start >> 8) & 0xFF;
        int startBlue = (int)start & 0xFF;
        int endRed = (int)(end >> 16) & 0xFF;
        int endGreen = (int)(end >> 8) & 0xFF;
        int endBlue = (int)end & 0xFF;
        int red = startRed + (((endRed - startRed) * scaled) >> 8);
        int green = startGreen + (((endGreen - startGreen) * scaled) >> 8);
        int blue = startBlue + (((endBlue - startBlue) * scaled) >> 8);
        return (uint)(((red << 16) & 0xFF0000) | ((green << 8) & 0xFF00) | (blue & 0xFF));
    }

    public static uint MixSmooth(uint start, uint end, float fraction)
    {
        float scaled = (fraction * -2.0f + 3.0f) * fraction * fraction * 255.0f;
        ushort weight = (ushort)FloatConversion.FloatToIntRounded(scaled);
        ushort inverse = (ushort)(0xFF - weight);
        uint result = 0;
        for (int shift = 0; shift <= 16; shift += 8)
        {
            uint startChannel = (start >> shift) & 0xFF;
            uint endChannel = (end >> shift) & 0xFF;
            uint channel = (uint)(((ushort)(endChannel * weight) >> 8) + ((ushort)(startChannel * inverse) >> 8));
            if (channel > 0xFF)
            {
                channel = 0xFF;
            }
            result |= channel << shift;
        }
        return result;
    }

    public static uint ChannelToByte(float channel) => (uint)Numbers.TruncateToInt(channel * 255.0f);

    public static uint Pack(float red, float green, float blue) =>
        (ChannelToByte(red) << 16) | (ChannelToByte(green) << 8) | ChannelToByte(blue);

    public static (float Red, float Green, float Blue) Unpack(uint color) =>
        (((color >> 16) & 0xFF) * ByteToChannel, ((color >> 8) & 0xFF) * ByteToChannel, (color & 0xFF) * ByteToChannel);
}
