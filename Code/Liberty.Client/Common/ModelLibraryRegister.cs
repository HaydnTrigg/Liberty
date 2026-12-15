using System;
using System.Collections.Generic;
using System.Linq;

namespace Liberty.Client.Common;

public static class ModelLibraryRegister
{
    public static ModelLibraries? Load(string? file, bool activate, int maxTextureSize)
    {
        if (file == null || file.Length == 0)
        {
            return null;
        }

        if (Add(file, out ModelLibraries entry))
        {
            var description = new global::Liberty.Files.FileSystems.OpenDescription(file);
            global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
            try
            {
                if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(description, out fileSystem) < global::Liberty.Files.FileSystems.GeneralResult.Ok)
                {
                    GameLog.Error($"DATA: ModelLibraryRegister.Load could not load {file}.");
                    Remove(entry);
                    return null;
                }
                else if (!LoadLibraries(entry, fileSystem, maxTextureSize))
                {
                    Remove(entry);
                    return null;
                }
            }
            finally
            {
                fileSystem?.Release();
            }
        }

        if (activate)
        {
            entry.Activate();
        }
        return entry;
    }

    public static ModelLibraries? LoadFrom(global::Liberty.Files.FileSystems.FileSystem? fileSystem, string? file, bool activate, int maxTextureSize)
    {
        if (Add(file, out ModelLibraries entry) && !LoadLibraries(entry, fileSystem, maxTextureSize))
        {
            Remove(entry);
            return null;
        }

        if (activate)
        {
            entry.Activate();
        }
        return entry;
    }

    public static int LoadList(IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, global::System.Span<ModelLibraries?> loaded, uint maxCount)
    {
        int count = 0;
        if (libraries != null)
        {
            if ((uint)libraries.Count() > maxCount)
            {
                GameLog.Error("too many material files passed to the material loader");
            }

            foreach (var library in libraries)
            {
                if (count >= (int)maxCount)
                {
                    break;
                }
                loaded[count] = Load(library.File, true, library.Id);
                count++;
            }
        }
        return count;
    }

    public static void Activate(ModelLibraries? library)
    {
        if (library == null)
        {
            return;
        }

        lock (s_lock)
        {
            library.Activate();
            return;
        }
    }

    public static void Release(ref ModelLibraries? library)
    {
        int referencesLeft = -1;
        if (library != null)
        {
            lock (s_lock)
            {
                ModelLibraries entry = library;
                referencesLeft = entry.Release();
                if (referencesLeft <= 0)
                {
                    s_entries.Remove(entry.Id);
                }
            }
        }
        library = null;
    }

    public static void ReleaseAll()
    {
        lock (s_lock)
        {
            foreach (ModelLibraries entry in s_entries.Values)
            {
                entry.Unload();
            }
            s_entries.Clear();
        }
    }

    public static void Update(float seconds)
    {
        RenderHost.Textures.Update(0, seconds);
        RenderHost.Animations.Update(seconds);
    }

    internal static readonly object s_lock = new();

    internal static SortedDictionary<uint, ModelLibraries> s_entries = [];

    internal static bool Add(string? file, out ModelLibraries entry)
    {
        lock (s_lock)
        {
            ArgumentNullException.ThrowIfNull(file);
            uint id = global::Liberty.Engine.Components.DacomCrc.Compute(file);
            if (s_entries.TryGetValue(id, out ModelLibraries? existing))
            {
                entry = existing;
                entry.ReferenceCount++;
                return false;
            }
            entry = new ModelLibraries(id);
            s_entries.Add(id, entry);
            return true;
        }
    }

    internal static void Remove(ModelLibraries entry)
    {
        lock (s_lock)
        {
            s_entries.Remove(entry.Id);
        }
    }

    internal static bool LoadLibraries(ModelLibraries entry, global::Liberty.Files.FileSystems.FileSystem? fileSystem, int maxTextureSize)
    {
        bool textures = entry.LoadTextures(fileSystem, maxTextureSize);
        bool materials = false;
        if (RenderHost.Started)
        {
            materials = RenderHost.Batcher.LoadLibrary(fileSystem, out entry.Materials);
        }
        if (RenderHost.Started)
        {
            entry.Animations = RenderHost.Animations.LoadLibrary(fileSystem);
        }
        if (RenderHost.Started)
        {
            entry.Meshes = RenderHost.Meshes.LoadLibrary(fileSystem, -1);
        }
        return textures || materials || entry.Meshes != null || entry.Animations != null;
    }
}
