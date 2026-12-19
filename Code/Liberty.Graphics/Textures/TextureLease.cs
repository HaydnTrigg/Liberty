using System;

namespace Liberty.Graphics.Textures;

public sealed class TextureLease : IDisposable
{
    public static readonly TextureLease None = new(null, TextureObject.None);

    private TextureLibrary? _library;

    internal TextureLease(TextureLibrary? library, TextureObject texture)
    {
        _library = library;
        Texture = texture;
    }

    public TextureObject Texture { get; }

    public void Dispose()
    {
        _library?.Release(Texture);
        _library = null;
    }
}
