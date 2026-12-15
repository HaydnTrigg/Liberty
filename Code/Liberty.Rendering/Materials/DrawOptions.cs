namespace Liberty.Rendering.Materials;

public readonly record struct DrawOptions
{
    public bool PersistentVertices { get; init; }

    public bool PersistentIndices { get; init; }

    public bool HasDepth { get; init; }

    public bool Sorted { get; init; }

    public bool NoVertexBuffer { get; init; }

    public bool Prebound { get; init; }

    public bool NoAlphaTest { get; init; }
}
