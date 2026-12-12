using System;

namespace Liberty.Graphics;

public sealed class VertexBufferDescription
{
    public const int MapChannels = 2;

    private const int RhwBit = 1 << 0;
    private const int NormalBit = 1 << 1;
    private const int DiffuseBit = 1 << 2;
    private const int SpecularBit = 1 << 3;
    private const int FirstMapBit = 1 << 4;
    private const int SecondMapBit = 1 << 5;

    private const VertexFormat PositionNormal = VertexFormat.Xyz | VertexFormat.Normal;
    private const VertexFormat PositionNormalMap = PositionNormal | VertexFormat.Texture1;
    private const VertexFormat PositionNormalDiffuseMap = PositionNormal | VertexFormat.Diffuse | VertexFormat.Texture1;
    private const VertexFormat PositionNormalTwoMaps = PositionNormal | VertexFormat.Texture2;
    private const VertexFormat PositionNormalDiffuseTwoMaps = PositionNormal | VertexFormat.Diffuse | VertexFormat.Texture2;

    private readonly VertexItem[] _mapCoordinates = new VertexItem[MapChannels];

    public VertexDescriptionFlags Flags { get; set; }

    public VertexItem Positions { get; set; }

    public VertexItem Normals { get; set; }

    public VertexItem Colors { get; set; }

    public Span<VertexItem> MapCoordinates => _mapCoordinates;

    public VertexFormat Format { get; set; }

    public int VertexCount { get; set; }

    public void Copy(Span<byte> destination, VertexFormat format, int start, int count) => Copy(destination, format, start, count, 0);

    public void CopyTo(Span<byte> destination, VertexFormat format, int start, int count) => Copy(destination, format, start, count, start);

    private void Copy(Span<byte> destination, VertexFormat format, int start, int count, int first)
    {
        const VertexDescriptionFlags ArrayOfStructures = VertexDescriptionFlags.ArrayOfStructures;
        const VertexDescriptionFlags Indexed = VertexDescriptionFlags.Indexed;
        switch (Flags & (ArrayOfStructures | Indexed), Format == format)
        {
            case (0, false):
                if (!CopyConversion(destination, format, start, count, false, first))
                {
                    CopyItems(destination, format, start, count, false, first);
                }
                break;
            case (0, true):
                CopySameFormat(destination, format, start, count, false, first);
                break;
            case (ArrayOfStructures, false):
                CopyItems(destination, format, start, count, false, first);
                break;
            case (ArrayOfStructures, true):
            {
                int size = format.Size();
                Positions.Data.Span.Slice(start * Positions.Stride, count * size).CopyTo(destination[((start - first) * size)..]);
                break;
            }
            case (Indexed, false):
                if (!CopyConversion(destination, format, start, count, true, first))
                {
                    CopyItems(destination, format, start, count, true, first);
                }
                break;
            case (Indexed, true):
                CopySameFormat(destination, format, start, count, true, first);
                break;
            case (Indexed | ArrayOfStructures, true):
                CopyItems(destination, format, start, count, true, first);
                break;
        }
    }

    private bool CopyConversion(Span<byte> destination, VertexFormat format, int start, int count, bool indexed, int first)
    {
        (bool color, int sets) = (Format, format, indexed) switch
        {
            (PositionNormal, PositionNormalDiffuseTwoMaps, true) => (false, 0),
            (PositionNormal, PositionNormalTwoMaps, true) => (false, 0),
            (PositionNormal, PositionNormalMap, true) => (false, 0),
            (PositionNormalMap, PositionNormalDiffuseTwoMaps, _) => (false, 1),
            (PositionNormalMap, PositionNormalTwoMaps, _) => (false, 1),
            (PositionNormalDiffuseMap, PositionNormalDiffuseTwoMaps, true) => (true, 1),
            (PositionNormalTwoMaps, PositionNormalDiffuseTwoMaps, _) => (false, 2),
            _ => (false, -1),
        };
        if (sets < 0)
        {
            return false;
        }
        CopyFixed(destination, format, start, count, indexed, color, sets, first);
        return true;
    }

    private void CopySameFormat(Span<byte> destination, VertexFormat format, int start, int count, bool indexed, int first)
    {
        int index = TableIndex(format);
        if (index == 64)
        {
            CopyItems(destination, format, start, count, indexed, first);
            return;
        }
        if ((index & RhwBit) != 0 || ((index & SpecularBit) != 0 && (index & DiffuseBit) == 0) || ((index & SecondMapBit) != 0 && (index & FirstMapBit) == 0))
        {
            return;
        }
        int sets = (index & SecondMapBit) != 0 ? 2 : (index & FirstMapBit) != 0 ? 1 : 0;
        bool normal = (index & NormalBit) != 0;
        bool color = (index & DiffuseBit) != 0;
        bool fixedLayout = normal && (index & SpecularBit) == 0 && (indexed
            ? (!color || sets == 1)
            : (!color && sets == 1));
        if (fixedLayout)
        {
            CopyFixed(destination, format, start, count, indexed, color, sets, first);
        }
        else
        {
            CopyItems(destination, format, start, count, indexed, first);
        }
    }

    private static int TableIndex(VertexFormat format)
    {
        if (format.TextureSets() > 2 && (format & VertexFormat.XyzRhw) == 0)
        {
            return 64;
        }
        uint bits = (uint)format;
        int index = (int)((bits >> 8) & 0x03) << 4;
        if (index == SecondMapBit)
        {
            index = SecondMapBit | FirstMapBit;
        }
        index |= (int)((bits >> 6) & 0x03) << 2;
        index |= (int)((bits >> 4) & 0x01) << 1;
        index |= (int)((bits >> 2) & 0x01);
        return index;
    }

    private void CopyFixed(Span<byte> destination, VertexFormat format, int start, int count, bool indexed, bool color, int sets, int first)
    {
        int size = format.Size();
        int colorOffset = 24;
        int mapOffset = (format & VertexFormat.Diffuse) != 0 ? 28 : 24;
        for (int vertex = start; vertex < start + count; vertex++)
        {
            Span<byte> output = destination.Slice((vertex - first) * size, size);
            Positions.BytesOf(vertex, indexed, 12, 12).CopyTo(output);
            Normals.BytesOf(vertex, indexed, 12, 12).CopyTo(output[12..]);
            if (color)
            {
                Colors.BytesOf(vertex, indexed, 4, 4).CopyTo(output[colorOffset..]);
            }
            for (int set = 0; set < sets; set++)
            {
                _mapCoordinates[set].BytesOf(vertex, indexed, 8, 8).CopyTo(output[(mapOffset + set * 8)..]);
            }
        }
    }

    private void CopyItems(Span<byte> destination, VertexFormat format, int start, int count, bool indexed, int first)
    {
        bool sourceNormal = (Format & VertexFormat.Normal) != 0;
        bool sourceColor = (Format & VertexFormat.Diffuse) != 0;
        int sourceSets = Math.Min(Format.TextureSets(), MapChannels);
        int positionSize = format.PositionSize();
        bool normal = (format & VertexFormat.Normal) != 0;
        bool color = (format & VertexFormat.Diffuse) != 0;
        bool specular = (format & VertexFormat.Specular) != 0;
        int sets = format.TextureSets();
        int size = format.Size();
        for (int vertex = start; vertex < start + count; vertex++)
        {
            Span<byte> output = destination.Slice((vertex - first) * size, size);
            Positions.BytesOf(vertex, indexed, Positions.Stride, 12).CopyTo(output);
            int offset = positionSize;
            if (normal)
            {
                if (sourceNormal)
                {
                    Normals.BytesOf(vertex, indexed, Normals.Stride, 12).CopyTo(output[offset..]);
                }
                offset += 12;
            }
            if (color)
            {
                if (sourceColor)
                {
                    Colors.BytesOf(vertex, indexed, Colors.Stride, 4).CopyTo(output[offset..]);
                }
                offset += 4;
            }
            if (specular)
            {
                offset += 4;
            }
            for (int set = 0; set < sets; set++)
            {
                int slot = format.TextureSetSize(set) * 4;
                if (set < sourceSets)
                {
                    VertexItem coordinates = _mapCoordinates[set];
                    coordinates.BytesOf(vertex, indexed, coordinates.Stride, Math.Min(coordinates.Size, slot)).CopyTo(output[offset..]);
                }
                offset += slot;
            }
        }
    }
}
