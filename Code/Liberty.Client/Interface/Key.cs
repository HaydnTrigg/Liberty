using System;

namespace Liberty.Client.Interface;

public class Key
{
    public Key()
    {
        Code = 0;
        Modifiers = default;
    }

    public Key(int key, KeyModifiers modifiers)
    {
        this.Code = key;
        this.Modifiers = modifiers;
    }

    public bool Equal(Key other)
    {
        return Code == other.Code && Modifiers == other.Modifiers;
    }

    public int Code;

    public KeyModifiers Modifiers;

    public void CopyFrom(Key other)
    {
        Code = other.Code;
        Modifiers = other.Modifiers;
    }

    public bool Read(IniFileReader reader)
    {
        Code = 0;
        Modifiers = default;

        string? value = reader.GetValueString(0);
        if (value.StartsWith('"'))
        {
            Code = value.Length > 1 ? (sbyte)value[1] : 0;
        }
        else if (value.StartsWith('0'))
        {
            Code = unchecked((int)LeadingNumber.Hexadecimal(value));
        }
        else
        {
            int code = LeadingNumber.Integer(value);
            if (code < KeyMap.KeyWheel || code >= 256)
            {
                GameLog.Error($"invalid KeyMap key value ({value})");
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
