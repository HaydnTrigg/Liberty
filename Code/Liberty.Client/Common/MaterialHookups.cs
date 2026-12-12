namespace Liberty.Client.Common;

public static class MaterialHookups
{
    public static void HookUp(global::System.Func<object?> query)
    {
        global::Liberty.Rendering.Meshes.IMaterialHookUp? hookup = query() as global::Liberty.Rendering.Meshes.IMaterialHookUp;
        if (hookup != null)
        {
            hookup.HookUp();
        }
    }

    public static void HookUpArchetype(int archetype)
    {
        if (EngineHost.Engine.IsArchetypeCompound(archetype))
        {
            EngineHost.Engine.EnumerateArchetypeParts(archetype, (parent, part) => HookUpPart(part));
        }
        else
        {
            HookUpArchetypeLods(archetype);
        }
    }

    public static void HookUpInstance(int instance)
    {
        HookUpInstanceLods(instance);
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            HookUpInstanceLods(child);
        }
    }

    internal static void HookUpArchetypeLods(int archetype)
    {
        int count = 0;
        RenderHost.Renderer.GetArchetypeLodCount(archetype, out count);
        for (int level = 0; level < count; level++)
        {
            RenderHost.Renderer.SetArchetypeLod(archetype, count - level - 1);
            MaterialHookups.HookUp(() =>
            {
                return RenderHost.Renderer.QueryArchetype(archetype, typeof(global::Liberty.Rendering.Meshes.IMaterialHookUp));
            });
        }
    }

    internal static bool HookUpPart(int part)
    {
        HookUpArchetypeLods(part);
        return true;
    }

    internal static void HookUpInstanceLods(int instance)
    {
        int count = 0;
        RenderHost.Renderer.GetInstanceLodCount(instance, out count);
        for (int level = 0; level < count; level++)
        {
            RenderHost.Renderer.SetInstanceLod(instance, count - level - 1);
            MaterialHookups.HookUp(() =>
            {
                return RenderHost.Renderer.QueryInstance(instance, typeof(global::Liberty.Rendering.Meshes.IMaterialHookUp));
            });
        }
    }
}
