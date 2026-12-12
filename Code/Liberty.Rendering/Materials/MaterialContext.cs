using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public sealed class MaterialContext
{
    public nint Instance;

    public Transform ObjectToWorld = Transform.Identity;

    public Transform WorldToView = Transform.Identity;

    public VertexBufferDescription? Vertices;

    public ReadOnlyMemory<ushort> Indices;

    public MaterialVertexBuffer? VertexBuffer;

    public MaterialIndexBuffer? IndexBuffer;

    public IMaterial? Material;

    public object? ComponentContext;
}
