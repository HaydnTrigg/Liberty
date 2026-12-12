using System;
using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public static class ThornPathTypes
{
    public const string SplinePathName = "CV_CRSplinePath";

    public static readonly Dictionary<string, Func<SplinePath>> Types = new(StringComparer.Ordinal)
    {
        ["CV_CROrientationSplinePath"] = () => new OrientationSplinePath(),
        [SplinePathName] = () => new SplinePath(),
    };

    public static SplinePath? Create(string? name) => name != null && Types.TryGetValue(name, out Func<SplinePath>? make) ? make() : null;
}
