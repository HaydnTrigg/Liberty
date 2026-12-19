using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public sealed class IniFields<T> : Dictionary<string, Action<T, IniFileReader>>
{
    public IniFields() : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    public IniFields(IniFields<T> inherited) : base(inherited, StringComparer.OrdinalIgnoreCase)
    {
    }

    public bool Read(IniFileReader ini, T target)
    {
        if (!TryGetValue(ini.GetValueName(), out Action<T, IniFileReader>? read))
        {
            return false;
        }
        read(target, ini);
        return true;
    }
}
