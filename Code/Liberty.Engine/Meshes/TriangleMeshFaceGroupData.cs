namespace Liberty.Engine.Meshes;

public sealed class TriangleMeshFaceGroupData
{
    public uint MaterialId { get; init; }

    public bool Strip { get; init; }

    public ushort[]? FaceIndices { get; init; }

    public int MinVertex { get; init; }

    public int MaxVertex { get; init; }

    public ushort[]? EdgeIndices { get; init; }

    public float[]? EdgeAngles { get; init; }
}
