using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Common;

public static class InstanceLods
{
    public static void Force(EngineInstance? instance, int lod, List<(EngineInstance Part, int Level)>? saved)
    {
        if (instance == null)
        {
            return;
        }
        ForceOne(instance, lod, 0, saved);
        foreach (EngineInstance child in instance.Descendants)
        {
            ForceOne(child, lod, 1, saved);
        }
    }

    public static void Restore(List<(EngineInstance Part, int Level)> saved)
    {
        foreach ((EngineInstance part, int level) in saved)
        {
            int last = LastLod(part);
            RenderHost.Renderer.SetInstanceLod(part, level > last ? last : level);
        }
    }

    private static void ForceOne(EngineInstance instance, int lod, int extraLevels, List<(EngineInstance Part, int Level)>? saved)
    {
        if (saved != null && RenderHost.Renderer.InstanceLod(instance) is int current and not RenderManager.NoLevel)
        {
            saved.Add((instance, current));
        }
        int last = LastLod(instance);
        RenderHost.Renderer.SetInstanceLod(instance, lod > last + extraLevels ? last + extraLevels : lod);
    }

    private static int LastLod(EngineInstance instance) => int.Max(RenderHost.Renderer.LodCount(instance) - 1, 0);
}
