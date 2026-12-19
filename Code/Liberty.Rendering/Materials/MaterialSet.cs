using System;
using System.Collections.Generic;

namespace Liberty.Rendering.Materials;

public sealed class MaterialSet : IDisposable
{
    public static readonly MaterialSet None = new(null, []);

    private MaterialLibrary? _library;

    internal MaterialSet(MaterialLibrary? library, List<uint> materials)
    {
        _library = library;
        Materials = materials;
    }

    internal List<uint> Materials { get; }

    public void Dispose()
    {
        _library?.Release(this);
        _library = null;
    }
}
