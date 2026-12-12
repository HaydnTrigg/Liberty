using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Materials;

public sealed record MeshEdges(ReadOnlyMemory<float> Angles, ReadOnlyMemory<ushort> AngleIndices, ReadOnlyMemory<Vector> Points, ReadOnlyMemory<ushort> PointIndices);
