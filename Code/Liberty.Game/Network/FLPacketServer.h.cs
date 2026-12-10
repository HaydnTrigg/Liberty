global using static Liberty.Game.Network.FLPacketServer_h;

namespace Liberty.Game.Network;

public partial class CDAPConnectResponse : CDAPValuePacket
{
}

public partial class CDAPLoginResponse : CDAPacket
{
    public byte unknown20 = 0;
}

public partial class CDAPCharacterInfo : CDAPacket
{
    public partial class Character
    {
        public CHARACTER_ID id = new();
        public byte unknown200 = 0;
        public byte unknown201 = 0;
        public byte inUse = 0;
        public string name = "";
        public string description = "";
        public uint unknown224 = 0;
        public uint unknown228 = 0;
        public uint unknown22C = 0;
        public uint unknown230 = 0;
        public uint unknown234 = 0;
        public uint unknown238 = 0;
        public uint unknown23C = 0;
        public uint unknown240 = 0;
        public uint unknown244 = 0;
        public uint unknown248 = 0;
        public uint unknown24C = 0;
        public float unknown250 = 0.0f;
        public uint unknown254 = 0;
        public uint unknown258 = 0;
        public uint unknown25C = 0;
        public byte unknown260 = 0;
        public PacketEquipList equipment = new();
        public StdList<CollisionGroupDesc> collisionGroups = new();
        public PacketCostume? costume;
        public PacketCostume? commCostume;
    }

    public uint unknown20 = 0;
    public StdList<CDAPCharacterInfo.Character?> characters = new();
}

public partial class CDAPCharSelectVerified : CDAPacket
{
    public uint unknown20 = 0;
    public double unknown28 = 0.0;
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
    public bool unknown9C = false;
    public PacketVector unknownA0;
    public PacketVector unknownAC;
    public float unknownB8 = 0.0f;
    public uint unknownBC = 0;
    public ushort unknownC0 = 0;
    public byte unknownC2 = 0;
    public ushort unknownC4 = 0;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public uint nameLength = 0;
    public ushort[]? name;
    public uint affiliation = 0;
    public float attitude = 0.0f;
    public bool unknownE8 = false;
}

public partial class CDAPCreateSolar : CDAPCreateObjectPacket
{
    public bool unknown9C = false;
    public bool unknown9D = false;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public uint affiliation = 0;
    public float attitude = 0.0f;

    protected override void Destruct()
    {
        secondName.Delete();
        firstName.Delete();
        base.Destruct();
    }
}

public partial class CDAPCreateGuided : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public uint unknown30 = 0;
    public ushort unknown34 = 0;
    public uint unknown38 = 0;
    public PacketVector unknown3C;
    public PacketQuaternion unknown48 = new();
}

public partial class CDAPCreateMine : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public PacketQuaternion unknown30 = new();
    public PacketVector unknown40;
    public PacketVector unknown4C;
    public PacketVector unknown58;
    public uint unknown64 = 0;
}

public partial class CDAPCreateCounter : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
    public ushort unknown30 = 0;
    public PacketQuaternion unknown34 = new();
    public PacketVector unknown44;
    public PacketVector unknown50;
    public PacketVector unknown5C;
}

public partial class CDAPCreateLoot : CDAPacket
{
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 72)]
    public partial struct Item
    {
        public Item()
        {
        }

        [global::System.Runtime.InteropServices.FieldOffset(0)] public uint unknown00 = 0;
        [global::System.Runtime.InteropServices.FieldOffset(4)] public uint unknown04 = 0;
        [global::System.Runtime.InteropServices.FieldOffset(8)] public float unknown08 = 0.0f;
        [global::System.Runtime.InteropServices.FieldOffset(12)] public ushort unknown0C = 0;
        [global::System.Runtime.InteropServices.FieldOffset(16)] public uint unknown10 = 0;
        [global::System.Runtime.InteropServices.FieldOffset(20)] public float unknown14 = 0.0f;
        [global::System.Runtime.InteropServices.FieldOffset(24)] public uint unknown18 = 0;
        [global::System.Runtime.InteropServices.FieldOffset(28)] public PacketVector unknown1C;
        [global::System.Runtime.InteropServices.FieldOffset(40)] public PacketVector unknown28;
        [global::System.Runtime.InteropServices.FieldOffset(52)] public PacketQuaternion unknown34 = new();
        [global::System.Runtime.InteropServices.FieldOffset(68)] public bool unknown44 = false;
        [global::System.Runtime.InteropServices.FieldOffset(69)] public bool unknown45 = false;
    }

    public void AddItem(in CDAPCreateLoot.Item item)
    {
        items.push_back(item);
    }

    public StdList<CDAPCreateLoot.Item> GetItems()
    {
        return items;
    }

    public uint unknown20 = 0;
    public byte unknown24 = 0;
    public StdList<CDAPCreateLoot.Item> items = new();
}

public partial class CDAPExplodeAsteroidMine : CDAPacket
{
    public uint unknown20 = 0;
    public PacketVector unknown24;
}

public partial class CDAPDamageSpaceObj : CDAPacket
{
    public int GetDamage(DamageList list)
    {
        list.CopyFrom(damage);
        return PACKET_OK;
    }

    public void SetDamage(DamageList list)
    {
        damage.CopyFrom(list);
    }

    public uint unknown20 = 0;
    public DamageList damage = new();

    protected override void Destruct()
    {
        damage.Delete();
        base.Destruct();
    }
}

public partial class CDAPDestroyObject : CDAPacket
{
    public uint unknown20 = 0;
    public byte unknown24 = 0;
}

public partial class CDAPActivateObject : CDAPacket
{
    public uint unknown20 = 0;
    public byte unknown24 = 0;
    public uint unknown28 = 0;
}

public partial class CDAPItemTractored : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public ushort unknown28 = 0;
    public ushort unknown2A = 0;
}

public partial class CDAPRepairObject : CDAPValueTripletPacket
{
}

public partial class CDAPSetHullStatus : CDAPFloatPacket
{
}

public partial class CDAPSetCollisionGroups : CDAPCollisionGroupList
{
}

public partial class CDAPSetGuidedTarget : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public ushort unknown28 = 0;
}

public partial class CDAPBurnFuse : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public float unknown30 = 0.0f;
    public float unknown34 = -1.0f;
    public byte unknown38 = 0;
}

public partial class CDAPFormationUpdate : CDAPacket
{
    public uint unknown20 = 0;
    public PacketVector unknown24;
}

public partial class CDAPSetDirective : CDAPacket
{
    public FLPACKET_SETDIRECTIVE directive = new();
}

public partial class CDAPUseItem : CDAPacket
{
    public uint unknown20 = 0;
    public ushort unknown24 = 0;
    public ushort unknown26 = 0;
}

public partial class CDAPMarkObj : CDAPacket
{
    public uint unknown20 = 0;
    public byte unknown24 = 0;
}

public partial class CDAPMiscObjUpdate : CDAPacket
{
    public ushort flags = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public ushort unknown2C = 0;
    public uint unknown30 = 0;
    public uint unknown34 = 0;
    public uint unknown38 = 0;
    public uint unknown3C = 0;
    public string unknown40 = "";
    public uint unknown54 = 0xFFFFFFFF;
    public StdVector<uint> unknown58 = new();
    public byte unknown68 = 0;
}

public partial class CDAPObjectCargoUpdate : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public ushort unknown28 = 0;
    public ushort unknown2A = 1;
    public float unknown2C = 1.0f;
    public byte unknown30 = 0;
}

public partial class CDAPRemoteObjectCargoUpdate : CDAPEquipListPacket
{
    public byte unknown24 = 0;
    public uint unknown28 = 0;
}

public partial class CDAPScanNotify : CDAPValuePairPacket
{
}

public partial class CDAPLaunch : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public PacketVector unknown2C;
    public PacketQuaternion unknown38 = new();
}

public partial class CDAPLand : CDAPValueTripletPacket
{
}

public partial class CDAPSystemSwitchOut : CDAPValuePairPacket
{
}

public partial class CDAPSystemSwitchIn : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public PacketVector unknown28;
    public PacketQuaternion unknown34 = new();
}

public partial class CDAPRequestCreateShipResp : CDAPacket
{
    public bool unknown20 = false;
    public uint unknown24 = 0;
}

public partial class CDAPSetShipArch : CDAPValuePacket
{
}

public partial class CDAPSetEquipment : CDAPEquipListPacket
{
}

public partial class CDAPSetCargo : CDAPEquipListPacket
{
}

public partial class CDAPSetAddItem : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint hardpointLength = 0;
    public uint unknown2C = 0;
    public uint unknown30 = 0;
    public float unknown34 = 0.0f;
    public bool unknown38 = false;
    public bool unknown39 = false;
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
    public float unknown30 = 0.0f;
    public StdList<FLPACKET_REPRELATION> relations = new();
    public byte flags = 0;
    public uint target = 0;
    public uint affiliation = 0xFFFFFFFF;
    public uint nameLength = 0;
    public ushort[]? name;
}

public partial class CDAPAdjustAttitude : CDAPacket
{
    public uint unknown20 = 0;
    public float unknown24 = 0.0f;
}

public partial class CDAPSetGroupFeelings : CDAPacket
{
    public byte[]? name;
    public uint nameLength = 0;
    public StdList<FLPACKET_REPRELATION> relations = new();
}

public partial class CDAPRequestSpaceScript : CDAPacket
{
    public uint unknown20 = 0;
    public uint scriptLength = 0;
    public Vector unknown28;
    public bool unknown34 = true;
    public byte[]? script;
}

public partial class CDAPSetMissionObjectiveState : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public ushort unknown28 = 0;
}

public partial class CDAPReplaceMissionObjective : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public FmtStr text = new();

    protected override void Destruct()
    {
        text.Delete();
        base.Destruct();
    }
}

public partial class CDAPSetMissionObjectives : CDAPacket
{
    public partial class Objective
    {
        public byte unknown00 = 0;
        public FmtStr text = new();

        protected virtual void Destruct()
        {
            text.Delete();
        }

        public void Delete() => Destruct();
    }

    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public FmtStr unknown28 = new();
    public FmtStr unknown30 = new();
    public uint unknown38 = 0;
    public StdList<CDAPSetMissionObjectives.Objective?> objectives = new();
}

public partial class CDAPSetMissionMessage : CDAPacket
{
    public FmtStr text = new();
    public uint unknown28 = 0;

    protected override void Destruct()
    {
        text.Delete();
        base.Destruct();
    }
}

public partial class CDAPSetStoryCue : CDAPValuePacket
{
}

public partial class CDAPRequestReturned : CDAPacket
{
    public uint unknown20 = 0;
    public byte unknown24 = 0;
    public sbyte unknown25 = 0;
    public sbyte unknown26 = 0;
}

public partial class CDAPCfgInterfaceNotification : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public byte unknown28 = 0;
}

public partial class CDAPSetCamera : CDAPacket
{
    public PacketVector unknown20;
    public PacketQuaternion unknown2C = new();
    public float unknown3C = 0.0f;
    public float unknown40 = 0.0f;
}

public partial class CDAPRevertCamera : CDAPacket
{
}

public partial class CDAPLoadHint : CDAPacket
{
    public CostumeHint hint = new();

    protected override void Destruct()
    {
        hint.Delete();
        base.Destruct();
    }
}

public partial class CDAPSendComm : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public Costume costume = new();
    public uint unknown60 = 0;
    public uint[]? lines;
    public sbyte lineCount = 0;
    public uint unknown6C = 0;
    public float unknown70 = 0.0f;
    public bool unknown74 = true;
}

public partial class CDAPSendNNMessage : CDAPValuePacket
{
}

public partial class CDAPSetMusic : CDAPacket
{
    public uint unknown20 = 0;
    public uint unknown24 = 0;
    public uint unknown28 = 0;
    public uint unknown2C = 0;
    public bool unknown30 = false;
    public float unknown34 = 0.0f;
}

public partial class CDAPCancelMusic : CDAPacket
{
}

public partial class CDAPPlaySoundEffect : CDAPValuePacket
{
}

public partial class CDAPSetNumKills : CDAPValuePacket
{
}

public partial class CDAPSetMissionSuccesses : CDAPValuePacket
{
}

public partial class CDAPSetMissionFailures : CDAPValuePacket
{
}

public partial class CDAPMissionSaveA : CDAPValuePacket
{
}

public partial class CDAPPlayerList : CDAPacket
{
    public uint unknown20 = 3;
    public ushort[]? name;
    public uint unknown28 = 0;
    public byte unknown2C = 0;
}

public partial class CDAPGFScriptBehavior : CDAPacket
{
    public ScriptBehavior behavior = new();

    protected override void Destruct()
    {
        behavior.Delete();
        base.Destruct();
    }
}

public partial class CDAPGFUpdateMissionComputer : CDAPacket
{
    public MissionVendorProperties mission = new();

    protected override void Destruct()
    {
        mission.Delete();
        base.Destruct();
    }
}

public partial class CDAPGFUpdateNewsBroadcast : CDAPacket
{
    public NewsBroadcastProperties news = new();

    protected override void Destruct()
    {
        news.Delete();
        base.Destruct();
    }
}

public partial class CDAPGFUpdateAmbientScript : CDAPacket
{
    public AmbientScriptProperties script = new();
}

public partial class CDAPGFMissionVendorAcceptance : CDAPacket
{
    public MissionVendorAcceptance acceptance = new();

    protected override void Destruct()
    {
        acceptance.Delete();
        base.Destruct();
    }
}

public partial class CDAPGFMissionVendorWhyEmpty : CDAPacket
{
    public byte unknown20 = 0;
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
    public const uint FLPACKET_SERVER_SETCARGO = (PACKET_SERVER << 16) | 0x25;
    public const uint FLPACKET_SERVER_GFUPDATECHAR = (PACKET_SERVER << 16) | 0x26;
    public const uint FLPACKET_SERVER_REQUESTCREATESHIPRESP = (PACKET_SERVER << 16) | 0x27;
    public const uint FLPACKET_SERVER_CREATELOOT = (PACKET_SERVER << 16) | 0x28;
    public const uint FLPACKET_SERVER_SETREPUTATION = (PACKET_SERVER << 16) | 0x29;
    public const uint FLPACKET_SERVER_ADJUSTATTITUDE = (PACKET_SERVER << 16) | 0x2A;
    public const uint FLPACKET_SERVER_SETGROUPFEELINGS = (PACKET_SERVER << 16) | 0x2B;
    public const uint FLPACKET_SERVER_CREATEMINE = (PACKET_SERVER << 16) | 0x2C;
    public const uint FLPACKET_SERVER_CREATECOUNTER = (PACKET_SERVER << 16) | 0x2D;
    public const uint FLPACKET_SERVER_SETADDITEM = (PACKET_SERVER << 16) | 0x2E;
    public const uint FLPACKET_SERVER_SETREMOVEITEM = (PACKET_SERVER << 16) | 0x2F;
    public const uint FLPACKET_SERVER_SETCASH = (PACKET_SERVER << 16) | 0x30;
    public const uint FLPACKET_SERVER_EXPLODEASTEROIDMINE = (PACKET_SERVER << 16) | 0x31;
    public const uint FLPACKET_SERVER_REQUESTSPACESCRIPT = (PACKET_SERVER << 16) | 0x32;
    public const uint FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE = (PACKET_SERVER << 16) | 0x33;
    public const uint FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE = (PACKET_SERVER << 16) | 0x34;
    public const uint FLPACKET_SERVER_SETMISSIONOBJECTIVES = (PACKET_SERVER << 16) | 0x35;
    public const uint FLPACKET_SERVER_CREATEGUIDED = (PACKET_SERVER << 16) | 0x37;
    public const uint FLPACKET_SERVER_ITEMTRACTORED = (PACKET_SERVER << 16) | 0x38;
    public const uint FLPACKET_SERVER_SCANNOTIFY = (PACKET_SERVER << 16) | 0x39;
    public const uint FLPACKET_SERVER_REPAIROBJECT = (PACKET_SERVER << 16) | 0x3C;
    public const uint FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE = (PACKET_SERVER << 16) | 0x3D;
    public const uint FLPACKET_SERVER_SETNUMKILLS = (PACKET_SERVER << 16) | 0x3E;
    public const uint FLPACKET_SERVER_SETMISSIONSUCCESSES = (PACKET_SERVER << 16) | 0x3F;
    public const uint FLPACKET_SERVER_SETMISSIONFAILURES = (PACKET_SERVER << 16) | 0x40;
    public const uint FLPACKET_SERVER_BURNFUSE = (PACKET_SERVER << 16) | 0x41;
    public const uint FLPACKET_SERVER_CREATESOLAR = (PACKET_SERVER << 16) | 0x42;
    public const uint FLPACKET_SERVER_SET_STORY_CUE = (PACKET_SERVER << 16) | 0x43;
    public const uint FLPACKET_SERVER_REQUEST_RETURNED = (PACKET_SERVER << 16) | 0x44;
    public const uint FLPACKET_SERVER_SET_MISSION_MESSAGE = (PACKET_SERVER << 16) | 0x45;
    public const uint FLPACKET_SERVER_MARKOBJ = (PACKET_SERVER << 16) | 0x46;
    public const uint FLPACKET_SERVER_CFGINTERFACENOTIFICATION = (PACKET_SERVER << 16) | 0x47;
    public const uint FLPACKET_SERVER_SETCOLLISIONGROUPS = (PACKET_SERVER << 16) | 0x48;
    public const uint FLPACKET_SERVER_SETHULLSTATUS = (PACKET_SERVER << 16) | 0x49;
    public const uint FLPACKET_SERVER_SETGUIDEDTARGET = (PACKET_SERVER << 16) | 0x4A;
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
    public const int MISCOBJ_UNKNOWN34 = 0x0001;
    public const int MISCOBJ_UNKNOWN38 = 0x0002;
    public const int MISCOBJ_UNKNOWN24 = 0x0004;
    public const int MISCOBJ_UNKNOWN28 = 0x0008;
    public const int MISCOBJ_UNKNOWN40 = 0x0010;
    public const int MISCOBJ_UNKNOWN54 = 0x0020;
    public const int MISCOBJ_UNKNOWN2C = 0x0040;
    public const int MISCOBJ_UNKNOWN30 = 0x0080;
    public const int MISCOBJ_UNKNOWN58 = 0x0100;
}
