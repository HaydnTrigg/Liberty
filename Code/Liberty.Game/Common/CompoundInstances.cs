using System;
using System.Collections.Generic;
using System.Linq;

using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public static class CompoundInstances
{
    public static IEnumerable<EngineInstance> SelfAndParts(EngineInstance instance)
    {
        yield return instance;
        foreach (EngineInstance part in instance.Descendants)
        {
            yield return part;
        }
    }

    public static void Collect(EngineInstance instance, ref int count, ref EngineInstance[] list)
    {
        list = [.. SelfAndParts(instance)];
        count = list.Length;
    }

    public static EngineInstance? FindFirstName(EngineInstance instance, string? name) =>
        SelfAndParts(instance).FirstOrDefault(part => string.Equals(part.PartName.Name ?? "", name, StringComparison.OrdinalIgnoreCase));
}
