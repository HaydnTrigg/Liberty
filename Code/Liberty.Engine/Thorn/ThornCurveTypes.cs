using System;
using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public static class ThornCurveTypes
{
    public static readonly Dictionary<string, Func<ParameterCurve>> Types = new(StringComparer.Ordinal)
    {
        ["FreeFormPCurve"] = () => new FreeFormCurve(),
        ["CatmullRomPCurve"] = () => new CatmullRomCurve(),
    };

    public static ParameterCurve? Create(string? name) => name != null && Types.TryGetValue(name, out Func<ParameterCurve>? make) ? make() : null;
}
