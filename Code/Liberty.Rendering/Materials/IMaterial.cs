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

    bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags);

    string Name { get; }

    void SetName(string name);

    string TypeName { get; }

    uint PassCount { get; }

    uint Flags { get; }

    int OptionCount { get; }

    bool GetOption(int index, out MaterialOption option);

    bool GetOptionValue(int index, out MaterialOptionValue value);

    bool SetOptionValue(int index, in MaterialOptionValue value);
}

public static class MaterialFlags
{
    public const uint TwoSided = 0x01;

    public const uint Translucent = 0x02;

    public const uint Unknown08 = 0x08;

    public const uint Batched = 0x10;

    public const uint ApplyPerPrimitive = 0x20;

    public const uint Unknown40 = 0x40;

    public const uint Unknown80 = 0x80;
}

public static class MaterialRenderFlags
{
    public const uint DontClip = 0x0002;

    public const uint PersistentVertices = 0x0004;

    public const uint PersistentIndices = 0x0008;

    public const uint HasDepth = 0x0020;

    public const uint Sorted = 0x0040;

    public const uint NoVertexBuffer = 0x0080;

    public const uint Prebound = 0x0100;

    public const uint NoAlphaTest = 0x0400;
}

public readonly record struct MaterialVertexBuffer(uint Handle, uint Unknown4, uint BaseVertex);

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

    public object? Extra;
}
