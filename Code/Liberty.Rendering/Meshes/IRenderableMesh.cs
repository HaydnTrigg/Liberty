using System;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public interface IRenderableMesh
{
    int VertexCount { get; }

    void CopyVertices(Span<byte> destination, VertexFormat vertexFormat, int start, int count);

    int IndexCount { get; }

    void CopyIndices(Span<ushort> destination, int count);
}
