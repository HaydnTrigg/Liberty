using System;
using System.Collections.Generic;

namespace Liberty.Graphics.Textures;

public sealed class TextureSet : IDisposable
{
    public static readonly TextureSet None = new(null, []);

    private TextureLibrary? _library;

    internal TextureSet(TextureLibrary? library, List<TextureReference> references)
    {
        _library = library;
        References = references;
    }

    internal List<TextureReference> References { get; }

    public void Dispose()
    {
        _library?.Release(this);
        _library = null;
    }
}
