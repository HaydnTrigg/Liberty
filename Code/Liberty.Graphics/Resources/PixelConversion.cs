using System;

namespace Liberty.Graphics.Resources;

internal static class PixelConversion
{
    public static void Convert(Span<byte> destination, int destinationWidth, int destinationHeight, int destinationPitch, PixelLayout destinationLayout,
        ReadOnlySpan<byte> source, int sourceWidth, int sourceHeight, int sourcePitch, PixelLayout sourceLayout, ReadOnlySpan<byte> palette,
        ReadOnlySpan<byte> alphaMap)
    {
        if (destinationWidth <= 0 || destinationHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            return;
        }

        int destinationBytes = destinationLayout.Bytes;
        int sourceBytes = sourceLayout.Bytes;

        if (destinationWidth == sourceWidth && destinationHeight == sourceHeight && SameLayout(destinationLayout, sourceLayout) && destinationBytes == sourceBytes)
        {
            int rowBytes = destinationWidth * destinationBytes;
            for (int row = 0; row < destinationHeight; row++)
            {
                source.Slice(row * sourcePitch, rowBytes).CopyTo(destination.Slice(row * destinationPitch, rowBytes));
            }
            return;
        }

        bool indexed = sourceLayout.Indexed;
        if (indexed && palette.IsEmpty)
        {
            return;
        }

        bool gray = !indexed && Width(sourceLayout.RedMask) == 8 && sourceLayout.GreenMask == 0 && sourceLayout.BlueMask == 0;
        bool pixelAlpha = !indexed && sourceLayout.AlphaMask != 0;

        for (int destinationY = 0; destinationY < destinationHeight; destinationY++)
        {
            int sourceY = (int)((long)destinationY * sourceHeight / destinationHeight);
            ReadOnlySpan<byte> sourceRow = source[(sourceY * sourcePitch)..];
            int destinationPixel = destinationY * destinationPitch;

            for (int destinationX = 0; destinationX < destinationWidth; destinationX++, destinationPixel += destinationBytes)
            {
                int sourceX = (int)((long)destinationX * sourceWidth / destinationWidth);
                byte red;
                byte green;
                byte blue;
                byte alpha = !alphaMap.IsEmpty ? alphaMap[sourceY * sourceWidth + sourceX] : (byte)0xFF;

                if (indexed)
                {
                    int entry = sourceRow[sourceX] * 3;
                    red = palette[entry];
                    green = palette[entry + 1];
                    blue = palette[entry + 2];
                }
                else
                {
                    uint pixel = ReadPixel(sourceRow.Slice(sourceX * sourceBytes, sourceBytes));
                    red = Channel(pixel, sourceLayout.RedMask);
                    if (gray)
                    {
                        green = blue = red;
                    }
                    else
                    {
                        green = Channel(pixel, sourceLayout.GreenMask);
                        blue = Channel(pixel, sourceLayout.BlueMask);
                    }
                    if (pixelAlpha)
                    {
                        alpha = Channel(pixel, sourceLayout.AlphaMask);
                    }
                }

                if (destinationBytes == 1)
                {
                    destination[destinationPixel] = red;
                }
                else
                {
                    uint packed = destinationLayout.Pack(red, green, blue, alpha);
                    for (int index = 0; index < destinationBytes; index++)
                    {
                        destination[destinationPixel + index] = (byte)(packed >> (index * 8));
                    }
                }
            }
        }
    }

    private static bool SameLayout(PixelLayout left, PixelLayout right) =>
        left.Indexed || right.Indexed ? left.Indexed == right.Indexed :
        left.RedMask == right.RedMask && left.GreenMask == right.GreenMask && left.BlueMask == right.BlueMask && left.AlphaMask == right.AlphaMask;

    private static uint ReadPixel(ReadOnlySpan<byte> pixel)
    {
        uint value = 0;
        for (int index = 0; index < pixel.Length; index++)
        {
            value |= (uint)pixel[index] << (index * 8);
        }
        return value;
    }

    private static int Width(uint mask) => System.Numerics.BitOperations.PopCount(mask);

    private static byte Channel(uint pixel, uint mask)
    {
        int width = Width(mask);
        if (width <= 0)
        {
            return 0;
        }
        uint value = (pixel & mask) >> System.Numerics.BitOperations.TrailingZeroCount(mask);
        if (width >= 8)
        {
            return (byte)(value >> (width - 8));
        }
        uint result = 0;
        for (int position = 8 - width; position > -width; position -= width)
        {
            result |= position >= 0 ? value << position : value >> -position;
        }
        return (byte)result;
    }
}
