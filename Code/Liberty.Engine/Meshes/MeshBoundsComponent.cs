using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public sealed class MeshBoundsComponent(IEngineServices engine)
{
    private static readonly Func<UtfEntry, object?>[] Components = [SphereMeshData.Load, directory => TriMeshData.Load(directory, true)];

    private readonly Dictionary<nint, object[]> archetypes = [];

    private readonly HashSet<nint> triMeshInstances = [];

    public bool CreateArchetype(nint archetype, UtfEntry directory)
    {
        if (archetypes.ContainsKey(archetype))
        {
            return false;
        }
        object[]? levels = CreateMultiLevel(directory) ?? (Create(directory) is object level ? [level] : null);
        if (levels == null)
        {
            return false;
        }
        archetypes.Add(archetype, levels);
        return true;
    }

    public void DestroyArchetype(nint archetype) => archetypes.Remove(archetype);

    public bool CreateInstance(nint instance, nint archetype)
    {
        if (!archetypes.TryGetValue(archetype, out object[]? levels))
        {
            return false;
        }
        foreach (object level in levels)
        {
            Vector center;
            float radius;
            if (level is TriMeshData mesh)
            {
                if (!triMeshInstances.Add(instance))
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
        return true;
    }

    public void DestroyInstance(nint instance)
    {
        if (archetypes.TryGetValue(engine.GetArchetype(instance), out object[]? levels) && Array.Exists(levels, level => level is TriMeshData))
        {
            triMeshInstances.Remove(instance);
        }
    }

    private static object? Create(UtfEntry directory)
    {
        foreach (Func<UtfEntry, object?> component in Components)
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
            ? MemoryMarshal.Cast<byte, float>(distances).Length - 1 : 1;
        object[] levels = new object[count];
        for (int level = 0; level < count; level++)
        {
            object? read = null;
            if (MeshFile.Directory(multiLevel, $"Level{level}") is UtfEntry folder)
            {
                foreach (Func<UtfEntry, object?> component in Components)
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
