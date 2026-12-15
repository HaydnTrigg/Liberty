using System;

namespace Liberty.Client.Common;

internal static class Required
{
    public static T Require<T>(T? thing) where T : class =>
        thing ?? throw new InvalidOperationException($"There is no {typeof(T).Name} where one is needed.");
}
