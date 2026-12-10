using System;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public interface IMesh
{
    int FaceGroupCount { get; }

    GraphicsResult LockFaceGroup(int faceGroup);

    GraphicsResult UnlockFaceGroup();

    GraphicsResult GetFaceGroupPrimitiveType(out uint primitiveType);

    GraphicsResult GetFaceGroupMaterial(out IMaterial? material);

    GraphicsResult LockFaceGroupData(uint elements);

    GraphicsResult LockFaceGroupIndices(uint elements);

    GraphicsResult GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint stride, out uint size, out uint count) where T : unmanaged;

    GraphicsResult GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count);
}

public interface IRenderableMesh
{
    int VertexCount { get; }

    GraphicsResult CopyVertices(Span<byte> destination, uint vertexFormat, int start, int count);

    int IndexCount { get; }

    GraphicsResult CopyIndices(Span<ushort> destination, int count);
}
