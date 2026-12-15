using System;
using System.Collections.Generic;
using System.Linq;

using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public static class CompoundInstances
{
    public static IEnumerable<int> SelfAndParts(int instance)
    {
        yield return instance;
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, SceneEngine.InvalidIndex, recurse: false);
            child != SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(instance, child, recurse: false))
        {
            foreach (int part in SelfAndParts(child))
            {
                yield return part;
            }
        }
    }

    public static void Collect(int instance, ref int count, ref int[] list)
    {
        list = [.. SelfAndParts(instance)];
        count = list.Length;
    }

    public static int FindFirstName(int instance, string? name) =>
        SelfAndParts(instance).FirstOrDefault(
            part => string.Equals(EngineHost.Engine.GetInstancePartName(part).Name ?? "", name, StringComparison.OrdinalIgnoreCase),
            SceneEngine.InvalidIndex);
}
