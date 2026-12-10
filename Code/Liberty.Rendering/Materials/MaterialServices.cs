using System;
using Vector4 = System.Numerics.Vector4;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials;

public sealed class MaterialServices(Func<RenderPipeline> pipeline, Func<TextureLibrary?> textures, MaterialLibrary library)
{
    public RenderPipeline Pipeline => pipeline();

    public TextureLibrary? Textures => textures();

    public MaterialLibrary Library { get; } = library;

    public MaterialBatcher? Batcher => Library as MaterialBatcher;

    public IMaterialInstances? Instances { get; set; }

    public IMaterialAnimations? Animations { get; set; }
}

public readonly record struct AppearanceColor(Vector4 Color, float Opacity);

public interface IAppearanceColor
{
    AppearanceColor AppearanceColor { get; }
}

public interface IMaterialInstances
{
    bool TryGetRootValue(nint instance, out Appearance.AppearanceValue value);

    bool TryGetAppearanceColor(nint instance, out AppearanceColor color);

    IWireframe? FindWireframe(nint instance);

    IMeshEdges? FindMeshEdges(nint instance);
}

public interface IWireframe
{
    void Draw();
}

public interface IMeshEdges
{
    bool TryGetEdges(int faceGroup, out MeshEdges? edges);
}

public sealed record MeshEdges(ReadOnlyMemory<float> Angles, ReadOnlyMemory<ushort> AngleIndices, ReadOnlyMemory<Vector> Points, ReadOnlyMemory<ushort> PointIndices);
