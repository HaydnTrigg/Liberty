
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
    public uint id = 0;
    public bool enter = false;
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

public partial class CDAPGFSelectObject : CDAPValuePacket
{
}

public partial class CDAPReqShipArch : CDAPValuePacket
{
}

public partial class CDAPReqEquipment : CDAPEquipListPacket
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
    public uint munition = 0;
    public uint attacker = 0;
    public uint target = 0;
    public ushort subObj = 0;
}

public partial class CDAPObjCollision : CDAPacket
{
    public uint target = 0;
    public ushort subObj = 0;
    public uint attacker = 0;
    public float damage = 0.0f;
}

public partial class CDAPBadLandsObjCollision : CDAPacket
{
    public uint @object = 0;
    public uint killer = 0;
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
    public uint ship = 0;
    public ushort id = 0;
    public ushort count = 0;
}

public partial class CDAPReqCollisionGroups : CDAPCollisionGroupList
{
}

public partial class CDAPReqHullStatus : CDAPFloatPacket
{
}

public partial class CDAPReqInvincibility : CDAPacket
{
    public uint ship = 0;
    public byte reason = 0;
    public bool enable = false;
}

public partial class CDAPReqDifficultyScale : CDAPFloatPacket
{
}

public partial class CDAPSetManeuver : CDAPValueTripletPacket
{
}

public partial class CDAPMissionResponse : CDAPacket
{
    public uint id = 0;
    public uint kind = 0;
    public bool accepted = false;
}

public partial class CDAPRequestEvent : CDAPacket
{
    public byte requestType = 0;
    public uint ship = 0;
    public uint target = 0;
    public uint param = 0;
    public sbyte noTimeout = 0;
}

public partial class CDAPRequestCancel : CDAPacket
{
    public byte requestType = 0;
    public uint ship = 0;
    public uint target = 0;
    public sbyte param = 0;
}

public partial class CDAPCommComplete : CDAPacket
{
    public uint sender = 0;
    public uint receiver = 0;
    public uint line = 0;
    public uint result = 0;
}

public partial class CDAPHail : CDAPValueTripletPacket
{
}

public partial class CDAPAbortMission : CDAPacket
{
}

public partial class CDAPRTCDone : CDAPValuePacket
{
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
    public const uint FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE = (PACKET_CLIENT << 16) | 0x0B;
    public const uint FLPACKET_CLIENT_OBJCOLLISION = (PACKET_CLIENT << 16) | 0x0C;
    public const uint FLPACKET_CLIENT_EXITBASE = (PACKET_CLIENT << 16) | 0x0D;
    public const uint FLPACKET_CLIENT_ENTERLOCATION = (PACKET_CLIENT << 16) | 0x0E;
    public const uint FLPACKET_CLIENT_EXITLOCATION = (PACKET_CLIENT << 16) | 0x0F;
    public const uint FLPACKET_CLIENT_REQUESTCREATESHIP = (PACKET_CLIENT << 16) | 0x10;
    public const uint FLPACKET_CLIENT_GFSELECTOBJECT = (PACKET_CLIENT << 16) | 0x13;
    public const uint FLPACKET_CLIENT_MISSIONRESPONSE = (PACKET_CLIENT << 16) | 0x14;
    public const uint FLPACKET_CLIENT_REQSHIPARCH = (PACKET_CLIENT << 16) | 0x15;
    public const uint FLPACKET_CLIENT_REQEQUIPMENT = (PACKET_CLIENT << 16) | 0x16;
    public const uint FLPACKET_CLIENT_REQADDITEM = (PACKET_CLIENT << 16) | 0x18;
    public const uint FLPACKET_CLIENT_REQREMOVEITEM = (PACKET_CLIENT << 16) | 0x19;
    public const uint FLPACKET_CLIENT_REQMODIFYITEM = (PACKET_CLIENT << 16) | 0x1A;
    public const uint FLPACKET_CLIENT_REQSETCASH = (PACKET_CLIENT << 16) | 0x1B;
    public const uint FLPACKET_CLIENT_REQCHANGECASH = (PACKET_CLIENT << 16) | 0x1C;
    public const uint FLPACKET_CLIENT_SAVEGAME = (PACKET_CLIENT << 16) | 0x1E;
    public const uint FLPACKET_CLIENT_MINEASTEROID = (PACKET_CLIENT << 16) | 0x20;
    public const uint FLPACKET_CLIENT_DOCK = (PACKET_CLIENT << 16) | 0x24;
    public const uint FLPACKET_CLIENT_CARGOSCAN = (PACKET_CLIENT << 16) | 0x2B;
    public const uint FLPACKET_CLIENT_SETMANEUVER = (PACKET_CLIENT << 16) | 0x2F;
    public const uint FLPACKET_CLIENT_REQUEST_EVENT = (PACKET_CLIENT << 16) | 0x31;
    public const uint FLPACKET_CLIENT_REQUEST_CANCEL = (PACKET_CLIENT << 16) | 0x32;
    public const uint FLPACKET_CLIENT_REQCOLLISIONGROUPS = (PACKET_CLIENT << 16) | 0x36;
    public const uint FLPACKET_CLIENT_COMMCOMPLETE = (PACKET_CLIENT << 16) | 0x37;
    public const uint FLPACKET_CLIENT_CREATENEWCHAR = (PACKET_CLIENT << 16) | 0x39;
    public const uint FLPACKET_CLIENT_DESTROYCHAR = (PACKET_CLIENT << 16) | 0x3A;
    public const uint FLPACKET_CLIENT_REQHULLSTATUS = (PACKET_CLIENT << 16) | 0x3B;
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
