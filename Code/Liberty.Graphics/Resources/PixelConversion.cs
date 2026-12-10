using System;

namespace Liberty.Graphics.Resources;

internal static unsafe class PixelConversion
{
    public static bool Convert(byte* destination, int destinationWidth, int destinationHeight, int destinationPitch, PixelLayout destinationLayout,
        byte* source, int sourceWidth, int sourceHeight, int sourcePitch, PixelLayout sourceLayout, byte* palette, byte* alphaMap)
    {
        if (destinationWidth <= 0 || destinationHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            return false;
        }

        int destinationBytes = destinationLayout.Bytes;
        int sourceBytes = sourceLayout.Bytes;

        if (destinationWidth == sourceWidth && destinationHeight == sourceHeight && SameLayout(destinationLayout, sourceLayout) && destinationBytes == sourceBytes)
        {
            for (int row = 0; row < destinationHeight; row++)
            {
                Buffer.MemoryCopy(source + row * sourcePitch, destination + row * destinationPitch, destinationWidth * destinationBytes, destinationWidth * destinationBytes);
            }
            return true;
        }

        bool indexed = sourceLayout.Indexed;
        if (indexed && palette == null)
        {
            return false;
        }

        bool grey = !indexed && Width(sourceLayout.RedMask) == 8 && sourceLayout.GreenMask == 0 && sourceLayout.BlueMask == 0;
        bool pixelAlpha = !indexed && sourceLayout.AlphaMask != 0;

        for (int y = 0; y < destinationHeight; y++)
        {
            int sourceY = (int)((long)y * sourceHeight / destinationHeight);
            byte* sourceRow = source + sourceY * sourcePitch;
            byte* destinationPixel = destination + y * destinationPitch;

            for (int x = 0; x < destinationWidth; x++, destinationPixel += destinationBytes)
            {
                int sourceX = (int)((long)x * sourceWidth / destinationWidth);
                byte red;
                byte green;
                byte blue;
                byte alpha = alphaMap != null ? alphaMap[sourceY * sourceWidth + sourceX] : (byte)0xFF;

                if (indexed)
                {
                    byte* entry = palette + sourceRow[sourceX] * 3;
                    red = entry[0];
                    green = entry[1];
                    blue = entry[2];
                }
                else
                {
                    uint pixel = ReadPixel(sourceRow + sourceX * sourceBytes, sourceBytes);
                    red = Channel(pixel, sourceLayout.RedMask);
                    if (grey)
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
                    *destinationPixel = red;
                }
                else
                {
                    uint value = destinationLayout.Pack(red, green, blue, alpha);
                    Buffer.MemoryCopy(&value, destinationPixel, destinationBytes, destinationBytes);
                }
            }
        }
        return true;
    }

    private static bool SameLayout(PixelLayout left, PixelLayout right) =>
        left.Indexed || right.Indexed ? left.Indexed == right.Indexed :
        left.RedMask == right.RedMask && left.GreenMask == right.GreenMask && left.BlueMask == right.BlueMask && left.AlphaMask == right.AlphaMask;

    private static uint ReadPixel(byte* pixel, int bytes)
    {
        uint value = 0;
        Buffer.MemoryCopy(pixel, &value, 4, bytes);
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
