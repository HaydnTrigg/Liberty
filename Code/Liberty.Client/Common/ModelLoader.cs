using System;
using System.Collections.Generic;
using Liberty.Client.Flight;

namespace Liberty.Client.Common;

public static class ModelLoader
{
    public static int LoadInstance(string? file, ModelAnimations? animations, IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, List<ModelLibraries?>? loaded)
    {
        int archetype = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        return LoadInstance(file, animations, libraries, loaded, ref archetype);
    }

    public static int LoadInstance(string? file, ModelAnimations? animations, IEnumerable<ArchetypeClient.MaterialLibraryFile>? libraries, List<ModelLibraries?>? loaded, ref int archetype)
    {
        int instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        int existing = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.FromName(file));
        if (existing != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            archetype = existing;

            instance = EngineHost.Engine.CreateInstance(existing, null);
            EngineHost.Engine.ReleaseArchetype(existing);
            if (animations != null)
            {
                global::Liberty.Files.FileSystems.FileSystem? scriptFileSystem = null;
                DataFiles.CreateFileSystem(file, ref scriptFileSystem, null);
                animations.SetScripts(EngineHost.Animation.CreateScriptSetArchetype(Require(scriptFileSystem)));
                DataFiles.ReleaseFileSystem(ref scriptFileSystem);
            }

            return instance;
        }

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        DataFiles.CreateFileSystem(file, ref fileSystem, null);
        if (fileSystem == null)
        {
            GameLog.Warning($"file ({file}) does not exist.");
            return instance;
        }

        ModelLibraries? fileLibraries = ModelLibraryRegister.LoadFrom(fileSystem, file, true, -1);
        ModelLibraries?[] listLibraries = new ModelLibraries?[5];
        int count = ModelLibraryRegister.LoadList(libraries, listLibraries, 5);

        int loadedArchetype = 0;
        bool archetypeLoaded = Archetype.Load(fileSystem, ref loadedArchetype);
        if (!archetypeLoaded)
        {
            GameLog.Warning($"couldnt load archetype ({file}) .");
        }
        else
        {
            archetype = loadedArchetype;

            instance = EngineHost.Engine.CreateInstance(loadedArchetype, null);
            EngineHost.Engine.ReleaseArchetype(loadedArchetype);
            if (animations != null)
            {
                animations.SetScripts(EngineHost.Animation.CreateScriptSetArchetype(fileSystem));
            }
        }

        DataFiles.ReleaseFileSystem(ref fileSystem);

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

    public static int LoadTextureLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        uint library = unchecked((uint)-1);
        DataFiles.CreateFileSystem(file, ref fileSystem, "UTF");
        RenderHost.Textures.LoadLibrary(fileSystem, out library);
        DataFiles.ReleaseFileSystem(ref fileSystem);
        return (int)library;
    }

    public static void ReleaseTextureLibrary(int library)
    {
        RenderHost.Textures.FreeLibrary((uint)library);
    }

    public static int LoadMaterialLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        uint library = unchecked((uint)-1);
        DataFiles.CreateFileSystem(file, ref fileSystem, null);
        RenderHost.Batcher.LoadLibrary(fileSystem, out library);
        RenderHost.Batcher.VerifyLibrary(library, 0, 1.0f);
        RenderHost.Batcher.UpdateLibrary(library, 0.0f);
        DataFiles.ReleaseFileSystem(ref fileSystem);
        return (int)library;
    }
}
