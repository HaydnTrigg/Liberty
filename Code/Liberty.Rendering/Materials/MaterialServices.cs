using System;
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
