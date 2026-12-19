using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

internal sealed class TriangleMeshFaceGroup(TriangleMeshFaceGroupData data)
{
    public TriangleMeshFaceGroupData Data { get; } = data;

    public MaterialBase? Material { get; set; }

    public FaceGroupPass RenderOrder { get; set; } = FaceGroupPass.NoMaterial;

    public PrimitiveType PrimitiveType => Data.Strip ? PrimitiveType.TriangleStrip : PrimitiveType.TriangleList;

    public ushort[] FaceIndices => Data.FaceIndices ?? [];
}
