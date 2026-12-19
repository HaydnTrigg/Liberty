using System;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class ShadowTexture
{
    public const string Name = "efxshadow";

    private TextureLibrary? _library;
    private bool _initialized;

    public PipelineTexture Texture { get; private set; } = PipelineTexture.None;

    public TextureLease Source { get; private set; } = TextureLease.None;

    public void Initialize(TextureLibrary? textures)
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;
        _library = textures;
        if (_library?.Acquire(DacomCrc.Compute(Name)) is not { } found || found == TextureLease.None)
        {
            Log.Warning("couldnt find texture '" + Name + "' (from efx.txm?)");
            return;
        }
        Source = found;
        if (found.Texture.FrameCount > 0)
        {
            Texture = found.Texture.Frame(0).Texture;
        }
    }

    public void Release()
    {
        Source.Dispose();
        Source = TextureLease.None;
    }
}
