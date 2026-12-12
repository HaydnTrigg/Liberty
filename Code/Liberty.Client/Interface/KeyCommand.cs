using System;
using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class KeyCommand
{
    public KeyCommand()
    {
        Id = UserCommand.None;
        IdsName = 0;
        IdsInfo = 0;
        State = KeyCommandStates.KeyDown;
    }

    public bool IsValid()
    {
        return Id != UserCommand.None;
    }

    public int Id;

    public int IdsName;

    public int IdsInfo;

    public KeyCommandStates State;

    public List<Key> Keys = [];

    public bool Match(Key key, KeyMapState @event)
    {
        if ((State & (@event.Down ? KeyCommandStates.KeyDown : KeyCommandStates.KeyUp)) == 0)
        {
            return false;
        }
        if (@event.Repeat && (State & KeyCommandStates.Repeat) == 0)
        {
            return false;
        }
        if ((State & KeyCommandStates.ShiftIgnore) != 0)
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
                IdsName = FloatToInt(reader.GetValueFloat(0));
            }
            else if (reader.IsValue("ids_info"))
            {
                IdsInfo = FloatToInt(reader.GetValueFloat(0));
            }
            else if (reader.IsValue("state"))
            {
                KeyCommandStates flags = KeyCommandStates.None;
                for (int valueIndex = 0; !reader.IsValueEmpty((uint)valueIndex); valueIndex++)
                {
                    string? value = reader.GetValueString((uint)valueIndex);
                    if (string.Equals(value, "keydown", StringComparison.OrdinalIgnoreCase))
                    {
                        flags |= KeyCommandStates.KeyDown;
                    }
                    else if (string.Equals(value, "keyup", StringComparison.OrdinalIgnoreCase))
                    {
                        flags |= KeyCommandStates.KeyUp;
                    }
                    else if (string.Equals(value, "repeat", StringComparison.OrdinalIgnoreCase))
                    {
                        flags |= KeyCommandStates.Repeat;
                    }
                    else if (string.Equals(value, "shift_ignore", StringComparison.OrdinalIgnoreCase))
                    {
                        flags |= KeyCommandStates.ShiftIgnore;
                    }
                }
                State = flags != KeyCommandStates.None ? flags : KeyCommandStates.KeyDown;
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
