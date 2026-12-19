using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public sealed class MaterialContext
{
    public EngineInstance? Instance;

    public Transform ObjectToWorld = Transform.Identity;

    public Transform WorldToView = Transform.Identity;

    public VertexBufferDescription? Vertices;

    public VertexBufferDescription RequiredVertices => Vertices ?? throw new InvalidOperationException("The draw has no vertices.");

    public ReadOnlyMemory<ushort> Indices;

    public MaterialVertexBuffer? VertexBuffer;

    public MaterialIndexBuffer? IndexBuffer;

    public MaterialBase? Material;

    public MaterialBase RequiredMaterial => Material ?? throw new InvalidOperationException("The face group has no material.");

    public object? ComponentContext;
}
