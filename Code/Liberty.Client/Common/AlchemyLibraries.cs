using System;
using System.Collections.Generic;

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

        if (RenderHost.Alchemy == null)
        {
            return -1;
        }

        global::Liberty.Files.FileSystems.FileSystem? libraryFile = null;
        try
        {
            var description = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(description, out libraryFile) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                GameLog.Error($"Failed to load {(string)file}.");
                return -1;
            }

            RenderHost.Alchemy.Nodes.Read(libraryFile);
            RenderHost.RequiredAlchemy.Runtime.EffectLibrary.Read(libraryFile);

            int id = s_nextId++;
            s_libraries.Add(file.Value, new LoadedLibrary { ReferenceCount = 1, Id = id });
            return id;
        }
        finally
        {
            libraryFile?.Release();
        }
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
                    GameLog.Error($"{name} ref count < 0!");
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
                GameLog.Warning($"AlchemyLibraries.Shutdown: {name} has {entry.ReferenceCount} dangling references.");
            }
        }

        s_libraries.Clear();
    }

    public class LoadedLibrary
    {
        public int ReferenceCount;
        public int Id;
    }

    internal static Dictionary<string, LoadedLibrary> s_libraries = new(StringComparer.OrdinalIgnoreCase);
    internal static int s_nextId = 1;
}
