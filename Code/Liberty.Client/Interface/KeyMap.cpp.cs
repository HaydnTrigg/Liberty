
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Liberty.Client;
using static Liberty.Client.KeyMap_cpp;

public partial class KeySet
{
    public string name = "";
    public List<KeyCmd?> cmds = [];
}

public partial class EventRegistry
{
    public Dictionary<int, List<Event.Handler?>> handlers = [];
    public Event.Handler? currentHandler;
    public List<Event.Handler?> handlerStack = [];
    public List<Event.Handler?> cancelStack = [];
}

public static partial class Event
{
    public partial interface Handler
    {

        void add(int @event)
        {
            Dictionary<int, List<Event.Handler?>> handlers = Registry().handlers;
            if (!handlers.TryGetValue(@event, out List<Event.Handler?>? registered))
            {
                handlers[@event] = registered = [];
            }
            registered.Add(this);
        }

        void remove(int @event)
        {
            Dictionary<int, List<Event.Handler?>> handlers = Registry().handlers;
            if (handlers.TryGetValue(@event, out List<Event.Handler?>? registered) &&
                registered.RemoveAll(handler => handler == this) != 0 && registered.Count == 0)
            {
                handlers.Remove(@event);
            }
        }

        void remove_all()
        {
            Dictionary<int, List<Event.Handler?>> handlers = Registry().handlers;
            foreach ((int @event, List<Event.Handler?> registered) in handlers)
            {
                if (registered.RemoveAll(handler => handler == this) != 0 && registered.Count == 0)
                {
                    handlers.Remove(@event);
                }
            }
        }

        void remove_cancel()
        {
            Registry().cancelStack.RemoveAll(handler => handler == this);
        }

        void add_cancel()
        {
            remove_cancel();
            Registry().cancelStack.Add(this);
        }
    }
}

public partial class KeyCmd
{
    public bool match(Key key, KeyMapState @event)
    {
        if ((state & (@event.down ? KeyCommandStates.KeyDown : KeyCommandStates.KeyUp)) == 0)
        {
            return false;
        }
        if (@event.repeat && (state & KeyCommandStates.Repeat) == 0)
        {
            return false;
        }
        if ((state & KeyCommandStates.ShiftIgnore) != 0)
        {
            return true;
        }
        return key.modifiers == @event.modifiers;
    }

    public bool read(INI_Reader reader)
    {
        id = USER_NONE;
        while (reader.read_value())
        {
            if (reader.is_value("nickname"))
            {
                id = FindEvent(reader.get_value_string());
                if (id == USER_NONE)
                {
                    return false;
                }
            }
            else if (reader.is_value("ids_name"))
            {
                ids_name = FloatToInt(reader.get_value_float(0));
            }
            else if (reader.is_value("ids_info"))
            {
                ids_info = FloatToInt(reader.get_value_float(0));
            }
            else if (reader.is_value("state"))
            {
                KeyCommandStates flags = KeyCommandStates.None;
                for (int i = 0; !reader.is_value_empty((uint)i); i++)
                {
                    string? value = reader.get_value_string((uint)i);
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
                state = flags != KeyCommandStates.None ? flags : KeyCommandStates.KeyDown;
            }
            else if (reader.is_value("key"))
            {
                Key key = new();
                if (key.read(reader))
                {
                    keys.Add(key);
                }
            }
        }
        return is_valid();
    }
}

public partial class Key
{
    public bool read(INI_Reader reader)
    {
        key = 0;
        modifiers = 0;

        string? value = reader.get_value_string(0);
        if (value!.StartsWith('"'))
        {
            key = value.Length > 1 ? (sbyte)value[1] : 0;
        }
        else if (value.StartsWith('0'))
        {
            key = unchecked((int)LeadingNumber.Hexadecimal(value));
        }
        else
        {
            int code = LeadingNumber.Integer(value);
            if (code < KEY_WHEEL || code >= 256)
            {
                GameLog.Error($"Lancer/Interface/KeyMap.cpp(506) : *** ERROR: invalid KeyMap key value ({value})");
                return false;
            }
            key = code;
        }

        for (int i = 1; !reader.is_value_empty((uint)i); i++)
        {
            value = reader.get_value_string((uint)i);
            if (value!.Length == 0)
            {
                break;
            }
            if (value.StartsWith("shift", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= KeyModifiers.Shift;
            }
            else if (value.StartsWith("control", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= KeyModifiers.Control;
            }
            else if (value.StartsWith("alt", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= KeyModifiers.Alt;
            }
            else
            {
                return false;
            }
        }
        return true;
    }
}

public static partial class Globals
{
    public static string? KeyMap_GetDefaultPath()
    {
        return defaultFile;
    }

    public static string? KeyMap_GetUserPath()
    {
        if (userFile.Length == 0)
        {
            GetUserDataPath(ref userFile);
            userFile += "/UserKeyMap.ini";
        }
        return userFile;
    }

    public static KeyModifiers KeyMap_GetModifiers()
    {
        KeyModifiers modifiers = KeyModifiers.None;
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_SHIFT) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Shift;
        }
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_CONTROL) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Control;
        }
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_MENU) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Alt;
        }
        return modifiers;
    }

    public static KeyMapState? KeyMap_GetState()
    {
        return state;
    }

    public static bool KeyMap_SendEvent(int @event, bool keepState)
    {
        if (!keepState)
        {
            state.Zero();
            state.modifiers = KeyMap_GetModifiers();
            state.down = true;
        }
        return KeyMap_Dispatch(@event, 0);
    }

    public static uint KeyMap_LoadUser(string? name)
    {
        uint count = 0;
        string path = "";
        GetFileSysPath(ref path, name, null);

        INI_Reader reader = new INI_Reader();
        if (!reader.open(path))
        {
            return 0;
        }
        if (!ReadVersion(reader))
        {
            return 0;
        }

        foreach (KeyCmd cmd in keyCmds)
        {
            cmd.keys.Clear();
        }

        while (reader.read_header())
        {
            if (!reader.is_header("KeyCmd"))
            {
                continue;
            }

            KeyCmd? cmd = null;
            while (reader.read_value())
            {
                if (reader.is_value("nickname"))
                {
                    cmd = KeyMap_FindCmd(reader.get_value_string());
                }
                else if (reader.is_value("key") && cmd != null)
                {
                    Key key = new Key();
                    if (key.read(reader))
                    {
                        cmd.keys.Add(key);
                    }
                }
            }
            count++;
        }
        return count;
    }

    public static void KeyMap_SaveUser(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        StringBuilder text = new(PRODUCT_KEYMAP_HEADER);
        text.Append($"\n[{KEYMAP_VERSION}]\n");
        foreach (KeyCmd cmd in keyCmds)
        {
            if (cmd.keys.Count == 0 || cmd.id == USER_NONE)
            {
                continue;
            }

            text.Append("\n[KeyCmd]\n");
            text.Append($"nickname = {GetEventName((uint)cmd.id)}\n");
            foreach (Key key in cmd.keys)
            {
                text.Append(CultureInfo.InvariantCulture, $"key = {key.key}");
                if ((key.modifiers & KeyModifiers.Shift) != 0)
                {
                    text.Append(",SHIFT");
                }
                if ((key.modifiers & KeyModifiers.Control) != 0)
                {
                    text.Append(",CONTROL");
                }
                if ((key.modifiers & KeyModifiers.Alt) != 0)
                {
                    text.Append(",ALT");
                }
                text.Append('\n');
            }
        }
        try
        {
            File.WriteAllText(path, text.Replace("\n", "\r\n").ToString(), Encoding.Latin1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void KeyMap_ActivateMap(string? name)
    {
        KeySet? set = GetSet(name);
        if (set == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, "Invalid accelerator", "Error:", MB_OK);
            return;
        }

        if (activeSets.Contains(set))
        {
            return;
        }
        activeSets.AddFirst(set);
    }

    public static void KeyMap_DeactivateMap(string? name)
    {
        if (activeSets.Count == 0)
        {
            return;
        }

        KeySet? set = GetSet(name);
        if (set == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, "Invalid accelerator", "Error:", MB_OK);
            return;
        }

        activeSets.Remove(set);
    }

    public static bool KeyMap_MouseEvent(KeyMapState? @event)
    {
        int id = USER_NONE;
        switch (@event!.key)
        {
            case KEY_BUTTON0:
                id = USER_BUTTON0;
                break;
            case KEY_BUTTON1:
                id = USER_BUTTON1;
                break;
            case KEY_BUTTON2:
                id = USER_BUTTON2;
                break;
            case KEY_BUTTON3:
                id = USER_BUTTON3;
                break;
            case KEY_BUTTON4:
                id = USER_BUTTON4;
                break;
            case KEY_BUTTON5:
                id = USER_BUTTON5;
                break;
            case KEY_BUTTON6:
                id = USER_BUTTON6;
                break;
            case KEY_BUTTON7:
                id = USER_BUTTON7;
                break;
            case KEY_WHEEL:
                id = USER_WHEEL;
                break;
        }

        state.CopyFrom(@event);
        state.message = 0;
        state.wParam = 0;
        state.modifiers = KeyMap_GetModifiers();
        if (KeyMap_Dispatch(id, 2))
        {
            return true;
        }
        return DispatchKey(2);
    }

    public static bool KeyMap_KeyMessage(uint message, long wParam, long lParam)
    {
        int @event;
        state.repeat = false;
        switch (message)
        {
            case WM_KEYDOWN:
            case WM_SYSKEYDOWN:
                state.key = (int)wParam;
                state.repeat = (lParam & 0x40000000) != 0;
                @event = USER_KEY;
                state.down = true;
                break;
            case WM_KEYUP:
            case WM_SYSKEYUP:
                state.key = (int)wParam;
                state.down = false;
                state.repeat = (lParam & 0xF0000000) == 0x40000000;
                @event = USER_KEY;
                break;
            case WM_CHAR:
                state.key = 0;
                @event = USER_CHAR;
                state.down = true;
                break;
            default:
                return false;
        }

        state.message = message;
        state.wParam = wParam;
        state.modifiers = KeyMap_GetModifiers();
        if (KeyMap_Dispatch(@event, 1))
        {
            return true;
        }

        if (state.key != 0)
        {
            bool restore = false;
            KeyModifiers modifiers = state.modifiers;
            if (@event == USER_KEY && state.key != VK_SHIFT && state.key != VK_CONTROL && state.key != VK_MENU &&
                !state.repeat)
            {
                if (state.down)
                {
                    pressedKeys.Add(new Key(state.key, modifiers));
                }
                else
                {
                    for (int index = 0; index < pressedKeys.Count;)
                    {
                        if (pressedKeys[index].key == state.key)
                        {
                            state.modifiers = pressedKeys[index].modifiers;
                            pressedKeys.RemoveAt(index);
                            restore = true;
                        }
                        else
                        {
                            index++;
                        }
                    }
                }
            }

            if (DispatchKey(1))
            {
                return true;
            }

            if (restore)
            {
                state.modifiers = modifiers;
            }
        }

        return @event == USER_KEY && wParam == VK_MENU;
    }

    public static void KeyMap_PushHandler(Event.Handler? handler)
    {
        EventRegistry registry = Registry();
        if (registry.currentHandler != null)
        {
            registry.handlerStack.Add(registry.currentHandler);
        }
        registry.currentHandler = handler;
    }

    public static void KeyMap_RemoveHandler(Event.Handler? handler)
    {
        EventRegistry registry = Registry();
        if (registry.currentHandler == handler)
        {
            if (registry.handlerStack.Count == 0)
            {
                registry.currentHandler = null;
                return;
            }
            registry.currentHandler = registry.handlerStack[^1];
            registry.handlerStack.RemoveAt(registry.handlerStack.Count - 1);
            return;
        }

        registry.handlerStack.Remove(handler);
    }

    public static Event.Handler? KeyMap_GetHandler()
    {
        return Registry().currentHandler;
    }

    public static bool KeyMap_FindBinding(int id, KeyBinding? binding)
    {
        foreach (KeySet? set in activeSets)
        {
            foreach (KeyCmd? cmd in set!.cmds)
            {
                if (cmd!.id == id && GetBinding(cmd, binding, 0))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static bool KeyMap_GetKey(int id, KeyBinding? binding)
    {
        return GetCmdBinding(id, binding, 0);
    }

    public static bool KeyMap_GetAltKey(int id, KeyBinding? binding)
    {
        return GetCmdBinding(id, binding, 1);
    }

    public static KeyCmd? KeyMap_FindCmd(int id)
    {
        foreach (KeyCmd cmd in keyCmds)
        {
            if (cmd.id == id)
            {
                return cmd;
            }
        }
        return null;
    }

    public static KeyCmd? KeyMap_FindCmd(string? name)
    {
        return KeyMap_FindCmd(FindEvent(name));
    }

    public static void KeyMap_GetKeyName(KeyBinding? binding, ref string buffer, int size)
    {
        const uint IDS_UNKNOWN_KEY = 942;

        if ((uint)binding!.key > 256)
        {
            uint ids;
            switch (binding.key)
            {
                case KEY_BUTTON0:
                    ids = 934;
                    break;
                case KEY_BUTTON1:
                    ids = 935;
                    break;
                case KEY_BUTTON2:
                    ids = 936;
                    break;
                case KEY_BUTTON3:
                    ids = 937;
                    break;
                case KEY_BUTTON4:
                    ids = 938;
                    break;
                case KEY_BUTTON5:
                    ids = 939;
                    break;
                case KEY_BUTTON6:
                    ids = 940;
                    break;
                case KEY_BUTTON7:
                    ids = 941;
                    break;
                case KEY_WHEEL:
                    ids = 1258;
                    break;
                default:
                    ids = IDS_UNKNOWN_KEY;
                    break;
            }
            LoadResourceString(ids, ref buffer, size);
        }
        else
        {
            uint scan = global::Liberty.Platform.Keyboard.MapVirtualKey((uint)binding.key, 0) << 16;
            bool extended = binding.key == VK_UP || binding.key == VK_END || binding.key == VK_HOME ||
                binding.key == VK_LEFT || binding.key == VK_RIGHT || binding.key == VK_DOWN ||
                binding.key == VK_INSERT || binding.key == VK_DELETE || binding.key == VK_PRIOR ||
                binding.key == VK_NEXT;
            if (scan != 0 && (extended || (buffer = global::Liberty.Platform.Keyboard.GetKeyNameText((int)scan, size)).Length == 0))
            {
                scan |= 0x1000000;
                if ((buffer = global::Liberty.Platform.Keyboard.GetKeyNameText((int)scan, size)).Length == 0)
                {
                    scan = 0;
                }
            }
            if (scan == 0)
            {
                LoadResourceString(IDS_UNKNOWN_KEY, ref buffer, size);
            }
        }

        if (binding.modifiers == KeyModifiers.None)
        {
            return;
        }

        string name = buffer;
        buffer = "";
        if ((binding.modifiers & KeyModifiers.Shift) != 0)
        {
            AddModifierName(ref buffer, size, VK_SHIFT, 1259);
        }
        if ((binding.modifiers & KeyModifiers.Control) != 0)
        {
            AddModifierName(ref buffer, size, VK_CONTROL, 1260);
        }
        if ((binding.modifiers & KeyModifiers.Alt) != 0)
        {
            AddModifierName(ref buffer, size, VK_MENU, 1261);
        }

        if ((uint)(buffer.Length + name.Length) < (uint)size)
        {
            buffer = buffer + name;
        }
        else
        {
            LoadResourceString(IDS_UNKNOWN_KEY, ref buffer, size);
        }
    }

    public static void KeyMap_SetKey(int id, int key, KeyModifiers modifiers, int oldKey, KeyModifiers oldModifiers)
    {
        KeyCmd? cmd = KeyMap_FindCmd(id);
        if (cmd == null)
        {
            return;
        }

        Key old = new Key(oldKey, oldModifiers);
        int index = cmd.keys.FindIndex(listed => listed.Equal(old));
        if (index != -1)
        {
            if (key == 0)
            {
                cmd.keys.RemoveAt(index);
            }
            else
            {
                cmd.keys[index].CopyFrom(new Key(key, modifiers));
            }
            return;
        }

        if (cmd.keys.Count < 2 && key != 0)
        {
            cmd.keys.Add(new Key(key, modifiers));
        }
    }

    public static bool KeyMap_IsCmdKeyDown(int id)
    {
        KeyCmd? cmd = KeyMap_FindCmd(id);
        if (cmd == null)
        {
            return false;
        }

        foreach (Key key in cmd.keys)
        {
            if ((KeyMap_GetModifiers() & key.modifiers) == key.modifiers && IsKeyDown(key.key))
            {
                return true;
            }
        }
        return false;
    }

    public static void CensusKeyMap(CensusWriter census)
    {
        if (!loaded)
        {
            GetSet("");
        }

        census.section("client.keymap");
        int index = 0;
        foreach (KeyCmd cmd in keyCmds)
        {
            using CensusScope scope = new CensusScope(census, $"keycmd[{index++}]");
            census.text("nickname", GetEventName((uint)cmd.id));
            census.integer("ids_name", cmd.ids_name);
            census.integer("ids_info", cmd.ids_info);
            census.hex("state", (uint)cmd.state);
            census.integer("key.count", cmd.keys.Count);
            for (int i = 0; i < cmd.keys.Count; i++)
            {
                using CensusScope key = new CensusScope(census, $"key[{(uint)i}]");
                census.integer("key", cmd.keys[i].key);
                census.hex("modifiers", (uint)cmd.keys[i].modifiers);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "keycmd");
            census.integer("count", index);
        }

        index = 0;
        foreach (KeySet set in keySets)
        {
            using CensusScope scope = new CensusScope(census, $"keymap[{index++}]");
            census.text("nickname", set.name);
            census.integer("key.count", set.cmds.Count);
            int key = 0;
            foreach (KeyCmd? cmd in set.cmds)
            {
                census.text($"key[{key++}]", GetEventName((uint)cmd!.id));
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "keymap");
            census.integer("count", index);
        }

        index = 0;
        foreach (KeySet? set in activeSets)
        {
            census.text($"active[{index++}]", set!.name);
        }
        census.integer("active.count", index);
    }
}

internal static partial class KeyMap_cpp
{
    internal static string?[] eventNames = new string?[] { "USER_NONE", "USER_KEY", "USER_CHAR", "USER_BUTTON", "USER_WHEEL", "USER_MOVE", "USER_BUTTON0", "USER_BUTTON1", "USER_BUTTON2", "USER_BUTTON3", "USER_BUTTON4", "USER_BUTTON5", "USER_BUTTON6", "USER_BUTTON7", "USER_EVENTS", "USER_CANCEL", "USER_STACKABLE_CANCEL", "USER_ENTER", "USER_NO", "USER_YES", "USER_PAUSE", "USER_RESET", "USER_SAVE_GAME", "USER_FULLSCREEN", "USER_USE_ITEM", "USER_ACTIVATE_ITEM", "USER_NEXT_ITEM", "USER_PREV_ITEM", "USER_SET_TARGET", "USER_NEXT_TARGET", "USER_PREV_TARGET", "USER_NEXT_WEAPON_SUBTARGET", "USER_PREV_WEAPON_SUBTARGET", "USER_NEXT_SUBTARGET", "USER_PREV_SUBTARGET", "USER_CLEAR_TARGET", "USER_NEXT_ENEMY", "USER_PREV_ENEMY", "USER_CLOSEST_ENEMY", "USER_ZOOM_IN", "USER_ZOOM_OUT", "USER_ZOOM_TOGGLE", "USER_X_ROTATE", "USER_X_UNROTATE", "USER_Y_ROTATE", "USER_Y_UNROTATE", "USER_Z_ROTATE", "USER_Z_UNROTATE", "USER_VIEW_RESET", "USER_COCKPIT_CAMERA_MODE", "USER_LOOK_ROTATE_CAMERA_LEFT", "USER_LOOK_ROTATE_CAMERA_RIGHT", "USER_LOOK_ROTATE_CAMERA_UP", "USER_LOOK_ROTATE_CAMERA_DOWN", "USER_LOOK_ROTATE_CAMERA_RESET", "USER_CHASE_CAMERA_MODE", "USER_REARVIEW_CAMERA_MODE", "USER_REARVIEW_CAMERA_MODE_OFF", "USER_AFTERBURN", "USER_AFTERBURN_OFF", "USER_AFTERBURN_ON", "USER_TOGGLE_AUTO_AVOIDANCE", "USER_TOGGLE_AUTO_LEVEL", "USER_TOGGLE_LEVEL_CAMERA", "USER_WARP", "USER_ENGINE_TOGGLE", "USER_SET_THROTTLE", "USER_INC_THROTTLE", "USER_DEC_THROTTLE", "USER_CRUISE", "USER_THROTTLE_0", "USER_THROTTLE_10", "USER_THROTTLE_20", "USER_THROTTLE_25", "USER_THROTTLE_30", "USER_THROTTLE_40", "USER_THROTTLE_50", "USER_THROTTLE_60", "USER_THROTTLE_70", "USER_THROTTLE_75", "USER_THROTTLE_80", "USER_THROTTLE_90", "USER_THROTTLE_100", "USER_RADAR", "USER_CONTACT_LIST", "USER_RADAR_ZOOM", "USER_SWITCH_TO_PLAYER_SHIP", "USER_SWITCH_TO_WEAPON_LIST", "USER_SWITCH_TO_TARGET", "USER_FORMATION_LIST", "USER_RADAR_ZOOM_IN", "USER_RADAR_ZOOM_OUT", "USER_RADIO", "USER_CHAT", "USER_STATUS", "USER_TARGET", "USER_STATUS_MODE", "USER_TOGGLE_MAINFRAME", "USER_NN", "USER_NAV_MAP", "USER_NAVMAP", "USER_PLAYER_STATS", "USER_INVENTORY", "USER_STORY_STAR", "USER_CHAT_WINDOW", "USER_GROUP_WINDOW", "USER_HELP", "USER_INVENTORY_CLOSE", "NN_TOGGLE_OPEN", "USER_MINIMIZE_HUD", "USER_DISPLAY_LAST_OBJECTIVE", "USER_COLLECT_LOOT", "USER_ACTIONS", "USER_MANEUVER", "USER_SET_MANEUVER_DIRECTION", "USER_MANEUVER_WINDOW", "USER_MANEUVER_TRAIL", "USER_MANEUVER_AFTERBURNER", "USER_MANEUVER_EVADE", "USER_MANEUVER_ENGINEKILL", "USER_MANEUVER_BRAKE_REVERSE", "USER_MANEUVER_DOCK", "USER_MANEUVER_GOTO", "USER_MANEUVER_FACE", "USER_MANEUVER_CRUISE", "USER_MANEUVER_TRADE_LANE", "USER_MANEUVER_DRASTIC_EVADE", "USER_MANEUVER_FORMATION", "USER_MANEUVER_STRAFE", "USER_MANEUVER_TRAIL_CLOSER", "USER_MANEUVER_TRAIL_FARTHER", "USER_MANEUVER_CORKSCREW_EVADE", "USER_MANEUVER_SLIDE_EVADE", "USER_MANEUVER_SLIDE_EVADE_LEFT", "USER_MANEUVER_SLIDE_EVADE_RIGHT", "USER_MANEUVER_SLIDE_EVADE_UP", "USER_MANEUVER_SLIDE_EVADE_DOWN", "USER_ACTIVATE_MANEUVER", "USER_SCAN_CARGO", "USER_TRACTOR_BEAM", "USER_JAMMER", "USER_STEALTH", "USER_CLOAK", "USER_REPAIR_HEALTH", "USER_REPAIR_SHIELD", "USER_WEAPON_GROUP1", "USER_WEAPON_GROUP2", "USER_WEAPON_GROUP3", "USER_WEAPON_GROUP4", "USER_WEAPON_GROUP5", "USER_WEAPON_GROUP6", "USER_TOGGLE_WEAPON1", "USER_TOGGLE_WEAPON2", "USER_TOGGLE_WEAPON3", "USER_TOGGLE_WEAPON4", "USER_TOGGLE_WEAPON5", "USER_TOGGLE_WEAPON6", "USER_TOGGLE_WEAPON7", "USER_TOGGLE_WEAPON8", "USER_TOGGLE_WEAPON9", "USER_TOGGLE_WEAPON10", "USER_FIRE_WEAPON1", "USER_FIRE_WEAPON2", "USER_FIRE_WEAPON3", "USER_FIRE_WEAPON4", "USER_FIRE_WEAPON5", "USER_FIRE_WEAPON6", "USER_FIRE_WEAPON7", "USER_FIRE_WEAPON8", "USER_FIRE_WEAPON9", "USER_FIRE_WEAPON10", "USER_FIRE_WEAPON_GROUP1", "USER_FIRE_WEAPON_GROUP2", "USER_FIRE_WEAPON_GROUP3", "USER_FIRE_WEAPON_GROUP4", "USER_FIRE_WEAPON_GROUP5", "USER_FIRE_WEAPON_GROUP6", "USER_ASSIGN_WEAPON_GROUP1", "USER_ASSIGN_WEAPON_GROUP2", "USER_ASSIGN_WEAPON_GROUP3", "USER_ASSIGN_WEAPON_GROUP4", "USER_ASSIGN_WEAPON_GROUP5", "USER_ASSIGN_WEAPON_GROUP6", "USER_REMAPPABLE_LEFT", "USER_REMAPPABLE_RIGHT", "USER_REMAPPABLE_UP", "USER_REMAPPABLE_DOWN", "USER_FIRE_FORWARD", "USER_LAUNCH_MISSILES", "USER_LAUNCH_MINES", "USER_LAUNCH_COUNTERMEASURES", "USER_AUTO_TURRET", "USER_LAUNCH_TORPEDOS", "USER_LAUNCH_CRUISE_DISRUPTORS", "USER_TURN", "USER_NEXT_OBJECT", "USER_PREV_OBJECT", "USER_EXIT_GAME", "USER_MANEUVER_FREE_FLIGHT", "USER_FIRE_WEAPONS", "USER_TURN_SHIP", "USER_GROUP_INVITE", "USER_TRADE_REQUEST", "USER_SCREEN_SHOT" };
    internal const uint EVENT_COUNT = 204;
    internal const string defaultFile = "interface/KeyMap.ini";
    internal const string KEYMAP_VERSION = "KeyMap=1.1";

    internal static EventRegistry? Registry_registry;
    internal static bool Registry_registry_guard;

    internal static EventRegistry Registry()
    {
        if (!Registry_registry_guard)
        {
            Registry_registry = new EventRegistry();
            Registry_registry_guard = true;
        }
        return Registry_registry!;
    }

    internal static bool loaded = false;
    internal static string userFile = "";
    internal static KeyMapState state = new();
    internal static List<Key> pressedKeys = [];
    internal static List<KeyCmd> keyCmds = [];
    internal static List<KeySet> keySets = [];
    internal static LinkedList<KeySet?> activeSets = []; 

    internal static int FindEvent(string? name)
    {
        for (uint i = 0; i < EVENT_COUNT; i++)
        {
            if (string.Equals(name, eventNames[i], StringComparison.OrdinalIgnoreCase))
            {
                return (int)i;
            }
        }
        return USER_NONE;
    }

    internal static string? GetEventName(uint id)
    {
        return id < EVENT_COUNT ? eventNames[id] : "USER_NONE";
    }

    internal static bool IsKeyDown(int key)
    {
        if (key < 0)
        {
            int mask = 0;
            switch (key)
            {
                case KEY_BUTTON0:
                    mask = 1;
                    break;
                case KEY_BUTTON1:
                    mask = 2;
                    break;
                case KEY_BUTTON2:
                    mask = 4;
                    break;
            }
            return (mouseButtons & mask) != 0;
        }
        return (global::Liberty.Platform.Keyboard.GetKeyState(key) & 0x8000) != 0;
    }

    internal static bool KeyMap_Dispatch(int @event, int type)
    {
        EventRegistry registry = Registry();
        if (registry.handlers.Count == 0)
        {
            return false;
        }

        List<Event.Handler?> found = [];
        if (registry.handlers.TryGetValue(@event, out List<Event.Handler?>? registered))
        {
            foreach (Event.Handler? handler in registered)
            {
                if (type != 1 || registry.currentHandler == null || registry.currentHandler == handler)
                {
                    found.Add(handler);
                }
            }
        }

        for (int index = found.Count - 1; index >= 0; index--)
        {
            if (found[index]!.handle(@event))
            {
                return true;
            }
        }

        if (type == 1 && @event == USER_CANCEL && state.down && registry.cancelStack.Count != 0)
        {
            Event.Handler? handler = registry.cancelStack[^1];
            registry.cancelStack.RemoveAt(registry.cancelStack.Count - 1);
            handler!.handle(USER_STACKABLE_CANCEL);
            return true;
        }
        return false;
    }

    internal static void ReadSet(INI_Reader reader)
    {
        KeySet set = new();
        keySets.Add(set);
        while (reader.read_value())
        {
            if (reader.is_value("nickname"))
            {
                set.name = reader.get_value_string();
            }
            else if (reader.is_value("key"))
            {
                KeyCmd? cmd = KeyMap_FindCmd(reader.get_value_string(0));
                if (cmd != null)
                {
                    set.cmds.Add(cmd);
                }
            }
        }
    }

    internal static bool ReadVersion(INI_Reader reader)
    {
        return reader.read_header() && reader.is_header(KEYMAP_VERSION);
    }

    internal static KeySet? FindSet(string? name)
    {
        foreach (KeySet set in keySets)
        {
            if (string.Equals(set.name, name, StringComparison.OrdinalIgnoreCase))
            {
                return set;
            }
        }
        return null;
    }

    internal static int LoadFile(string? name)
    {
        int count = 0;
        string path = "";
        GetFileSysPath(ref path, name, null);

        INI_Reader reader = new INI_Reader();
        if (reader.open(path))
        {
            if (!ReadVersion(reader))
            {
                GameLog.Error($"Lancer/Interface/KeyMap.cpp(627) : *** ERROR: KeyMap file ({path}) is an old version");
                reader.reset();
            }

            while (reader.read_header())
            {
                if (reader.is_header("KeyCmd"))
                {
                    KeyCmd cmd = new();
                    keyCmds.Add(cmd);
                    if (!cmd.read(reader))
                    {
                        keyCmds.RemoveAt(keyCmds.Count - 1);
                    }
                }
                else if (reader.is_header("KeyMap"))
                {
                    count++;
                    ReadSet(reader);
                }
            }
        }
        else
        {
            main_cpp.Main_FatalError(200, path);
        }
        return count;
    }

    internal static KeySet? GetSet(string? name)
    {
        if (!loaded)
        {
            loaded = true;
            if (LoadFile(defaultFile) != 0)
            {
                KeyMap_LoadUser(KeyMap_GetUserPath());
            }
        }
        return FindSet(name);
    }

    internal static bool DispatchKey(int type)
    {
        if (state.key == 0)
        {
            return false;
        }

        for (LinkedListNode<KeySet?>? node = activeSets.First; node != null; node = node.Next)
        {
            KeySet? set = node.Value;
            for (int cmdIndex = 0; cmdIndex < set!.cmds.Count; cmdIndex++)
            {
                KeyCmd? cmd = set.cmds[cmdIndex];
                foreach (Key key in cmd!.keys)
                {
                    if (key.key == state.key && cmd.match(key, state) && KeyMap_Dispatch(cmd.id, type))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    internal static bool GetBinding(KeyCmd cmd, KeyBinding? binding, uint index)
    {
        if (index >= (uint)cmd.keys.Count)
        {
            return false;
        }
        binding.key = cmd.keys[(int)index].key;
        binding.modifiers = cmd.keys[(int)index].modifiers;
        return true;
    }

    internal static bool GetCmdBinding(int id, KeyBinding? binding, uint index)
    {
        foreach (KeyCmd cmd in keyCmds)
        {
            if (cmd.id == id && GetBinding(cmd, binding, index))
            {
                return true;
            }
        }
        return false;
    }

    internal static void AddModifierName(ref string buffer, int size, int virtualKey, uint ids)
    {
        int length = buffer.Length;
        uint scan = global::Liberty.Platform.Keyboard.MapVirtualKey((uint)virtualKey, 0) << 16;
        string name = global::Liberty.Platform.Keyboard.GetKeyNameText((int)scan, size - length);
        if (name.Length == 0)
        {
            string tail = "";
            LoadResourceString(ids, ref tail, size - length);
            buffer = buffer + tail;
        }
        else
        {
            buffer = buffer + name;
            if ((uint)(buffer.Length + 3) < (uint)size)
            {
                buffer = buffer + " + ";
            }
        }
    }
}
