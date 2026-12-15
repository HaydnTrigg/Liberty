using System;
using Liberty.Engine.Meshes;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public interface IMesh
{
    int FaceGroupCount { get; }

    GraphicsResult LockFaceGroup(int faceGroup);

    void UnlockFaceGroup();

    void GetFaceGroupPrimitiveType(out PrimitiveType primitiveType);

    void GetFaceGroupMaterial(out IMaterial? material);

    GraphicsResult LockFaceGroupData(bool angles);

    void LockFaceGroupIndices();

    void GetFaceGroupData<T>(MeshElement element, out ReadOnlySpan<T> data, out uint count) where T : unmanaged;

    void GetFaceGroupIndices(MeshElement element, out ReadOnlySpan<ushort> indices, out uint count);
}
