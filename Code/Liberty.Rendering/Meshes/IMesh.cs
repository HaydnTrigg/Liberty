using System;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public interface IMesh
{
    int FaceGroupCount { get; }

    GraphicsResult LockFaceGroup(int faceGroup);

    void UnlockFaceGroup();

    void GetFaceGroupPrimitiveType(out uint primitiveType);

    void GetFaceGroupMaterial(out IMaterial? material);

    GraphicsResult LockFaceGroupData(uint elements);

    void LockFaceGroupIndices(uint elements);

    void GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint count) where T : unmanaged;

    void GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count);
}

public interface IRenderableMesh
{
    int VertexCount { get; }

    void CopyVertices(Span<byte> destination, VertexFormat vertexFormat, int start, int count);

    int IndexCount { get; }

    void CopyIndices(Span<ushort> destination, int count);
}
