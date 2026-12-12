using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

internal sealed class TriangleMeshFaceGroup(TriangleMeshFaceGroupData data)
{
    public const int OpacityPass = 0;

    public const int Translucent = 1;

    public const int NoOpacityPass = 3;

    public const int NoMaterial = 4;

    public const int TwoSided = 2;

    public TriangleMeshFaceGroupData Data { get; } = data;

    public IMaterial? Material { get; set; }

    public int RenderOrder { get; set; } = NoMaterial;

    public uint PrimitiveType => Data.Strip ? D3D8Values.PrimitiveTriangleStrip : D3D8Values.PrimitiveTriangleList;

    public ushort[] FaceIndices => Data.FaceIndices ?? [];
}
