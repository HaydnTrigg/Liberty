using System;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public interface IMesh
{
    int FaceGroupCount { get; }

    MeshFaceGroup FaceGroup(int faceGroup);

    int VertexCount { get; }

    void CopyVertices(Span<byte> destination, VertexFormat vertexFormat, int start, int count);

    int IndexCount { get; }

    void CopyIndices(Span<ushort> destination);
}
