using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class KeyMap
{
    public static void SaveUser(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        StringBuilder text = new(Product.KeymapHeader);
        text.Append($"\n[{KeymapVersion}]\n");
        foreach (KeyCommand command in s_keyCommands)
        {
            if (command.Keys.Count == 0 || command.Id == UserCommand.None)
            {
                continue;
            }

            text.Append("\n[KeyCmd]\n");
            text.Append($"nickname = {GetEventName((uint)command.Id)}\n");
            foreach (Key key in command.Keys)
            {
                text.Append(CultureInfo.InvariantCulture, $"key = {key.Code}");
                if ((key.Modifiers & KeyModifiers.Shift) != 0)
                {
                    text.Append(",SHIFT");
                }
                if ((key.Modifiers & KeyModifiers.Control) != 0)
                {
                    text.Append(",CONTROL");
                }
                if ((key.Modifiers & KeyModifiers.Alt) != 0)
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

    public static void ActivateMap(string? name)
    {
        KeySet? set = GetSet(name);
        if (set == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, "Invalid accelerator", "Error:", MessageBoxOk);
            return;
        }

        if (s_activeSets.Contains(set))
        {
            return;
        }
        s_activeSets.AddFirst(set);
    }

    public static void DeactivateMap(string? name)
    {
        if (s_activeSets.Count == 0)
        {
            return;
        }

        KeySet? set = GetSet(name);
        if (set == null)
        {
            global::Liberty.Platform.Interop.User32.MessageBoxW(0, "Invalid accelerator", "Error:", MessageBoxOk);
            return;
        }

        s_activeSets.Remove(set);
    }

    public static bool MouseEvent(KeyMapState? @event)
    {
        int id = UserCommand.None;
        switch (@event!.Key)
        {
            case KeyButton0:
                id = UserCommand.Button0;
                break;
            case KeyButton1:
                id = UserCommand.Button1;
                break;
            case KeyButton2:
                id = UserCommand.Button2;
                break;
            case KeyButton3:
                id = UserCommand.Button3;
                break;
            case KeyButton4:
                id = UserCommand.Button4;
                break;
            case KeyButton5:
                id = UserCommand.Button5;
                break;
            case KeyButton6:
                id = UserCommand.Button6;
                break;
            case KeyButton7:
                id = UserCommand.Button7;
                break;
            case KeyWheel:
                id = UserCommand.Wheel;
                break;
        }

        s_state.CopyFrom(@event);
        s_state.Message = 0;
        s_state.MessageParameter = 0;
        s_state.Modifiers = GetModifiers();
        if (Dispatch(id, 2))
        {
            return true;
        }
        return DispatchKey(2);
    }

    public static bool KeyMessage(uint message, long keyCode, long keyFlags)
    {
        int @event;
        s_state.Repeat = false;
        switch (message)
        {
            case WindowMessages.KeyDown:
            case WindowMessages.SystemKeyDown:
                s_state.Key = (int)keyCode;
                s_state.Repeat = (keyFlags & 0x40000000) != 0;
                @event = UserCommand.Key;
                s_state.Down = true;
                break;
            case WindowMessages.KeyUp:
            case WindowMessages.SystemKeyUp:
                s_state.Key = (int)keyCode;
                s_state.Down = false;
                s_state.Repeat = (keyFlags & 0xF0000000) == 0x40000000;
                @event = UserCommand.Key;
                break;
            case WindowMessages.Character:
                s_state.Key = 0;
                @event = UserCommand.Character;
                s_state.Down = true;
                break;
            default:
                return false;
        }

        s_state.Message = message;
        s_state.MessageParameter = keyCode;
        s_state.Modifiers = GetModifiers();
        if (Dispatch(@event, 1))
        {
            return true;
        }

        if (s_state.Key != 0)
        {
            bool restore = false;
            KeyModifiers modifiers = s_state.Modifiers;
            if (@event == UserCommand.Key && s_state.Key != VirtualKeys.Shift && s_state.Key != VirtualKeys.Control && s_state.Key != VirtualKeys.Menu &&
                !s_state.Repeat)
            {
                if (s_state.Down)
                {
                    s_pressedKeys.Add(new Key(s_state.Key, modifiers));
                }
                else
                {
                    for (int keyIndex = 0; keyIndex < s_pressedKeys.Count;)
                    {
                        if (s_pressedKeys[keyIndex].Code == s_state.Key)
                        {
                            s_state.Modifiers = s_pressedKeys[keyIndex].Modifiers;
                            s_pressedKeys.RemoveAt(keyIndex);
                            restore = true;
                        }
                        else
                        {
                            keyIndex++;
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
                s_state.Modifiers = modifiers;
            }
        }

        return @event == UserCommand.Key && keyCode == VirtualKeys.Menu;
    }

    public static void PushHandler(Event.IHandler? handler)
    {
        EventRegistry registry = Registry();
        if (registry.CurrentHandler != null)
        {
            registry.HandlerStack.Add(registry.CurrentHandler);
        }
        registry.CurrentHandler = handler;
    }

    public static void RemoveHandler(Event.IHandler? handler)
    {
        EventRegistry registry = Registry();
        if (registry.CurrentHandler == handler)
        {
            if (registry.HandlerStack.Count == 0)
            {
                registry.CurrentHandler = null;
                return;
            }
            registry.CurrentHandler = registry.HandlerStack[^1];
            registry.HandlerStack.RemoveAt(registry.HandlerStack.Count - 1);
            return;
        }

        registry.HandlerStack.Remove(handler);
    }

    public static Event.IHandler? GetHandler()
    {
        return Registry().CurrentHandler;
    }

    public static bool FindBinding(int id, KeyBinding? binding)
    {
        foreach (KeySet? set in s_activeSets)
        {
            foreach (KeyCommand? command in set!.Commands)
            {
                if (command!.Id == id && GetBinding(command, binding, 0))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static bool GetKey(int id, KeyBinding? binding)
    {
        return GetCommandBinding(id, binding, 0);
    }

    public static bool GetAltKey(int id, KeyBinding? binding)
    {
        return GetCommandBinding(id, binding, 1);
    }

    public static KeyCommand? FindCommand(int id)
    {
        foreach (KeyCommand command in s_keyCommands)
        {
            if (command.Id == id)
            {
                return command;
            }
        }
        return null;
    }

    public static KeyCommand? FindCommand(string? name)
    {
        return FindCommand(FindEvent(name));
    }

    public static void GetKeyName(KeyBinding? binding, ref string buffer, int size)
    {
        const uint IdsUnknownKey = 942;

        if ((uint)binding!.Key > 256)
        {
            uint ids;
            switch (binding.Key)
            {
                case KeyButton0:
                    ids = 934;
                    break;
                case KeyButton1:
                    ids = 935;
                    break;
                case KeyButton2:
                    ids = 936;
                    break;
                case KeyButton3:
                    ids = 937;
                    break;
                case KeyButton4:
                    ids = 938;
                    break;
                case KeyButton5:
                    ids = 939;
                    break;
                case KeyButton6:
                    ids = 940;
                    break;
                case KeyButton7:
                    ids = 941;
                    break;
                case KeyWheel:
                    ids = 1258;
                    break;
                default:
                    ids = IdsUnknownKey;
                    break;
            }
            ResourceStrings.Load(ids, ref buffer, size);
        }
        else
        {
            uint scan = global::Liberty.Platform.Keyboard.MapVirtualKey((uint)binding.Key, 0) << 16;
            bool extended = binding.Key == VirtualKeys.Up || binding.Key == VirtualKeys.End || binding.Key == VirtualKeys.Home ||
                binding.Key == VirtualKeys.Left || binding.Key == VirtualKeys.Right || binding.Key == VirtualKeys.Down ||
                binding.Key == VirtualKeys.Insert || binding.Key == VirtualKeys.Delete || binding.Key == VirtualKeys.Prior ||
                binding.Key == VirtualKeys.Next;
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
                ResourceStrings.Load(IdsUnknownKey, ref buffer, size);
            }
        }

        if (binding.Modifiers == KeyModifiers.None)
        {
            return;
        }

        string name = buffer;
        buffer = "";
        if ((binding.Modifiers & KeyModifiers.Shift) != 0)
        {
            AddModifierName(ref buffer, size, VirtualKeys.Shift, 1259);
        }
        if ((binding.Modifiers & KeyModifiers.Control) != 0)
        {
            AddModifierName(ref buffer, size, VirtualKeys.Control, 1260);
        }
        if ((binding.Modifiers & KeyModifiers.Alt) != 0)
        {
            AddModifierName(ref buffer, size, VirtualKeys.Menu, 1261);
        }

        if ((uint)(buffer.Length + name.Length) < (uint)size)
        {
            buffer = buffer + name;
        }
        else
        {
            ResourceStrings.Load(IdsUnknownKey, ref buffer, size);
        }
    }

    public static void SetKey(int id, int key, KeyModifiers modifiers, int oldKey, KeyModifiers oldModifiers)
    {
        KeyCommand? command = FindCommand(id);
        if (command == null)
        {
            return;
        }

        Key old = new Key(oldKey, oldModifiers);
        int index = command.Keys.FindIndex(listed => listed.Equal(old));
        if (index != -1)
        {
            if (key == 0)
            {
                command.Keys.RemoveAt(index);
            }
            else
            {
                command.Keys[index].CopyFrom(new Key(key, modifiers));
            }
            return;
        }

        if (command.Keys.Count < 2 && key != 0)
        {
            command.Keys.Add(new Key(key, modifiers));
        }
    }

    public static bool IsCommandKeyDown(int id)
    {
        KeyCommand? command = FindCommand(id);
        if (command == null)
        {
            return false;
        }

        foreach (Key key in command.Keys)
        {
            if ((GetModifiers() & key.Modifiers) == key.Modifiers && IsKeyDown(key.Code))
            {
                return true;
            }
        }
        return false;
    }

    public static void WriteCensus(CensusWriter census)
    {
        if (!s_loaded)
        {
            GetSet("");
        }

        census.Section("client.keymap");
        int index = 0;
        foreach (KeyCommand command in s_keyCommands)
        {
            using CensusScope scope = new CensusScope(census, $"keycmd[{index++}]");
            census.Text("nickname", GetEventName((uint)command.Id));
            census.Integer("ids_name", command.IdsName);
            census.Integer("ids_info", command.IdsInfo);
            census.Hex("state", (uint)command.State);
            census.Integer("key.count", command.Keys.Count);
            for (int keyIndex = 0; keyIndex < command.Keys.Count; keyIndex++)
            {
                using CensusScope key = new CensusScope(census, $"key[{(uint)keyIndex}]");
                census.Integer("key", command.Keys[keyIndex].Code);
                census.Hex("modifiers", (uint)command.Keys[keyIndex].Modifiers);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "keycmd");
            census.Integer("count", index);
        }

        index = 0;
        foreach (KeySet set in s_keySets)
        {
            using CensusScope scope = new CensusScope(census, $"keymap[{index++}]");
            census.Text("nickname", set.Name);
            census.Integer("key.count", set.Commands.Count);
            int key = 0;
            foreach (KeyCommand? command in set.Commands)
            {
                census.Text($"key[{key++}]", GetEventName((uint)command!.Id));
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "keymap");
            census.Integer("count", index);
        }

        index = 0;
        foreach (KeySet? set in s_activeSets)
        {
            census.Text($"active[{index++}]", set!.Name);
        }
        census.Integer("active.count", index);
    }

    public static string? GetDefaultPath()
    {
        return DefaultFile;
    }

    public static string? GetUserPath()
    {
        if (s_userFile.Length == 0)
        {
            GamePaths.GetUserDataPath(ref s_userFile);
            s_userFile += "/UserKeyMap.ini";
        }
        return s_userFile;
    }

    public static KeyModifiers GetModifiers()
    {
        KeyModifiers modifiers = KeyModifiers.None;
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Shift) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Shift;
        }
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Control) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Control;
        }
        if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Menu) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Alt;
        }
        return modifiers;
    }

    public static KeyMapState? GetState()
    {
        return s_state;
    }

    public static bool SendEvent(int @event, bool keepState)
    {
        if (!keepState)
        {
            s_state.Zero();
            s_state.Modifiers = GetModifiers();
            s_state.Down = true;
        }
        return Dispatch(@event, 0);
    }

    public static uint LoadUser(string? name)
    {
        uint count = 0;
        string path = "";
        GamePaths.GetFileSystemPath(ref path, name, null);

        IniFileReader reader = new IniFileReader();
        if (!reader.Open(path))
        {
            return 0;
        }
        if (!ReadVersion(reader))
        {
            return 0;
        }

        foreach (KeyCommand command in s_keyCommands)
        {
            command.Keys.Clear();
        }

        while (reader.ReadHeader())
        {
            if (!reader.IsHeader("KeyCmd"))
            {
                continue;
            }

            KeyCommand? command = null;
            while (reader.ReadValue())
            {
                if (reader.IsValue("nickname"))
                {
                    command = FindCommand(reader.GetValueString());
                }
                else if (reader.IsValue("key") && command != null)
                {
                    Key key = new Key();
                    if (key.Read(reader))
                    {
                        command.Keys.Add(key);
                    }
                }
            }
            count++;
        }
        return count;
    }

    internal static string?[] s_eventNames = new string?[] { "USER_NONE", "USER_KEY", "USER_CHAR", "USER_BUTTON", "USER_WHEEL", "USER_MOVE", "USER_BUTTON0", "USER_BUTTON1", "USER_BUTTON2", "USER_BUTTON3", "USER_BUTTON4", "USER_BUTTON5", "USER_BUTTON6", "USER_BUTTON7", "USER_EVENTS", "USER_CANCEL", "USER_STACKABLE_CANCEL", "USER_ENTER", "USER_NO", "USER_YES", "USER_PAUSE", "USER_RESET", "USER_SAVE_GAME", "USER_FULLSCREEN", "USER_USE_ITEM", "USER_ACTIVATE_ITEM", "USER_NEXT_ITEM", "USER_PREV_ITEM", "USER_SET_TARGET", "USER_NEXT_TARGET", "USER_PREV_TARGET", "USER_NEXT_WEAPON_SUBTARGET", "USER_PREV_WEAPON_SUBTARGET", "USER_NEXT_SUBTARGET", "USER_PREV_SUBTARGET", "USER_CLEAR_TARGET", "USER_NEXT_ENEMY", "USER_PREV_ENEMY", "USER_CLOSEST_ENEMY", "USER_ZOOM_IN", "USER_ZOOM_OUT", "USER_ZOOM_TOGGLE", "USER_X_ROTATE", "USER_X_UNROTATE", "USER_Y_ROTATE", "USER_Y_UNROTATE", "USER_Z_ROTATE", "USER_Z_UNROTATE", "USER_VIEW_RESET", "USER_COCKPIT_CAMERA_MODE", "USER_LOOK_ROTATE_CAMERA_LEFT", "USER_LOOK_ROTATE_CAMERA_RIGHT", "USER_LOOK_ROTATE_CAMERA_UP", "USER_LOOK_ROTATE_CAMERA_DOWN", "USER_LOOK_ROTATE_CAMERA_RESET", "USER_CHASE_CAMERA_MODE", "USER_REARVIEW_CAMERA_MODE", "USER_REARVIEW_CAMERA_MODE_OFF", "USER_AFTERBURN", "USER_AFTERBURN_OFF", "USER_AFTERBURN_ON", "USER_TOGGLE_AUTO_AVOIDANCE", "USER_TOGGLE_AUTO_LEVEL", "USER_TOGGLE_LEVEL_CAMERA", "USER_WARP", "USER_ENGINE_TOGGLE", "USER_SET_THROTTLE", "USER_INC_THROTTLE", "USER_DEC_THROTTLE", "USER_CRUISE", "USER_THROTTLE_0", "USER_THROTTLE_10", "USER_THROTTLE_20", "USER_THROTTLE_25", "USER_THROTTLE_30", "USER_THROTTLE_40", "USER_THROTTLE_50", "USER_THROTTLE_60", "USER_THROTTLE_70", "USER_THROTTLE_75", "USER_THROTTLE_80", "USER_THROTTLE_90", "USER_THROTTLE_100", "USER_RADAR", "USER_CONTACT_LIST", "USER_RADAR_ZOOM", "USER_SWITCH_TO_PLAYER_SHIP", "USER_SWITCH_TO_WEAPON_LIST", "USER_SWITCH_TO_TARGET", "USER_FORMATION_LIST", "USER_RADAR_ZOOM_IN", "USER_RADAR_ZOOM_OUT", "USER_RADIO", "USER_CHAT", "USER_STATUS", "USER_TARGET", "USER_STATUS_MODE", "USER_TOGGLE_MAINFRAME", "USER_NN", "USER_NAV_MAP", "USER_NAVMAP", "USER_PLAYER_STATS", "USER_INVENTORY", "USER_STORY_STAR", "USER_CHAT_WINDOW", "USER_GROUP_WINDOW", "USER_HELP", "USER_INVENTORY_CLOSE", "NN_TOGGLE_OPEN", "USER_MINIMIZE_HUD", "USER_DISPLAY_LAST_OBJECTIVE", "USER_COLLECT_LOOT", "USER_ACTIONS", "USER_MANEUVER", "USER_SET_MANEUVER_DIRECTION", "USER_MANEUVER_WINDOW", "USER_MANEUVER_TRAIL", "USER_MANEUVER_AFTERBURNER", "USER_MANEUVER_EVADE", "USER_MANEUVER_ENGINEKILL", "USER_MANEUVER_BRAKE_REVERSE", "USER_MANEUVER_DOCK", "USER_MANEUVER_GOTO", "USER_MANEUVER_FACE", "USER_MANEUVER_CRUISE", "USER_MANEUVER_TRADE_LANE", "USER_MANEUVER_DRASTIC_EVADE", "USER_MANEUVER_FORMATION", "USER_MANEUVER_STRAFE", "USER_MANEUVER_TRAIL_CLOSER", "USER_MANEUVER_TRAIL_FARTHER", "USER_MANEUVER_CORKSCREW_EVADE", "USER_MANEUVER_SLIDE_EVADE", "USER_MANEUVER_SLIDE_EVADE_LEFT", "USER_MANEUVER_SLIDE_EVADE_RIGHT", "USER_MANEUVER_SLIDE_EVADE_UP", "USER_MANEUVER_SLIDE_EVADE_DOWN", "USER_ACTIVATE_MANEUVER", "USER_SCAN_CARGO", "USER_TRACTOR_BEAM", "USER_JAMMER", "USER_STEALTH", "USER_CLOAK", "USER_REPAIR_HEALTH", "USER_REPAIR_SHIELD", "USER_WEAPON_GROUP1", "USER_WEAPON_GROUP2", "USER_WEAPON_GROUP3", "USER_WEAPON_GROUP4", "USER_WEAPON_GROUP5", "USER_WEAPON_GROUP6", "USER_TOGGLE_WEAPON1", "USER_TOGGLE_WEAPON2", "USER_TOGGLE_WEAPON3", "USER_TOGGLE_WEAPON4", "USER_TOGGLE_WEAPON5", "USER_TOGGLE_WEAPON6", "USER_TOGGLE_WEAPON7", "USER_TOGGLE_WEAPON8", "USER_TOGGLE_WEAPON9", "USER_TOGGLE_WEAPON10", "USER_FIRE_WEAPON1", "USER_FIRE_WEAPON2", "USER_FIRE_WEAPON3", "USER_FIRE_WEAPON4", "USER_FIRE_WEAPON5", "USER_FIRE_WEAPON6", "USER_FIRE_WEAPON7", "USER_FIRE_WEAPON8", "USER_FIRE_WEAPON9", "USER_FIRE_WEAPON10", "USER_FIRE_WEAPON_GROUP1", "USER_FIRE_WEAPON_GROUP2", "USER_FIRE_WEAPON_GROUP3", "USER_FIRE_WEAPON_GROUP4", "USER_FIRE_WEAPON_GROUP5", "USER_FIRE_WEAPON_GROUP6", "USER_ASSIGN_WEAPON_GROUP1", "USER_ASSIGN_WEAPON_GROUP2", "USER_ASSIGN_WEAPON_GROUP3", "USER_ASSIGN_WEAPON_GROUP4", "USER_ASSIGN_WEAPON_GROUP5", "USER_ASSIGN_WEAPON_GROUP6", "USER_REMAPPABLE_LEFT", "USER_REMAPPABLE_RIGHT", "USER_REMAPPABLE_UP", "USER_REMAPPABLE_DOWN", "USER_FIRE_FORWARD", "USER_LAUNCH_MISSILES", "USER_LAUNCH_MINES", "USER_LAUNCH_COUNTERMEASURES", "USER_AUTO_TURRET", "USER_LAUNCH_TORPEDOS", "USER_LAUNCH_CRUISE_DISRUPTORS", "USER_TURN", "USER_NEXT_OBJECT", "USER_PREV_OBJECT", "USER_EXIT_GAME", "USER_MANEUVER_FREE_FLIGHT", "USER_FIRE_WEAPONS", "USER_TURN_SHIP", "USER_GROUP_INVITE", "USER_TRADE_REQUEST", "USER_SCREEN_SHOT" };

    internal const uint EventCount = 204;

    internal const string DefaultFile = "interface/KeyMap.ini";

    internal const string KeymapVersion = "KeyMap=1.1";

    internal static EventRegistry? s_registry;

    internal static bool s_registryCreated;

    internal static EventRegistry Registry()
    {
        if (!s_registryCreated)
        {
            s_registry = new EventRegistry();
            s_registryCreated = true;
        }
        return s_registry!;
    }

    internal static bool s_loaded = false;

    internal static string s_userFile = "";

    internal static KeyMapState s_state = new();

    internal static List<Key> s_pressedKeys = [];

    internal static List<KeyCommand> s_keyCommands = [];

    internal static List<KeySet> s_keySets = [];

    internal static LinkedList<KeySet?> s_activeSets = [];

    internal static int FindEvent(string? name)
    {
        for (uint eventIndex = 0; eventIndex < EventCount; eventIndex++)
        {
            if (string.Equals(name, s_eventNames[eventIndex], StringComparison.OrdinalIgnoreCase))
            {
                return (int)eventIndex;
            }
        }
        return UserCommand.None;
    }

    internal static string? GetEventName(uint id)
    {
        return id < EventCount ? s_eventNames[id] : "USER_NONE";
    }

    internal static bool IsKeyDown(int key)
    {
        if (key < 0)
        {
            int mask = 0;
            switch (key)
            {
                case KeyButton0:
                    mask = 1;
                    break;
                case KeyButton1:
                    mask = 2;
                    break;
                case KeyButton2:
                    mask = 4;
                    break;
            }
            return (Mouse.Buttons & mask) != 0;
        }
        return (global::Liberty.Platform.Keyboard.GetKeyState(key) & 0x8000) != 0;
    }

    internal static bool Dispatch(int @event, int type)
    {
        EventRegistry registry = Registry();
        if (registry.Handlers.Count == 0)
        {
            return false;
        }

        List<Event.IHandler?> found = [];
        if (registry.Handlers.TryGetValue(@event, out List<Event.IHandler?>? registered))
        {
            foreach (Event.IHandler? handler in registered)
            {
                if (type != 1 || registry.CurrentHandler == null || registry.CurrentHandler == handler)
                {
                    found.Add(handler);
                }
            }
        }

        for (int handlerIndex = found.Count - 1; handlerIndex >= 0; handlerIndex--)
        {
            if (found[handlerIndex]!.Handle(@event))
            {
                return true;
            }
        }

        if (type == 1 && @event == UserCommand.Cancel && s_state.Down && registry.CancelStack.Count != 0)
        {
            Event.IHandler? handler = registry.CancelStack[^1];
            registry.CancelStack.RemoveAt(registry.CancelStack.Count - 1);
            handler!.Handle(UserCommand.StackableCancel);
            return true;
        }
        return false;
    }

    internal static void ReadSet(IniFileReader reader)
    {
        KeySet set = new();
        s_keySets.Add(set);
        while (reader.ReadValue())
        {
            if (reader.IsValue("nickname"))
            {
                set.Name = reader.GetValueString();
            }
            else if (reader.IsValue("key"))
            {
                KeyCommand? command = FindCommand(reader.GetValueString(0));
                if (command != null)
                {
                    set.Commands.Add(command);
                }
            }
        }
    }

    internal static bool ReadVersion(IniFileReader reader)
    {
        return reader.ReadHeader() && reader.IsHeader(KeymapVersion);
    }

    internal static KeySet? FindSet(string? name)
    {
        foreach (KeySet set in s_keySets)
        {
            if (string.Equals(set.Name, name, StringComparison.OrdinalIgnoreCase))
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
        GamePaths.GetFileSystemPath(ref path, name, null);

        IniFileReader reader = new IniFileReader();
        if (reader.Open(path))
        {
            if (!ReadVersion(reader))
            {
                GameLog.Error($"KeyMap file ({path}) is an old version");
                reader.Reset();
            }

            while (reader.ReadHeader())
            {
                if (reader.IsHeader("KeyCmd"))
                {
                    KeyCommand command = new();
                    s_keyCommands.Add(command);
                    if (!command.Read(reader))
                    {
                        s_keyCommands.RemoveAt(s_keyCommands.Count - 1);
                    }
                }
                else if (reader.IsHeader("KeyMap"))
                {
                    count++;
                    ReadSet(reader);
                }
            }
        }
        else
        {
            ClientMain.FatalError(200, path);
        }
        return count;
    }

    internal static KeySet? GetSet(string? name)
    {
        if (!s_loaded)
        {
            s_loaded = true;
            if (LoadFile(DefaultFile) != 0)
            {
                LoadUser(GetUserPath());
            }
        }
        return FindSet(name);
    }

    internal static bool DispatchKey(int type)
    {
        if (s_state.Key == 0)
        {
            return false;
        }

        for (LinkedListNode<KeySet?>? node = s_activeSets.First; node != null; node = node.Next)
        {
            KeySet? set = node.Value;
            for (int commandIndex = 0; commandIndex < set!.Commands.Count; commandIndex++)
            {
                KeyCommand? command = set.Commands[commandIndex];
                foreach (Key key in command!.Keys)
                {
                    if (key.Code == s_state.Key && command.Match(key, s_state) && Dispatch(command.Id, type))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    internal static bool GetBinding(KeyCommand command, KeyBinding? binding, uint index)
    {
        if (index >= (uint)command.Keys.Count)
        {
            return false;
        }
        binding.Key = command.Keys[(int)index].Code;
        binding.Modifiers = command.Keys[(int)index].Modifiers;
        return true;
    }

    internal static bool GetCommandBinding(int id, KeyBinding? binding, uint index)
    {
        foreach (KeyCommand command in s_keyCommands)
        {
            if (command.Id == id && GetBinding(command, binding, index))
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
            ResourceStrings.Load(ids, ref tail, size - length);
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

    public const int KeyButton0 = -1;

    public const int KeyButton1 = -2;

    public const int KeyButton2 = -3;

    public const int KeyButton3 = -4;

    public const int KeyButton4 = -5;

    public const int KeyButton5 = -6;

    public const int KeyButton6 = -7;

    public const int KeyButton7 = -8;

    public const int KeyWheel = -9;

    public const uint MessageBoxOk = 0x00000000;
}
