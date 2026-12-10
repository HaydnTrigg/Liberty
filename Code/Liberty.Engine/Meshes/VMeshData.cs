using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public readonly record struct VMeshGroup(uint MaterialCrc, ushort StartVertex, ushort EndVertex, ushort IndexCount);

public sealed class VMeshData
{
    public const string FileName = "VMeshData";

    public const uint GroupIndices = 1 << 0;

    public const uint Unknown800 = 1 << 11;

    private const int HeaderSize = 16;
    private const int GroupSize = 12;

    private static readonly (uint Element, uint FormatMask, int Size)[] Elements =
    [
        (MeshElements.Points, 0x400E, 12),
        (Unknown800, 0x000C, 48),
        (MeshElements.Normals, 0x0010, 12),
        (MeshElements.Uv0, 0x0100, 8),
        (MeshElements.Uv1, 0x0200, 8),
        (MeshElements.Color0, 0x0040, 4),
    ];

    private VMeshData(byte[] bytes)
    {
        Bytes = bytes;
        ReadOnlySpan<byte> data = bytes;
        Flags = BinaryPrimitives.ReadUInt32LittleEndian(data);
        PrimitiveType = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        int groupCount = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        int indexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        VertexFormat = BinaryPrimitives.ReadUInt16LittleEndian(data[12..]);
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

    public uint Flags { get; }

    public uint PrimitiveType { get; }

    public uint VertexFormat { get; }

    public int VertexCount { get; }

    public VMeshGroup[] Groups { get; }

    public ushort[] Indices { get; }

    public int VertexOffset { get; }

    public static VMeshData? Read(UtfEntry directory)
    {
        byte[]? bytes = MeshFile.Read(directory, FileName);
        if (bytes == null || bytes.Length < HeaderSize)
        {
            return null;
        }
        ReadOnlySpan<byte> header = bytes;
        long size = HeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(header[8..]) * (long)GroupSize +
            BinaryPrimitives.ReadUInt16LittleEndian(header[10..]) * 2L +
            VertexSize(BinaryPrimitives.ReadUInt16LittleEndian(header[12..])) * (long)BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        return bytes.Length < size ? null : new VMeshData(bytes);
    }

    public bool GetElement(uint element, int startVertex, out int offset, out int size, out int stride)
    {
        offset = size = stride = 0;
        if (!HasElement(VertexFormat, element))
        {
            return false;
        }
        stride = VertexSize(VertexFormat);
        offset = VertexOffset + stride * startVertex + ElementOffset(VertexFormat, element);
        size = ElementSize(element);
        return true;
    }

    public static bool HasElement(uint vertexFormat, uint element)
    {
        foreach ((uint entry, uint mask, _) in Elements)
        {
            if (entry != element)
            {
                continue;
            }
            if ((mask & 0xF00) != 0)
            {
                uint sets = (vertexFormat & 0xF00) >> 8;
                return sets != 0 && sets >= element - 2;
            }
            return (mask & vertexFormat) != 0;
        }
        return false;
    }

    public static int ElementOffset(uint vertexFormat, uint element)
    {
        int offset = 0;
        if (HasElement(vertexFormat, element))
        {
            foreach ((uint entry, _, int size) in Elements)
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

    public static int ElementSize(uint element)
    {
        foreach ((uint entry, _, int size) in Elements)
        {
            if (entry == element)
            {
                return size;
            }
        }
        return 0;
    }

    public static int VertexSize(uint vertexFormat)
    {
        int size = 0;
        if ((vertexFormat & 0x00C) == 0x00C)
        {
            size = 28;
        }
        else if ((vertexFormat & 0x004) == 0x004)
        {
            size = 16;
        }
        else if ((vertexFormat & 0x002) == 0x002)
        {
            size = 12;
        }
        if ((vertexFormat & 0x010) != 0)
        {
            size += 12;
        }
        if ((vertexFormat & 0x040) != 0)
        {
            size += 4;
        }
        if ((vertexFormat & 0x080) != 0)
        {
            size += 4;
        }
        uint sets = (vertexFormat & 0xF00) >> 8;
        for (uint set = 0; set < sets; set++)
        {
            size += ((vertexFormat >> (int)((16 + set * 2) & 31)) & 3) switch
            {
                0 => 8,
                1 => 12,
                2 => 16,
                _ => 4,
            };
        }
        return size;
    }
}

public sealed class VMeshRef
{
    public const string FileName = "VMeshRef";

    private const int RecordSize = 60;

    public uint MeshCrc { get; init; }

    public ushort StartVertex { get; init; }

    public ushort VertexCount { get; init; }

    public ushort StartIndex { get; init; }

    public ushort IndexCount { get; init; }

    public ushort StartGroup { get; init; }

    public ushort GroupCount { get; init; }

    public float[] BoundingBox { get; init; } = new float[6];

    public Vector Center { get; init; }

    public float Radius { get; init; }

    public static VMeshRef Read(UtfEntry directory)
    {
        byte[]? bytes = MeshFile.Read(directory, FileName);
        if (bytes == null || bytes.Length < RecordSize)
        {
            return new VMeshRef();
        }
        ReadOnlySpan<byte> data = bytes;
        float[] box = MemoryMarshal.Cast<byte, float>(data.Slice(20, 24)).ToArray();
        ReadOnlySpan<float> sphere = MemoryMarshal.Cast<byte, float>(data.Slice(44, 16));
        return new VMeshRef
        {
            MeshCrc = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]),
            StartVertex = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]),
            VertexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]),
            StartIndex = BinaryPrimitives.ReadUInt16LittleEndian(data[12..]),
            IndexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[14..]),
            StartGroup = BinaryPrimitives.ReadUInt16LittleEndian(data[16..]),
            GroupCount = BinaryPrimitives.ReadUInt16LittleEndian(data[18..]),
            BoundingBox = box,
            Center = new Vector(sphere[0], sphere[1], sphere[2]),
            Radius = sphere[3],
        };
    }
}

public sealed class VWireData
{
    public const string FileName = "VWireData";

    private const int HeaderSize = 16;

    private VWireData(byte[] bytes)
    {
        Bytes = bytes;
        ReadOnlySpan<byte> data = bytes;
        MeshCrc = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        StartVertex = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        VertexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        VertexRange = BinaryPrimitives.ReadUInt16LittleEndian(data[14..]);
        Indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(HeaderSize, BinaryPrimitives.ReadUInt16LittleEndian(data[12..]) * 2)).ToArray();
    }

    public byte[] Bytes { get; }

    public uint MeshCrc { get; }

    public ushort StartVertex { get; }

    public ushort VertexCount { get; }

    public ushort VertexRange { get; }

    public ushort[] Indices { get; }

    public static VWireData? Read(UtfEntry directory)
    {
        byte[]? bytes = MeshFile.Read(directory, FileName);
        return bytes == null || bytes.Length < HeaderSize || bytes.Length < HeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(12)) * 2
            ? null : new VWireData(bytes);
    }
}
