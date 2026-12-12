using System;
using System.Buffers.Binary;

namespace Liberty.Graphics.Resources;

internal static class BlockDecoder
{
    public static void Decode(SurfaceFormat format, ReadOnlySpan<byte> blocks, int width, int height, Span<byte> pixels)
    {
        int blockSize = SurfaceFormats.BlockSize(format);
        int blocksWide = Math.Max(1, (width + 3) / 4);
        int blocksHigh = Math.Max(1, (height + 3) / 4);
        uint[] colors = new uint[16];
        uint[] palette = new uint[4];
        for (int blockY = 0; blockY < blocksHigh; blockY++)
        {
            for (int blockX = 0; blockX < blocksWide; blockX++)
            {
                ReadOnlySpan<byte> block = blocks.Slice((blockY * blocksWide + blockX) * blockSize, blockSize);
                DecodeBlock(format, block, colors, palette);
                for (int row = 0; row < 4; row++)
                {
                    for (int column = 0; column < 4; column++)
                    {
                        int pixelX = blockX * 4 + column;
                        int pixelY = blockY * 4 + row;
                        if (pixelX < width && pixelY < height)
                        {
                            BinaryPrimitives.WriteUInt32LittleEndian(pixels[((pixelY * width + pixelX) * 4)..], colors[row * 4 + column]);
                        }
                    }
                }
            }
        }
    }

    private static void DecodeBlock(SurfaceFormat format, ReadOnlySpan<byte> block, uint[] colors, uint[] palette)
    {
        bool isDxt1 = format == SurfaceFormat.Dxt1;
        ReadOnlySpan<byte> colorBlock = isDxt1 ? block : block[8..];
        ushort color0 = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock);
        ushort color1 = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock[2..]);
        uint indices = BinaryPrimitives.ReadUInt32LittleEndian(colorBlock[4..]);

        palette[0] = Expand565(color0);
        palette[1] = Expand565(color1);
        if (color0 > color1 || !isDxt1)
        {
            palette[2] = Mix(palette[0], palette[1], 2, 1, 3);
            palette[3] = Mix(palette[0], palette[1], 1, 2, 3);
        }
        else
        {
            palette[2] = Mix(palette[0], palette[1], 1, 1, 2);
            palette[3] = 0;
        }

        for (int pixel = 0; pixel < 16; pixel++)
        {
            uint color = palette[(indices >> (pixel * 2)) & 3];
            if (isDxt1)
            {
                colors[pixel] = color;
            }
            else
            {
                colors[pixel] = (color & 0x00FFFFFF) | ((uint)Alpha(format, block, pixel) << 24);
            }
        }
    }

    private static byte Alpha(SurfaceFormat format, ReadOnlySpan<byte> block, int pixel)
    {
        if (format is SurfaceFormat.Dxt2 or SurfaceFormat.Dxt3)
        {
            int nibble = (block[pixel / 2] >> ((pixel & 1) * 4)) & 0xF;
            return (byte)(nibble * 17);
        }

        int alpha0 = block[0];
        int alpha1 = block[1];
        ulong bits = 0;
        for (int index = 0; index < 6; index++)
        {
            bits |= (ulong)block[2 + index] << (index * 8);
        }
        int code = (int)((bits >> (pixel * 3)) & 7);
        if (code == 0)
        {
            return (byte)alpha0;
        }
        if (code == 1)
        {
            return (byte)alpha1;
        }
        if (alpha0 > alpha1)
        {
            return (byte)(((8 - code) * alpha0 + (code - 1) * alpha1) / 7);
        }
        return code switch
        {
            6 => 0,
            7 => 255,
            _ => (byte)(((6 - code) * alpha0 + (code - 1) * alpha1) / 5),
        };
    }

    private static uint Expand565(ushort color)
    {
        uint red = (uint)(color >> 11) & 0x1F;
        uint green = (uint)(color >> 5) & 0x3F;
        uint blue = (uint)color & 0x1F;
        red = (red << 3) | (red >> 2);
        green = (green << 2) | (green >> 4);
        blue = (blue << 3) | (blue >> 2);
        return 0xFF000000 | (red << 16) | (green << 8) | blue;
    }

    private static uint Mix(uint first, uint second, uint firstWeight, uint secondWeight, uint divisor)
    {
        uint result = 0xFF000000;
        for (int shift = 0; shift < 24; shift += 8)
        {
            uint mixed = (((first >> shift) & 0xFF) * firstWeight + ((second >> shift) & 0xFF) * secondWeight) / divisor;
            result |= mixed << shift;
        }
        return result;
    }
}
