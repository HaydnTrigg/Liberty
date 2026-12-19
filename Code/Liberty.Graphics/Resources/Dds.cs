using System;
using System.Buffers.Binary;

namespace Liberty.Graphics.Resources;

internal static class Dds
{
    private const uint Magic = 0x20534444;
    public const int HeaderSize = 4 + 124;
    private const uint FlagsPitch = 0x8;
    private const uint FlagsMipMap = 0x20000;
    private const uint PixelFourCC = 0x4;
    private const uint PixelRgb = 0x40;
    private const uint PixelAlphaPixels = 0x1;
    private const uint PixelAlpha = 0x2;
    private const uint PixelLuminance = 0x20000;
    private const uint Caps2CubeMap = 0x200;
    private const uint DxtFourCC = 0x545844;
    public readonly record struct Header(uint Flags, uint Width, uint Height, uint Pitch, uint MipMapCount, uint FourCC, uint BitCount, PixelFormat Format,
        bool Cube)
    {
        public uint FileLevels => (Flags & FlagsMipMap) != 0 ? Math.Max(1, MipMapCount) : 1;

        public bool Compressed => (Flags & FlagsPitch) == 0;
    }

    public static bool TryReadHeader(ReadOnlySpan<byte> file, out Header header)
    {
        header = default;
        if (file.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            return false;
        }
        ReadOnlySpan<byte> headerBytes = file[4..];
        header = new Header(Read(headerBytes, 4), Read(headerBytes, 12), Read(headerBytes, 8), Read(headerBytes, 16), Read(headerBytes, 24), Read(headerBytes, 80),
            Read(headerBytes, 84), FormatOf(Read(headerBytes, 76), Read(headerBytes, 80), Read(headerBytes, 84), Read(headerBytes, 88), Read(headerBytes, 92),
                Read(headerBytes, 96), Read(headerBytes, 100)), (Read(headerBytes, 108) & Caps2CubeMap) != 0);
        return true;
    }

    private static uint Read(ReadOnlySpan<byte> header, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(header[offset..]);

    public static PixelFormat DxtFormat(uint fourCC) => (fourCC & 0xFFFFFF) != DxtFourCC ? PixelFormat.Unknown : (fourCC >> 24) switch
    {
        '1' => PixelFormat.Dxt1,
        '2' => PixelFormat.Dxt2,
        '3' => PixelFormat.Dxt3,
        '4' => PixelFormat.Dxt4,
        '5' => PixelFormat.Dxt5,
        _ => PixelFormat.Unknown,
    };

    private static PixelFormat FormatOf(uint flags, uint fourCC, uint bits, uint red, uint green, uint blue, uint alpha)
    {
        if ((flags & PixelFourCC) != 0)
        {
            return DxtFormat(fourCC);
        }
        bool hasAlpha = (flags & PixelAlphaPixels) != 0;
        if ((flags & PixelRgb) != 0)
        {
            return bits switch
            {
                32 when red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => hasAlpha && alpha == 0xFF000000 ? PixelFormat.A8R8G8B8 : PixelFormat.X8R8G8B8,
                24 when red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => PixelFormat.R8G8B8,
                16 when red == 0xF800 && green == 0x7E0 && blue == 0x1F => PixelFormat.R5G6B5,
                16 when red == 0x7C00 && green == 0x3E0 && blue == 0x1F => hasAlpha && alpha == 0x8000 ? PixelFormat.A1R5G5B5 : PixelFormat.X1R5G5B5,
                16 when red == 0xF00 && green == 0xF0 && blue == 0xF => hasAlpha && alpha == 0xF000 ? PixelFormat.A4R4G4B4 : PixelFormat.X4R4G4B4,
                _ => PixelFormat.Unknown,
            };
        }
        if ((flags & PixelAlpha) != 0 && bits == 8)
        {
            return PixelFormat.A8;
        }
        if ((flags & PixelLuminance) != 0)
        {
            return bits switch
            {
                8 => PixelFormat.L8,
                16 => PixelFormat.A8L8,
                _ => PixelFormat.Unknown,
            };
        }
        return PixelFormat.Unknown;
    }

    public static Texture? Load(GraphicsDevice device, ReadOnlySpan<byte> file, bool cube)
    {
        if (!TryReadHeader(file, out Header header) || header.Format == PixelFormat.Unknown || header.Cube != cube)
        {
            return null;
        }

        PixelFormat fileFormat = header.Format;
        PixelFormat format = fileFormat == PixelFormat.R8G8B8 ? PixelFormat.X8R8G8B8 : fileFormat;
        int width = (int)header.Width;
        int height = cube ? width : (int)header.Height;
        int fileLevels = (int)header.FileLevels;
        int faces = cube ? 6 : 1;
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        long dataSize = 0;
        for (int level = 0; level < fileLevels; level++)
        {
            dataSize += fileFormat.LevelSize(Math.Max(1, width >> level), Math.Max(1, height >> level));
        }
        if (file.Length < HeaderSize + dataSize * faces)
        {
            return null;
        }

        bool makeMips = fileLevels == 1 && cube && format is PixelFormat.A8R8G8B8 or PixelFormat.X8R8G8B8;
        Texture? texture = Texture.Create(device, format, width, height, makeMips ? 0 : fileLevels, cube);
        if (texture == null)
        {
            return null;
        }

        int offset = HeaderSize;
        for (int face = 0; face < faces; face++)
        {
            byte[]? upper = null;
            for (int level = 0; level < fileLevels; level++)
            {
                int levelWidth = Math.Max(1, width >> level);
                int levelHeight = Math.Max(1, height >> level);
                int levelSize = fileFormat.LevelSize(levelWidth, levelHeight);
                ReadOnlySpan<byte> source = file.Slice(offset, levelSize);
                offset += levelSize;
                if (level >= texture.Levels)
                {
                    continue;
                }

                byte[] pixels = fileFormat == PixelFormat.R8G8B8 ? WidenR8G8B8(source, levelWidth, levelHeight) : source.ToArray();
                texture.Upload(face, level, pixels, format.RowBytes(levelWidth));
                upper = pixels;
            }

            for (int level = 1; makeMips && upper != null && level < texture.Levels; level++)
            {
                byte[] lower = BoxFilter(upper, texture.LevelWidth(level - 1), texture.LevelHeight(level - 1), texture.LevelWidth(level), texture.LevelHeight(level));
                texture.Upload(face, level, lower, texture.LevelWidth(level) * 4);
                upper = lower;
            }
        }
        return texture;
    }

    private static byte[] WidenR8G8B8(ReadOnlySpan<byte> source, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        for (int pixel = 0; pixel < width * height; pixel++)
        {
            pixels[pixel * 4 + 0] = source[pixel * 3 + 0];
            pixels[pixel * 4 + 1] = source[pixel * 3 + 1];
            pixels[pixel * 4 + 2] = source[pixel * 3 + 2];
            pixels[pixel * 4 + 3] = 0xFF;
        }
        return pixels;
    }

    private static byte[] BoxFilter(byte[] source, int sourceWidth, int sourceHeight, int width, int height)
    {
        byte[] result = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
        {
            int sourceTop = Math.Min(row * 2, sourceHeight - 1);
            int sourceBottom = Math.Min(row * 2 + 1, sourceHeight - 1);
            for (int column = 0; column < width; column++)
            {
                int sourceLeft = Math.Min(column * 2, sourceWidth - 1);
                int sourceRight = Math.Min(column * 2 + 1, sourceWidth - 1);
                for (int channel = 0; channel < 4; channel++)
                {
                    int sum = source[(sourceTop * sourceWidth + sourceLeft) * 4 + channel] + source[(sourceTop * sourceWidth + sourceRight) * 4 + channel] +
                        source[(sourceBottom * sourceWidth + sourceLeft) * 4 + channel] + source[(sourceBottom * sourceWidth + sourceRight) * 4 + channel];
                    result[(row * width + column) * 4 + channel] = (byte)((sum + 2) / 4);
                }
            }
        }
        return result;
    }
}
