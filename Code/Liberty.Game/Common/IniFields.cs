using System;
using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public sealed class IniFields<T> : Dictionary<string, Action<T, IniReader>>
{
    public IniFields() : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    public IniFields(IniFields<T> inherited) : base(inherited, StringComparer.OrdinalIgnoreCase)
    {
    }

    public bool Read(IniReader ini, T target)
    {
        if (!TryGetValue(ini.Name, out Action<T, IniReader>? read))
        {
            return false;
        }
        read(target, ini);
        return true;
    }
}
