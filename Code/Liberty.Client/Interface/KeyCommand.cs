using System;
using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class KeyCommand
{
    public KeyCommand()
    {
        Id = UserCommand.None;
        IdsName = StringId.None;
        IdsInfo = StringId.None;
    }

    public bool IsValid()
    {
        return Id != UserCommand.None;
    }

    public UserCommand Id;

    public StringId IdsName;

    public StringId IdsInfo;

    public bool OnKeyDown = true;

    public bool OnKeyUp;

    public bool OnRepeat;

    public bool IgnoresModifiers;

    public List<Key> Keys = [];

    public bool Match(Key key, KeyMapState @event)
    {
        if (!(@event.Down ? OnKeyDown : OnKeyUp))
        {
            return false;
        }
        if (@event.Repeat && !OnRepeat)
        {
            return false;
        }
        if (IgnoresModifiers)
        {
            return true;
        }
        return key.Modifiers == @event.Modifiers;
    }

    public bool Read(IniFileReader reader)
    {
        Id = UserCommand.None;
        while (reader.ReadValue())
        {
            if (reader.IsValue("nickname"))
            {
                Id = KeyMap.FindEvent(reader.GetValueString());
                if (Id == UserCommand.None)
                {
                    return false;
                }
            }
            else if (reader.IsValue("ids_name"))
            {
                IdsName = (StringId)FloatToInt(reader.GetValueFloat(0));
            }
            else if (reader.IsValue("ids_info"))
            {
                IdsInfo = (StringId)FloatToInt(reader.GetValueFloat(0));
            }
            else if (reader.IsValue("state"))
            {
                OnKeyDown = OnKeyUp = OnRepeat = IgnoresModifiers = false;
                for (int valueIndex = 0; !reader.IsValueEmpty((uint)valueIndex); valueIndex++)
                {
                    string? value = reader.GetValueString((uint)valueIndex);
                    if (string.Equals(value, "keydown", StringComparison.OrdinalIgnoreCase))
                    {
                        OnKeyDown = true;
                    }
                    else if (string.Equals(value, "keyup", StringComparison.OrdinalIgnoreCase))
                    {
                        OnKeyUp = true;
                    }
                    else if (string.Equals(value, "repeat", StringComparison.OrdinalIgnoreCase))
                    {
                        OnRepeat = true;
                    }
                    else if (string.Equals(value, "shift_ignore", StringComparison.OrdinalIgnoreCase))
                    {
                        IgnoresModifiers = true;
                    }
                }
                if (!(OnKeyDown || OnKeyUp || OnRepeat || IgnoresModifiers))
                {
                    OnKeyDown = true;
                }
            }
            else if (reader.IsValue("key"))
            {
                Key key = new();
                if (key.Read(reader))
                {
                    Keys.Add(key);
                }
            }
        }
        return IsValid();
    }
}
