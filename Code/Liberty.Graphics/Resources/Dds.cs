using System;
using System.Buffers.Binary;

namespace Liberty.Graphics.Resources;

internal static unsafe class Dds
{
    private const uint Magic = 0x20534444;
    private const int HeaderSize = 4 + 124;
    private const uint FlagsMipMap = 0x20000;
    private const uint PixelFourCC = 0x4;
    private const uint PixelRgb = 0x40;
    private const uint PixelAlphaPixels = 0x1;
    private const uint PixelAlpha = 0x2;
    private const uint PixelLuminance = 0x20000;
    private const uint Caps2CubeMap = 0x200;
    private const uint ResourceTexture = 3;
    private const uint ResourceCubeTexture = 5;
    private const uint ImageFileDds = 4;

    private readonly record struct Header(uint Flags, uint Width, uint Height, uint Depth, uint MipMapCount, SurfaceFormat Format, bool Cube)
    {
        public uint FileLevels => (Flags & FlagsMipMap) != 0 ? Math.Max(1, MipMapCount) : 1;
    }

    public static GraphicsResult GetInfo(ReadOnlySpan<byte> file, out DdsInfo info)
    {
        info = default;
        if (file.Length < HeaderSize)
        {
            return GraphicsResult.FileError;
        }
        if (!TryReadHeader(file, out Header header))
        {
            return GraphicsResult.Failed;
        }
        info = new DdsInfo
        {
            Width = header.Width,
            Height = header.Height,
            Depth = Math.Max(1, header.Depth),
            MipLevels = header.FileLevels,
            Format = (uint)header.Format,
            ResourceType = header.Cube ? ResourceCubeTexture : ResourceTexture,
            ImageFileFormat = ImageFileDds,
        };
        return GraphicsResult.Ok;
    }

    private static bool TryReadHeader(ReadOnlySpan<byte> file, out Header header)
    {
        header = default;
        if (file.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            return false;
        }
        ReadOnlySpan<byte> h = file[4..];
        header = new Header(Read(h, 4), Read(h, 12), Read(h, 8), Read(h, 20), Read(h, 24),
            FormatOf(Read(h, 76), Read(h, 80), Read(h, 84), Read(h, 88), Read(h, 92), Read(h, 96), Read(h, 100)), (Read(h, 108) & Caps2CubeMap) != 0);
        return true;
    }

    private static uint Read(ReadOnlySpan<byte> header, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(header[offset..]);

    private static SurfaceFormat FormatOf(uint flags, uint fourCC, uint bits, uint red, uint green, uint blue, uint alpha)
    {
        if ((flags & PixelFourCC) != 0)
        {
            return fourCC switch
            {
                (uint)SurfaceFormat.Dxt1 or (uint)SurfaceFormat.Dxt2 or (uint)SurfaceFormat.Dxt3 or (uint)SurfaceFormat.Dxt4 or (uint)SurfaceFormat.Dxt5 => (SurfaceFormat)fourCC,
                _ => SurfaceFormat.Unknown,
            };
        }
        bool hasAlpha = (flags & PixelAlphaPixels) != 0;
        if ((flags & PixelRgb) != 0)
        {
            return bits switch
            {
                32 when red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => hasAlpha && alpha == 0xFF000000 ? SurfaceFormat.A8R8G8B8 : SurfaceFormat.X8R8G8B8,
                24 when red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => SurfaceFormat.R8G8B8,
                16 when red == 0xF800 && green == 0x7E0 && blue == 0x1F => SurfaceFormat.R5G6B5,
                16 when red == 0x7C00 && green == 0x3E0 && blue == 0x1F => hasAlpha && alpha == 0x8000 ? SurfaceFormat.A1R5G5B5 : SurfaceFormat.X1R5G5B5,
                16 when red == 0xF00 && green == 0xF0 && blue == 0xF => hasAlpha && alpha == 0xF000 ? SurfaceFormat.A4R4G4B4 : SurfaceFormat.X4R4G4B4,
                _ => SurfaceFormat.Unknown,
            };
        }
        if ((flags & PixelAlpha) != 0 && bits == 8)
        {
            return SurfaceFormat.A8;
        }
        if ((flags & PixelLuminance) != 0)
        {
            return bits switch
            {
                8 => SurfaceFormat.L8,
                16 => SurfaceFormat.A8L8,
                _ => SurfaceFormat.Unknown,
            };
        }
        return SurfaceFormat.Unknown;
    }

    public static Texture? Load(GraphicsDevice device, ReadOnlySpan<byte> file, bool cube)
    {
        if (!TryReadHeader(file, out Header header) || header.Format == SurfaceFormat.Unknown || header.Cube != cube)
        {
            return null;
        }

        SurfaceFormat fileFormat = header.Format;
        SurfaceFormat format = fileFormat == SurfaceFormat.R8G8B8 ? SurfaceFormat.X8R8G8B8 : fileFormat;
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
            dataSize += SurfaceFormats.LevelSize(fileFormat, Math.Max(1, width >> level), Math.Max(1, height >> level));
        }
        if (file.Length < HeaderSize + dataSize * faces)
        {
            return null;
        }

        bool makeMips = fileLevels == 1 && cube && format is SurfaceFormat.A8R8G8B8 or SurfaceFormat.X8R8G8B8;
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
                int levelSize = SurfaceFormats.LevelSize(fileFormat, levelWidth, levelHeight);
                ReadOnlySpan<byte> source = file.Slice(offset, levelSize);
                offset += levelSize;
                if (level >= texture.Levels)
                {
                    continue;
                }

                byte[] pixels = fileFormat == SurfaceFormat.R8G8B8 ? Widen24(source, levelWidth, levelHeight) : source.ToArray();
                fixed (byte* data = pixels)
                {
                    texture.Upload(face, level, data, SurfaceFormats.RowBytes(format, levelWidth));
                }
                upper = pixels;
            }

            for (int level = 1; makeMips && level < texture.Levels; level++)
            {
                byte[] lower = BoxFilter(upper!, texture.LevelWidth(level - 1), texture.LevelHeight(level - 1), texture.LevelWidth(level), texture.LevelHeight(level));
                fixed (byte* data = lower)
                {
                    texture.Upload(face, level, data, texture.LevelWidth(level) * 4);
                }
                upper = lower;
            }
        }
        return texture;
    }

    private static byte[] Widen24(ReadOnlySpan<byte> source, int width, int height)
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
        for (int y = 0; y < height; y++)
        {
            int y0 = Math.Min(y * 2, sourceHeight - 1);
            int y1 = Math.Min(y * 2 + 1, sourceHeight - 1);
            for (int x = 0; x < width; x++)
            {
                int x0 = Math.Min(x * 2, sourceWidth - 1);
                int x1 = Math.Min(x * 2 + 1, sourceWidth - 1);
                for (int channel = 0; channel < 4; channel++)
                {
                    int sum = source[(y0 * sourceWidth + x0) * 4 + channel] + source[(y0 * sourceWidth + x1) * 4 + channel] +
                        source[(y1 * sourceWidth + x0) * 4 + channel] + source[(y1 * sourceWidth + x1) * 4 + channel];
                    result[(y * width + x) * 4 + channel] = (byte)((sum + 2) / 4);
                }
            }
        }
        return result;
    }
}
