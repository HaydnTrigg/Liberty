global using static Liberty.Game.Server.ControllerMessage;

namespace Liberty.Game.Server;

public enum ControllerMessage
{
    CONTROLLER_MSG_PLAYER_CHANGED = 0x00,
    CONTROLLER_MSG_BASE_ENTER = 0x01,
    CONTROLLER_MSG_BASE_EXIT = 0x02,
    CONTROLLER_MSG_SCAN_CARGO = 0x03,
    CONTROLLER_MSG_WRITE_SAVE = 0x04,
    CONTROLLER_MSG_CHARACTER_LOADED = 0x05,
    CONTROLLER_MSG_PLAYER_LAUNCH = 0x06,
    CONTROLLER_MSG_LOGIN = 0x07,
    CONTROLLER_MSG_LOGOUT = 0x08,
    CONTROLLER_MSG_GROUP_MEMBER_REMOVED = 0x09,
    CONTROLLER_MSG_GROUP_MEMBER_ADDED = 0x0A,
    CONTROLLER_MSG_COMM_COMPLETE = 0x0B,
    CONTROLLER_MSG_DESTROYED = 0x0C,
    CONTROLLER_MSG_DAMAGE = 0x0D,
    CONTROLLER_MSG_DOCK_CANCEL = 0x10,
    CONTROLLER_MSG_JUMP_OUT = 0x11,
    CONTROLLER_MSG_DOCK_REQUEST = 0x12,
    CONTROLLER_MSG_EQUIPMENT_LOOT = 0x13,
    CONTROLLER_MSG_LANE_REQUEST = 0x14,
    CONTROLLER_MSG_LANE_CANCEL = 0x15,
    CONTROLLER_MSG_TRADELANE_ENTER = 0x16,
    CONTROLLER_MSG_TRADELANE_LEAVE = 0x17,
    CONTROLLER_MSG_TRACTORED = 0x18,
    CONTROLLER_MSG_FORMATION_REQUEST = 0x19,
    CONTROLLER_MSG_FORMATION_CANCEL = 0x1A,
    CONTROLLER_MSG_GF_OBJ_SELECTED = 0x1B,
    CONTROLLER_MSG_GF_GOOD_BUY = 0x1C,
    CONTROLLER_MSG_GF_GOOD_SELL = 0x1D,
    CONTROLLER_MSG_GF_GOOD_VAPORIZED = 0x1E,
    CONTROLLER_MSG_HAIL = 0x1F,
    CONTROLLER_MSG_HEARTBEAT = 0x20,
    CONTROLLER_MSG_INTERFACE_ITEM_USED = 0x21,
    CONTROLLER_MSG_RTC_DONE = 0x22,
    CONTROLLER_MSG_JETTISON = 0x23,
    CONTROLLER_MSG_ABORT_MISSION = 0x24,
    CONTROLLER_MSG_SHIP_JUMPED = 0x25,
    CONTROLLER_MSG_JUMP_IN_COMPLETE = 0x26,
    CONTROLLER_MSG_DOCKED = 0x27,
    CONTROLLER_MSG_LAUNCH_COMPLETE = 0x28,
    CONTROLLER_MSG_LOCATION_ENTER = 0x29,
    CONTROLLER_MSG_LOCATION_EXIT = 0x2A,
    CONTROLLER_MSG_LOOT_CREATED = 0x2B,
    CONTROLLER_MSG_MISSION_RESPONSE = 0x2C,
    CONTROLLER_MSG_PHANTOM_ENTER = 0x2D,
    CONTROLLER_MSG_PHANTOM_LEAVE = 0x2E,
    CONTROLLER_MSG_MANEUVER = 0x2F,
    CONTROLLER_MSG_POPUP_DIALOG = 0x30,
    CONTROLLER_MSG_BEST_PATH = 0x31,
    CONTROLLER_MSG_FREE_TERMINAL = 0x32,
    CONTROLLER_MSG_PLAYER_STATS = 0x33,
    CONTROLLER_MSG_SHIP_CHANGED = 0x35,
    CONTROLLER_MSG_PLAYER_LAUNCHED = 0x36,
    CONTROLLER_MSG_PLAYER_SHIP_DESTROYED = 0x37,
    CONTROLLER_MSG_DEATH_FUSE = 0x38,
    CONTROLLER_MSG_OBJECT_DESTROYED = 0x39,
    CONTROLLER_MSG_SYSTEM_EXIT = 0x3A,
    CONTROLLER_MSG_SYSTEM_ENTER = 0x3B,
    CONTROLLER_MSG_CHARACTER_SELECTED = CONTROLLER_MSG_SYSTEM_ENTER,
    CONTROLLER_MSG_SYSTEM_LOADED = 0x3C,
    CONTROLLER_MSG_SYSTEM_UNLOADED = 0x3D,
    CONTROLLER_MSG_TIMER_EXPIRED = 0x3E,
    CONTROLLER_MSG_TRADE_RESPONSE = 0x3F,
    CONTROLLER_MSG_LOAD_GAME = 0x40,
    CONTROLLER_MSG_SAVE_GAME = 0x41,
}

public partial class ShipRequestMessage
{
    public uint ship;
    public uint target;
    public uint system;
}

public partial class DockRequestMessage
{
    public uint ship;
    public uint target;
    public uint system;
    public bool unknown0C;
}

public partial class LaneRequestMessage
{
    public uint ship;
    public uint target;
    public uint param;
    public uint system;
}

public partial class WriteSaveMessage
{
    public uint client;
    public CFile? file;
}

public partial class CharacterLoadedMessage
{
    public uint client;
    public INI_Reader? ini;
}

public partial class BestPathMessage
{
    public uint client;
    public uint id;
    public uint fromSystem;
    public Vector from;
    public Vector to;
    public uint toSystem;
}

public partial class JettisonMessage
{
    public uint ship;
    public ushort id;
    public uint good;
    public uint count;
}

public partial struct PlayerLaunchMessage
{
    public uint client;
    public uint @base;
}

public partial class PlayerLaunchedMessage
{
    public uint system;
    public uint client;
    public uint dockObject;
    public int dockIndex;
}

public partial class ManeuverMessage
{
    public uint client;
    public uint ship;
    public uint maneuver;
}

public partial class FreeTerminalMessage
{
    public uint client;
    public uint @object;
}

public partial class CommCompleteMessage
{
    public uint arg2;
    public uint system;
    public uint arg1;
    public uint arg3;
    public int result;
}

public partial class HailMessage
{
    public uint ship;
    public uint target;
    public uint system;
}

public partial class PhantomMessage
{
    public uint @object;
    public object? phantom;
    public uint system;
}

public partial class DeathFuseMessage
{
    public uint system;
    public uint @object;
    public uint type;
    public float time;
}

public partial class ShipDestroyedMessage
{
    public uint system;
    public uint client;
    public uint unknown08;
    public uint unknown0C;
}

public partial class DockedMessage
{
    public uint ship;
    public uint target;
    public uint host;
    public bool landed;
}

public partial class JumpOutMessage
{
    public uint ship;
    public uint gate;
    public uint system;
}

public partial class LootCreatedMessage
{
    public uint id;
    public uint owner;
    public uint good;
    public uint units;
}

public partial class TradelaneMessage
{
    public uint ship;
    public uint ring1;
    public uint ring2;
    public uint system;
}

public partial class TractoredMessage
{
    public uint loot;
    public uint ship;
    public ushort id;
    public uint good;
    public uint count;
}

public partial class ControllerArgs
{
    public uint id;
    public uint client;
}

public partial struct ControllerArgPair
{
    public uint arg1;
    public uint arg2;
}

public partial class MissionResponseMessage
{
    public uint id;
    public uint type;
    public bool accepted;
    public uint client;
}

public partial class ShipEventMessage
{
    public uint param;
    public uint ship;
}
