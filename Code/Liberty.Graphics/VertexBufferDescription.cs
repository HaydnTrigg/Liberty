using System;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed class VertexBufferDescription
{
    public const int MapChannels = 2;

    private const VertexFormat PositionNormal = VertexFormat.Xyz | VertexFormat.Normal;
    private const VertexFormat PositionNormalMap = PositionNormal | VertexFormat.Texture1;
    private const VertexFormat PositionNormalDiffuseMap = PositionNormal | VertexFormat.Diffuse | VertexFormat.Texture1;
    private const VertexFormat PositionNormalTwoMaps = PositionNormal | VertexFormat.Texture2;
    private const VertexFormat PositionNormalDiffuseTwoMaps = PositionNormal | VertexFormat.Diffuse | VertexFormat.Texture2;

    private readonly VertexItem[] _mapCoordinates = new VertexItem[MapChannels];

    public bool IsArrayOfStructures { get; set; }

    public bool IsIndexed { get; set; }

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
        bool sameFormat = Format == format;
        if (!IsArrayOfStructures)
        {
            if (sameFormat)
            {
                CopySameFormat(destination, format, start, count, IsIndexed, first);
            }
            else if (!CopyConversion(destination, format, start, count, IsIndexed, first))
            {
                CopyItems(destination, format, start, count, IsIndexed, first);
            }
        }
        else if (sameFormat && !IsIndexed)
        {
            int size = format.Size();
            Positions.Data.Span.Slice(start * Positions.Stride, count * size).CopyTo(destination[((start - first) * size)..]);
        }
        else if (sameFormat || !IsIndexed)
        {
            CopyItems(destination, format, start, count, IsIndexed, first);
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
        if ((format & VertexFormat.XyzRhw) != 0)
        {
            return;
        }
        int sets = format.TextureSets();
        if (sets > MapChannels)
        {
            CopyItems(destination, format, start, count, indexed, first);
            return;
        }
        bool normal = (format & VertexFormat.Normal) != 0;
        bool color = (format & VertexFormat.Diffuse) != 0;
        bool specular = (format & VertexFormat.Specular) != 0;
        if (specular && !color)
        {
            return;
        }
        bool fixedLayout = normal && !specular && (indexed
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
