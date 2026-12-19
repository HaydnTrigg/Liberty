using System;
using System.Collections.Generic;
using Liberty.Files;
using Liberty.Files.Utf;

namespace Liberty.Client.Common;

public static class AlchemyLibraries
{
    public static int Load(in UniqueCacheString file)
    {
        if (file.Value.Length == 0)
        {
            return -1;
        }

        if (s_libraries.TryGetValue(file.Value, out LoadedLibrary? loaded))
        {
            ++loaded.ReferenceCount;
            return loaded.Id;
        }

        if (!RenderHost.Started)
        {
            return -1;
        }

        using UtfArchive? archive = DataFolder.OpenArchive(file.Value);
        if (archive == null)
        {
            Log.Error($"Failed to load {(string)file}.");
            return -1;
        }

        RenderHost.Alchemy.Nodes.Read(archive.Root);
        RenderHost.Alchemy.Runtime.EffectLibrary.Read(archive.Root);

        int id = s_nextId++;
        s_libraries.Add(file.Value, new LoadedLibrary { ReferenceCount = 1, Id = id });
        return id;
    }

    public static void Release(int id)
    {
        if (id == -1)
        {
            return;
        }

        foreach ((string name, LoadedLibrary entry) in s_libraries)
        {
            if (entry.Id == id)
            {
                int referenceCount = --entry.ReferenceCount;
                if (referenceCount < 0)
                {
                    Log.Error($"{name} ref count < 0!");
                }
                return;
            }
        }
    }

    public static void Shutdown()
    {
        foreach ((string name, LoadedLibrary entry) in s_libraries)
        {
            if (entry.ReferenceCount > 0)
            {
                Log.Warning($"AlchemyLibraries.Shutdown: {name} has {entry.ReferenceCount} dangling references.");
            }
        }

        s_libraries.Clear();
    }

    public class LoadedLibrary
    {
        public int ReferenceCount;
        public int Id;
    }

    internal static readonly Dictionary<string, LoadedLibrary> s_libraries = new(StringComparer.OrdinalIgnoreCase);
    internal static int s_nextId = 1;
}
