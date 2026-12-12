using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public sealed class MeshBoundsComponent(IEngineServices engine)
{
    private static readonly Func<UtfEntry, object?>[] s_components = [SphereMeshData.Load, directory => TriangleMeshData.Load(directory, true)];

    private readonly Dictionary<nint, object[]> _archetypes = [];

    private readonly HashSet<nint> _triangleMeshInstances = [];

    public void CreateArchetype(nint archetype, UtfEntry directory)
    {
        if (_archetypes.ContainsKey(archetype))
        {
            return;
        }
        object[]? levels = CreateMultiLevel(directory) ?? (Create(directory) is object level ? [level] : null);
        if (levels == null)
        {
            return;
        }
        _archetypes.Add(archetype, levels);
    }

    public void DestroyArchetype(nint archetype) => _archetypes.Remove(archetype);

    public void CreateInstance(nint instance, nint archetype)
    {
        if (!_archetypes.TryGetValue(archetype, out object[]? levels))
        {
            return;
        }
        foreach (object level in levels)
        {
            Vector center;
            float radius;
            if (level is TriangleMeshData mesh)
            {
                if (!_triangleMeshInstances.Add(instance))
                {
                    continue;
                }
                mesh.GetBoundingSphere(out center, out radius);
            }
            else
            {
                ((SphereMeshData)level).GetBoundingSphere(out center, out radius);
            }
            engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, center);
        }
    }

    public void DestroyInstance(nint instance)
    {
        if (_archetypes.TryGetValue(engine.GetArchetype(instance), out object[]? levels) && Array.Exists(levels, level => level is TriangleMeshData))
        {
            _triangleMeshInstances.Remove(instance);
        }
    }

    private static object? Create(UtfEntry directory)
    {
        foreach (Func<UtfEntry, object?> component in s_components)
        {
            if (component(directory) is object level)
            {
                return level;
            }
        }
        return null;
    }

    private static object[]? CreateMultiLevel(UtfEntry directory)
    {
        if (MeshFile.Directory(directory, "MultiLevel") is not UtfEntry multiLevel)
        {
            return null;
        }
        int count = MeshFile.Read(multiLevel, "Switch2") is byte[] distances && distances.Length >= sizeof(float)
            ? distances.Length / sizeof(float) - 1 : 1;
        object[] levels = new object[count];
        for (int level = 0; level < count; level++)
        {
            object? read = null;
            if (MeshFile.Directory(multiLevel, $"Level{level}") is UtfEntry folder)
            {
                foreach (Func<UtfEntry, object?> component in s_components)
                {
                    read = component(folder) ?? read;
                }
            }
            if (read == null)
            {
                return null;
            }
            levels[level] = read;
        }
        return levels;
    }
}
