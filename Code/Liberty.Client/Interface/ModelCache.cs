using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class ModelCache
{
    public void Add(int archetype)
    {
        foreach (var entry in Entries)
        {
            if (entry.Equal(archetype))
                return;
        }
        Entries.Add(new ModelCacheEntry(archetype));
    }

    public List<ModelCacheEntry> Entries = [];

    public static ModelCache Instance = new();

    public void Release()
    {
        foreach (var entry in Entries)
        {
            if (entry.Archetype != -1)
            {
                EngineHost.Engine.ReleaseArchetype(entry.Archetype);
                entry.Archetype = -1;
            }
            ModelLibraryRegister.Release(ref entry.ModelMaterials);
        }
        Entries.Clear();
    }

    public void Load(string? file)
    {
        int archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.FromName(file));
        if (archetype != -1)
        {
            foreach (var entry in Entries)
            {
                if (entry.Equal(archetype))
                {
                    EngineHost.Engine.ReleaseArchetype(archetype);
                    return;
                }
            }
            Entries.Add(new ModelCacheEntry(archetype));
            return;
        }

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        try
        {
            var openDescription = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(openDescription, out fileSystem) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
                return;

            ModelLibraries? modelMaterials = ModelLibraryRegister.LoadFrom(fileSystem, file, true, -1);
            int loaded = -1;
            global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = null;
            if (!Archetype.Load(Require(fileSystem), ref loaded, ref scripts))
                return;
            archetype = loaded;

            Add(archetype);
            foreach (var entry in Entries)
            {
                if (entry.Equal(archetype))
                {
                    entry.ModelMaterials = modelMaterials;
                }
            }
        }
        finally
        {
            fileSystem?.Release();
        }
    }
}
