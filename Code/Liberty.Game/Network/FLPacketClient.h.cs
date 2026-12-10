
namespace Liberty.Game.Network;

public partial class CDAPLogin : CDAPacket
{
    public SLoginData data;
}

public partial class CDAPRequestCharInfo : CDAPacket
{
}

public partial class CDAPCharacterIdPacket : CDAPacket
{
    public CHARACTER_ID id;
}

public partial class CDAPSelectCharacter : CDAPCharacterIdPacket
{
}

public partial class CDAPDestroyChar : CDAPCharacterIdPacket
{
}

public partial class CDAPRequestNewCharInfo : CDAPacket
{
}

public partial class CDAPCreateNewChar : CDAPacket
{
    public SCreateCharacterInfo data;
}

public partial class CDAPSaveGame : CDAPacket
{
    public CHARACTER_ID id;
    public ushort[]? description;
    public uint descriptionLength = 0;
}

public partial class CDAPSkipAutosave : CDAPacket
{
}

public partial class CDAPMissionSaveB : CDAPValuePacket
{
}

public partial class CDAPEnterBase : CDAPValuePacket
{
}

public partial class CDAPExitBase : CDAPValuePacket
{
}

public partial class CDAPEnterLocation : CDAPValuePacket
{
}

public partial class CDAPExitLocation : CDAPValuePacket
{
}

public partial class CDAPInfoRequestPacket : CDAPacket
{
    public uint unknown20 = 0;
    public bool unknown24 = false;
}

public partial class CDAPRequestBaseInfo : CDAPInfoRequestPacket
{
}

public partial class CDAPRequestLocationInfo : CDAPInfoRequestPacket
{
}

public partial class CDAPRequestLaunch : CDAPValuePacket
{
}

public partial class CDAPLaunchComplete : CDAPValuePairPacket
{
}

public partial class CDAPJumpInComplete : CDAPValuePairPacket
{
}

public partial class CDAPSystemSwitchOutComplete : CDAPValuePacket
{
}

public partial class CDAPRequestCreateShip : CDAPacket
{
}

public partial class CDAPDock : CDAPValuePacket
{
}

public partial class CDAPGFRequestShipInfo : CDAPacket
{
}

public partial class CDAPGFSelectObject : CDAPValuePacket
{
}

public partial class CDAPGFGoodBuy : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
}

public partial class CDAPGFGoodSell : CDAPValueTripletPacket
{
}

public partial class CDAPGFGoodVaporized : CDAPValueTripletPacket
{
}

public partial class CDAPReqShipArch : CDAPValuePacket
{
}

public partial class CDAPReqEquipment : CDAPEquipListPacket
{
}

public partial class CDAPReqCargo : CDAPEquipListPacket
{
}

public partial class CDAPReqAddItem : CDAPacket
{
    public uint goodID = 0;
    public int count = 0;
    public uint hardpointLength = 0;
    public float status = 0.0f;
    public bool mounted = false;
    public byte[]? hardpoint;
}

public partial class CDAPReqModifyItem : CDAPacket
{
    public int count = 0;
    public uint hardpointLength = 0;
    public uint slotID = 0;
    public float status = 0.0f;
    public bool mounted = false;
    public byte[]? hardpoint;
}

public partial class CDAPReqRemoveItem : CDAPValuePairPacket
{
}

public partial class CDAPReqSetCash : CDAPValuePacket
{
}

public partial class CDAPReqChangeCash : CDAPValuePacket
{
}

public partial class CDAPCargoScan : CDAPValuePairPacket
{
}

public partial class CDAPMunCollision : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public PacketVector pos;
}

public partial class CDAPObjCollision : CDAPacket
{
    public uint unknown20 = 0;
    public ushort unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public float unknown30 = 0.0f;
}

public partial class CDAPBadLandsObjCollision : CDAPacket
{
    public uint unknown20 = 0;
    public ushort unknown24 = 0;
    public uint unknown28 = 0;
}

public partial class CDAPMineAsteroid : CDAPacket
{
    public uint systemID = 0;
    public PacketVector pos;
    public uint crateID = 0;
    public uint lootID = 0;
    public uint count = 0;
}

public partial class CDAPRequestUseItem : CDAPacket
{
    public uint unknown20 = 0;
    public ushort unknown24 = 0;
    public ushort unknown26 = 0;
}

public partial class CDAPReqCollisionGroups : CDAPCollisionGroupList
{
}

public partial class CDAPReqHullStatus : CDAPFloatPacket
{
}

public partial class CDAPReqInvincibility : CDAPacket
{
    public uint unknown20 = 0;
    public byte unknown24 = 0;
    public bool unknown25 = false;
}

public partial class CDAPReqDifficultyScale : CDAPFloatPacket
{
}

public partial class CDAPSetManeuver : CDAPValueTripletPacket
{
}

public partial class CDAPMissionResponse : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public bool unknown28 = false;
}

public partial class CDAPRequestEvent : CDAPacket
{
    public byte unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
    public sbyte unknown30 = 0;
}

public partial class CDAPRequestCancel : CDAPacket
{
    public byte unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public sbyte unknown2C = 0;
}

public partial class CDAPCommComplete : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
}

public partial class CDAPHail : CDAPValueTripletPacket
{
}

public partial class CDAPInterfaceItemUsed : CDAPValuePacket
{
}

public partial class CDAPAbortMission : CDAPValuePacket
{
}

public partial class CDAPRTCDone : CDAPValuePacket
{
}

public partial class CDAPDbgCreateShip : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
    public uint unknown30 = 0;
    public PacketVector unknown34;
    public PacketVector unknown40;
    public PacketQuaternion unknown4C = new();
    public uint unknown5C = 0;
    public ushort[]? unknown60;
    public uint unknown64 = 0;
    public uint unknown68 = 0;
    public uint unknown6C = 0;
    public uint unknown70 = 0;
    public uint unknown74 = 0;
    public uint unknown78 = 0;
    public uint unknown7C = 0;
    public uint unknown80 = 0;
    public uint[]? unknown84;
    public byte[]? unknown88;
    public byte[]? unknown8C;
}

public partial class CDAPDbgLoadSystem : CDAPacket
{
    public byte[]? unknown20;
    public uint unknown24 = 0;
}

public partial class CDAPDbgFreeSystem : CDAPacket
{
}

public partial class CDAPDbgDestroyObject : CDAPacket
{
    public uint unknown20 = 0;
    public ushort unknown24 = 0;
}

public partial class CDAPDbgRelocateShip : CDAPacket
{
    public uint unknown20 = 0;
    public PacketVector unknown24;
}

public partial class CDAPDbgConsole : CDAPacket
{
    public uint unknown20 = 0;
    public byte[] text = new byte[128];
}

public static partial class Globals
{
    public const uint FLPACKET_CLIENT_LOGIN = (PACKET_CLIENT << 16) | 0x01;
    public const uint FLPACKET_CLIENT_MUNCOLLISION = (PACKET_CLIENT << 16) | 0x03;
    public const uint FLPACKET_CLIENT_REQUESTLAUNCH = (PACKET_CLIENT << 16) | 0x04;
    public const uint FLPACKET_CLIENT_REQUESTCHARINFO = (PACKET_CLIENT << 16) | 0x05;
    public const uint FLPACKET_CLIENT_SELECTCHARACTER = (PACKET_CLIENT << 16) | 0x06;
    public const uint FLPACKET_CLIENT_ENTERBASE = (PACKET_CLIENT << 16) | 0x07;
    public const uint FLPACKET_CLIENT_REQUESTBASEINFO = (PACKET_CLIENT << 16) | 0x08;
    public const uint FLPACKET_CLIENT_REQUESTLOCATIONINFO = (PACKET_CLIENT << 16) | 0x09;
    public const uint FLPACKET_CLIENT_GFREQUESTSHIPINFO = (PACKET_CLIENT << 16) | 0x0A;
    public const uint FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE = (PACKET_CLIENT << 16) | 0x0B;
    public const uint FLPACKET_CLIENT_OBJCOLLISION = (PACKET_CLIENT << 16) | 0x0C;
    public const uint FLPACKET_CLIENT_EXITBASE = (PACKET_CLIENT << 16) | 0x0D;
    public const uint FLPACKET_CLIENT_ENTERLOCATION = (PACKET_CLIENT << 16) | 0x0E;
    public const uint FLPACKET_CLIENT_EXITLOCATION = (PACKET_CLIENT << 16) | 0x0F;
    public const uint FLPACKET_CLIENT_REQUESTCREATESHIP = (PACKET_CLIENT << 16) | 0x10;
    public const uint FLPACKET_CLIENT_GFGOODSELL = (PACKET_CLIENT << 16) | 0x11;
    public const uint FLPACKET_CLIENT_GFGOODBUY = (PACKET_CLIENT << 16) | 0x12;
    public const uint FLPACKET_CLIENT_GFSELECTOBJECT = (PACKET_CLIENT << 16) | 0x13;
    public const uint FLPACKET_CLIENT_MISSIONRESPONSE = (PACKET_CLIENT << 16) | 0x14;
    public const uint FLPACKET_CLIENT_REQSHIPARCH = (PACKET_CLIENT << 16) | 0x15;
    public const uint FLPACKET_CLIENT_REQEQUIPMENT = (PACKET_CLIENT << 16) | 0x16;
    public const uint FLPACKET_CLIENT_REQCARGO = (PACKET_CLIENT << 16) | 0x17;
    public const uint FLPACKET_CLIENT_REQADDITEM = (PACKET_CLIENT << 16) | 0x18;
    public const uint FLPACKET_CLIENT_REQREMOVEITEM = (PACKET_CLIENT << 16) | 0x19;
    public const uint FLPACKET_CLIENT_REQMODIFYITEM = (PACKET_CLIENT << 16) | 0x1A;
    public const uint FLPACKET_CLIENT_REQSETCASH = (PACKET_CLIENT << 16) | 0x1B;
    public const uint FLPACKET_CLIENT_REQCHANGECASH = (PACKET_CLIENT << 16) | 0x1C;
    public const uint FLPACKET_CLIENT_SAVEGAME = (PACKET_CLIENT << 16) | 0x1E;
    public const uint FLPACKET_CLIENT_MINEASTEROID = (PACKET_CLIENT << 16) | 0x20;
    public const uint FLPACKET_CLIENT_DBGCREATESHIP = (PACKET_CLIENT << 16) | 0x22;
    public const uint FLPACKET_CLIENT_DBGLOADSYSTEM = (PACKET_CLIENT << 16) | 0x23;
    public const uint FLPACKET_CLIENT_DOCK = (PACKET_CLIENT << 16) | 0x24;
    public const uint FLPACKET_CLIENT_DBGDESTROYOBJECT = (PACKET_CLIENT << 16) | 0x25;
    public const uint FLPACKET_CLIENT_CARGOSCAN = (PACKET_CLIENT << 16) | 0x2B;
    public const uint FLPACKET_CLIENT_DBGCONSOLE = (PACKET_CLIENT << 16) | 0x2D;
    public const uint FLPACKET_CLIENT_DBGFREESYSTEM = (PACKET_CLIENT << 16) | 0x2E;
    public const uint FLPACKET_CLIENT_SETMANEUVER = (PACKET_CLIENT << 16) | 0x2F;
    public const uint FLPACKET_CLIENT_DBGRELOCATE_SHIP = (PACKET_CLIENT << 16) | 0x30;
    public const uint FLPACKET_CLIENT_REQUEST_EVENT = (PACKET_CLIENT << 16) | 0x31;
    public const uint FLPACKET_CLIENT_REQUEST_CANCEL = (PACKET_CLIENT << 16) | 0x32;
    public const uint FLPACKET_CLIENT_INTERFACEITEMUSED = (PACKET_CLIENT << 16) | 0x35;
    public const uint FLPACKET_CLIENT_REQCOLLISIONGROUPS = (PACKET_CLIENT << 16) | 0x36;
    public const uint FLPACKET_CLIENT_COMMCOMPLETE = (PACKET_CLIENT << 16) | 0x37;
    public const uint FLPACKET_CLIENT_REQUESTNEWCHARINFO = (PACKET_CLIENT << 16) | 0x38;
    public const uint FLPACKET_CLIENT_CREATENEWCHAR = (PACKET_CLIENT << 16) | 0x39;
    public const uint FLPACKET_CLIENT_DESTROYCHAR = (PACKET_CLIENT << 16) | 0x3A;
    public const uint FLPACKET_CLIENT_REQHULLSTATUS = (PACKET_CLIENT << 16) | 0x3B;
    public const uint FLPACKET_CLIENT_GFGOODVAPORIZED = (PACKET_CLIENT << 16) | 0x3C;
    public const uint FLPACKET_CLIENT_BADLANDSOBJCOLLISION = (PACKET_CLIENT << 16) | 0x3D;
    public const uint FLPACKET_CLIENT_LAUNCHCOMPLETE = (PACKET_CLIENT << 16) | 0x3E;
    public const uint FLPACKET_CLIENT_HAIL = (PACKET_CLIENT << 16) | 0x3F;
    public const uint FLPACKET_CLIENT_REQUEST_USE_ITEM = (PACKET_CLIENT << 16) | 0x40;
    public const uint FLPACKET_CLIENT_ABORT_MISSION = (PACKET_CLIENT << 16) | 0x41;
    public const uint FLPACKET_CLIENT_SKIP_AUTOSAVE = (PACKET_CLIENT << 16) | 0x42;
    public const uint FLPACKET_CLIENT_JUMPINCOMPLETE = (PACKET_CLIENT << 16) | 0x43;
    public const uint FLPACKET_CLIENT_REQINVINCIBILITY = (PACKET_CLIENT << 16) | 0x44;
    public const uint FLPACKET_CLIENT_MISSIONSAVEB = (PACKET_CLIENT << 16) | 0x45;
    public const uint FLPACKET_CLIENT_REQDIFFICULTYSCALE = (PACKET_CLIENT << 16) | 0x46;
    public const uint FLPACKET_CLIENT_RTCDONE = (PACKET_CLIENT << 16) | 0x47;
}
