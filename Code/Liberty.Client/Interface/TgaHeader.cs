using System;
using System.Buffers.Binary;
using Liberty.Graphics;

namespace Liberty.Client.Interface;

public struct TgaHeader
{
    public const int Size = 18;

    private const int ImageKindMask = 7;

    private const int ColorMappedKind = 1;

    private const int GrayscaleKind = 3;

    public static TgaHeader Read(ReadOnlySpan<byte> file) =>
        new TgaHeader
        {
            IdLength = file[0],
            ColorMapType = file[1],
            ImageType = file[2],
            ColorMapFirst = BinaryPrimitives.ReadInt16LittleEndian(file[3..]),
            ColorMapLength = BinaryPrimitives.ReadInt16LittleEndian(file[5..]),
            ColorMapBits = file[7],
            XOrigin = BinaryPrimitives.ReadInt16LittleEndian(file[8..]),
            YOrigin = BinaryPrimitives.ReadInt16LittleEndian(file[10..]),
            Width = BinaryPrimitives.ReadInt16LittleEndian(file[12..]),
            Height = BinaryPrimitives.ReadInt16LittleEndian(file[14..]),
            Bits = file[16],
            Descriptor = file[17],
        };

    public readonly bool HasAlpha()
    {
        if ((ImageType & ImageKindMask) == ColorMappedKind)
        {
            return ColorMapBits == 32;
        }
        return Bits == 32;
    }

    public readonly int ColorMapSize()
    {
        if ((ImageType & ImageKindMask) == ColorMappedKind)
        {
            return ColorMapLength + ColorMapFirst;
        }
        if ((ImageType & ImageKindMask) == GrayscaleKind)
        {
            return 256;
        }
        return 0;
    }

    public readonly PixelFormat Format =>
        (ImageType & ImageKindMask) == ColorMappedKind && ColorMapType == 1 ? PixelFormat.P8 :
        Bits == 16 ? PixelFormat.X1R5G5B5 :
        (ImageType & ImageKindMask) == GrayscaleKind ? PixelFormat.Unknown :
        HasAlpha() ? PixelFormat.A8R8G8B8 : PixelFormat.R8G8B8;

    public readonly int Pixels()
    {
        if ((ImageType & ImageKindMask) == ColorMappedKind)
        {
            return (ColorMapSize() + 6) * 3 + IdLength;
        }
        return IdLength + Size;
    }

    public byte IdLength;

    public byte ColorMapType;

    public byte ImageType;

    public short ColorMapFirst;

    public short ColorMapLength;

    public byte ColorMapBits;

    public short XOrigin;

    public short YOrigin;

    public short Width;

    public short Height;

    public byte Bits;

    public byte Descriptor;
}
