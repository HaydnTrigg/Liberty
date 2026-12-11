using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.CSolar_cpp;

public static partial class SolarReps
{
    public static int FindSolarRep(in ID_String rep)
    {
        if (Reputation.Vibe.Verify((int)rep.get_id()))
        {
            return (int)rep.get_id();
        }
        return -1;
    }
}

public partial class CSolar
{
    public CSolar(CObject.Class object_class = CObject.Class.CSOLAR_OBJECT) : base(object_class)
    {
        destructible = false;
        dynamic = false;
        jumpSystem = 0;
        activated = false;
        visitValue = 0;

        atmosphereRange = 0.0f;
        gateTimer = 0.0f;
        prevRing = 0;
        nextRing = 0;
        tradelaneSpaceName = 0;
        gateState = (int)GateState.GATE_CLOSED;
    }

    protected override void Destruct()
    {
        flush_animations();
        if (is_waypoint())
        {
            Reputation.Vibe.Free(get_vibe());
        }

        foreach (ref ContinualAnimHandle animation in CollectionsMarshal.AsSpan(animations))
        {
            animation.Destruct();
        }
        continualAnim.Destruct();
        base.Destruct();
    }

    public void init(CSolar.CreateParms parms)
    {
        base.init(parms);
        nickname = parms.nickname.id;
        destructible = parms.destructible;
        dynamic = parms.dynamic;
        if (!SinglePlayer() && !dynamic)
        {
            recovers = true;
        }
        jumpSystem = parms.destSystem;
        jumpObject = parms.destGate.id;
        prevRing = parms.prevRing;
        nextRing = parms.nextRing;
        tradelaneSpaceName = parms.tradelaneSpaceName;
        atmosphereRange = parms.atmosphereRange;
        visitValue = parms.visit;
        parentNickname = parms.parent;
        if (jumpSystem != 0)
        {
            configure_system_gate(solararch().openAnim.get_string());
        }

        @base = parms.@base;
        dockTarget = parms.dockBase;
        if ((get_type() & DOCKABLE_TYPES) != 0 && (get_type() & OBJ_PLANET) == 0 && (parms.dockBase & 0x3FFFFFFF) == 0 &&
            (get_dest_system() & 0x3FFFFFFF) == 0)
        {
            GameLog.Error($"Common/CSolar.cpp(221) : *** ERROR: {parms.nickname.get_string()} is dockable, but doesn't have a valid base or system to go to ");
        }
        if ((get_type() & VISITED_TYPES) != 0)
        {
            SetVisitValue(VisitFlags.SEEN);
        }
        init_docking_points(parms.dockBase);
        foreach (CacheString animation in parms.animations)
        {
            init_continual_anim(animation.get_string());
        }
        update_zones();
    }

    public override void init_physics(in Vector velocity, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = PhySys.CollisionGroupOf(id);
        if (angular_velocity.MagnitudeSquared() > 0.0f)
        {
            parms.unmoveable = false;
            parms.linearDamping = 1.0e12f;
            parms.angularDamping = default;
        }
        else
        {
            parms.unmoveable = true;
            parms.linearDamping = 1000000.0f;
            parms.angularDamping = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
        }
        parms.mass = solararch().mass;
        parms.animTechnique = 1;
        parms.system = objectDB.get_system().get_id();

        if (string.Equals(Path.GetExtension(solararch().archName.value), ".sph", StringComparison.OrdinalIgnoreCase))
        {
            float radius = solararch().solarRadius;
            if (radius > 0.0f)
            {
                PhySys.BuildIVP_Sphere(this, radius, parms);
            }
        }
        else
        {
            PhySys.BuildIVP_Real(this, parms);
        }
        if (!parms.unmoveable)
        {
            PhySys.AddToAngularVelocityOS(this, angular_velocity);
        }
    }

    public override void cache_physical_props()
    {
        if (physical != null)
        {
            physicalRadius = PhySys.GetRadiusR(this, true, ref physicalCenter);
        }
        else
        {
            GameLog.Error("Common/CSolar.cpp(288) : *** ERROR: Missing ivp_real in CSimple::cache_physical_props()");
            base.cache_physical_props();
        }
    }

    public float get_atmosphere_immersion(in Vector position)
    {
        if (atmosphereRange > 0.0f && (position - get_position()).MagnitudeSquared() < atmosphereRange * atmosphereRange)
        {
            return 1.0f;
        }
        return 0.0f;
    }

    public override Vector get_angular_velocity()
    {
        if (is_planetary() && physical != null)
        {
            return get_orientation() * PhySys.GetAngularVelocityOS(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override Vector get_velocity()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override float get_mass()
    {
        return archetype.mass;
    }

    protected void configure_system_gate(string? animation)
    {
        if (animation.Length == 0)
        {
            return;
        }
        continualAnim.handle = EngineHost.Anim.CreateScriptInstance(archetype.get_script_index(), get_index(), animation);
        if (continualAnim.handle == -1)
        {
            GameLog.Error($"Common/CSolar.cpp(338) : *** ERROR: failed to find animation ({animation}) in object ({archetype.archID.get_string()})\n");
        }
    }

    public override int update(float delta, UpdateFlags flags)
    {
        base.update(delta, flags);
        if (is_system_gate())
        {
            update_system_gate(delta);
        }
        return 0;
    }

    protected void update_system_gate(float delta)
    {
        if (gateState == (int)GateState.GATE_OPENING)
        {
            gateTimer += delta;
        }
        else if (gateState == (int)GateState.GATE_ABOUT_TO_CLOSE)
        {
            gateTimer -= delta;
        }
        else
        {
            gateTimer = 0.0f;
        }

        int notice;
        if (activated)
        {
            switch (gateState)
            {
                case (int)GateState.GATE_CLOSING:
                case (int)GateState.GATE_CLOSED:
                    notice = (int)GateNotice.GATE_NOTICE_OPENING;
                    notify(INotify.Event.SYSTEM_GATE, notice);
                    gateState = (int)GateState.GATE_OPENING;
                    gateTimer = 0.0f;
                    break;
                case (int)GateState.GATE_OPENING:
                    if (gateTimer > GATE_OPEN_TIME)
                    {
                        gateState = (int)GateState.GATE_OPEN;
                        notice = (int)GateNotice.GATE_NOTICE_OPEN;
                        notify(INotify.Event.SYSTEM_GATE, notice);
                    }
                    else if (continualAnim.handle != -1)
                    {
                        EngineHost.Anim.ScriptStart(continualAnim.handle);
                        AnimDB.Add(continualAnim.handle);
                    }
                    break;
                case (int)GateState.GATE_ABOUT_TO_CLOSE:
                    gateState = (int)GateState.GATE_OPEN;
                    notice = (int)GateNotice.GATE_NOTICE_OPEN;
                    notify(INotify.Event.SYSTEM_GATE, notice);
                    break;
                default:
                    break;
            }
        }
        else
        {
            switch (gateState)
            {
                case (int)GateState.GATE_OPENING:
                case (int)GateState.GATE_OPEN:
                    gateState = (int)GateState.GATE_ABOUT_TO_CLOSE;
                    gateTimer = GATE_CLOSE_DELAY;
                    break;
                case (int)GateState.GATE_ABOUT_TO_CLOSE:
                    if (gateTimer <= 0.0f)
                    {
                        if (continualAnim.handle != -1)
                        {
                            EngineHost.Anim.ScriptStart(continualAnim.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards);
                            AnimDB.Add(continualAnim.handle);
                        }
                        notice = (int)GateNotice.GATE_NOTICE_CLOSING;
                        notify(INotify.Event.SYSTEM_GATE, notice);
                        gateState = (int)GateState.GATE_CLOSING;
                    }
                    break;
                case (int)GateState.GATE_CLOSING:
                    if (EngineHost.Anim.ScriptIsDone(continualAnim.handle))
                    {
                        gateState = (int)GateState.GATE_CLOSED;
                        notice = (int)GateNotice.GATE_NOTICE_CLOSED;
                        notify(INotify.Event.SYSTEM_GATE, notice);
                    }
                    break;
                default:
                    break;
            }
        }
    }

    public override ObjActivateResult activate(bool on, uint index)
    {
        if (is_system_gate())
        {
            if (index != 0)
            {
                GameLog.Error("Common/CSolar.cpp(450) : *** ERROR: UHH index not 0");
            }
            bool changed = on != activated;
            activated = on;
            return (ObjActivateResult)(changed ? 1 : 2);
        }
        if (is_lane_ring())
        {
            return (ObjActivateResult)1;
        }
        return base.activate(on, index);
    }

    public override bool get_activate_state(List<bool> states)
    {
        if (is_system_gate())
        {
            states.Add(activated);
            return activated;
        }
        if (is_lane_ring())
        {
            return false;
        }
        return base.get_activate_state(states);
    }

    protected void init_continual_anim(string? name)
    {
        ContinualAnimHandle animation = new();
        animation.handle = EngineHost.Anim.CreateScriptInstance(solararch().get_script_index(), index, name);
        if (animation.handle == -1)
        {
            GameLog.Error($"Common/CSolar.cpp(490) : *** ERROR: failed to find animation ({name}) in object ({archetype.archID.get_string()})\n");
        }
        else
        {
            animations.Insert(0, animation);
            EngineHost.Anim.ScriptStart(animation.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop);
            AnimDB.Add(animation.handle);
        }
    }

    protected override CEquip? alloc_equip(ushort id, Archetype.Equipment? arch, bool temporary)
    {
        if (arch.get_class_type() == Archetype.AClassType.TRADE_LANE_EQUIP)
        {
            return new CETradeLaneEquip(this, id, (Archetype.TradeLaneEquip?)arch, temporary);
        }
        return base.alloc_equip(id, arch, temporary);
    }

    public override void flush_animations()
    {
        foreach (ContinualAnimHandle animation in animations)
        {
            if (animation.handle != -1)
            {
                AnimDB.Rem(animation.handle);
            }
        }
        AnimDB.Rem(continualAnim.handle);
        base.flush_animations();
    }

    public static void ReadObj(INI_Reader ini, ref Archetype.Solar? arch, CSolar.CreateParms parms)
    {
        arch = null;
        ID_String loadout = new();
        bool destructible_read = false;
        bool atmosphere_read = false;

        while (ini.read_value())
        {
            if (ini.is_value("archetype"))
            {
                ID_String archetype_name = new(ini.get_value_string());
                arch = Archetype.GetSolar(Archetype.GetSolarID(archetype_name));
                if (arch == null)
                {
                    GameLog.Warning($"Common/CSolar.cpp(545) : *** WARNING: Archetype \"{archetype_name.get_string()}\" not found while reading Solar object \"{parms.nickname.get_string()}\"\n");
                    return;
                }
                arch.get_undamaged_collision_group_list(parms.collisionGroups);
            }
            else if (ini.is_value("nickname"))
            {
                parms.nickname = ini.get_value_string();
                parms.id = parms.nickname.id;
            }
            else if (ini.is_value("pos"))
            {
                parms.position = ini.get_vector();
            }
            else if (ini.is_value("rotate"))
            {
                parms.orientation = EulerMatrix(ini.get_vector());
            }
            else if (ini.is_value("spin"))
            {
                parms.angularVelocity = ini.get_vector();
            }
            else if (ini.is_value("visit"))
            {
                parms.visit = (VisitFlags)(byte)ini.get_value_int(0);
            }
            else if (ini.is_value("parent"))
            {
                parms.parent = ini.get_value_string();
            }
            else if (ini.is_value("goto"))
            {
                parms.destSystem = Universe.get_system_id(ini.get_value_string(0));
                if ((parms.destSystem & 0x3FFFFFFF) == 0)
                {
                    GameLog.Error($"Common/CSolar.cpp(580) : *** ERROR: Jumpgate has invalid destination: {ini.get_value_string(0)}\n");
                }
                parms.destGate = ini.get_value_string(1);
            }
            else if (ini.is_value("base"))
            {
                string? name = ini.get_value_string();
                parms.@base = Universe.get_base_id(name);
                if (parms.@base == 0)
                {
                    GameLog.Error($"Common/CSolar.cpp(591) : *** ERROR: Could not find base {name} for solar object.");
                }
            }
            else if (ini.is_value("dock_with"))
            {
                string? name = ini.get_value_string();
                parms.dockBase = Universe.get_base_id(name);
                if (parms.dockBase == 0)
                {
                    GameLog.Error($"Common/CSolar.cpp(601) : *** ERROR: Could not find docking target {name} for solar object.");
                }
            }
            else if (ini.is_value("loadout"))
            {
                loadout = ini.get_value_string();
            }
            else if (ini.is_value("atmosphere_range"))
            {
                parms.atmosphereRange = ini.get_value_float(0);
                atmosphere_read = true;
            }
            else if (ini.is_value("anim"))
            {
                parms.animations.Add(new CacheString(ini.get_value_string()));
            }
            else if (ini.is_value("prev_ring"))
            {
                parms.prevRing = CreateID(ini.get_value_ptr());
            }
            else if (ini.is_value("next_ring"))
            {
                parms.nextRing = CreateID(ini.get_value_ptr());
            }
            else if (ini.is_value("tradelane_space_name"))
            {
                parms.tradelaneSpaceName = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("destructible"))
            {
                destructible_read = true;
                parms.destructible = ini.get_value_bool(0);
            }
            else if (ini.is_value("space_costume"))
            {
                CostumeDescriptions? costumes = GetCostumeDescriptions();
                if (!ini.is_value_empty(0) && ini.get_value_string(0).Length != 0)
                {
                    bodypart? head = costumes.find_bodypart(HEAD_PART, ini.get_value_string(0));
                    if (head != null)
                    {
                        parms.costume.head = head.get_name_crc();
                    }
                    else
                    {
                        GameLog.Error($"Common/CSolar.cpp(646) : *** ERROR: space costume head {ini.get_value_string(0)} does not exist\n");
                    }
                }
                if (!ini.is_value_empty(1) && ini.get_value_string(1).Length != 0)
                {
                    bodypart? body = costumes.find_bodypart(BODY_PART, ini.get_value_string(1));
                    if (body != null)
                    {
                        parms.costume.body = body.get_name_crc();
                    }
                    else
                    {
                        GameLog.Error($"Common/CSolar.cpp(659) : *** ERROR: space costume body {ini.get_value_string(1)} does not exist\n");
                    }
                }
                for (uint i = 2; !ini.is_value_empty(i) && parms.costume.accessories < Costume.MAX_ACCESSORIES; i++)
                {
                    accessory? found = costumes.find_accessory(ini.get_value_string(i));
                    if (found != null)
                    {
                        parms.costume.add_accessory(found.get_name_crc());
                    }
                    else
                    {
                        GameLog.Error($"Common/CSolar.cpp(672) : *** ERROR: space costume accessory {ini.get_value_string(i)} does not exist\n");
                    }
                }
                if (parms.costume.body == 0)
                {
                    GameLog.Error($"Common/CSolar.cpp(678) : *** ERROR: space costume malformed {ini.get_value_string()}");
                }
            }
            else if (ini.is_value("voice"))
            {
                parms.voiceID = CreateID(ini.get_value_ptr());
            }
            else if (ini.is_value("comm_appr"))
            {
                GetCostumeDescriptions().get_costume(ini.get_value_string(), ref parms.costume);
            }
        }

        if (atmosphere_read && arch != null && arch.solarRadius > parms.atmosphereRange)
        {
            GameLog.Error($"Common/CSolar.cpp(695) : *** ERROR: Solar with Archetype({arch.archID.get_string()}) is larger than atmosphere {FloatToInt(parms.atmosphereRange)}f in INI File({ini.get_file_name()})!");
        }
        if (arch == null)
        {
            GameLog.Error($"Common/CSolar.cpp(700) : *** ERROR: Solar with Nickname({parms.nickname.get_string()}) missing archetype in INI File({ini.get_file_name()})!");
            return;
        }
        if (parms.nickname.IsEmpty())
        {
            GameLog.Error($"Common/CSolar.cpp(706) : *** ERROR: Solar with Archetype({arch.archID.get_string()}) missing nickname in INI File({ini.get_file_name()})!");
            return;
        }
        parms.vibe = SolarReps.FindSolarRep(parms.nickname);
        if (parms.vibe == -1)
        {
            GameLog.Error($"Common/CSolar.cpp(713) : *** ERROR: Failed to read reputation information for solar({parms.nickname.get_string()})!");
            return;
        }
        if (loadout.IsEmpty())
        {
            loadout = arch.loadoutID;
        }
        if (!loadout.IsEmpty() && loadout.get_id() != 0)
        {
            Loadout.Map? map = Loadout.Get(loadout.get_id());
            if (map != null)
            {
                parms.equipment.CopyFrom(map.equipment);
            }
            else
            {
                GameLog.Error($"Common/CSolar.cpp(729) : *** ERROR: {parms.nickname.get_string()}: Unable to find [Loadout] {loadout.get_string()}.");
            }
        }
        if (!destructible_read)
        {
            parms.destructible = arch.destructible;
        }
    }

    public VisitFlags GetVisitValue()
    {
        return visitValue;
    }

    public void SetVisitValue(VisitFlags visit)
    {
        visitValue = visit;
    }

    public uint get_tradelane_space_name()
    {
        return tradelaneSpaceName;
    }

    public ref readonly ID_String GetParentNickname()
    {
        return ref parentNickname;
    }
}

public static partial class Globals
{
    public static void ReadSolarReputations(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("Object"))
            {
                ReadSolarReputation(ini);
            }
        }
    }

    public static void ClearSolarReputations()
    {
        Reputation.FreeStaticVibes();
    }
}

internal static partial class CSolar_cpp
{
    public enum GateState
    {
        GATE_OPENING = 0,
        GATE_OPEN = 1,
        GATE_ABOUT_TO_CLOSE = 2,
        GATE_CLOSING = 3,
        GATE_CLOSED = 4,
    }

    public enum GateNotice
    {
        GATE_NOTICE_OPENING = 0,
        GATE_NOTICE_OPEN = 1,
        GATE_NOTICE_CLOSING = 2,
        GATE_NOTICE_CLOSED = 3,
    }

    internal const float GATE_OPEN_TIME = 10.0f;
    internal const float GATE_CLOSE_DELAY = 5.0f;
    internal const ObjectType DOCKABLE_TYPES = OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_STATION | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_CAPITAL | OBJ_MINING;
    internal const ObjectType VISITED_TYPES = OBJ_SUN | OBJ_TRADELANE_RING;
    internal const int BODY_PART = 0;
    internal const int HEAD_PART = 1;

    internal static void CreateSolarVibe(in ID_String nickname, uint ids_name, string group, uint infocard, Archetype.Solar? arch)
    {
        int vibe = (int)nickname.get_id();
        Reputation.Vibe.Alloc(vibe);
        Reputation.Vibe.SetAffiliation(vibe, Reputation.get_id(group), false);
        FmtStr name = new();
        FmtStr short_name = new();
        name.begin_mad_lib(ids_name);
        Reputation.Vibe.SetName(vibe, name, short_name, null);
        Reputation.Vibe.SetInfocard(vibe, infocard);
        if (arch != null)
        {
            Reputation.Vibe.SetRank(vibe, (uint)arch.toughness);
        }
    }

    internal static void ReadSolarReputation(INI_Reader ini)
    {
        ID_String nickname = new();
        string group = "";
        uint ids_name = 0;
        uint infocard = 0;
        Archetype.Solar? arch = null;
        while (ini.read_value())
        {
            if (ids_name != 0 && !nickname.IsEmpty() && group.Length != 0)
            {
                break;
            }
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (ini.is_value("ids_name"))
            {
                ids_name = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("infocard_ids") || ini.is_value("ids_info"))
            {
                infocard = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("group"))
            {
                group = ini.get_value_string()!;
            }
            else if (ini.is_value("archetype"))
            {
                arch = Archetype.GetSolar(Archetype.GetSolarID(ini.get_value_string()));
            }
        }
        if (!nickname.IsEmpty())
        {
            CreateSolarVibe(nickname, ids_name, group, infocard, arch);
            return;
        }
    }
}
