global using static Liberty.Client.KeyMap_h;
global using static Liberty.Client.WinUser_h;

namespace Liberty.Client;

public partial class KeyMapState : IClone<KeyMapState>
{
    public int @event;
    public int key;
    public int modifiers;
    public uint message;
    public long wParam;
    public long lParam;
    public bool down;
    public bool repeat;
    public bool dblclick;

    public KeyMapState Clone()
    {
        KeyMapState copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(KeyMapState other)
    {
        @event = other.@event;
        key = other.key;
        modifiers = other.modifiers;
        message = other.message;
        wParam = other.wParam;
        lParam = other.lParam;
        down = other.down;
        repeat = other.repeat;
        dblclick = other.dblclick;
    }

    public void Zero()
    {
        @event = 0;
        key = 0;
        modifiers = 0;
        message = 0;
        wParam = 0;
        lParam = 0;
        down = false;
        repeat = false;
        dblclick = false;
    }
}

public partial class Key : IClone<Key>
{
    public Key()
    {
        key = 0;
        modifiers = 0;
    }

    public Key(int key, int modifiers)
    {
        this.key = key;
        this.modifiers = modifiers;
    }

    public bool Equal(Key other)
    {
        return key == other.key && modifiers == other.modifiers;
    }

    public int key;
    public int modifiers;

    public Key Clone()
    {
        return new Key(key, modifiers);
    }

    public void CopyFrom(Key other)
    {
        key = other.key;
        modifiers = other.modifiers;
    }
}

public partial class KeyBinding
{
    public int id;
    public int key;
    public int modifiers;
}

public partial class KeyCmd
{
    public KeyCmd()
    {
        id = USER_NONE;
        ids_name = 0;
        ids_info = 0;
        state = KEYCMD_KEYDOWN;
    }

    public bool is_valid()
    {
        return id != USER_NONE;
    }

    public int id;
    public int ids_name;
    public int ids_info;
    public int state;
    public StdVector<Key> keys = new(() => new Key());
}

public static partial class Globals
{
    public const int USER_TARGET_CHANGED = 0xCC;
}

public static partial class WinUser_h
{
    public const uint WM_CLOSE = 0x0010;
    public const uint WM_ERASEBKGND = 0x0014;
    public const uint WM_ACTIVATEAPP = 0x001C;
    public const uint WM_NCHITTEST = 0x0084;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const uint WM_CHAR = 0x0102;
    public const uint WM_SYSKEYDOWN = 0x0104;
    public const uint WM_SYSKEYUP = 0x0105;
    public const uint WM_INITDIALOG = 0x0110;
    public const uint WM_COMMAND = 0x0111;
    public const uint WM_SYSCOMMAND = 0x0112;
    public const uint WM_MOUSEMOVE = 0x0200;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_LBUTTONDBLCLK = 0x0203;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_RBUTTONUP = 0x0205;
    public const uint WM_RBUTTONDBLCLK = 0x0206;
    public const uint WM_MBUTTONDOWN = 0x0207;
    public const uint WM_MBUTTONUP = 0x0208;
    public const uint WM_IME_CHAR = 0x0286;
    public const uint MK_SHIFT = 0x0004;
    public const uint MK_CONTROL = 0x0008;
    public const uint MAPVK_VK_TO_VSC = 0;
    public const int VK_BACK = 0x08;
    public const int VK_TAB = 0x09;
    public const int VK_RETURN = 0x0D;
    public const int VK_SHIFT = 0x10;
    public const int VK_CONTROL = 0x11;
    public const int VK_MENU = 0x12;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_PRIOR = 0x21;
    public const int VK_NEXT = 0x22;
    public const int VK_END = 0x23;
    public const int VK_HOME = 0x24;
    public const int VK_LEFT = 0x25;
    public const int VK_UP = 0x26;
    public const int VK_RIGHT = 0x27;
    public const int VK_DOWN = 0x28;
    public const int VK_PRINT = 0x2A;
    public const int VK_INSERT = 0x2D;
    public const int VK_DELETE = 0x2E;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;
    public const int VK_NUMPAD0 = 0x60;
    public const int VK_NUMPAD9 = 0x69;
    public const int VK_ADD = 0x6B;
    public const int VK_SUBTRACT = 0x6D;
    public const int VK_F1 = 0x70;
    public const int VK_F4 = 0x73;
    public const uint MB_OK = 0x00000000;
}

public static partial class KeyMap_h
{
    public const int USER_NONE = 0;
    public const int USER_KEY = 1;
    public const int USER_CHAR = 2;
    public const int USER_BUTTON = 3;
    public const int USER_WHEEL = 4;
    public const int USER_MOVE = 5;
    public const int USER_BUTTON0 = 6;
    public const int USER_BUTTON1 = 7;
    public const int USER_BUTTON2 = 8;
    public const int USER_BUTTON3 = 9;
    public const int USER_BUTTON4 = 10;
    public const int USER_BUTTON5 = 11;
    public const int USER_BUTTON6 = 12;
    public const int USER_BUTTON7 = 13;
    public const int USER_EVENTS = 14;
    public const int USER_CANCEL = 15;
    public const int USER_STACKABLE_CANCEL = 16;
    public const int USER_ENTER = 17;
    public const int USER_NO = 18;
    public const int USER_YES = 19;
    public const int USER_PAUSE = 20;
    public const int USER_RESET = 21;
    public const int USER_SAVE_GAME = 22;
    public const int USER_FULLSCREEN = 23;
    public const int USER_USE_ITEM = 24;
    public const int USER_ACTIVATE_ITEM = 25;
    public const int USER_NEXT_ITEM = 26;
    public const int USER_PREV_ITEM = 27;
    public const int USER_SET_TARGET = 28;
    public const int USER_NEXT_TARGET = 29;
    public const int USER_PREV_TARGET = 30;
    public const int USER_NEXT_WEAPON_SUBTARGET = 31;
    public const int USER_PREV_WEAPON_SUBTARGET = 32;
    public const int USER_NEXT_SUBTARGET = 33;
    public const int USER_PREV_SUBTARGET = 34;
    public const int USER_CLEAR_TARGET = 35;
    public const int USER_NEXT_ENEMY = 36;
    public const int USER_PREV_ENEMY = 37;
    public const int USER_CLOSEST_ENEMY = 38;
    public const int USER_ZOOM_IN = 39;
    public const int USER_ZOOM_OUT = 40;
    public const int USER_ZOOM_TOGGLE = 41;
    public const int USER_X_ROTATE = 42;
    public const int USER_X_UNROTATE = 43;
    public const int USER_Y_ROTATE = 44;
    public const int USER_Y_UNROTATE = 45;
    public const int USER_Z_ROTATE = 46;
    public const int USER_Z_UNROTATE = 47;
    public const int USER_VIEW_RESET = 48;
    public const int USER_COCKPIT_CAMERA_MODE = 49;
    public const int USER_LOOK_ROTATE_CAMERA_LEFT = 50;
    public const int USER_LOOK_ROTATE_CAMERA_RIGHT = 51;
    public const int USER_LOOK_ROTATE_CAMERA_UP = 52;
    public const int USER_LOOK_ROTATE_CAMERA_DOWN = 53;
    public const int USER_LOOK_ROTATE_CAMERA_RESET = 54;
    public const int USER_CHASE_CAMERA_MODE = 55;
    public const int USER_REARVIEW_CAMERA_MODE = 56;
    public const int USER_REARVIEW_CAMERA_MODE_OFF = 57;
    public const int USER_AFTERBURN = 58;
    public const int USER_AFTERBURN_OFF = 59;
    public const int USER_AFTERBURN_ON = 60;
    public const int USER_TOGGLE_AUTO_AVOIDANCE = 61;
    public const int USER_TOGGLE_AUTO_LEVEL = 62;
    public const int USER_TOGGLE_LEVEL_CAMERA = 63;
    public const int USER_WARP = 64;
    public const int USER_ENGINE_TOGGLE = 65;
    public const int USER_SET_THROTTLE = 66;
    public const int USER_INC_THROTTLE = 67;
    public const int USER_DEC_THROTTLE = 68;
    public const int USER_CRUISE = 69;
    public const int USER_THROTTLE_0 = 70;
    public const int USER_THROTTLE_10 = 71;
    public const int USER_THROTTLE_20 = 72;
    public const int USER_THROTTLE_25 = 73;
    public const int USER_THROTTLE_30 = 74;
    public const int USER_THROTTLE_40 = 75;
    public const int USER_THROTTLE_50 = 76;
    public const int USER_THROTTLE_60 = 77;
    public const int USER_THROTTLE_70 = 78;
    public const int USER_THROTTLE_75 = 79;
    public const int USER_THROTTLE_80 = 80;
    public const int USER_THROTTLE_90 = 81;
    public const int USER_THROTTLE_100 = 82;
    public const int USER_RADAR = 83;
    public const int USER_CONTACT_LIST = 84;
    public const int USER_RADAR_ZOOM = 85;
    public const int USER_SWITCH_TO_PLAYER_SHIP = 86;
    public const int USER_SWITCH_TO_WEAPON_LIST = 87;
    public const int USER_SWITCH_TO_TARGET = 88;
    public const int USER_FORMATION_LIST = 89;
    public const int USER_RADAR_ZOOM_IN = 90;
    public const int USER_RADAR_ZOOM_OUT = 91;
    public const int USER_RADIO = 92;
    public const int USER_CHAT = 93;
    public const int USER_STATUS = 94;
    public const int USER_TARGET = 95;
    public const int USER_STATUS_MODE = 96;
    public const int USER_TOGGLE_MAINFRAME = 97;
    public const int USER_NN = 98;
    public const int USER_NAV_MAP = 99;
    public const int USER_NAVMAP = 100;
    public const int USER_PLAYER_STATS = 101;
    public const int USER_INVENTORY = 102;
    public const int USER_STORY_STAR = 103;
    public const int USER_CHAT_WINDOW = 104;
    public const int USER_GROUP_WINDOW = 105;
    public const int USER_HELP = 106;
    public const int USER_INVENTORY_CLOSE = 107;
    public const int NN_TOGGLE_OPEN = 108;
    public const int USER_MINIMIZE_HUD = 109;
    public const int USER_DISPLAY_LAST_OBJECTIVE = 110;
    public const int USER_COLLECT_LOOT = 111;
    public const int USER_ACTIONS = 112;
    public const int USER_MANEUVER = 113;
    public const int USER_SET_MANEUVER_DIRECTION = 114;
    public const int USER_MANEUVER_WINDOW = 115;
    public const int USER_MANEUVER_TRAIL = 116;
    public const int USER_MANEUVER_AFTERBURNER = 117;
    public const int USER_MANEUVER_EVADE = 118;
    public const int USER_MANEUVER_ENGINEKILL = 119;
    public const int USER_MANEUVER_BRAKE_REVERSE = 120;
    public const int USER_MANEUVER_DOCK = 121;
    public const int USER_MANEUVER_GOTO = 122;
    public const int USER_MANEUVER_FACE = 123;
    public const int USER_MANEUVER_CRUISE = 124;
    public const int USER_MANEUVER_TRADE_LANE = 125;
    public const int USER_MANEUVER_DRASTIC_EVADE = 126;
    public const int USER_MANEUVER_FORMATION = 127;
    public const int USER_MANEUVER_STRAFE = 128;
    public const int USER_MANEUVER_TRAIL_CLOSER = 129;
    public const int USER_MANEUVER_TRAIL_FARTHER = 130;
    public const int USER_MANEUVER_CORKSCREW_EVADE = 131;
    public const int USER_MANEUVER_SLIDE_EVADE = 132;
    public const int USER_MANEUVER_SLIDE_EVADE_LEFT = 133;
    public const int USER_MANEUVER_SLIDE_EVADE_RIGHT = 134;
    public const int USER_MANEUVER_SLIDE_EVADE_UP = 135;
    public const int USER_MANEUVER_SLIDE_EVADE_DOWN = 136;
    public const int USER_ACTIVATE_MANEUVER = 137;
    public const int USER_SCAN_CARGO = 138;
    public const int USER_TRACTOR_BEAM = 139;
    public const int USER_JAMMER = 140;
    public const int USER_STEALTH = 141;
    public const int USER_CLOAK = 142;
    public const int USER_REPAIR_HEALTH = 143;
    public const int USER_REPAIR_SHIELD = 144;
    public const int USER_WEAPON_GROUP1 = 145;
    public const int USER_WEAPON_GROUP2 = 146;
    public const int USER_WEAPON_GROUP3 = 147;
    public const int USER_WEAPON_GROUP4 = 148;
    public const int USER_WEAPON_GROUP5 = 149;
    public const int USER_WEAPON_GROUP6 = 150;
    public const int USER_TOGGLE_WEAPON1 = 151;
    public const int USER_TOGGLE_WEAPON2 = 152;
    public const int USER_TOGGLE_WEAPON3 = 153;
    public const int USER_TOGGLE_WEAPON4 = 154;
    public const int USER_TOGGLE_WEAPON5 = 155;
    public const int USER_TOGGLE_WEAPON6 = 156;
    public const int USER_TOGGLE_WEAPON7 = 157;
    public const int USER_TOGGLE_WEAPON8 = 158;
    public const int USER_TOGGLE_WEAPON9 = 159;
    public const int USER_TOGGLE_WEAPON10 = 160;
    public const int USER_FIRE_WEAPON1 = 161;
    public const int USER_FIRE_WEAPON2 = 162;
    public const int USER_FIRE_WEAPON3 = 163;
    public const int USER_FIRE_WEAPON4 = 164;
    public const int USER_FIRE_WEAPON5 = 165;
    public const int USER_FIRE_WEAPON6 = 166;
    public const int USER_FIRE_WEAPON7 = 167;
    public const int USER_FIRE_WEAPON8 = 168;
    public const int USER_FIRE_WEAPON9 = 169;
    public const int USER_FIRE_WEAPON10 = 170;
    public const int USER_FIRE_WEAPON_GROUP1 = 171;
    public const int USER_FIRE_WEAPON_GROUP2 = 172;
    public const int USER_FIRE_WEAPON_GROUP3 = 173;
    public const int USER_FIRE_WEAPON_GROUP4 = 174;
    public const int USER_FIRE_WEAPON_GROUP5 = 175;
    public const int USER_FIRE_WEAPON_GROUP6 = 176;
    public const int USER_ASSIGN_WEAPON_GROUP1 = 177;
    public const int USER_ASSIGN_WEAPON_GROUP2 = 178;
    public const int USER_ASSIGN_WEAPON_GROUP3 = 179;
    public const int USER_ASSIGN_WEAPON_GROUP4 = 180;
    public const int USER_ASSIGN_WEAPON_GROUP5 = 181;
    public const int USER_ASSIGN_WEAPON_GROUP6 = 182;
    public const int USER_REMAPPABLE_LEFT = 183;
    public const int USER_REMAPPABLE_RIGHT = 184;
    public const int USER_REMAPPABLE_UP = 185;
    public const int USER_REMAPPABLE_DOWN = 186;
    public const int USER_FIRE_FORWARD = 187;
    public const int USER_LAUNCH_MISSILES = 188;
    public const int USER_LAUNCH_MINES = 189;
    public const int USER_LAUNCH_COUNTERMEASURES = 190;
    public const int USER_AUTO_TURRET = 191;
    public const int USER_LAUNCH_TORPEDOS = 192;
    public const int USER_LAUNCH_CRUISE_DISRUPTORS = 193;
    public const int USER_TURN = 194;
    public const int USER_NEXT_OBJECT = 195;
    public const int USER_PREV_OBJECT = 196;
    public const int USER_EXIT_GAME = 197;
    public const int USER_MANEUVER_FREE_FLIGHT = 198;
    public const int USER_FIRE_WEAPONS = 199;
    public const int USER_TURN_SHIP = 200;
    public const int USER_GROUP_INVITE = 201;
    public const int USER_TRADE_REQUEST = 202;
    public const int USER_SCREEN_SHOT = 203;
    public const int KEYMOD_SHIFT = 0x01;
    public const int KEYMOD_CONTROL = 0x04;
    public const int KEYMOD_ALT = 0x10;
    public const int KEY_BUTTON0 = -1;
    public const int KEY_BUTTON1 = -2;
    public const int KEY_BUTTON2 = -3;
    public const int KEY_BUTTON3 = -4;
    public const int KEY_BUTTON4 = -5;
    public const int KEY_BUTTON5 = -6;
    public const int KEY_BUTTON6 = -7;
    public const int KEY_BUTTON7 = -8;
    public const int KEY_WHEEL = -9;
    public const int KEYCMD_KEYDOWN = 1;
    public const int KEYCMD_KEYUP = 2;
    public const int KEYCMD_REPEAT = 4;
    public const int KEYCMD_SHIFT_IGNORE = 8;
}
