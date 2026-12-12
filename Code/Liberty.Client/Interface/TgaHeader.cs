namespace Liberty.Client.Interface;

public struct TgaHeader
{
    public const int Size = 18;

    public static TgaHeader Read(global::System.ReadOnlySpan<byte> file)
    {
        return new TgaHeader
        {
            IdLength = file[0],
            ColorMapType = file[1],
            ImageType = file[2],
            ColorMapFirst = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[3..]),
            ColorMapLength = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[5..]),
            ColorMapBits = file[7],
            XOrigin = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[8..]),
            YOrigin = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[10..]),
            Width = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[12..]),
            Height = global::System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(file[14..]),
            Bits = file[16],
            Descriptor = file[17],
        };
    }

    public readonly bool HasAlpha()
    {
        if ((ImageType & 7) == 1)
        {
            return ColorMapBits == 32;
        }
        return Bits == 32;
    }

    public readonly int ColorMapSize()
    {
        if ((ImageType & 7) == 1)
        {
            return ColorMapLength + ColorMapFirst;
        }
        if ((ImageType & 7) == 3)
        {
            return 256;
        }
        return 0;
    }

    public readonly bool GetFormat(PixelFormatId format)
    {
        if ((ImageType & 7) == 1 && ColorMapType == 1)
        {
            return format.Initialize(8, 0, 0, 0, 0);
        }
        if (Bits == 16)
        {
            return format.Initialize(16, 5, 5, 5, 0);
        }
        if ((ImageType & 7) == 3)
        {
            return format.Initialize(8, 8, 0, 0, 0);
        }
        return HasAlpha() ? format.Initialize(32, 8, 8, 8, 8) : format.Initialize(24, 8, 8, 8, 0);
    }

    public readonly int Pixels()
    {
        if ((ImageType & 7) == 1)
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
