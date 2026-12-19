using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Platform;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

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
            using UtfArchive? archive = DataFolder.OpenArchive(file);
            if (archive == null)
            {
                Log.Error($"DATA: ModelLibraryRegister.Load could not load {file}.");
                Remove(entry);
                return null;
            }
            if (!LoadLibraries(entry, archive.Root, maxTextureSize))
            {
                Remove(entry);
                return null;
            }
        }

        if (activate)
        {
            entry.Activate();
        }
        return entry;
    }

    public static ModelLibraries? LoadFrom(UtfEntry root, string? file, bool activate, int maxTextureSize)
    {
        if (Add(file, out ModelLibraries entry) && !LoadLibraries(entry, root, maxTextureSize))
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

    public static int LoadList(IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, Span<ModelLibraries?> loaded, uint maxCount)
    {
        int count = 0;
        if (libraries != null)
        {
            if ((uint)libraries.Count() > maxCount)
            {
                Log.Error("too many material files passed to the material loader");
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
        RenderHost.Textures.Update(seconds);
        RenderHost.Animations.Update(seconds);
    }

    internal static readonly object s_lock = new();

    internal static readonly SortedDictionary<uint, ModelLibraries> s_entries = [];

    internal static bool Add(string? file, out ModelLibraries entry)
    {
        lock (s_lock)
        {
            ArgumentNullException.ThrowIfNull(file);
            uint id = DacomCrc.Compute(file);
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

    internal static bool LoadLibraries(ModelLibraries entry, UtfEntry root, int maxTextureSize)
    {
        bool textures = entry.LoadTextures(root, maxTextureSize);
        bool materials = false;
        if (RenderHost.Started)
        {
            entry.Materials = RenderHost.Materials.LoadLibrary(root);
            materials = entry.Materials != MaterialSet.None;
        }
        if (RenderHost.Started)
        {
            entry.Animations = RenderHost.Animations.LoadLibrary(root);
        }
        if (RenderHost.Started)
        {
            entry.Meshes = RenderHost.Meshes.LoadLibrary(root);
        }
        return textures || materials || entry.Meshes != VMeshSet.None || entry.Animations != null;
    }
}
