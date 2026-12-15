namespace Liberty.Rendering.Meshes;

public readonly record struct RenderOptions
{
    public LodMode Lod { get; init; }

    public bool SkipCulling { get; init; }

    public bool SkipChildren { get; init; }

    public bool LocalScale { get; init; }

    public bool NoVertexBuffer { get; init; }
}
