using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files;
using Liberty.Files.Utf;

namespace Liberty.Client.Interface;

public class ModelCache
{
    public void Add(ArchetypeLease? archetype)
    {
        foreach (var entry in Entries)
        {
            if (entry.Equal(archetype?.Archetype))
                return;
        }
        Entries.Add(new ModelCacheEntry(archetype));
    }

    public readonly List<ModelCacheEntry> Entries = [];

    public static readonly ModelCache Instance = new();

    public void Release()
    {
        foreach (var entry in Entries)
        {
            entry.Archetype?.Dispose();
            entry.Archetype = null;
            ModelLibraryRegister.Release(ref entry.ModelMaterials);
        }
        Entries.Clear();
    }

    public void Load(string? file)
    {
        ArchetypeLease? archetype = EngineHost.Engine.FindArchetype(PartName.FromName(file));
        if (archetype != null)
        {
            foreach (var entry in Entries)
            {
                if (entry.Equal(archetype.Archetype))
                {
                    archetype.Dispose();
                    return;
                }
            }
            Entries.Add(new ModelCacheEntry(archetype));
            return;
        }

        using UtfArchive? archive = DataFolder.OpenArchive(file);
        if (archive == null)
            return;

        ModelLibraries? modelMaterials = ModelLibraryRegister.LoadFrom(archive.Root, file, true, -1);
        ScriptSet? scripts = null;
        if (!Archetype.Load(file, archive.Root, out archetype, ref scripts))
            return;

        Add(archetype);
        foreach (var entry in Entries)
        {
            if (entry.Equal(archetype?.Archetype))
            {
                entry.ModelMaterials = modelMaterials;
            }
        }
    }
}
