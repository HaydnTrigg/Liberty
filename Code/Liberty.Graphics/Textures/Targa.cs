using System;
using System.Buffers.Binary;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics.Textures;

internal static class Targa
{
    public const int HeaderSize = 18;

    public const int IndexedType = 1;

    public const int TrueColorType = 2;

    public const int GrayType = 3;

    public const int RunLengthBit = 8;

    private const int TypeMask = 7;

    public readonly struct Header
    {
        public Header(ReadOnlySpan<byte> file)
        {
            Span<byte> bytes = new byte[HeaderSize];
            file[..Math.Min(file.Length, HeaderSize)].CopyTo(bytes);
            IdLength = bytes[0];
            Palette = bytes[1];
            ImageType = bytes[2];
            ColorStart = BinaryPrimitives.ReadUInt16LittleEndian(bytes[3..]);
            PaletteColors = BinaryPrimitives.ReadUInt16LittleEndian(bytes[5..]);
            BitsPerColor = bytes[7];
            Width = BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]);
            Height = BinaryPrimitives.ReadUInt16LittleEndian(bytes[14..]);
            BitsPerPixel = bytes[16];
            Descriptor = bytes[17];
        }

        public int IdLength { get; }
        public int Palette { get; }
        public int ImageType { get; }
        public int ColorStart { get; }
        public int PaletteColors { get; }
        public int BitsPerColor { get; }
        public int Width { get; }
        public int Height { get; }
        public int BitsPerPixel { get; }
        public int Descriptor { get; }

        public bool IsValid => Palette <= 1 && (ImageType & ~RunLengthBit) <= GrayType && BitsPerPixel is 8 or 15 or 16 or 24 or 32;

        public bool TopOrigin => (Descriptor & 0x20) != 0;

        public bool RightOrigin => (Descriptor & 0x10) != 0;

        public bool HasPalette => Palette == 1;

        public bool IsIndexed => (ImageType & TypeMask) == IndexedType;

        public bool IsGray => (ImageType & TypeMask) == GrayType;

        public bool HasAlpha => IsIndexed ? BitsPerColor == 32 : BitsPerPixel == 32;

        public int ColorCount => IsIndexed ? ColorStart + PaletteColors : IsGray ? 256 : 0;
    }

    public readonly record struct Image(PixelFormat Format, int Stride, byte[] Pixels, byte[] Palette);

    public static Image Decode(ReadOnlySpan<byte> file, Header header, int width, int height)
    {
        PixelFormat format = header.IsIndexed && header.HasPalette ? PixelFormat.P8 :
            header.BitsPerPixel == 16 ? PixelFormat.X1R5G5B5 :
            header.HasAlpha ? PixelFormat.A8R8G8B8 : PixelFormat.R8G8B8;
        bool indexed = format == PixelFormat.P8;

        byte[] palette = new byte[256 * 3];
        if (indexed)
        {
            int entryBytes = header.BitsPerColor >> 3;
            int paletteStart = HeaderSize + header.IdLength;
            for (int entry = 0; entry < 256; entry++)
            {
                for (int component = 0; component < entryBytes; component++)
                {
                    int index = entry * entryBytes + component;
                    if (index < palette.Length)
                    {
                        palette[index] = ByteAt(file, paletteStart + entry * entryBytes + entryBytes - component - 1);
                    }
                }
            }
        }

        int stride = width * SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(format)).Bytes;
        byte[] pixels = new byte[Math.Max(0, height * stride)];
        int start = HeaderSize + header.IdLength + (indexed ? header.ColorCount * 3 : 0);
        int rowBytes = indexed ? width : stride;
        for (int row = 0; row < height; row++)
        {
            int source = start + row * stride;
            int destination = (header.TopOrigin == header.RightOrigin ? row : height - row - 1) * stride;
            if (header.RightOrigin)
            {
                for (int column = 0; column < rowBytes; column++)
                {
                    pixels[destination + rowBytes - column - 1] = ByteAt(file, source + column);
                }
            }
            else
            {
                Copy(file, source, pixels.AsSpan(destination, stride));
            }
        }
        return new Image(format, stride, pixels, palette);
    }

    private static byte ByteAt(ReadOnlySpan<byte> file, int index) => index >= 0 && index < file.Length ? file[index] : (byte)0;

    private static void Copy(ReadOnlySpan<byte> file, int offset, Span<byte> destination)
    {
        if (offset >= file.Length)
        {
            return;
        }
        ReadOnlySpan<byte> source = file[offset..];
        source[..Math.Min(source.Length, destination.Length)].CopyTo(destination);
    }
}
