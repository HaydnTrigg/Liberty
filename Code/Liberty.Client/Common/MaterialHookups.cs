using Liberty.Engine.Scene;

namespace Liberty.Client.Common;

public static class MaterialHookups
{
    public static void HookUpArchetype(EngineArchetype? archetype)
    {
        if (archetype is { IsCompound: true })
        {
            foreach (ArchetypePart part in archetype.Parts)
            {
                HookUpArchetypeLods(part.Archetype);
            }
        }
        else
        {
            HookUpArchetypeLods(archetype);
        }
    }

    public static void HookUpInstance(EngineInstance? instance)
    {
        HookUpInstanceLods(instance);
        if (instance == null)
        {
            return;
        }
        foreach (EngineInstance child in instance.Children)
        {
            HookUpInstanceLods(child);
        }
    }

    internal static void HookUpArchetypeLods(EngineArchetype? archetype)
    {
        int count = RenderHost.Renderer.LodCount(archetype);
        for (int level = 0; level < count; level++)
        {
            RenderHost.Renderer.SetArchetypeLod(archetype, count - level - 1);
            RenderHost.Renderer.Part(archetype)?.HookUp();
        }
    }

    internal static void HookUpInstanceLods(EngineInstance? instance)
    {
        int count = RenderHost.Renderer.LodCount(instance);
        for (int level = 0; level < count; level++)
        {
            RenderHost.Renderer.SetInstanceLod(instance, count - level - 1);
            RenderHost.Renderer.HookUp(instance);
        }
    }
}
