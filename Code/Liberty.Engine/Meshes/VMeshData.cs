using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Meshes;

public sealed class VMeshData
{
    public const string FileName = "VMeshData";

    private const uint GroupIndicesFlag = 1 << 0;

    private const int HeaderSize = 16;
    private const int GroupSize = 12;

    private static readonly (MeshElement Element, VertexFormat FormatMask, int Size)[] s_elements =
    [
        (MeshElement.Points, VertexFormat.PositionMask, 12),
        (MeshElement.BlendWeights, VertexFormat.XyzB4, 48),
        (MeshElement.Normals, VertexFormat.Normal, 12),
        (MeshElement.Uv0, VertexFormat.Texture1, 8),
        (MeshElement.Uv1, VertexFormat.Texture2, 8),
        (MeshElement.Color0, VertexFormat.Diffuse, 4),
    ];

    private VMeshData(byte[] bytes)
    {
        Bytes = bytes;
        ReadOnlySpan<byte> data = bytes;
        HasGroupIndices = (BinaryPrimitives.ReadUInt32LittleEndian(data) & GroupIndicesFlag) != 0;
        PrimitiveType = (PrimitiveType)BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        int groupCount = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        int indexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        VertexFormat = (VertexFormat)BinaryPrimitives.ReadUInt16LittleEndian(data[12..]);
        VertexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[14..]);
        Groups = new VMeshGroup[groupCount];
        for (int group = 0; group < groupCount; group++)
        {
            ReadOnlySpan<byte> record = data[(HeaderSize + group * GroupSize)..];
            Groups[group] = new VMeshGroup(BinaryPrimitives.ReadUInt32LittleEndian(record),
                BinaryPrimitives.ReadUInt16LittleEndian(record[4..]), BinaryPrimitives.ReadUInt16LittleEndian(record[6..]),
                BinaryPrimitives.ReadUInt16LittleEndian(record[8..]));
        }
        int indexStart = HeaderSize + groupCount * GroupSize;
        Indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(indexStart, indexCount * 2)).ToArray();
        VertexOffset = indexStart + indexCount * 2;
    }

    public byte[] Bytes { get; }

    public bool HasGroupIndices { get; }

    public PrimitiveType PrimitiveType { get; }

    public VertexFormat VertexFormat { get; }

    public int VertexCount { get; }

    public VMeshGroup[] Groups { get; }

    public ushort[] Indices { get; }

    public int VertexOffset { get; }

    public static VMeshData? Read(UtfEntry directory)
    {
        byte[]? bytes = directory.ReadAll(FileName);
        if (bytes == null || bytes.Length < HeaderSize)
        {
            return null;
        }
        ReadOnlySpan<byte> header = bytes;
        long size = HeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(header[8..]) * (long)GroupSize +
            BinaryPrimitives.ReadUInt16LittleEndian(header[10..]) * 2L +
            ((VertexFormat)BinaryPrimitives.ReadUInt16LittleEndian(header[12..])).Size() * (long)BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        return bytes.Length < size ? null : new VMeshData(bytes);
    }

    public bool GetElement(MeshElement element, int startVertex, out int offset, out int size, out int stride)
    {
        offset = size = stride = 0;
        if (!HasElement(VertexFormat, element))
        {
            return false;
        }
        stride = VertexFormat.Size();
        offset = VertexOffset + stride * startVertex + ElementOffset(VertexFormat, element);
        size = ElementSize(element);
        return true;
    }

    public static bool HasElement(VertexFormat vertexFormat, MeshElement element)
    {
        foreach ((MeshElement entry, VertexFormat mask, _) in s_elements)
        {
            if (entry != element)
            {
                continue;
            }
            if ((mask & VertexFormat.TextureCountMask) != 0)
            {
                return (vertexFormat & VertexFormat.TextureCountMask) >= mask;
            }
            return (mask & vertexFormat) != 0;
        }
        return false;
    }

    public static int ElementOffset(VertexFormat vertexFormat, MeshElement element)
    {
        int offset = 0;
        if (HasElement(vertexFormat, element))
        {
            foreach ((MeshElement entry, _, int size) in s_elements)
            {
                if (entry == element)
                {
                    break;
                }
                if (HasElement(vertexFormat, entry))
                {
                    offset += size;
                }
            }
        }
        return offset;
    }

    public static int ElementSize(MeshElement element)
    {
        foreach ((MeshElement entry, _, int size) in s_elements)
        {
            if (entry == element)
            {
                return size;
            }
        }
        return 0;
    }
}
