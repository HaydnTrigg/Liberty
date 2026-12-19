using System;
using System.Collections.Generic;
using Liberty.Client.Flight;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Common;

public static class ModelLoader
{
    public static EngineInstance? LoadInstance(string? file, ModelAnimations? animations, IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, List<ModelLibraries?>? loaded) =>
        LoadInstance(file, animations, libraries, loaded, out _);

    public static EngineInstance? LoadInstance(string? file, ModelAnimations? animations, IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, List<ModelLibraries?>? loaded, out EngineArchetype? archetype)
    {
        EngineInstance? instance = null;
        archetype = null;
        if (EngineHost.Engine.FindArchetype(PartName.FromName(file)) is { } existing)
        {
            archetype = existing.Archetype;

            instance = EngineHost.Engine.CreateInstance(existing.Archetype, null);
            existing.Dispose();
            if (animations != null)
            {
                using UtfArchive? scripts = DataFiles.OpenArchive(file);
                animations.SetScripts(EngineHost.Engine.Animation.LoadScriptSet(Require(scripts).Root));
            }

            return instance;
        }

        using UtfArchive? archive = DataFiles.OpenArchive(file);
        if (archive == null)
        {
            Log.Warning($"file ({file}) does not exist.");
            return instance;
        }

        ModelLibraries? fileLibraries = ModelLibraryRegister.LoadFrom(archive.Root, file, true, -1);
        ModelLibraries?[] listLibraries = new ModelLibraries?[5];
        int count = ModelLibraryRegister.LoadList(libraries, listLibraries, 5);

        bool archetypeLoaded = Archetype.Load(file, archive.Root, out ArchetypeLease? loadedArchetype);
        if (!archetypeLoaded)
        {
            Log.Warning($"couldnt load archetype ({file}) .");
        }
        else
        {
            archetype = loadedArchetype?.Archetype;

            instance = EngineHost.Engine.CreateInstance(loadedArchetype?.Archetype, null);
            loadedArchetype?.Dispose();
            animations?.SetScripts(EngineHost.Engine.Animation.LoadScriptSet(archive.Root));
        }

        if (archetypeLoaded && loaded != null)
        {
            loaded.Add(fileLibraries);
            for (int libraryIndex = 0; libraryIndex < count; libraryIndex++)
            {
                loaded.Add(listLibraries[libraryIndex]);
            }
        }
        else
        {
            ModelLibraryRegister.Release(ref fileLibraries);
            for (int libraryIndex = 0; libraryIndex < count; libraryIndex++)
            {
                ModelLibraryRegister.Release(ref listLibraries[libraryIndex]);
            }
        }

        return instance;
    }

    public static TextureSet LoadTextureLibrary(string? file)
    {
        using UtfArchive? archive = DataFiles.OpenArchive(file);
        return RenderHost.Textures.LoadLibrary(archive?.Root);
    }

    public static MaterialSet LoadMaterialLibrary(string? file)
    {
        using UtfArchive? archive = DataFiles.OpenArchive(file);
        MaterialSet library = RenderHost.Materials.LoadLibrary(archive?.Root);
        RenderHost.Materials.VerifyLibrary(library);
        RenderHost.Materials.UpdateLibrary(library, 0.0f);
        return library;
    }
}
