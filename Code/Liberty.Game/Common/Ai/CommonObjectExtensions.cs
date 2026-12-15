using System;

namespace Liberty.Game.Common.Ai;

public static class CommonObjectExtensions
{
    public static T RequireCommonObject<T>(this ReadOnlySpaceObject spaceObject) where T : GameObject =>
        spaceObject.GetCommonObject() as T ?? throw new InvalidOperationException($"The space object has no {typeof(T).Name}.");
}
