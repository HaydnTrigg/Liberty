using System;
using Liberty.Files.Ini;

namespace Liberty.Client.Interface;

public class Key
{
    public Key()
    {
    }

    public Key(VirtualKey key, KeyModifiers modifiers)
    {
        this.Code = key;
        this.Modifiers = modifiers;
    }

    public bool Equal(Key other) => Code == other.Code && Modifiers == other.Modifiers;

    public VirtualKey Code;

    public KeyModifiers Modifiers;

    public void CopyFrom(Key other)
    {
        Code = other.Code;
        Modifiers = other.Modifiers;
    }

    public bool Read(IniFileReader reader)
    {
        Code = VirtualKey.None;
        Modifiers = default;

        string? value = reader.GetValueString(0);
        if (value.StartsWith('"'))
        {
            Code = value.Length > 1 ? (VirtualKey)(sbyte)value[1] : VirtualKey.None;
        }
        else if (value.StartsWith('0'))
        {
            Code = (VirtualKey)unchecked((int)Numbers.ParseClampedHexadecimal(value, allowSign: false));
        }
        else
        {
            VirtualKey code = (VirtualKey)Numbers.ParseClampedInt(value);
            if (code < KeyMap.KeyWheel || (int)code >= 256)
            {
                Log.Error($"invalid KeyMap key value ({value})");
                return false;
            }
            Code = code;
        }

        for (int valueIndex = 1; !reader.IsValueEmpty((uint)valueIndex); valueIndex++)
        {
            value = reader.GetValueString((uint)valueIndex);
            if (value.Length == 0)
            {
                break;
            }
            if (value.StartsWith("shift", StringComparison.OrdinalIgnoreCase))
            {
                Modifiers.Shift = true;
            }
            else if (value.StartsWith("control", StringComparison.OrdinalIgnoreCase))
            {
                Modifiers.Control = true;
            }
            else if (value.StartsWith("alt", StringComparison.OrdinalIgnoreCase))
            {
                Modifiers.Alt = true;
            }
            else
            {
                return false;
            }
        }
        return true;
    }
}
