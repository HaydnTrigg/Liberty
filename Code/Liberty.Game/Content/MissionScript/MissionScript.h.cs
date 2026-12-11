
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;

public abstract partial class TriggerCondition
{
    public TriggerCondition(MissionBase? mission)
    {
        this.mission = mission;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void read(INI_Reader ini);

    public abstract bool test(int @event, object? data);

    public virtual void activate()
    {
    }

    public virtual void deactivate()
    {
    }

    public virtual void save(TextWriter? file)
    {
    }

    public virtual void load(INI_Reader ini)
    {
    }

    public MissionBase? mission;
}

public abstract partial class TriggerAction
{
    public TriggerAction(MissionBase? mission)
    {
        this.mission = mission;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void read(INI_Reader ini);

    public abstract void execute();

    public void set_trigger(in ID_String id)
    {
        trigger = id;
    }

    public MissionBase? mission;
    public ID_String trigger = new();
}

public partial class Cnd_BaseEnter : TriggerCondition
{
    public Cnd_BaseEnter(MissionBase? mission) : base(mission)
    {
        @base = 0;
    }

    public uint @base;
}

public partial class Cnd_BaseExit : TriggerCondition
{
    public Cnd_BaseExit(MissionBase? mission) : base(mission)
    {
        @base = 0;
    }

    public uint @base;
}

public partial class Cnd_CargoScanned : TriggerCondition
{
    public Cnd_CargoScanned(MissionBase? mission) : base(mission)
    {
        scanner = "";
        scanned = "";
        scanner_id = 0;
        scanned_id = 0;
    }

    public string scanner { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string scanned { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint scanner_id;
    public uint scanned_id;
}

public partial class Cnd_CharSelect : TriggerCondition
{
    public Cnd_CharSelect(MissionBase? mission) : base(mission)
    {
        location = 0;
        fixture = "";
        @base = 0;
    }

    public uint location;
    public string fixture { get; set => field = CutText(value, MaxShortNameLength); } = "";
    public uint @base;
}

public partial class Cnd_CommComplete : TriggerCondition
{
    public Cnd_CommComplete(MissionBase? mission) : base(mission)
    {
        sender = "";
        comm = 0;
        sender_id = 0;
    }

    public string sender { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint comm;
    public uint sender_id;
}

public partial class Cnd_CmpToPlane : TriggerCondition
{
    public Cnd_CmpToPlane(MissionBase? mission) : base(mission)
    {
        @object = "";
        outside = false;
        object_id = 0;
    }

    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Vector normal;
    public float offset;
    public bool outside;
    public uint object_id;
}

public partial class Cnd_Destroyed : TriggerCondition
{
    public Cnd_Destroyed(MissionBase? mission) : base(mission)
    {
        expected = -1;
        killer = "";
        killer_id = 0;
        kind = 998;
    }

    public int count;
    public int expected;
    public ID_String @object = new();
    public string killer { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint killer_id;
    public int kind;
}

public partial class Cnd_DistCircle : TriggerCondition
{
    public Cnd_DistCircle(MissionBase? mission) : base(mission)
    {
        circle_id = 0;
        last = new Vector(0.0f, 0.0f, 0.0f);
    }

    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string circle { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint circle_id;
    public Vector last;
    public Vector center;
    public Vector normal;
    public float radius;
    public float plane;
}

public partial class Cnd_DistShip : TriggerCondition
{
    public Cnd_DistShip(MissionBase? mission) : base(mission)
    {
        @object = "";
        other_object = "";
        inside = false;
        duration = 0.0f;
        tick = 0;
        object_id = 0;
        other_object_id = 0;
    }

    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string other_object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float distance;
    public bool inside;
    public float time_left;
    public float duration;
    public int tick;
    public float last;
    public uint object_id;
    public uint other_object_id;
}

public partial class Cnd_DistVec : TriggerCondition
{
    public Cnd_DistVec(MissionBase? mission) : base(mission)
    {
        @object = "";
        inside = false;
        duration = 0.0f;
        tick = 0;
        object_id = 0;
    }

    public Vector position;
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float distance;
    public bool inside;
    public float time_left;
    public float duration;
    public int tick;
    public float last;
    public uint object_id;
}

public partial class Cnd_DistVecLbl : TriggerCondition
{
    public Cnd_DistVecLbl(MissionBase? mission) : base(mission)
    {
        inside = false;
        duration = 0.0f;
        label.id = 0;
    }

    public Vector position;
    public ID_String label = new();
    public float distance;
    public bool inside;
    public bool any;
    public float time_left;
    public float duration;
}

public partial class Cnd_EncLaunched : TriggerCondition
{
    public Cnd_EncLaunched(MissionBase? mission) : base(mission)
    {
    }

    public ID_String encounter = new();
}

public partial class Cnd_HasMsn : TriggerCondition
{
    public Cnd_HasMsn(MissionBase? mission) : base(mission)
    {
        has = true;
    }

    public bool has;
}

public partial class Cnd_HealthDec : TriggerCondition
{
    public Cnd_HealthDec(MissionBase? mission) : base(mission)
    {
        @object = "";
        attacker = "";
        object_id = 0;
        attacker_id = 0;
    }

    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string attacker { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float health;
    public uint object_id;
    public uint attacker_id;
}

public partial class Cnd_InSpace : TriggerCondition
{
    public Cnd_InSpace(MissionBase? mission) : base(mission)
    {
        in_space = true;
    }

    public bool in_space;
}

public partial class Cnd_InTradelane : TriggerCondition
{
    public Cnd_InTradelane(MissionBase? mission) : base(mission)
    {
        in_lane = true;
    }

    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool in_lane;
}

public partial class Cnd_InZone : TriggerCondition
{
    public Cnd_InZone(MissionBase? mission) : base(mission)
    {
        inside = true;
        zone_type = ZoneProperties.NONE;
        object_id = 0;
    }

    public bool inside;
    public ZoneProperties zone_type;
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint object_id;
}

public partial class Cnd_JumpgateAct : TriggerCondition
{
    public Cnd_JumpgateAct(MissionBase? mission) : base(mission)
    {
        gate = "";
        gate_id = 0;
    }

    public string gate { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint gate_id;
}

public partial class Cnd_JumpInComplete : TriggerCondition
{
    public Cnd_JumpInComplete(MissionBase? mission) : base(mission)
    {
        system = 0;
    }

    public uint system;
}

public partial class Cnd_LaunchComplete : TriggerCondition
{
    public Cnd_LaunchComplete(MissionBase? mission) : base(mission)
    {
        base_id = 0;
        ship_id = 0;
    }

    public string @base { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint base_id;
    public uint ship_id;
}

public partial class Cnd_LocEnter : TriggerCondition
{
    public Cnd_LocEnter(MissionBase? mission) : base(mission)
    {
        location = 0;
        @base = 0;
    }

    public uint location;
    public uint @base;
}

public partial class Cnd_LocExit : TriggerCondition
{
    public Cnd_LocExit(MissionBase? mission) : base(mission)
    {
        location = 0;
        @base = 0;
    }

    public uint location;
    public uint @base;
}

public partial class Cnd_LootAcquired : TriggerCondition
{
    public Cnd_LootAcquired(MissionBase? mission) : base(mission)
    {
        amount = -1;
        loot.id = 0;
    }

    public ID_String loot = new();
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public int count;
    public int amount;
}

public partial class Cnd_MsnResponse : TriggerCondition
{
    public Cnd_MsnResponse(MissionBase? mission) : base(mission)
    {
        accept = true;
    }

    public bool accept;
}

public partial class CndNpcEntry
{
    public CndNpcEntry(string name)
    {
        this.name = name;
        system = 0;
    }

    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint system;

    public CndNpcEntry Clone()
    {
        CndNpcEntry copy = new(name);
        copy.system = system;
        return copy;
    }
}

public partial class Cnd_NPCSystemEnter : TriggerCondition
{
    public List<CndNpcEntry> npcs = new();
    public List<CndNpcEntry> expected = new();
    public List<CndNpcEntry> tracked = new();
    public uint system;
    public bool any;
    public bool waiting;
    public float start;
    public float elapsed;
    public float delay;
}

public partial class Cnd_NPCSystemExit : TriggerCondition
{
    public List<CndNpcEntry> npcs = new();
    public List<CndNpcEntry> expected = new();
    public List<CndNpcEntry> tracked = new();
    public uint system;
    public bool any;
}

public partial class Cnd_PlayerLaunch : TriggerCondition
{
    public Cnd_PlayerLaunch(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }
}

public partial class Cnd_PlayerManeuver : TriggerCondition
{
    public Cnd_PlayerManeuver(MissionBase? mission) : base(mission)
    {
        target = "";
        inverse = false;
        target_id = 0;
    }

    public int maneuver;
    public string target { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool inverse;
    public uint target_id;
}

public partial class Cnd_PopUpDialog : TriggerCondition
{
    public Cnd_PopUpDialog(MissionBase? mission) : base(mission)
    {
        button = 0;
    }

    public int button;
}

public partial class Cnd_ProjHit : TriggerCondition
{
    public Cnd_ProjHit(MissionBase? mission) : base(mission)
    {
        target = "";
        source = "";
        hits = 1;
        target_id = 0;
        source_id = 0;
        count = 0;
    }

    public string target { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string source { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public int hits;
    public uint target_id;
    public uint source_id;
    public int count;
}

public partial class Cnd_ProjHitShipToLbl : TriggerCondition
{
    public Cnd_ProjHitShipToLbl(MissionBase? mission) : base(mission)
    {
        hits = 1;
        source_id = 0;
        count = 0;
    }

    public ID_String label = new();
    public string source { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public int hits;
    public uint source_id;
    public int count;
}

public partial class Cnd_RTCDone : TriggerCondition
{
    public Cnd_RTCDone(MissionBase? mission) : base(mission)
    {
    }

    public string rtc { get; set => field = CutText(value, MaxFileNameLength); } = "";
}

public partial class Cnd_RumorHeard : TriggerCondition
{
    public Cnd_RumorHeard(MissionBase? mission) : base(mission)
    {
        location = 0;
    }

    public uint location;
    public string fixture { get; set => field = CutText(value, MaxShortNameLength); } = "";
}

public partial class Cnd_SpaceEnter : TriggerCondition
{
    public Cnd_SpaceEnter(MissionBase? mission) : base(mission)
    {
        system = 0;
    }

    public uint system;
}

public partial class Cnd_SpaceExit : TriggerCondition
{
    public Cnd_SpaceExit(MissionBase? mission) : base(mission)
    {
        system = 0;
    }

    public uint system;
}

public partial class Cnd_SystemEnter : TriggerCondition
{
    public Cnd_SystemEnter(MissionBase? mission) : base(mission)
    {
        from_system = 0;
        system = 0;
    }

    public uint from_system;
    public uint system;
}

public partial class Cnd_SystemExit : TriggerCondition
{
    public Cnd_SystemExit(MissionBase? mission) : base(mission)
    {
        system = 0;
        to_system = 0;
    }

    public uint system;
    public uint to_system;
}

public partial class Cnd_TetherBroke : TriggerCondition
{
    public Cnd_TetherBroke(MissionBase? mission) : base(mission)
    {
        ship = "";
        other_ship = "";
        ship_id = 0;
        other_ship_id = 0;
        tethered = false;
        distance = 0.0f;
        inner_distance = 0.0f;
        duration = 0.0f;
        time_apart = 0.0f;
    }

    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string other_ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint ship_id;
    public uint other_ship_id;
    public bool tethered;
    public float distance;
    public float inner_distance;
    public float last_distance;
    public float duration;
    public float time_apart;
    public float last_time;
}

public partial class Cnd_Timer : TriggerCondition
{
    public float elapsed;
    public float time;
    public bool run_on_base;
}

public partial class Cnd_TLEntered : TriggerCondition
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string ring { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string other_ring { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint ship_id;
    public uint ring_id;
    public uint other_ring_id;
}

public partial class Cnd_TLExited : TriggerCondition
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string ring { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string other_ring { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint ship_id;
    public uint other_ring_id;
    public uint ring_id;
}

public partial class Cnd_True : TriggerCondition
{
    public override void read(INI_Reader ini)
    {
    }
}

public partial class Cnd_WatchTrigger : TriggerCondition
{
    public ID_String watched = new();
    public ID_String state = new();
}

public partial class Cnd_WatchVibe : TriggerCondition
{
    public int compare;
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string other_object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint object_id;
    public uint other_object_id;
    public float value;
}

public partial class Act_ActTrig : TriggerAction
{
    public ID_String target = new();
}

public partial class Act_AddAmbient : TriggerAction
{
    public MissionAmbiScene scene = new();
}

public partial class Act_AddRTC : TriggerAction
{
    public string file { get; set => field = CutText(value, MaxFileNameLength); } = "";
    public bool repeatable;
}

public partial class Act_AdjAcct : TriggerAction
{
    public int amount;
}

public partial class Act_AdjHealth : TriggerAction
{
    public ID_String label = new();
    public float amount;
}

public partial class Act_CallThorn : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string script { get; set => field = CutText(value, MaxFileNameLength); } = "";
    public Vector position;
    public uint mode;
}

public partial class Act_ChangeState : TriggerAction
{
    public int state;
    public int text;
}

public partial class Act_Cloak : TriggerAction
{
    public string label { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool cloak;
}

public partial class Act_DeactTrig : TriggerAction
{
    public ID_String target = new();
}

public partial class Act_DebugMsg : TriggerAction
{
}

public partial class Act_Destroy : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public DestroyType type;
}

public partial class Act_DisableEnc : TriggerAction
{
    public string encounter { get; set => field = CutText(value, MaxShortNameLength); } = "";
}

public partial class Act_DisableFriendlyFire : TriggerAction
{
    public List<string> names = new();
}

public partial class Act_DisableTradelane : TriggerAction
{
    public uint ring;
}

public partial class Act_DockRequest : TriggerAction
{
    public uint target;
}

public partial class Act_EnableEnc : TriggerAction
{
    public string encounter { get; set => field = CutText(value, MaxShortNameLength); } = "";
}

public partial class Act_EnableManeuver : TriggerAction
{
    public int maneuver;
    public bool enable;
}

public partial class Act_EtherComm : TriggerAction
{
    public string sender { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Costume costume = new();
    public uint voice;
    public uint name;
    public uint line;
    public int priority;
}

public partial class Act_ForceLand : TriggerAction
{
    public uint @base;
}

public partial class Act_GCSClamp : TriggerAction
{
    public bool clamp;
}

public partial class Act_GiveMB : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public ID_String behavior = new();
}

public partial class Act_GiveNNObjs : TriggerAction
{
    public override void read(INI_Reader ini)
    {
    }
}

public partial class Act_GiveObjList : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public ID_String list = new();
}

public partial class Act_HostileClamp : TriggerAction
{
    public bool clamp;
}

public partial class Act_Invulnerable : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool invulnerable;
    public bool allow_player_damage;
    public float max_hp_loss;
}

public partial class Act_Jumper : TriggerAction
{
    public ID_String label = new();
    public bool jumper;
}

public partial class Act_LightFuse : TriggerAction
{
    public string fuse { get; set => field = CutText(value, MaxLongNameLength); } = "";
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float delay;
}

public partial class Act_LockDock : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string gate { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool? @lock;
}

public partial class Act_LockManeuvers : TriggerAction
{
    public bool @lock;
}

public partial class Act_MarkObj : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public int mark;
}

public partial class Act_MovePlayer : TriggerAction
{
    public Vector position;
    public float range;
}

public partial class Act_NagClamp : TriggerAction
{
    public bool clamp;
}

public partial class Act_NagDistLeaving : TriggerAction
{
    public ID_String nag = new();
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string target { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Vector position;
    public bool has_position;
    public float distance;
    public int failure;
    public bool in_combat;
    public bool out_of_combat;
}

public partial class Act_NagDistTowards : TriggerAction
{
    public ID_String nag = new();
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string target { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float distance;
    public int failure;
    public Vector position;
    public bool in_combat;
    public bool out_of_combat;
}

public partial class Act_NagGreet : TriggerAction
{
    public ID_String nag = new();
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
}

public partial class Act_NagOff : TriggerAction
{
    public ID_String nag = new();
}

public partial class Act_NNIds : TriggerAction
{
    public uint ids;
    public MissionMessageType type;
}

public partial class Act_NNPath : TriggerAction
{
    public Vector position;
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint system;
    public int path_ids;
    public int arrival_ids;
}

public partial class Act_PilotParams : TriggerAction
{
    public int mode;
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
}

public partial class Act_PlayerCanDock : TriggerAction
{
    public bool can_dock;
    public List<uint> exceptions = new();
}

public partial class Act_PlayerCanTradelane : TriggerAction
{
    public bool can_tl;
    public List<TradeLaneException> exceptions = new();
}

public partial class Act_PlayerEnemyClamp : TriggerAction
{
    public int min_enemies;
    public int max_enemies;
}

public partial class Act_PlayerForm : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Formation? formation;
}

public partial class Act_PlayMusic : TriggerAction
{
    public Pub.Audio.Tryptich music = new();
    public bool cancel;
}

public partial class Act_PlayNN : TriggerAction
{
    public uint message;
}

public partial class Act_PlaySoundEffect : TriggerAction
{
    public uint sound;
}

public partial class Act_PobjIdle : TriggerAction
{
    public override void read(INI_Reader ini)
    {
    }
}

public partial class Act_PopUpDialog : TriggerAction
{
    public uint title;
    public uint message;
    public uint buttons;
}

public partial class Act_RandomPop : TriggerAction
{
    public bool on;
}

public partial class Act_RandomPopSphere : TriggerAction
{
    public Vector center;
    public float radius;
    public bool on;
}

public partial class Act_RelocateForm : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
}

public partial class Act_RelocateShip : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
}

public partial class Act_RemoveAmbient : TriggerAction
{
    public string script { get; set => field = CutText(value, MaxFileNameLength); } = "";
}

public partial class Act_RemoveCargo : TriggerAction
{
    public string cargo { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint count;
}

public partial class Act_RemoveRTC : TriggerAction
{
    public string rtc { get; set => field = CutText(value, MaxFileNameLength); } = "";
}

public partial class Act_RepChangeRequest : TriggerAction
{
    public MissionRepChangeRequest request = new();
}

public partial class Act_RevertCam : TriggerAction
{
    public override void read(INI_Reader ini)
    {
    }
}

public partial class Act_RpopAttClamp : TriggerAction
{
    public bool on;
}

public partial class Act_RpopTLAttacksEnabled : TriggerAction
{
    public bool on;
}

public partial class Act_Save : TriggerAction
{
    public ID_String save = new();
    public uint text;
}

public partial class Act_SendComm : TriggerAction
{
    public string sender { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string receiver { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint line;
    public Costume costume = new();
    public uint voice;
    public uint name;
    public int delay;
}

public partial class Act_SetFlee : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public int mode;
    public Vector position;
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float distance;
    public bool dock;
}

public partial class Act_SetInitialPlayerPos : TriggerAction
{
    public Transform transform = Transform.Identity;
}

public partial class Act_SetLifeTime : TriggerAction
{
    public string ship { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float lifetime;
}

public partial class Act_SetNNHidden : TriggerAction
{
    public bool show;
    public ID_String objective = new();
}

public partial class Act_SetNNObj : TriggerAction
{
    public ID_String objective = new();
    public int state;
}

public partial class Act_SetNNState : TriggerAction
{
    public ID_String objective = new();
    public int state;
}

public partial class Act_SetOffer : TriggerAction
{
    public uint text;
}

public partial class Act_SetOrient : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Quaternion orientation;
}

public partial class Act_SetPriority : TriggerAction
{
    public ID_String label = new();
    public int priority;
}

public partial class Act_SetRep : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint faction;
    public float value;
}

public partial class Act_SetShipAndLoadout : TriggerAction
{
    public EquipDescVector loadout = new();
    public uint ship;

    protected override void Destruct()
    {
        loadout.Delete();
        base.Destruct();
    }
}

public partial class Act_SetTitle : TriggerAction
{
    public uint text;
}

public partial class Act_SetVibe : TriggerAction
{
    public string object1 { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string object2 { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float min;
    public float max;
}

public partial class Act_SetVibeLbl : TriggerAction
{
    public ID_String label1 = new();
    public ID_String label2 = new();
    public float min;
    public float max;
}

public partial class Act_SetVibeLblToShip : TriggerAction
{
    public ID_String label = new();
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public float min;
    public float max;
}

public partial class Act_SetVibeOfferBaseHack : TriggerAction
{
    public uint @base;
}

public partial class Act_SetVibeShipToLbl : TriggerAction
{
    public string @object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public ID_String label = new();
    public float min;
    public float max;
}

public partial class Act_SpawnFormation : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public bool has_position;
    public bool has_orientation;
}

public partial class Act_SpawnLoot : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public bool has_position;
    public bool has_orientation;
}

public partial class Act_SpawnShip : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public bool has_position;
    public bool has_orientation;
    public ID_String objectives = new();
}

public partial class Act_SpawnShipRel : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string rel_object { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public string ship_name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public int mode;
    public bool has_name;
    public ID_String objectives = new();
    public float angle;
}

public partial class Act_SpawnSolar : TriggerAction
{
    public string name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public bool has_position;
    public bool has_orientation;
}

public partial class Act_StartDialog : TriggerAction
{
    public ID_String dialog = new();
    public int repeat;
    public bool waiting;
}

public partial class Act_StaticCam : TriggerAction
{
    public Transform transform = Transform.Identity;
}

public partial class MissionGreetNag : MissionBaseObject
{
    public MissionGreetNag()
    {
        events.Add((uint)CONTROLLER_MSG_LAUNCH_COMPLETE);
    }
}

public partial class MissionDistNag : MissionBaseObject
{
    public MissionBase? mission;
    public uint target;
    public float distance;
    public int failure;
    public Vector position;
    public Vector last;
    public float approach;
    public bool has_position;
    public bool in_combat;
    public bool out_of_combat;
    public bool at_position;
    public uint timer;
    public bool timing;
    public int count;
}

public static partial class Globals
{
    public const float NAG_DISTANCE = 4000.0f;
}
