using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public sealed class MeshBoundsComponent
{
    private static readonly Func<UtfEntry, object?>[] s_components = [SphereMeshData.Load, directory => TriangleMeshData.Load(directory, true)];

    private static readonly ComponentSlot<object[]> s_levels = new();

    public void CreateArchetype(EngineArchetype archetype, UtfEntry directory)
    {
        if (archetype.TryGet(s_levels, out _))
        {
            return;
        }
        object[]? levels = CreateMultiLevel(directory) ?? (Create(directory) is object level ? [level] : null);
        if (levels == null)
        {
            return;
        }
        archetype.Set(s_levels, levels);
    }

    public void DestroyArchetype(EngineArchetype archetype) => archetype.Clear(s_levels);

    public void CreateInstance(EngineInstance instance)
    {
        if (!instance.Archetype.TryGet(s_levels, out object[]? levels))
        {
            return;
        }
        bool triangleMesh = false;
        foreach (object level in levels)
        {
            Vector center;
            float radius;
            if (level is TriangleMeshData mesh)
            {
                if (triangleMesh)
                {
                    continue;
                }
                triangleMesh = true;
                mesh.GetBoundingSphere(out center, out radius);
            }
            else
            {
                ((SphereMeshData)level).GetBoundingSphere(out center, out radius);
            }
            instance.SetBoundingSphere(radius, center, recurse: false);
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
        if (directory.Directory("MultiLevel") is not UtfEntry multiLevel)
        {
            return null;
        }
        int count = multiLevel.ReadAll("Switch2") is byte[] distances && distances.Length >= sizeof(float)
            ? distances.Length / sizeof(float) - 1 : 1;
        object[] levels = new object[count];
        for (int level = 0; level < count; level++)
        {
            object? read = null;
            if (multiLevel.Directory($"Level{level}") is UtfEntry folder)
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
