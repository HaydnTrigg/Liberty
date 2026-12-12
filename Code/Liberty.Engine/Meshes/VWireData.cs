using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public sealed class VWireData
{
    public const string FileName = "VWireData";

    private const int HeaderSize = 16;

    private VWireData(byte[] bytes)
    {
        ReadOnlySpan<byte> data = bytes;
        MeshCrc = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        StartVertex = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        VertexCount = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        Indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(HeaderSize, BinaryPrimitives.ReadUInt16LittleEndian(data[12..]) * 2)).ToArray();
    }

    public uint MeshCrc { get; }

    public ushort StartVertex { get; }

    public ushort VertexCount { get; }

    public ushort[] Indices { get; }

    public static VWireData? Read(UtfEntry directory)
    {
        byte[]? bytes = MeshFile.Read(directory, FileName);
        return bytes == null || bytes.Length < HeaderSize || bytes.Length < HeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(12)) * 2
            ? null : new VWireData(bytes);
    }
}
