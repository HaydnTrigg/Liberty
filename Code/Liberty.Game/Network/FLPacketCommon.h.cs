global using static Liberty.Game.Network.FLPacketCommon_h;

namespace Liberty.Game.Network;

public partial class CDAPValuePacket : CDAPacket
{
    public uint unknown20 = 0;
}

public partial class CDAPValuePairPacket : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
}

public partial class CDAPValueTripletPacket : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
}

public partial class CDAPFloatPacket : CDAPacket
{
    public float unknown20 = 0.0f;
}

public partial class CDAPCollisionGroupList : CDAPacket
{
    public void SetGroups(StdList<CollisionGroupDesc> list)
    {
        groups.CopyFrom(list);
    }

    public StdList<CollisionGroupDesc> GetGroups()
    {
        return groups;
    }

    public StdList<CollisionGroupDesc> groups = new();
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 44)]
public partial struct UpdateObjectData
{
    public UpdateObjectData()
    {
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public sbyte state = 0;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public uint objID = 0;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public PacketVector pos;
    [global::System.Runtime.InteropServices.FieldOffset(20)] public PacketQuaternion dir = new();
    [global::System.Runtime.InteropServices.FieldOffset(36)] public float timestamp = 0.0f;
    [global::System.Runtime.InteropServices.FieldOffset(40)] public float throttle = 0.0f;
}

public partial class CDAPUpdateObject : CDAPacket
{
    public UpdateObjectData data = new();
}

public partial class CDAPFireWeapon : CDAPacket
{
    public uint @object = 0;
    public PacketVector target;
    public StdVector<ushort> hpIds = new();
}

public partial class CDAPSetTarget : CDAPacket
{
    public uint ship = 0;
    public uint target = 0;
    public ushort slot = 0;
    public ushort subObjID = 0;
}

public partial class CDAPChatMsg : CDAPacket
{
    public CHAT_ID to;
    public CHAT_ID from;
    public uint dataSize = 0;
    public byte[]? data;
}

public partial class CDAPActivateEquip : CDAPacket
{
    public uint ship = 0;
    public bool activate = false;
    public ushort id = 0;
}

public partial class CDAPActivateCruise : CDAPacket
{
    public uint ship = 0;
    public bool activate = false;
    public bool unknown25 = false;
}

public partial class CDAPActivateThrusters : CDAPacket
{
    public uint ship = 0;
    public bool activate = false;
}

public partial class CDAPGoTradelane : CDAPacket
{
    public uint ship = 0;
    public uint ring1 = 0;
    public uint ring2 = 0;
    public bool instant = false;
}

public partial class CDAPStopTradelane : CDAPacket
{
    public uint ship = 0;
    public uint ring1 = 0;
    public uint ring2 = 0;
}

public partial class CDAPPlayerTrade : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
    public bool unknown30 = false;
    public uint unknown34 = 0xFFFFFFFF;
    public uint unknown38 = 0;
    public float unknown3C = 0.0f;
    public ushort unknown40 = 0;
}

public partial class CDAPJettisonCargo : CDAPacket
{
    public uint ship = 0;
    public ushort slot = 0;
    public uint count = 0;
}

public partial class CDAPTractorObjects : CDAPacket
{
    public uint ship = 0;
    public ushort unknown24 = 0;
    public StdVector<uint> objects = new();
}

public partial class CDAPPopUpDialog : CDAPacket
{
    public FmtStr title = new();
    public FmtStr text = new();
    public uint button = 0;

    protected override void Destruct()
    {
        text.Delete();
        title.Delete();
        base.Destruct();
    }
}

public partial class CDAPSetWeaponGroup : CDAPacket
{
    public string groups = "";
}

public partial class CDAPSetVisitedState : CDAPacket
{
    public StdVector<VisitEntry> visits = new();
}

public partial class CDAPRequestBestPath : CDAPacket
{
    public BestPath path = new();
}

public partial class CDAPRequestPlayerStats : CDAPacket
{
    public bool answer = false;
    public PlayerStats stats = new();
}

public partial class CDAPRequestGroupPositions : CDAPacket
{
    public StdVector<GroupPosition> positions = new();
}

public partial class CDAPSetMissionLog : CDAPacket
{
    public MissionLogData log = new();
}

public partial class CDAPSetInterfaceState : CDAPacket
{
    public int state = 0;
}

public partial class CDAPRequestRankLevel : CDAPacket
{
    public int level = 0;
}

public static partial class Globals
{
    public const uint FLPACKET_COMMON_UPDATEOBJECT = (PACKET_COMMON << 16) | 0x01;
    public const uint FLPACKET_COMMON_FIREWEAPON = (PACKET_COMMON << 16) | 0x02;
    public const uint FLPACKET_COMMON_SETTARGET = (PACKET_COMMON << 16) | 0x04;
    public const uint FLPACKET_COMMON_CHATMSG = (PACKET_COMMON << 16) | 0x05;
    public const uint FLPACKET_COMMON_ACTIVATEEQUIP = (PACKET_COMMON << 16) | 0x08;
    public const uint FLPACKET_COMMON_ACTIVATECRUISE = (PACKET_COMMON << 16) | 0x0E;
    public const uint FLPACKET_COMMON_GOTRADELANE = (PACKET_COMMON << 16) | 0x0F;
    public const uint FLPACKET_COMMON_STOPTRADELANE = (PACKET_COMMON << 16) | 0x10;
    public const uint FLPACKET_COMMON_SET_WEAPON_GROUP = (PACKET_COMMON << 16) | 0x11;
    public const uint FLPACKET_COMMON_PLAYER_TRADE = (PACKET_COMMON << 16) | 0x12;
    public const uint FLPACKET_COMMON_SET_VISITED_STATE = (PACKET_COMMON << 16) | 0x13;
    public const uint FLPACKET_COMMON_JETTISONCARGO = (PACKET_COMMON << 16) | 0x14;
    public const uint FLPACKET_COMMON_ACTIVATETHRUSTERS = (PACKET_COMMON << 16) | 0x15;
    public const uint FLPACKET_COMMON_REQUEST_BEST_PATH = (PACKET_COMMON << 16) | 0x16;
    public const uint FLPACKET_COMMON_REQUEST_GROUP_POSITIONS = (PACKET_COMMON << 16) | 0x17;
    public const uint FLPACKET_COMMON_REQUEST_PLAYER_STATS = (PACKET_COMMON << 16) | 0x18;
    public const uint FLPACKET_COMMON_SET_MISSION_LOG = (PACKET_COMMON << 16) | 0x19;
    public const uint FLPACKET_COMMON_REQUEST_RANK_LEVEL = (PACKET_COMMON << 16) | 0x1A;
    public const uint FLPACKET_COMMON_POP_UP_DIALOG = (PACKET_COMMON << 16) | 0x1B;
    public const uint FLPACKET_COMMON_SET_INTERFACE_STATE = (PACKET_COMMON << 16) | 0x1C;
    public const uint FLPACKET_COMMON_TRACTOROBJECTS = (PACKET_COMMON << 16) | 0x1D;
}

public static partial class FLPacketCommon_h
{

    public const int PLAYERTRADE_INITIATE = 0x01;
    public const int PLAYERTRADE_TERMINATE = 0x02;
    public const int PLAYERTRADE_SET_MONEY = 0x04;
    public const int PLAYERTRADE_ADD_EQUIP = 0x08;
    public const int PLAYERTRADE_DEL_EQUIP = 0x10;
    public const int PLAYERTRADE_REQUEST = 0x20;
    public const int PLAYERTRADE_ACCEPT = 0x40;
    public const int PLAYERTRADE_STOP_REQUEST = 0x80;
}
