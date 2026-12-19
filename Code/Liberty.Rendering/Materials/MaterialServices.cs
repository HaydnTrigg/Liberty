using System;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials;

public sealed class MaterialServices(RenderPipeline pipeline, TextureLibrary textures, MaterialLibrary library)
{
    public RenderPipeline Pipeline { get; } = pipeline;

    public TextureLibrary Textures { get; } = textures;

    public MaterialLibrary Library { get; } = library;

    public Appearance.AppearanceRenderer? Instances { get; set; }

    public MaterialAnimation? Animations { get; set; }
}
