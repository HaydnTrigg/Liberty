
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.ALELib_cpp;

public static partial class ALELib
{
    public static int Load(in UniqueCacheString file)
    {
        if (file.value.Length == 0)
        {
            return -1;
        }

        if (libs.TryGetValue(file.value, out ALELibEntry? loaded))
        {
            ++loaded.refs;
            return loaded.id;
        }

        if (RenderHost.Alchemy == null)
        {
            return -1;
        }

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) != global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                GameLog.Error($"Lancer/cmn/ALELib.cpp(64) : *** ERROR: Failed to load {(string)file}.");
                return -1;
            }

            RenderHost.Alchemy.Nodes.Read(fs);
            RenderHost.Alchemy!.Runtime.EffectLibrary!.Read(fs);

            int id = nextID++;
            libs.Add(file.value, new ALELibEntry { refs = 1, id = id });
            return id;
        }
        finally
        {
            fs?.Release();
        }
    }

    public static void Release(int id)
    {
        if (id == -1)
        {
            return;
        }

        foreach ((string name, ALELibEntry entry) in libs)
        {
            if (entry.id == id)
            {
                int refs = --entry.refs;
                if (refs < 0)
                {
                    GameLog.Error($"Lancer/cmn/ALELib.cpp(90) : *** ERROR: {name} ref count < 0!");
                }
                return;
            }
        }
    }

    public static void Shutdown()
    {
        foreach ((string name, ALELibEntry entry) in libs)
        {
            if (entry.refs > 0)
            {
                GameLog.Warning($"Lancer/cmn/ALELib.cpp(106) : *** WARNING: ALELib::Shutdown(): {name} has {entry.refs} dangling refs.");
            }
        }

        libs.Clear();
    }
}

internal static partial class ALELib_cpp
{
    public partial class ALELibEntry
    {
        public int refs;
        public int id;
    }

    internal static Dictionary<string, ALELibEntry> libs = new(StringComparer.OrdinalIgnoreCase);
    internal static int nextID = 1;
}
