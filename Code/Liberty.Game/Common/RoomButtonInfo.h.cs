global using static Liberty.Game.Common.RoomButtonInfo_h;

namespace Liberty.Game.Common;

public partial class RoomButtonInfo
{
    public string? name;
    public string? roomSwitch;
    public string? virtualRoom;
    public string? setVirtualRoom;
    public int behavior;
    public uint stateSend;
    public uint stateRead;
    public string?[] stateTransitions = new string?[4];
}

public static partial class RoomButtonInfo_h
{
    public const int HOTSPOT_EXIT_DOOR = 1;
    public const int HOTSPOT_NEWS_VENDOR = 2;
    public const int HOTSPOT_MISSION_VENDOR = 3;
    public const int HOTSPOT_LAUNCH = 4;
    public const int HOTSPOT_START_DEALER = 5;
    public const int HOTSPOT_FRONT_DESK = 6;
    public const int HOTSPOT_START_SHIP_DEALER = 7;
    public const int HOTSPOT_START_EQUIP_DEALER = 8;
    public const int HOTSPOT_MOVE_RIGHT = 9;
    public const int HOTSPOT_MOVE_LEFT = 10;
    public const int HOTSPOT_VIRTUAL_ROOM = 11;
    public const int HOTSPOT_REPAIR = 12;
}
