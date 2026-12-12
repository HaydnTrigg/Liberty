using System.Collections.Generic;

namespace Liberty.Client.Common;

public static class InstanceLods
{
    public static void Force(int instance, int lod, Dictionary<int, int>? saved)
    {
        int maxLod = 0;

        if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            maxLod = ForceOne(instance, lod, 0, saved);

            for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
                child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                int last = ForceOne(child, lod, 1, saved);
                if (last > maxLod)
                {
                    maxLod = last;
                }
            }
        }
    }

    public static void Restore(Dictionary<int, int> saved)
    {
        foreach ((int part, int level) in saved)
        {
            int count = 0;
            RenderHost.Renderer.GetInstanceLodCount(part, out count);
            int last = count > 0 ? count - 1 : 0;
            RenderHost.Renderer.SetInstanceLod(part, level > last ? last : level);
        }
    }

    internal static int ForceOne(int instance, int lod, int extraLevels, Dictionary<int, int>? saved)
    {
        int current;
        if (saved != null && RenderHost.Renderer.GetInstanceLod(instance, out current))
        {
            saved[instance] = current;
        }

        int count = 0;
        RenderHost.Renderer.GetInstanceLodCount(instance, out count);
        int last = count > 0 ? count - 1 : 0;
        RenderHost.Renderer.SetInstanceLod(instance, lod > last + extraLevels ? last + extraLevels : lod);
        return last;
    }
}
