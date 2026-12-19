using System;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Client.Common;

public class LibraryTexture
{
    public virtual void Delete() => Release();

    public void Release()
    {
        _lease.Dispose();
        _lease = TextureLease.None;
    }

    public PipelineTexture GetPipelineHandle(uint frame) => GetPipelineTexture(frame);

    private TextureLease _lease = TextureLease.None;

    public TextureObject Texture => _lease.Texture;

    public bool? HasAlpha;

    internal static TextureLease Acquire(string name) => RenderHost.Textures.Acquire(DacomCrc.Compute(name));

    public static bool QueryAlpha(LibraryTexture texture)
    {
        if (texture.HasAlpha == null)
        {
            texture.HasAlpha = PixelFormats.HasAlpha(texture.Texture.Format);
        }
        return texture.HasAlpha.Value;
    }

    public void Load(string name)
    {
        Release();
        _lease = Acquire(name);
        if (_lease == TextureLease.None)
        {
            Log.Error($"texture ({name}) is not defined");
        }
    }

    public PipelineTexture GetPipelineTexture(uint frame) => Texture.Frame(frame).Texture;

    public void Set(TextureObject texture)
    {
        Release();
        _lease = RenderHost.Textures.Acquire(texture);
    }
}
