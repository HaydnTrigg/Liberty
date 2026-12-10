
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

        foreach (ref var animation in animations)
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
        if ((get_type() & DOCKABLE_TYPES) != 0 && (get_type() & PLANET_TYPE) == 0 && (parms.dockBase & 0x3FFFFFFF) == 0 &&
            (get_dest_system() & 0x3FFFFFFF) == 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s is dockable, but doesn't have a valid base or system to go to ",
                "Common/CSolar.cpp", 221, parms.nickname.get_string());
        }
        if ((get_type() & VISITED_TYPES) != 0)
        {
            SetVisitValue(1);
        }
        init_docking_points(parms.dockBase);
        foreach (ref var animation in parms.animations)
        {
            init_continual_anim(animation.get_string());
        }
        update_zones(0.0f, 0);
    }

    public override void init_physics(in Vector arg0, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = CRuntime._itoa((int)id, 24);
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

        CRuntime._splitpath(solararch().archName.value, out _, out _, out _, out string extension);
        extension = Text.Fit(extension, 256 - 1);
        if (CRuntime.StrICmp(extension, ".sph") == 0)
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Common/CSolar.cpp", 288,
                "Missing ivp_real in CSimple::cache_physical_props()");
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
        continualAnim.handle = DALib.Anim.CreateScriptInstance(archetype.get_script_index(), get_index(), animation);
        if (continualAnim.handle == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: failed to find animation (%s) in object (%s)\n",
                "Common/CSolar.cpp", 338, animation, archetype.archID.get_string());
        }
    }

    public override int update(float delta, uint flags)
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
                        DALib.Anim.ScriptStart(continualAnim.handle);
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
                            DALib.Anim.ScriptStart(continualAnim.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards);
                            AnimDB.Add(continualAnim.handle);
                        }
                        notice = (int)GateNotice.GATE_NOTICE_CLOSING;
                        notify(INotify.Event.SYSTEM_GATE, notice);
                        gateState = (int)GateState.GATE_CLOSING;
                    }
                    break;
                case (int)GateState.GATE_CLOSING:
                    if (DALib.Anim.ScriptIsDone(continualAnim.handle))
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
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Common/CSolar.cpp", 450, "UHH index not 0");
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

    public override bool get_activate_state(StdVector<bool> states)
    {
        if (is_system_gate())
        {
            states.push_back(activated);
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
        animations.push_front(new ContinualAnimHandle());
        ref ContinualAnimHandle animation = ref animations.front();
        animation.handle = DALib.Anim.CreateScriptInstance(solararch().get_script_index(), index, name);
        if (animation.handle == -1)
        {
            animations.pop_front();
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: failed to find animation (%s) in object (%s)\n",
                "Common/CSolar.cpp", 490, name, archetype.archID.get_string());
        }
        else
        {
            DALib.Anim.ScriptStart(animation.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop);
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
        foreach (ref var animation in animations)
        {
            if (animation.handle != -1)
            {
                AnimDB.Rem(animation.handle);
            }
        }
        AnimDB.Rem(continualAnim.handle);
        base.flush_animations();
    }

    public static bool ReadObj(INI_Reader ini, ref Archetype.Solar? arch, CSolar.CreateParms parms)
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
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Archetype \"%s\" not found while reading Solar object \"%s\"\n",
                        "Common/CSolar.cpp", 545, archetype_name.get_string(), parms.nickname.get_string());
                    return false;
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
                parms.visit = (byte)ini.get_value_int(0);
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
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Jumpgate has invalid destination: %s\n", "Common/CSolar.cpp", 580,
                        ini.get_value_string(0));
                }
                parms.destGate = ini.get_value_string(1);
            }
            else if (ini.is_value("base"))
            {
                string? name = ini.get_value_string();
                parms.@base = Universe.get_base_id(name);
                if (parms.@base == 0)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not find base %s for solar object.", "Common/CSolar.cpp", 591, name);
                }
            }
            else if (ini.is_value("dock_with"))
            {
                string? name = ini.get_value_string();
                parms.dockBase = Universe.get_base_id(name);
                if (parms.dockBase == 0)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not find docking target %s for solar object.", "Common/CSolar.cpp",
                        601, name);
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
                parms.animations.push_back(new CacheString(ini.get_value_string()));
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
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: space costume head %s does not exist\n", "Common/CSolar.cpp", 646,
                            ini.get_value_string(0));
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
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: space costume body %s does not exist\n", "Common/CSolar.cpp", 659,
                            ini.get_value_string(1));
                    }
                }
                for (uint i = 2; !ini.is_value_empty(i) && parms.costume.accessories < 8; i++)
                {
                    accessory? found = costumes.find_accessory(ini.get_value_string(i));
                    if (found != null)
                    {
                        parms.costume.accessory[parms.costume.accessories++] = found.get_name_crc();
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: space costume accessory %s does not exist\n", "Common/CSolar.cpp", 672,
                            ini.get_value_string(i));
                    }
                }
                if (parms.costume.body == 0)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: space costume malformed %s", "Common/CSolar.cpp", 678,
                        ini.get_value_string());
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Solar with Archetype(%s) is larger than atmosphere %df in INI File(%s)!",
                "Common/CSolar.cpp", 695, arch.archID.get_string(), FloatToInt(parms.atmosphereRange), ini.get_file_name());
        }
        if (arch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Solar with Nickname(%s) missing archetype in INI File(%s)!",
                "Common/CSolar.cpp", 700, parms.nickname.get_string(), ini.get_file_name());
            return false;
        }
        if (parms.nickname.IsEmpty())
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Solar with Archetype(%s) missing nickname in INI File(%s)!",
                "Common/CSolar.cpp", 706, arch.archID.get_string(), ini.get_file_name());
            return false;
        }
        parms.vibe = SolarReps.FindSolarRep(parms.nickname);
        if (parms.vibe == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to read reputation information for solar(%s)!",
                "Common/CSolar.cpp", 713, parms.nickname.get_string());
            return false;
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
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s: Unable to find [Loadout] %s.", "Common/CSolar.cpp", 729,
                    parms.nickname.get_string(), loadout.get_string());
            }
        }
        if (!destructible_read)
        {
            parms.destructible = arch.destructible;
        }
        return true;
    }

    public byte GetVisitValue()
    {
        return visitValue;
    }

    public void SetVisitValue(byte visit)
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
    internal const uint DOCKABLE_TYPES = 0x600D60;
    internal const uint PLANET_TYPE = 0x2;
    internal const uint VISITED_TYPES = 0x84;
    internal const int BODY_PART = 0;
    internal const int HEAD_PART = 1;

    internal static int CreateSolarVibe(in ID_String nickname, uint ids_name, string group, uint infocard, Archetype.Solar? arch)
    {
        int vibe = (int)nickname.get_id();
        Reputation.Vibe.Alloc(vibe);
        Reputation.Vibe.SetAffiliation(vibe, Reputation.get_id(group), false);
        FmtStr name = new();
        FmtStr short_name = new();
        name.begin_mad_lib(ids_name);
        name.end_mad_lib();
        Reputation.Vibe.SetName(vibe, name, short_name, null);
        Reputation.Vibe.SetInfocard(vibe, infocard);
        if (arch != null)
        {
            Reputation.Vibe.SetRank(vibe, (uint)arch.toughness);
        }
        return vibe;
    }

    internal static int ReadSolarReputation(INI_Reader ini)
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
                group = Text.Fit(ini.get_value_string(), 16 - 1);
            }
            else if (ini.is_value("archetype"))
            {
                arch = Archetype.GetSolar(Archetype.GetSolarID(ini.get_value_string()));
            }
        }
        if (!nickname.IsEmpty())
        {
            return CreateSolarVibe(nickname, ids_name, group, infocard, arch);
        }
        return -1;
    }
}
