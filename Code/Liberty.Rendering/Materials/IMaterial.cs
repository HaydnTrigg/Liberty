using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public interface IMaterial
{
    bool Initialize(MaterialServices services);

    bool Load(UtfArchive archive, UtfEntry directory);

    bool Verify(uint maxPasses, float maxDetailLevel);

    bool Update(float seconds);

    bool Apply(MaterialContext? context);

    bool Unapply(MaterialContext? context);

    bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags);

    string Name { get; }

    void SetName(string name);

    string TypeName { get; }

    uint PassCount { get; }

    MaterialFlags Flags { get; }

    int OptionCount { get; }

    bool GetOption(int index, out MaterialOption option);

    bool GetOptionValue(int index, out MaterialOptionValue value);

    bool SetOptionValue(int index, in MaterialOptionValue value);
}

[Flags]
public enum MaterialFlags : uint
{
    None = 0,

    TwoSided = 0x01,

    Translucent = 0x02,

    OpacityPass = 0x08,

    Batched = 0x10,

    ApplyPerPrimitive = 0x20,
}

[Flags]
public enum MaterialRenderFlags : uint
{
    None = 0,

    DontClip = 0x0002,

    PersistentVertices = 0x0004,

    PersistentIndices = 0x0008,

    HasDepth = 0x0020,

    Sorted = 0x0040,

    NoVertexBuffer = 0x0080,

    Prebound = 0x0100,

    KeepTransforms = 0x0200,

    NoAlphaTest = 0x0400,
}

public readonly record struct MaterialVertexBuffer(uint Handle, uint BaseVertex);

public readonly record struct MaterialIndexBuffer(uint Handle, uint BaseIndex);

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
