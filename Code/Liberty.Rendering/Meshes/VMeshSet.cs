using System;
using System.Collections.Generic;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshSet : IDisposable
{
    public static readonly VMeshSet None = new([]);

    private List<VMeshEntry> _meshes;

    internal VMeshSet(List<VMeshEntry> meshes) => _meshes = meshes;

    public void Dispose()
    {
        foreach (VMeshEntry mesh in _meshes)
        {
            mesh.Release();
        }
        _meshes = [];
    }
}
