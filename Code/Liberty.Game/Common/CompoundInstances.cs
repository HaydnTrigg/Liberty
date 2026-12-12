using System;

namespace Liberty.Game.Common;

public static class CompoundInstances
{
    public static void ForEach(int instance, global::System.Action<int, object?>? callback, object? context)
    {
        callback!(instance, context);
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            ForEach(child, callback, context);
        }
    }

    public static int Count(int instance)
    {
        int count = 0;
        CompoundInstances.ForEach(instance, (_, _) => { ++count; }, null);
        return count;
    }

    public static void Collect(int instance, ref int count, ref int[] list)
    {
        count = CompoundInstances.Count(instance);
        list = new int[count];
        int[] array = list;
        int next = 0;
        CompoundInstances.ForEach(instance, (instance, _) => { array[next++] = instance; }, null);
    }

    public static int FindFirstName(int instance, string? name)
    {
        NameSearch search = new() { Name = name, Found = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex };
        CompoundInstances.ForEach(instance, FindPartName, search);
        return search.Found;
    }

    internal class NameSearch
    {
        public string? Name;
        public int Found;
    }

    internal static void FindPartName(int instance, object? context)
    {
        CompoundInstances.NameSearch search = (CompoundInstances.NameSearch)context!;
        if (search.Found != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }
        string? part = EngineHost.Engine.GetInstancePartName(instance).Name;
        if (part == null)
        {
            part = "";
        }
        if (string.Equals(part, search.Name, StringComparison.OrdinalIgnoreCase))
        {
            search.Found = instance;
        }
    }
}
