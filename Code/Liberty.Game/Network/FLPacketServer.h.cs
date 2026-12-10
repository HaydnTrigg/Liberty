global using static Liberty.Game.Network.FLPacketServer_h;

namespace Liberty.Game.Network;

public partial class CDAPConnectResponse : CDAPValuePacket
{
}

public partial class CDAPLoginResponse : CDAPacket
{
    public byte response = 0;
}

public partial class CDAPCharacterInfo : CDAPacket
{
    public partial class Character
    {
        public CHARACTER_ID id = new();
        public byte isNewGame = 0;
        public byte isAutoSave = 0;
        public byte inUse = 0;
        public string name = "";
        public string description = "";
        public uint descriptionStrID = 0;
        public uint timeLow = 0;
        public uint timeHigh = 0;
        public uint ship = 0;
        public uint money = 0;
        public uint system = 0;
        public uint @base = 0;
        public uint room = 0;
        public uint voice = 0;
        public uint rank = 0;
        public float hullStatus = 0.0f;
        public PacketEquipList equipment = new();
        public StdList<CollisionGroupDesc> collisionGroups = new();
        public PacketCostume? costume;
        public PacketCostume? commCostume;
    }

    public uint failedSaves = 0;
    public StdList<CDAPCharacterInfo.Character?> characters = new();
}

public partial class CDAPCharSelectVerified : CDAPacket
{
    public uint reputation = 0;
    public bool accepted = false;
}

public partial class CDAPGFUpdateChar : CDAPacket
{
    public CharacterProperties character = new();
}

public partial class CDAPGFCompleteCharList : CDAPValuePacket
{
}

public partial class CDAPGFDestroyCharacter : CDAPValuePairPacket
{
}

public partial class CDAPSetStartRoom : CDAPValuePairPacket
{
}

public partial class CDAPCreateShip : CDAPCreateObjectPacket
{
    public bool usingTradelane = false;
    public PacketVector velocity;
    public uint ownerPlayer = 0;
    public byte rank = 0;
    public ushort groupID = 0;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public uint nameLength = 0;
    public ushort[]? name;
    public uint affiliation = 0;
    public float attitude = 0.0f;
    public bool flagged = false;
}

public partial class CDAPCreateSolar : CDAPCreateObjectPacket
{
    public bool flagged = false;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public uint affiliation = 0;
    public float attitude = 0.0f;

}

public partial class CDAPCreateGuided : CDAPacket
{
    public uint archID = 0;
    public uint ownerID = 0;
    public ushort launcherID = 0;
    public uint targetID = 0;
    public ushort targetSubObj = 0;
    public uint id = 0;
    public PacketVector position;
    public PacketQuaternion orientation = new();
}

public partial class CDAPCreateMine : CDAPacket
{
    public uint id = 0;
    public uint archID = 0;
    public uint ownerID = 0;
    public ushort launcherID = 0;
    public PacketQuaternion orientation = new();
    public PacketVector position;
    public PacketVector velocity;
    public PacketVector angularVelocity;
}

public partial class CDAPCreateCounter : CDAPacket
{
    public uint archID = 0;
    public uint id = 0;
    public uint ownerID = 0;
    public ushort launcherID = 0;
    public PacketQuaternion orientation = new();
    public PacketVector position;
    public PacketVector velocity;
    public PacketVector angularVelocity;
}

public partial class CDAPCreateLoot : CDAPacket
{
    public partial struct Item
    {
        public Item()
        {
        }

        public uint id = 0;
        public uint contentsArchID = 0;
        public float contentsHitPts = 0.0f;
        public ushort units = 0;
        public uint archID = 0;
        public float hitPts = 0.0f;
        public uint name = 0;
        public PacketVector position;
        public PacketVector velocity;
        public PacketQuaternion orientation = new();
        public bool flagged = false;
        public bool temporary = false;
    }

    public void AddItem(in CDAPCreateLoot.Item item)
    {
        items.push_back(item);
    }

    public uint ownerID = 0;
    public byte reason = 0;
    public StdList<CDAPCreateLoot.Item> items = new();
}

public partial class CDAPExplodeAsteroidMine : CDAPacket
{
    public uint asteroid = 0;
    public PacketVector position;
}

public partial class CDAPDamageSpaceObj : CDAPacket
{
    public void GetDamage(DamageList list)
    {
        list.CopyFrom(damage);
    }

    public void SetDamage(DamageList list)
    {
        damage.CopyFrom(list);
    }

    public uint @object = 0;
    public DamageList damage = new();

}

public partial class CDAPDestroyObject : CDAPacket
{
    public uint @object = 0;
    public byte destroyType = 0;
}

public partial class CDAPActivateObject : CDAPacket
{
    public uint id = 0;
    public byte active = 0;
    public uint index = 0;
}

public partial class CDAPItemTractored : CDAPacket
{
    public uint loot = 0;
    public uint ship = 0;
    public ushort tractor = 0;
    public ushort count = 0;
}

public partial class CDAPSetHullStatus : CDAPFloatPacket
{
}

public partial class CDAPSetCollisionGroups : CDAPCollisionGroupList
{
}

public partial class CDAPBurnFuse : CDAPacket
{
    public uint inflictor = 0;
    public uint @object = 0;
    public uint fuse = 0;
    public ushort subObj = 0;
    public float fuseTime = 0.0f;
    public float lifetime = -1.0f;
    public byte lit = 0;
}

public partial class CDAPFormationUpdate : CDAPacket
{
    public uint ship = 0;
    public PacketVector offset;
}

public partial class CDAPSetDirective : CDAPacket
{
    public FLPACKET_SETDIRECTIVE directive = new();
}

public partial class CDAPUseItem : CDAPacket
{
    public uint ship = 0;
    public ushort id = 0;
    public ushort count = 0;
}

public partial class CDAPMarkObj : CDAPacket
{
    public uint @object = 0;
    public byte mark = 0;
}

public partial class CDAPMiscObjUpdate : CDAPacket
{
    public ushort flags = 0;
    public uint player = 0;
    public uint ship = 0;
    public ushort rank = 0;
    public uint system = 0;
    public uint group = 0;
    public uint mission = 0;
    public uint setBy = 0;
    public string motd = "";
    public uint affiliation = 0xFFFFFFFF;
    public StdVector<uint> formation = new();
}

public partial class CDAPObjectCargoUpdate : CDAPacket
{
    public uint @object = 0;
    public uint archID = 0;
    public ushort id = 0;
    public ushort count = 1;
    public float status = 1.0f;
    public byte temporary = 0;
}

public partial class CDAPRemoteObjectCargoUpdate : CDAPEquipListPacket
{
    public uint ship = 0;
}

public partial class CDAPScanNotify : CDAPValuePairPacket
{
}

public partial class CDAPLaunch : CDAPacket
{
    public uint ship = 0;
    public uint from = 0;
    public uint dock = 0;
    public PacketVector position;
    public PacketQuaternion orientation = new();
}

public partial class CDAPLand : CDAPValueTripletPacket
{
}

public partial class CDAPSystemSwitchOut : CDAPValuePairPacket
{
}

public partial class CDAPSystemSwitchIn : CDAPacket
{
    public uint ship = 0;
    public uint gateType = 0;
    public PacketVector position;
    public PacketQuaternion orientation = new();
}

public partial class CDAPRequestCreateShipResp : CDAPacket
{
    public bool response = false;
    public uint ship = 0;
}

public partial class CDAPSetShipArch : CDAPValuePacket
{
}

public partial class CDAPSetEquipment : CDAPEquipListPacket
{
}

public partial class CDAPSetAddItem : CDAPacket
{
    public uint archID = 0;
    public uint count = 0;
    public uint hardpointLength = 0;
    public uint combined = 0;
    public uint id = 0;
    public float status = 0.0f;
    public bool equipped = false;
    public bool temporary = false;
    public byte[]? hardpoint;
}

public partial class CDAPSetRemoveItem : CDAPValueTripletPacket
{
}

public partial class CDAPSetCash : CDAPValuePacket
{
}

public partial class CDAPSetReputation : CDAPacket
{
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public float attitude = 0.0f;
    public StdList<FLPACKET_REPRELATION> relations = new();
    public uint target = 0;
    public uint affiliation = 0xFFFFFFFF;
    public uint nameLength = 0;
    public ushort[]? name;
}

public partial class CDAPRequestSpaceScript : CDAPacket
{
    public uint @object = 0;
    public uint scriptLength = 0;
    public Vector offset;
    public bool withoutOffset = true;
    public byte[]? script;
}

public partial class CDAPSetMissionObjectiveState : CDAPacket
{
    public uint mission = 0;
    public uint index = 0;
    public ushort state = 0;
}

public partial class CDAPSetMissionObjectives : CDAPacket
{
    public partial class Objective
    {
        public byte state = 0;
        public FmtStr text = new();

    }

    public uint mission = 0;
    public uint missionType = 0;
    public FmtStr title = new();
    public FmtStr text = new();
    public StdList<CDAPSetMissionObjectives.Objective?> objectives = new();
}

public partial class CDAPSetMissionMessage : CDAPacket
{
    public FmtStr text = new();
    public uint kind = 0;

}

public partial class CDAPRequestReturned : CDAPacket
{
    public uint ship = 0;
    public byte requestType = 0;
    public sbyte response = 0;
    public sbyte param = 0;
}

public partial class CDAPSetCamera : CDAPacket
{
    public PacketVector position;
    public PacketQuaternion orientation = new();
}

public partial class CDAPRevertCamera : CDAPacket
{
}

public partial class CDAPLoadHint : CDAPacket
{
    public CostumeHint hint = new();

}

public partial class CDAPSendComm : CDAPacket
{
    public uint sender = 0;
    public uint receiver = 0;
    public uint voice = 0;
    public Costume costume = new();
    public uint name = 0;
    public uint[]? lines;
    public sbyte lineCount = 0;
    public uint kind = 0;
    public float radioSilence = 0.0f;
    public bool hasCostume = true;
}

public partial class CDAPSendNNMessage : CDAPValuePacket
{
}

public partial class CDAPSetMusic : CDAPacket
{
    public uint spaceMusic = 0;
    public uint dangerMusic = 0;
    public uint battleMusic = 0;
    public uint overrideMusic = 0;
    public bool playOnce = false;
    public float crossFadeDuration = 0.0f;
}

public partial class CDAPCancelMusic : CDAPacket
{
}

public partial class CDAPPlaySoundEffect : CDAPValuePacket
{
}

public partial class CDAPMissionSaveA : CDAPValuePacket
{
}

public partial class CDAPPlayerList : CDAPacket
{
    public uint action = 3;
    public ushort[]? name;
    public uint player = 0;
    public byte quiet = 0;
}

public partial class CDAPGFScriptBehavior : CDAPacket
{
    public ScriptBehavior behavior = new();

}

public partial class CDAPGFUpdateMissionComputer : CDAPacket
{
    public MissionVendorProperties mission = new();

}

public partial class CDAPGFUpdateNewsBroadcast : CDAPacket
{
    public NewsBroadcastProperties news = new();

}

public partial class CDAPGFUpdateAmbientScript : CDAPacket
{
    public AmbientScriptProperties script = new();
}

public partial class CDAPGFMissionVendorAcceptance : CDAPacket
{
    public MissionVendorAcceptance acceptance = new();

}

public partial class CDAPGFMissionVendorWhyEmpty : CDAPacket
{
    public byte reason = 0;
}

public partial class CDAPGFCompleteMissionComputerList : CDAPValuePacket
{
}

public partial class CDAPGFCompleteNewsBroadcastList : CDAPValuePacket
{
}

public partial class CDAPGFCompleteScriptBehaviorList : CDAPValuePacket
{
}

public partial class CDAPGFCompleteAmbientScriptList : CDAPValuePacket
{
}

public partial class CDAPGFDestroyMissionComputer : CDAPValuePairPacket
{
}

public partial class CDAPGFDestroyNewsBroadcast : CDAPValuePairPacket
{
}

public partial class CDAPGFDestroyScriptBehavior : CDAPValuePairPacket
{
}

public partial class CDAPGFDestroyAmbientScript : CDAPValuePairPacket
{
}

public static partial class Globals
{
    public const uint FLPACKET_SERVER_CONNECTRESPONSE = (PACKET_SERVER << 16) | 0x01;
    public const uint FLPACKET_SERVER_LOGINRESPONSE = (PACKET_SERVER << 16) | 0x02;
    public const uint FLPACKET_SERVER_CHARACTERINFO = (PACKET_SERVER << 16) | 0x03;
    public const uint FLPACKET_SERVER_CREATESHIP = (PACKET_SERVER << 16) | 0x04;
    public const uint FLPACKET_SERVER_DAMAGEOBJECT = (PACKET_SERVER << 16) | 0x05;
    public const uint FLPACKET_SERVER_DESTROYOBJECT = (PACKET_SERVER << 16) | 0x06;
    public const uint FLPACKET_SERVER_LAUNCH = (PACKET_SERVER << 16) | 0x07;
    public const uint FLPACKET_SERVER_CHARSELECTVERIFIED = (PACKET_SERVER << 16) | 0x08;
    public const uint FLPACKET_SERVER_ACTIVATEOBJECT = (PACKET_SERVER << 16) | 0x0A;
    public const uint FLPACKET_SERVER_LAND = (PACKET_SERVER << 16) | 0x0B;
    public const uint FLPACKET_SERVER_SETSTARTROOM = (PACKET_SERVER << 16) | 0x0D;
    public const uint FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST = (PACKET_SERVER << 16) | 0x0E;
    public const uint FLPACKET_SERVER_GFCOMPLETECHARLIST = (PACKET_SERVER << 16) | 0x0F;
    public const uint FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST = (PACKET_SERVER << 16) | 0x10;
    public const uint FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST = (PACKET_SERVER << 16) | 0x11;
    public const uint FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST = (PACKET_SERVER << 16) | 0x13;
    public const uint FLPACKET_SERVER_GFDESTROYNEWSBROADCAST = (PACKET_SERVER << 16) | 0x14;
    public const uint FLPACKET_SERVER_GFDESTROYCHARACTER = (PACKET_SERVER << 16) | 0x15;
    public const uint FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER = (PACKET_SERVER << 16) | 0x16;
    public const uint FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR = (PACKET_SERVER << 16) | 0x17;
    public const uint FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT = (PACKET_SERVER << 16) | 0x19;
    public const uint FLPACKET_SERVER_GFSCRIPTBEHAVIOR = (PACKET_SERVER << 16) | 0x1A;
    public const uint FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER = (PACKET_SERVER << 16) | 0x1D;
    public const uint FLPACKET_SERVER_GFUPDATENEWSBROADCAST = (PACKET_SERVER << 16) | 0x1E;
    public const uint FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT = (PACKET_SERVER << 16) | 0x1F;
    public const uint FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE = (PACKET_SERVER << 16) | 0x20;
    public const uint FLPACKET_SERVER_SYSTEM_SWITCH_OUT = (PACKET_SERVER << 16) | 0x21;
    public const uint FLPACKET_SERVER_SYSTEM_SWITCH_IN = (PACKET_SERVER << 16) | 0x22;
    public const uint FLPACKET_SERVER_SETSHIPARCH = (PACKET_SERVER << 16) | 0x23;
    public const uint FLPACKET_SERVER_SETEQUIPMENT = (PACKET_SERVER << 16) | 0x24;
    public const uint FLPACKET_SERVER_GFUPDATECHAR = (PACKET_SERVER << 16) | 0x26;
    public const uint FLPACKET_SERVER_REQUESTCREATESHIPRESP = (PACKET_SERVER << 16) | 0x27;
    public const uint FLPACKET_SERVER_CREATELOOT = (PACKET_SERVER << 16) | 0x28;
    public const uint FLPACKET_SERVER_SETREPUTATION = (PACKET_SERVER << 16) | 0x29;
    public const uint FLPACKET_SERVER_CREATEMINE = (PACKET_SERVER << 16) | 0x2C;
    public const uint FLPACKET_SERVER_CREATECOUNTER = (PACKET_SERVER << 16) | 0x2D;
    public const uint FLPACKET_SERVER_SETADDITEM = (PACKET_SERVER << 16) | 0x2E;
    public const uint FLPACKET_SERVER_SETREMOVEITEM = (PACKET_SERVER << 16) | 0x2F;
    public const uint FLPACKET_SERVER_SETCASH = (PACKET_SERVER << 16) | 0x30;
    public const uint FLPACKET_SERVER_EXPLODEASTEROIDMINE = (PACKET_SERVER << 16) | 0x31;
    public const uint FLPACKET_SERVER_REQUESTSPACESCRIPT = (PACKET_SERVER << 16) | 0x32;
    public const uint FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE = (PACKET_SERVER << 16) | 0x33;
    public const uint FLPACKET_SERVER_SETMISSIONOBJECTIVES = (PACKET_SERVER << 16) | 0x35;
    public const uint FLPACKET_SERVER_CREATEGUIDED = (PACKET_SERVER << 16) | 0x37;
    public const uint FLPACKET_SERVER_ITEMTRACTORED = (PACKET_SERVER << 16) | 0x38;
    public const uint FLPACKET_SERVER_SCANNOTIFY = (PACKET_SERVER << 16) | 0x39;
    public const uint FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE = (PACKET_SERVER << 16) | 0x3D;
    public const uint FLPACKET_SERVER_BURNFUSE = (PACKET_SERVER << 16) | 0x41;
    public const uint FLPACKET_SERVER_CREATESOLAR = (PACKET_SERVER << 16) | 0x42;
    public const uint FLPACKET_SERVER_REQUEST_RETURNED = (PACKET_SERVER << 16) | 0x44;
    public const uint FLPACKET_SERVER_SET_MISSION_MESSAGE = (PACKET_SERVER << 16) | 0x45;
    public const uint FLPACKET_SERVER_MARKOBJ = (PACKET_SERVER << 16) | 0x46;
    public const uint FLPACKET_SERVER_SETCOLLISIONGROUPS = (PACKET_SERVER << 16) | 0x48;
    public const uint FLPACKET_SERVER_SETHULLSTATUS = (PACKET_SERVER << 16) | 0x49;
    public const uint FLPACKET_SERVER_SET_CAMERA = (PACKET_SERVER << 16) | 0x4B;
    public const uint FLPACKET_SERVER_REVERT_CAMERA = (PACKET_SERVER << 16) | 0x4C;
    public const uint FLPACKET_SERVER_LOADHINT = (PACKET_SERVER << 16) | 0x4D;
    public const uint FLPACKET_SERVER_SETDIRECTIVE = (PACKET_SERVER << 16) | 0x4E;
    public const uint FLPACKET_SERVER_SENDCOMM = (PACKET_SERVER << 16) | 0x4F;
    public const uint FLPACKET_SERVER_USE_ITEM = (PACKET_SERVER << 16) | 0x51;
    public const uint FLPACKET_SERVER_PLAYERLIST = (PACKET_SERVER << 16) | 0x52;
    public const uint FLPACKET_SERVER_FORMATION_UPDATE = (PACKET_SERVER << 16) | 0x53;
    public const uint FLPACKET_SERVER_MISCOBJUPDATE = (PACKET_SERVER << 16) | 0x54;
    public const uint FLPACKET_SERVER_OBJECTCARGOUPDATE = (PACKET_SERVER << 16) | 0x55;
    public const uint FLPACKET_SERVER_SENDNNMESSAGE = (PACKET_SERVER << 16) | 0x56;
    public const uint FLPACKET_SERVER_SET_MUSIC = (PACKET_SERVER << 16) | 0x57;
    public const uint FLPACKET_SERVER_CANCEL_MUSIC = (PACKET_SERVER << 16) | 0x58;
    public const uint FLPACKET_SERVER_PLAY_SOUND_EFFECT = (PACKET_SERVER << 16) | 0x59;
    public const uint FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY = (PACKET_SERVER << 16) | 0x5A;
    public const uint FLPACKET_SERVER_MISSIONSAVEA = (PACKET_SERVER << 16) | 0x5B;
}

public static partial class FLPacketServer_h
{
    public const int MISCOBJ_GROUP = 0x0001;
    public const int MISCOBJ_MISSION = 0x0002;
    public const int MISCOBJ_PLAYER = 0x0004;
    public const int MISCOBJ_SHIP = 0x0008;
    public const int MISCOBJ_MOTD = 0x0010;
    public const int MISCOBJ_AFFILIATION = 0x0020;
    public const int MISCOBJ_RANK = 0x0040;
    public const int MISCOBJ_SYSTEM = 0x0080;
    public const int MISCOBJ_FORMATION = 0x0100;
}
