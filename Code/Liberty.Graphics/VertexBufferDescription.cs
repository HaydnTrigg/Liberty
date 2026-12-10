using System;

namespace Liberty.Graphics;

public readonly partial record struct VertexItem(ReadOnlyMemory<byte> Data, int Size, int Stride, ReadOnlyMemory<uint> Indices, int Count)
{
    internal ReadOnlySpan<byte> Of(int vertex, bool indexed, int stride, int size)
    {
        int element = indexed ? (int)Indices.Span[vertex] : vertex;
        return Data.Span.Slice(element * stride, size);
    }
}

public sealed class VertexBufferDescription
{
    public const uint ArrayOfStructures = 1 << 1;

    public const uint Indexed = 1 << 2;

    public const int MapChannels = 2;

    private const uint SameFormat = 1 << 0;

    private const int Rhw = 1 << 0;
    private const int NormalBit = 1 << 1;
    private const int Color1 = 1 << 3;
    private const int Map0 = 1 << 4;
    private const int Map1 = 1 << 5;

    private const uint FormatPN = VertexFormat.Xyz | VertexFormat.Normal;
    private const uint FormatPNU = FormatPN | 0x100;
    private const uint FormatPNCU = FormatPN | VertexFormat.Diffuse | 0x100;
    private const uint FormatPNUU = FormatPN | 0x200;
    private const uint FormatPNCUU = FormatPN | VertexFormat.Diffuse | 0x200;

    private readonly VertexItem[] mapCoordinates = new VertexItem[MapChannels];

    public uint Flags { get; set; }

    public VertexItem Positions { get; set; }

    public VertexItem Normals { get; set; }

    public VertexItem Colors { get; set; }

    public Span<VertexItem> MapCoordinates => mapCoordinates;

    public uint Format { get; set; }

    public int VertexCount { get; set; }

    public void Copy(Span<byte> destination, uint format, int start, int count)
    {
        uint path = Format == format ? SameFormat : 0;
        path |= Flags & (ArrayOfStructures | Indexed);
        switch (path)
        {
            case 0:
                if (!CopyConversion(destination, format, start, count, false))
                {
                    CopyItems(destination, format, start, count, false);
                }
                break;
            case SameFormat:
                CopySameFormat(destination, format, start, count, false);
                break;
            case ArrayOfStructures:
                CopyItems(destination, format, start, count, false);
                break;
            case ArrayOfStructures | SameFormat:
            {
                int size = VertexFormat.Size(format);
                Positions.Data.Span.Slice(start * Positions.Stride, count * size).CopyTo(destination[(start * size)..]);
                break;
            }
            case Indexed:
                if (!CopyConversion(destination, format, start, count, true))
                {
                    CopyItems(destination, format, start, count, true);
                }
                break;
            case Indexed | SameFormat:
                CopySameFormat(destination, format, start, count, true);
                break;
            case Indexed | ArrayOfStructures | SameFormat:
                CopyItems(destination, format, start, count, true);
                break;
        }
    }

    private bool CopyConversion(Span<byte> destination, uint format, int start, int count, bool indexed)
    {
        (bool color, int sets) = (Format, format, indexed) switch
        {
            (FormatPN, FormatPNCUU, true) => (false, 0),
            (FormatPN, FormatPNUU, true) => (false, 0),
            (FormatPN, FormatPNU, true) => (false, 0),
            (FormatPNU, FormatPNCUU, _) => (false, 1),
            (FormatPNU, FormatPNUU, _) => (false, 1),
            (FormatPNCU, FormatPNCUU, true) => (true, 1),
            (FormatPNUU, FormatPNCUU, _) => (false, 2),
            _ => (false, -1),
        };
        if (sets < 0)
        {
            return false;
        }
        CopyFixed(destination, format, start, count, indexed, color, sets);
        return true;
    }

    private void CopySameFormat(Span<byte> destination, uint format, int start, int count, bool indexed)
    {
        int index = TableIndex(format);
        if (index == 64)
        {
            CopyItems(destination, format, start, count, indexed);
            return;
        }
        if ((index & Rhw) != 0 || ((index & Color1) != 0 && (index & (Color1 >> 1)) == 0) || ((index & Map1) != 0 && (index & Map0) == 0))
        {
            return;
        }
        int sets = (index & Map1) != 0 ? 2 : (index & Map0) != 0 ? 1 : 0;
        bool normal = (index & NormalBit) != 0;
        bool color = (index & (Color1 >> 1)) != 0;
        bool fixedLayout = normal && (index & Color1) == 0 && (indexed
            ? (!color || sets == 1)
            : (!color && sets == 1));
        if (fixedLayout)
        {
            CopyFixed(destination, format, start, count, indexed, color, sets);
        }
        else
        {
            CopyItems(destination, format, start, count, indexed);
        }
    }

    private static int TableIndex(uint format)
    {
        if (VertexFormat.TextureSets(format) > 2 && (format & VertexFormat.XyzRhw) == 0)
        {
            return 64;
        }
        int index = (int)((format >> 8) & 0x03) << 4;
        if (index == Map1)
        {
            index = Map1 | Map0;
        }
        index |= (int)((format >> 6) & 0x03) << 2;
        index |= (int)((format >> 4) & 0x01) << 1;
        index |= (int)((format >> 2) & 0x01);
        return index;
    }

    private void CopyFixed(Span<byte> destination, uint format, int start, int count, bool indexed, bool color, int sets)
    {
        int size = VertexFormat.Size(format);
        int colorOffset = 24;
        int mapOffset = (format & VertexFormat.Diffuse) != 0 ? 28 : 24;
        for (int vertex = start; vertex < start + count; vertex++)
        {
            Span<byte> output = destination.Slice(vertex * size, size);
            Positions.Of(vertex, indexed, 12, 12).CopyTo(output);
            Normals.Of(vertex, indexed, 12, 12).CopyTo(output[12..]);
            if (color)
            {
                Colors.Of(vertex, indexed, 4, 4).CopyTo(output[colorOffset..]);
            }
            for (int set = 0; set < sets; set++)
            {
                mapCoordinates[set].Of(vertex, indexed, 8, 8).CopyTo(output[(mapOffset + set * 8)..]);
            }
        }
    }

    private void CopyItems(Span<byte> destination, uint format, int start, int count, bool indexed)
    {
        bool sourceNormal = (Format & VertexFormat.Normal) != 0;
        bool sourceColor = (Format & VertexFormat.Diffuse) != 0;
        int sourceSets = Math.Min(VertexFormat.TextureSets(Format), MapChannels);
        int positionSize = VertexFormat.PositionSize(format);
        bool normal = (format & VertexFormat.Normal) != 0;
        bool color = (format & VertexFormat.Diffuse) != 0;
        bool specular = (format & VertexFormat.Specular) != 0;
        int sets = VertexFormat.TextureSets(format);
        int size = VertexFormat.Size(format);
        for (int vertex = start; vertex < start + count; vertex++)
        {
            Span<byte> output = destination.Slice(vertex * size, size);
            Positions.Of(vertex, indexed, Positions.Stride, 12).CopyTo(output);
            int offset = positionSize;
            if (normal)
            {
                if (sourceNormal)
                {
                    Normals.Of(vertex, indexed, Normals.Stride, 12).CopyTo(output[offset..]);
                }
                offset += 12;
            }
            if (color)
            {
                if (sourceColor)
                {
                    Colors.Of(vertex, indexed, Colors.Stride, 4).CopyTo(output[offset..]);
                }
                offset += 4;
            }
            if (specular)
            {
                offset += 4;
            }
            for (int set = 0; set < sets; set++)
            {
                int slot = VertexFormat.TextureSetSize(format, set) * 4;
                if (set < sourceSets)
                {
                    VertexItem coordinates = mapCoordinates[set];
                    coordinates.Of(vertex, indexed, coordinates.Stride, Math.Min(coordinates.Size, slot)).CopyTo(output[offset..]);
                }
                offset += slot;
            }
        }
    }
}
