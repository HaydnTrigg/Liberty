using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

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
