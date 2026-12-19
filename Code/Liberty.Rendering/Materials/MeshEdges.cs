using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Materials;

public sealed record MeshEdges(ReadOnlyMemory<float> Angles, ReadOnlyMemory<Vector> Points, ReadOnlyMemory<ushort> PointIndices)
{
    public static readonly MeshEdges None = new(default, default, default);
}
