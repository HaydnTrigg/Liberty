
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Archetype_cpp;

public static partial class Globals
{
    public static uint DecodeType(string? name)
    {
        uint type = default;
        if (FindName(OBJECT_TYPES, name, ref type))
        {
            return type;
        }
        COMMON_WARNING("Common/Archetype.cpp", 768, "unknown OBJECT_TYPE = '%s'\n", name);
        return 0;
    }
}

public static partial class Archetype
{
    public static uint GetIdCount(Archetype.AClassType type)
    {
        switch (type)
        {
            case AClassType.ROOT:
                return simples.Count();
            case AClassType.EQUIPMENT:
                return equipment.Count();
            case AClassType.SHIP:
                return ships.Count();
            case AClassType.SOLAR:
                return solars.Count();
            case AClassType.ASTEROID:
                return asteroids.Count();
            case AClassType.DYNAMIC_ASTEROID:
                return dynamicAsteroids.Count();
            default:
                return 0;
        }
    }

    public static uint GetId(Archetype.AClassType type, uint index)
    {
        switch (type)
        {
            case AClassType.ROOT:
                return simples.GetId(index);
            case AClassType.EQUIPMENT:
                return equipment.GetId(index);
            case AClassType.SHIP:
                return ships.GetId(index);
            case AClassType.SOLAR:
                return solars.GetId(index);
            case AClassType.ASTEROID:
                return asteroids.GetId(index);
            case AClassType.DYNAMIC_ASTEROID:
                return dynamicAsteroids.GetId(index);
            default:
                return unchecked((uint)(-1));
        }
    }

    public static ushort LargeIDToSmallID(uint id)
    {
        StdMap<uint, ushort>.Iterator it = largeToSmall.find(id);
        return it != largeToSmall.end() ? it.Value.second : (ushort)0;
    }

    public static uint SmallIDToLargeID(ushort id)
    {
        if (id != 0 && id <= smallToLarge.size())
        {
            return smallToLarge[id - 1];
        }
        return 0;
    }

    public static int GetArchMaxHitPts(uint id)
    {
        Archetype.Root? arch;
        if ((arch = ships.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(arch.hitPoints);
        }
        if ((arch = solars.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(arch.hitPoints);
        }
        if ((arch = equipment.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(arch.hitPoints);
        }
        return 1;
    }

    public static bool Load(global::Liberty.Files.FileSystems.FileSystem? file_system, ref int archetype, ref Liberty.Engine.Scene.Animation.ScriptSet? script)
    {
        if (DALib.Anim != null && !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref script) && script == null)
        {
            script = DALib.Anim.CreateScriptSetArchetype(file_system!);
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref archetype))
        {
            string name;
            name = Text.Fit(file_system!.GetFileName(), 256 - 1);
            archetype = DALib.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(name));
            if (archetype == -1)
            {
                archetype = DALib.Engine.CreateArchetype(global::Liberty.Engine.Scene.PartName.Of(name), file_system);
            }
        }
        return true;
    }

    public static bool Load(string? file, ref int archetype, ref Liberty.Engine.Scene.Animation.ScriptSet? script)
    {
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref archetype) && global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref script))
        {
            archetype = DALib.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
            if (archetype != -1)
            {
                return true;
            }
        }

        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> file_system = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
        if (DALib.Data!.CreateInstance(desc, out file_system.Out()) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            COMMON_WARNING("Common/Archetype.cpp", 894, "failed to open archetype (%s) file system\n", file);
            return false;
        }
        return Load(file_system.ptr, ref archetype, ref script);
    }
}

public static partial class Archetype
{
    public partial class Root
    {
        public Root(Archetype.ICliObj? cli = null)
        {
            cliObj = cli;
            type = 0;
            idsName = 0;
            idsInfo = 0;
            hitPoints = 100.0f;
            mass = 1.0f;
            explosionResistance = 1.0f;
            rotationInertia = new Vector(0.0f, 0.0f, 0.0f);
            hasRotationInertia = false;
            phantomPhysics = false;
            refCount = 0;
            engineIndex = -1;
            scriptIndex = null;
        }

        protected virtual void Destruct()
        {
            if (cliObj != null)
            {
                cliObj.Release();
            }
            foreach (ref StdPair<uint, PhyArch.Part> entry in phyParts)
            {
                entry.second.Delete();
            }
        }

        public void Delete() => Destruct();

        public int create_instance(global::Liberty.Engine.Scene.IInstanceHandler? handler)
        {
            if (engineIndex == -1)
            {
                if (archName.value.Length == 0)
                {
                    COMMON_ERROR("Common/Archetype.cpp", 963, "Cannot create_instance(). Archetype (%s) has no file assigned. NOT IGNORABLE!\n", archID.get_string());
                }
                else
                {
                    COMMON_ERROR("Common/Archetype.cpp", 967, "Cannot create_instance(). Archetype (%s) file isn't loaded/valid: %s.  NOT IGNORABLE!\n", archID.get_string(), archName.value);
                }
                return -1;
            }
            return DALib.Engine.CreateInstance(engineIndex, handler);
        }

        public int get_engine_index()
        {
            return engineIndex;
        }

        public virtual bool read(INI_Reader ini)
        {
            if (ini.is_value("nickname"))
            {
                archID = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("DA_archetype") || ini.is_value("attachment_archetype"))
            {
                archName = new UniqueCacheString(ini.get_value_string(0));
            }
            else if (ini.is_value("type"))
            {
                type = DecodeType(ini.get_value_string(0));
            }
            else if (ini.is_value("ids_name"))
            {
                idsName = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("ids_info"))
            {
                idsInfo = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("explosion_arch"))
            {
                explosionArch = new ID_String(ini.get_value_string(0));
            }
            else if (ini.is_value("explosion_resistance"))
            {
                explosionResistance = ini.get_value_float(0);
            }
            else if (ini.is_value("hit_pts"))
            {
                hitPoints = ini.get_value_float(0);
            }
            else if (ini.is_value("mass"))
            {
                mass = ini.get_value_float(0);
            }
            else if (ini.is_value("rotation_inertia"))
            {
                rotationInertia = ini.get_vector();
                hasRotationInertia = true;
            }
            else if (ini.is_value("phantom_physics"))
            {
                phantomPhysics = ini.get_value_bool(0);
            }
            else if (ini.is_value("mission_property"))
            {
            }
            else
            {
                return cliObj != null ? cliObj.read(ini) : false;
            }
            return true;
        }

        public virtual void redefine(Archetype.Root other)
        {
            if (cliObj != null)
            {
                cliObj.redefine(other.cliObj);
            }

            idsName = other.idsName;
            idsInfo = other.idsInfo;
            hitPoints = other.hitPoints;
            explosionArch = other.explosionArch;
            explosionResistance = other.explosionResistance;
            mass = other.mass;
            rotationInertia = other.rotationInertia;
        }

        public bool is_loaded()
        {
            return engineIndex != -1;
        }

        public virtual bool load()
        {
            bool loaded = false;
            if (engineIndex == -1 && archName.value.Length != 0)
            {
                if (Archetype.Load(archName.value, ref engineIndex, ref scriptIndex))
                {
                    init_physical_representation();
                    loaded = true;
                }
                else
                {
                    COMMON_WARNING("Common/Archetype.cpp", 1073, "missing Archetype file %s\n", archName.value);
                }
            }
            AddRef();
            return loaded;
        }

        protected virtual void free_resources()
        {
            if (scriptIndex != null)
            {
                DALib.Anim.ReleaseScriptSetArchetype(scriptIndex);
                scriptIndex = null;
            }
            if (engineIndex != -1)
            {
                DALib.Engine.ReleaseArchetype(engineIndex);
            }
            free_physical_representation();
            engineIndex = -1;

            if (cliObj != null)
            {
                cliObj.free_resources();
            }
        }

        protected bool init_physical_representation()
        {
            if (engineIndex == -1)
            {
                return false;
            }

            string drive;
            string dir;
            string fname;
            string ext;
            CRuntime._splitpath(archName.value, out drive, out dir, out fname, out ext);
            drive = Text.Fit(drive, 4 - 1);
            dir = Text.Fit(dir, CRuntime.MAX_PATH - 1);
            fname = Text.Fit(fname, 256 - 1);
            ext = Text.Fit(ext, 256 - 1);
            if (CRuntime.StrICmp(ext, ".sph") == 0)
            {
                return true;
            }

            string path;
            path = CRuntime._makepath(drive, dir, fname, "sur");

            return PhyArch.LoadSurfaces(path, phyParts);
        }

        protected void free_physical_representation()
        {
            foreach (ref StdPair<uint, PhyArch.Part> entry in phyParts)
            {
                entry.second.Delete();
            }
            phyParts.clear();
        }

        public void AddRef()
        {
            refCount++;
        }

        public int Release()
        {
            int count = --refCount;
            if (count == 0)
            {
                free_resources();
            }
            return count;
        }

        public PhyArch.Part? get_phy_part(uint part)
        {
            StdMap<uint, PhyArch.Part>.Iterator it = phyParts.find(part);
            return it != phyParts.end() ? it.Value.second : null;
        }
    }
}

public static partial class Archetype
{
    public static int LoadSimples(string? file_name, bool redefine, Archetype.ICliObjFactory? factory)
    {
        uint count = simples.Count();

        using INI_Reader ini = new();
        if (ini.open(file_name, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header("Simple"))
                {
                    LoadSimple(ini, redefine, factory);
                }
                else if (ini.is_header("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
            }
        }
        return (int)(simples.Count() - count);
    }

    public static Archetype.Root? GetSimple(uint id)
    {
        return simples.Get(id);
    }

    public static uint GetSimpleID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static Archetype.Root? GetSimpleByName(in ID_String nickname)
    {
        return simples.Get(nickname);
    }

    public static void EnumSimples(Archetype.ArchEnumerator? enumerator)
    {
        simples.Enum(enumerator);
    }
}

public static partial class Archetype
{
    public partial class EqObj
    {
        public EqObj(Archetype.ICliObj? cli = null) : base(cli)
        {
            collisionGroups = null;
            nomad = false;
            dockingCamera = true;
        }

        protected override void Destruct()
        {
            Archetype.CollisionGroup? group = collisionGroups;
            while (group != null)
            {
                Archetype.CollisionGroup? next = group.next;
                group.Delete();
                group = next;
            }
            base.Destruct();
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("docking_camera"))
            {
                dockingCamera = ini.get_value_bool(0);
            }
            else if (ini.is_value("docking_sphere"))
            {
                Archetype.DockHardpointInfo dock = new();
                int type = default;
                dock.type = FindName(DOCK_TYPES, ini.get_value_string(0), ref type) ? type : 0;
                string hardpoint;
                hardpoint = Text.Fit(ini.get_value_string(1), 256 - 1);
                dock.hardpoint = new CacheString(CRuntime._strlwr(hardpoint));
                dock.radius = ini.get_value_float(2);
                if (!ini.is_value_empty(3))
                {
                    dock.animation = new CacheString(ini.get_value_string(3));
                }
                dockInfo.push_back(dock);
            }
            else if (ini.is_value("fuse"))
            {
                Archetype.FuseIgnition fuse = new();
                fuse.fuse = new ID_String(ini.get_value_string(0));
                fuse.fuseT = ini.get_value_float(1);
                fuse.hitPts = ini.get_value_float(2);
                fuseIgnitions.push_back(fuse);
            }
            else if (ini.is_value("shield_link"))
            {
                shieldLinks.push_back(new Archetype.ShieldLink());
                Archetype.ShieldLink link = shieldLinks.back();
                link.shieldArch = new ID_String(ini.get_value_string(0));
                link.shieldID = shieldIDMaker.CreateShieldID();
                link.hardpoint = new CacheString(ini.get_value_string(1));
                for (uint i = 2; !ini.is_value_empty(i); i++)
                {
                    link.linkedHardpoints.push_back(new CacheString(ini.get_value_string(i)));
                }
            }
            else if (ini.is_value("nomad"))
            {
                nomad = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root other)
        {
            base.redefine(other);
        }

        public bool traverse_groups(ref Archetype.CollisionGroup? group)
        {
            group = group != null ? group.next : collisionGroups;
            return group != null;
        }

        public Archetype.CollisionGroup? get_group_by_id(ushort id)
        {
            Archetype.CollisionGroup? group = null;
            while (traverse_groups(ref group))
            {
                if (group!.id == id)
                {
                    return group;
                }
            }
            return null;
        }

        public Archetype.CollisionGroup? get_group_by_name(in CacheString name)
        {
            Archetype.CollisionGroup? group = null;
            while (traverse_groups(ref group))
            {
                if (group!.obj.value == name.value)
                {
                    return group;
                }
            }
            return null;
        }

        public bool get_undamaged_collision_group_list(StdList<CollisionGroupDesc> groups)
        {
            groups.clear();

            Archetype.CollisionGroup? group = null;
            while (traverse_groups(ref group))
            {
                CollisionGroupDesc desc = default;
                desc.id = group!.id;
                desc.health = 1.0f;
                groups.push_back(desc);
            }
            return true;
        }
    }
}

public static partial class Archetype
{
    public partial class Ship
    {
        public Ship(Archetype.ICliObj? cli = null) : base(cli)
        {
            hpTractorSource = new CacheString("HpHeadlight");
            idsInfo1 = 0;
            idsInfo2 = 0;
            idsInfo3 = 0;
            shipClass = 0;
            numExhaustNozzles = MAX_EXHAUST_NOZZLES;
            holdSize = 0.0f;
            linearDrag = SHIP_LINEAR_DRAG;
            angularDrag = new Vector(SHIP_ANGULAR_DRAG, SHIP_ANGULAR_DRAG, SHIP_ANGULAR_DRAG);
            steeringTorque = new Vector(SHIP_STEERING_TORQUE, SHIP_STEERING_TORQUE, SHIP_STEERING_TORQUE);
            nudgeForce = 0.0f;
            strafeForce = 0.0f;
            strafePowerUsage = 0.0f;
            maxBankAngle = 0.0f;
            nanobotLimit = -1;
            shieldBatteryLimit = -1;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("bay_door_anim"))
            {
                bayDoorAnim = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("HP_bay_surface"))
            {
                hpBaySurface = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("HP_bay_external"))
            {
                hpBayExternal = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("HP_tractor_source"))
            {
                hpTractorSource = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("num_exhaust_nozzles"))
            {
                numExhaustNozzles = ini.get_value_int(0);
            }
            else if (ini.is_value("hold_size"))
            {
                holdSize = ini.get_value_float(0);
            }
            else if (ini.is_value("linear_drag"))
            {
                linearDrag = ini.get_value_float(0);
            }
            else if (ini.is_value("angular_drag"))
            {
                angularDrag = ini.get_vector();
            }
            else if (ini.is_value("steering_torque"))
            {
                steeringTorque = ini.get_vector();
            }
            else if (ini.is_value("nudge_force"))
            {
                nudgeForce = ini.get_value_float(0);
            }
            else if (ini.is_value("strafe_force"))
            {
                strafeForce = ini.get_value_float(0);
            }
            else if (ini.is_value("strafe_power_usage"))
            {
                strafePowerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("ids_info1"))
            {
                idsInfo1 = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("ids_info2"))
            {
                idsInfo2 = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("ids_info3"))
            {
                idsInfo3 = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("ship_class"))
            {
                shipClass = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("nanobot_limit"))
            {
                nanobotLimit = ini.get_value_int(0);
            }
            else if (ini.is_value("shield_battery_limit"))
            {
                shieldBatteryLimit = ini.get_value_int(0);
            }
            else if (ini.is_value("max_bank_angle"))
            {
                float angle = ini.get_value_float(0);
                maxBankAngle = (angle > 180.0f ? 180.0f : angle) * 0.017453292f;
            }
            else if (((CommReferrable)this).read_comm_ini_data(ini))
            {
            }
            else if (ini.is_value("hp_type"))
            {
                HpAttachmentType type = DecodeHpType(ini.get_value_string(0));
                if (type != HP_NONE)
                {
                    hpTypes.push_back(new HpType());
                    HpType hp = hpTypes.back();
                    hp.type = type;
                    for (uint i = 1; !ini.is_value_empty(i); i++)
                    {
                        hp.hardpoints.push_back(new CacheString(ini.get_value_string(i)));
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Ship other = (Archetype.Ship)root;

            base.redefine(root);
            hpBaySurface = other.hpBaySurface;
            hpBayExternal = other.hpBayExternal;
            hpTractorSource = other.hpTractorSource;
            holdSize = other.holdSize;
            linearDrag = other.linearDrag;
            angularDrag = other.angularDrag;
            steeringTorque = other.steeringTorque;
            nudgeForce = other.nudgeForce;
            strafeForce = other.strafeForce;
            maxBankAngle = other.maxBankAngle;
        }

        public StdVector<CacheString>? get_legal_hps(HpAttachmentType type)
        {
            foreach (HpType hp in hpTypes)
            {
                if (hp.type == type)
                {
                    return hp.hardpoints;
                }
            }
            return null;
        }
    }

    public static int LoadShips(string? file_name, bool redefine, Archetype.ICliObjFactory? factory)
    {
        int count = ships.map.size();

        using INI_Reader ini = new();
        if (ini.open(file_name, false))
        {
            Archetype.Ship? arch = null;
            SubObjectID.CollGroupIdMaker groupIDs = new();

            while (ini.read_header())
            {
                if (ini.is_header("Ship"))
                {
                    Archetype.ICliObj? cli = null;
                    if (factory != null)
                    {
                        factory.create(AClassType.SHIP, ref cli);
                    }

                    arch = new Archetype.Ship(cli);
                    groupIDs.Reset();

                    while (ini.read_value())
                    {
                        if (ini.is_value("inherit"))
                        {
                            ID_String id = ini.get_value_string();
                            Archetype.Ship? @base = GetShip(id.id);
                            if (@base != null)
                            {
                                ID_String nickname = arch.archID;
                                if (cli != null)
                                {
                                    cli.AddRef();
                                    cli.copy(@base.cliObj);
                                }
                                Archetype.Ship copy = @base.Clone();
                                arch.CopyFrom(copy);
                                copy.Delete();
                                if (arch.cliObj != null)
                                {
                                    arch.cliObj.Release();
                                }
                                arch.cliObj = cli;
                                arch.archID = nickname;
                                for (Archetype.CollisionGroup? group = arch.collisionGroups; group != null; group = group.next)
                                {
                                    groupIDs.CreateGroupID();
                                }
                            }
                            else
                            {
                                COMMON_WARNING("Common/Archetype.cpp", 1579, "'inherit' failed. couldn't find %s", id.get_string());
                            }
                        }
                        else
                        {
                            arch.read(ini);
                        }
                    }

                    if (!AddArchetype(ships, arch, "Ship"))
                    {
                        if (arch.archID.id == 0)
                        {
                        }
                        else if (redefine)
                        {
                            ships.Get(arch.archID)!.redefine(arch);
                        }
                        else
                        {
                            COMMON_WARNING("Common/Archetype.cpp", 1600, "[Ship] nickname = %s value is not unique. Aborted second version.", arch.archID.get_string());
                        }
                        arch.Delete();
                        arch = null;
                    }
                }
                else if (ini.is_header("CollisionGroup"))
                {
                    if (arch != null)
                    {
                        ushort id = groupIDs.CreateGroupID();
                        if (id != SUBOBJ_ID_NONE)
                        {
                            ReadCollisionGroup(ini, arch, id);
                        }
                        else
                        {
                            COMMON_WARNING("Common/Archetype.cpp", 1617, "[Ship] nickname = %s: Exceeds maximum collision group", arch.archID.get_string());
                        }
                    }
                }
                else if (ini.is_header("LOD"))
                {
                    if (arch != null && arch.cliObj != null)
                    {
                        arch.cliObj.read_lod(ini);
                    }
                }
                else if (ini.is_header("Simple"))
                {
                    LoadSimple(ini, redefine, factory);
                }
                else if (ini.is_header("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
            }
        }
        return ships.map.size() - count;
    }

    public static Archetype.Ship? GetShip(uint id)
    {
        return ships.Get(id);
    }

    public static Archetype.Ship? GetShipByName(in ID_String nickname)
    {
        return ships.Get(nickname);
    }

    public static uint GetShipID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static void EnumShips(Archetype.ArchEnumerator? enumerator)
    {
        ships.Enum(enumerator);
    }
}

public static partial class Archetype
{
    public partial class Solar
    {
        public Solar(Archetype.ICliObj? cli = null) : base(cli)
        {
            destructible = false;
            unknown95 = false;
            solarRadius = 500.0f;
            toughness = 0;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("toughness"))
            {
                toughness = ini.get_value_int(0);
            }
            else if (ini.is_value("destructible"))
            {
                destructible = ini.get_value_bool(0);
            }
            else if (ini.is_value("open_anim"))
            {
                openAnim = ini.get_value_string();
            }
            else if (ini.is_value("loadout"))
            {
                loadoutID = ini.get_value_string();
            }
            else if (ini.is_value("jump_out_hp"))
            {
                jumpOutHp = ini.get_value_string();
            }
            else if (ini.is_value("solar_radius"))
            {
                solarRadius = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            toughness = ((Archetype.Solar)root).toughness;
        }
    }

    public static int LoadSolar(string? file_name, bool redefine, Archetype.ICliObjFactory? factory)
    {
        int count = solars.map.size();

        using INI_Reader ini = new();
        if (ini.open(file_name, false))
        {
            Archetype.Solar? arch = null;
            SubObjectID.CollGroupIdMaker groupIDs = new();

            while (ini.read_header())
            {
                if (ini.is_header("Solar"))
                {
                    Archetype.ICliObj? cli = null;
                    if (factory != null)
                    {
                        factory.create(AClassType.SOLAR, ref cli);
                    }

                    arch = new Archetype.Solar(cli);
                    groupIDs.Reset();

                    while (ini.read_value())
                    {
                        if (ini.is_value("inherit"))
                        {
                            ID_String id = ini.get_value_string();
                            Archetype.Solar? @base = GetSolarByName(id);
                            if (@base != null)
                            {
                                ID_String nickname = arch.archID;
                                if (cli != null)
                                {
                                    cli.AddRef();
                                    if (@base.cliObj != null)
                                    {
                                        cli.copy(@base.cliObj);
                                    }
                                }
                                Archetype.Solar copy = @base.Clone();
                                arch.CopyFrom(copy);
                                copy.Delete();
                                if (arch.cliObj != null)
                                {
                                    arch.cliObj.Release();
                                }
                                arch.cliObj = cli;
                                arch.archID = nickname;
                                for (Archetype.CollisionGroup? group = arch.collisionGroups; group != null; group = group.next)
                                {
                                    groupIDs.CreateGroupID();
                                }
                            }
                        }
                        else
                        {
                            arch.read(ini);
                        }
                    }

                    if (!AddArchetype(solars, arch, "Solar"))
                    {
                        if (arch.archID.id != 0)
                        {
                            solars.Get(arch.archID)!.redefine(arch);
                        }
                        arch.Delete();
                        arch = null;
                    }
                }
                else if (ini.is_header("CollisionGroup"))
                {
                    if (arch != null)
                    {
                        ushort id = groupIDs.CreateGroupID();
                        if (id != SUBOBJ_ID_NONE)
                        {
                            ReadCollisionGroup(ini, arch, id);
                        }
                        else
                        {
                            COMMON_WARNING("Common/Archetype.cpp", 1799, "[Solar] nickname = %s: Exceeds maximum collision group", arch.archID.get_string());
                        }
                    }
                    else
                    {
                        COMMON_ERROR("Common/Archetype.cpp", 1804, "%s", "Attempt to load a solar group into a solar that wasn't loaded.\n");
                    }
                }
                else if (ini.is_header("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
                else if (ini.is_header("LOD") && arch != null)
                {
                    if (arch.cliObj != null)
                    {
                        arch.cliObj.read_lod(ini);
                    }
                }
            }
        }
        return solars.map.size() - count;
    }

    public static Archetype.Solar? GetSolar(uint id)
    {
        return solars.Get(id);
    }

    public static Archetype.Solar? GetSolarByName(in ID_String nickname)
    {
        return solars.Get(nickname);
    }

    public static uint GetSolarID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static void EnumSolars(Archetype.ArchEnumerator? enumerator)
    {
        solars.Enum(enumerator);
    }
}

public static partial class Archetype
{
    public partial class Equipment
    {
        public Equipment(Archetype.ICliObj? cli = null) : base(cli)
        {
            volume = 0.0f;
            useCount = true;
            unitsPerContainer = 1;
            lootable = true;
            hitPoints = 1.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("inherit"))
            {
                Archetype.Equipment? @base = equipment.Get(CreateID(ini.get_value_string()));
                if (@base != null)
                {
                    InheritEquipment(this, @base);
                }
                else
                {
                    COMMON_WARNING("Common/Archetype.cpp", 1865, "'inherit' failed. couldn't find %s", ini.get_value_string());
                }
            }
            else if (ini.is_value("use_count"))
            {
                useCount = ini.get_value_bool(0);
            }
            else if (ini.is_value("units_per_container"))
            {
                unitsPerContainer = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("hit_pts"))
            {
                hitPoints = ini.get_value_float(0);
            }
            else if (ini.is_value("volume"))
            {
                volume = ini.get_value_float(0);
            }
            else if (ini.is_value("tractored_explosion"))
            {
                tractoredExplosion = ini.get_value_string();
            }
            else if (ini.is_value("lootable"))
            {
                lootable = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Equipment other = (Archetype.Equipment)root;

            base.redefine(root);
            useCount = other.useCount;
            unitsPerContainer = other.unitsPerContainer;
            volume = other.volume;
            lootable = other.lootable;
        }
    }

    public static int LoadEquipment(string? file_name, bool redefine, Archetype.ICliObjFactory? factory)
    {
        int count = equipment.map.size() + motors.map.size();

        using INI_Reader ini = new();
        if (ini.open(file_name, false))
        {
            Archetype.Equipment? current = null;

            while (ini.read_header())
            {
                if (ini.is_header("Motor"))
                {
                    current = null;

                    Archetype.MotorData motor = new Archetype.MotorData();
                    while (ini.read_value())
                    {
                        motor.read(ini);
                    }
                    if (!motors.Add(motor, motor.archID, "Motor"))
                    {
                        if (motor.archID.id != 0)
                        {
                            motors.Get(motor.archID)!.redefine(motor);
                        }
                    }
                    continue;
                }
                if (ini.is_header("Explosion"))
                {
                    current = null;
                    LoadExplosion(ini, redefine);
                    continue;
                }

                EquipmentSection? section = null;
                foreach (EquipmentSection entry in EQUIPMENT_SECTIONS)
                {
                    if (ini.is_header(entry.header))
                    {
                        section = entry;
                        break;
                    }
                }

                if (section == null)
                {
                    if (ini.is_header("LOD") && current != null && current.cliObj != null)
                    {
                        current.cliObj.read_lod(ini);
                    }
                    continue;
                }

                Archetype.ICliObj? cli = null;
                if (factory != null)
                {
                    factory.create(section.type, ref cli);
                }

                Archetype.Equipment arch = section.create!(cli)!;
                while (ini.read_value())
                {
                    arch.read(ini);
                }

                if (AddArchetype(equipment, arch, "Equipment"))
                {
                    current = arch;
                }
                else
                {
                    if (redefine && arch.archID.id != 0)
                    {
                        equipment.Get(arch.archID)!.redefine(arch);
                    }
                    arch.Delete();
                    current = null;
                }
            }
        }

        Munition.LoadBeamArchIdx();
        return equipment.map.size() + motors.map.size() - count;
    }

    public static Archetype.Equipment? GetEquipment(uint id)
    {
        return equipment.Get(id);
    }

    public static Archetype.Equipment? GetEquipmentByName(in ID_String nickname)
    {
        return equipment.Get(nickname);
    }

    public static uint GetEquipmentID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static void EnumEquipment(Archetype.ArchEnumerator? enumerator)
    {
        equipment.Enum(enumerator);
    }

    public static Archetype.MotorData? GetMotor(uint id)
    {
        return motors.Get(id);
    }
}

public static partial class Archetype
{
    public partial class LootCrate
    {
        public LootCrate(Archetype.ICliObj? cli = null) : base(cli)
        {
            type = (uint)ObjectTypeBits.OBJECT_LOOT;
        }
    }
}

public static partial class Archetype
{
    public partial class Commodity
    {
        public Commodity(Archetype.ICliObj? cli = null) : base(cli)
        {
            decayPerSecond = 0.0f;
            lootAppearance = null;
            podAppearance = null;
            type = (uint)ObjectTypeBits.OBJECT_LOOT;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("decay_per_second"))
            {
                decayPerSecond = ini.get_value_float(0);
            }
            else if (ini.is_value("loot_appearance"))
            {
                lootAppearance = equipment.Get(new ID_String(ini.get_value_string()));
            }
            else if (ini.is_value("pod_appearance"))
            {
                Archetype.Equipment? pod = equipment.Get(new ID_String(ini.get_value_string()));
                if (pod != null && pod.get_class_type() == AClassType.CARGO_POD)
                {
                    podAppearance = (Archetype.CargoPod)pod;
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            decayPerSecond = ((Archetype.Commodity)root).decayPerSecond;
        }

        public override Archetype.Equipment? get_loot_appearance()
        {
            return lootAppearance != null ? lootAppearance : this;
        }

        public override Archetype.CargoPod? get_pod_appearance()
        {
            return podAppearance;
        }

        public float get_decay_per_second()
        {
            float limit = hitPoints * 0.25f;
            return decayPerSecond < limit ? decayPerSecond : limit;
        }
    }
}

public static partial class Archetype
{
    public partial class Power
    {
        public Power(Archetype.ICliObj? cli = null) : base(cli)
        {
            capacity = 0.0f;
            chargeRate = 0.0f;
            thrustCapacity = 0.0f;
            thrustChargeRate = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("capacity"))
            {
                capacity = ini.get_value_float(0);
            }
            else if (ini.is_value("charge_rate"))
            {
                chargeRate = ini.get_value_float(0);
            }
            else if (ini.is_value("thrust_capacity"))
            {
                thrustCapacity = ini.get_value_float(0);
            }
            else if (ini.is_value("thrust_charge_rate"))
            {
                thrustChargeRate = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Power other = (Archetype.Power)root;

            base.redefine(root);
            capacity = other.capacity;
            chargeRate = other.chargeRate;
            thrustCapacity = other.thrustCapacity;
            thrustChargeRate = other.thrustChargeRate;
        }
    }
}

public static partial class Archetype
{
    public partial class Scanner
    {
        public Scanner(Archetype.ICliObj? cli = null) : base(cli)
        {
            powerUsage = 0.0f;
            range = 1000.0f;
            cargoScanRange = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("power_usage"))
            {
                powerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("range"))
            {
                range = ini.get_value_float(0);
            }
            else if (ini.is_value("cargo_scan_range"))
            {
                cargoScanRange = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Scanner other = (Archetype.Scanner)root;

            base.redefine(root);
            powerUsage = other.powerUsage;
            range = other.range;
            cargoScanRange = other.cargoScanRange;
        }
    }
}

public static partial class Archetype
{
    public partial class Light
    {
        public Light(Archetype.ICliObj? cli = null) : base(cli)
        {
            alwaysOn = true;
            dockingLight = false;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("always_on"))
            {
                alwaysOn = ini.get_value_bool(0);
            }
            else if (ini.is_value("docking_light"))
            {
                dockingLight = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }
    }
}

public static partial class Archetype
{
    public partial class Tractor
    {
        public Tractor(Archetype.ICliObj? cli = null) : base(cli)
        {
            maxLength = 0.0f;
            reachSpeed = 100.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("max_length"))
            {
                maxLength = ini.get_value_float(0);
            }
            else if (ini.is_value("reach_speed"))
            {
                reachSpeed = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Tractor other = (Archetype.Tractor)root;

            base.redefine(root);
            maxLength = other.maxLength;
            reachSpeed = other.reachSpeed;
        }
    }
}

public static partial class Archetype
{
    public partial class RepairDroid
    {
        public RepairDroid(Archetype.ICliObj? cli = null) : base(cli)
        {
            repairRate = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("repair_rate"))
            {
                repairRate = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            repairRate = ((Archetype.RepairDroid)root).repairRate;
        }
    }
}

public static partial class Archetype
{
    public partial class RepairKit
    {
        public RepairKit(Archetype.ICliObj? cli = null) : base(cli)
        {
            lootAppearance = null;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("loot_appearance"))
            {
                lootAppearance = equipment.Get(new ID_String(ini.get_value_string()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override Archetype.Equipment? get_loot_appearance()
        {
            return lootAppearance != null ? lootAppearance : this;
        }
    }
}

public static partial class Archetype
{
    public partial class ShieldBattery
    {
        public ShieldBattery(Archetype.ICliObj? cli = null) : base(cli)
        {
            lootAppearance = null;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("loot_appearance"))
            {
                lootAppearance = equipment.Get(new ID_String(ini.get_value_string()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override Archetype.Equipment? get_loot_appearance()
        {
            return lootAppearance != null ? lootAppearance : this;
        }
    }
}

public static partial class Archetype
{
    public partial class AttachedFXEquip
    {
        public AttachedFXEquip(Archetype.ICliObj? cli = null) : base(cli)
        {
        }
    }
}

public static partial class Archetype
{
    public partial class InternalFXEquip
    {
        public InternalFXEquip(Archetype.ICliObj? cli = null) : base(cli)
        {
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("use_animation"))
            {
                useAnimation = ini.get_value_string();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            useAnimation = ((Archetype.InternalFXEquip)root).useAnimation;
        }
    }
}

public static partial class Archetype
{
    public partial class Engine
    {
        public Engine(Archetype.ICliObj? cli = null) : base(cli)
        {
            maxForce = 0.0f;
            linearDrag = 0.0f;
            powerUsage = 0.0f;
            cruisePowerUsage = 0.0f;
            cruiseChargeTime = 0.0f;
            indestructible = false;
            reverseFraction = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("power_usage"))
            {
                powerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("cruise_power_usage"))
            {
                cruisePowerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("cruise_charge_time"))
            {
                cruiseChargeTime = ini.get_value_float(0);
            }
            else if (ini.is_value("max_force"))
            {
                maxForce = ini.get_value_float(0);
            }
            else if (ini.is_value("linear_drag"))
            {
                linearDrag = ini.get_value_float(0);
            }
            else if (ini.is_value("indestructible"))
            {
                indestructible = ini.get_value_bool(0);
            }
            else if (ini.is_value("reverse_fraction"))
            {
                reverseFraction = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Engine other = (Archetype.Engine)root;

            base.redefine(root);
            powerUsage = other.powerUsage;
            cruisePowerUsage = other.cruisePowerUsage;
            cruiseChargeTime = other.cruiseChargeTime;
            maxForce = other.maxForce;
            linearDrag = other.linearDrag;
            reverseFraction = other.reverseFraction;
        }
    }
}

public static partial class Archetype
{
    public partial class Armor
    {
        public Armor(Archetype.ICliObj? cli = null) : base(cli)
        {
            hitPtsScale = 1.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("hit_pts_scale"))
            {
                hitPtsScale = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            hitPtsScale = ((Archetype.Armor)root).hitPtsScale;
        }
    }
}

public static partial class Archetype
{
    public partial class AttachedEquipment
    {
        public AttachedEquipment(Archetype.ICliObj? cli = null) : base(cli)
        {
            childImpulse = 0.0f;
            parentImpulse = 0.0f;
            toughness = 0;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("separation_explosion"))
            {
                separationExplosion = ini.get_value_string(0);
            }
            else if (ini.is_value("debris_type"))
            {
                debrisType = ini.get_value_string(0);
            }
            else if (ini.is_value("child_impulse"))
            {
                childImpulse = ini.get_value_float(0);
            }
            else if (ini.is_value("parent_impulse"))
            {
                parentImpulse = ini.get_value_float(0);
            }
            else if (ini.is_value("HP_child"))
            {
                hpChild = ini.get_value_string(0);
            }
            else if (ini.is_value("toughness"))
            {
                toughness = ini.get_value_int(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.AttachedEquipment other = (Archetype.AttachedEquipment)root;

            base.redefine(root);
            separationExplosion = other.separationExplosion;
            debrisType = other.debrisType;
            childImpulse = other.childImpulse;
            parentImpulse = other.parentImpulse;
            hpChild = other.hpChild;
        }
    }
}

public static partial class Archetype
{
    public partial class CargoPod
    {
        public CargoPod(Archetype.ICliObj? cli = null) : base(cli)
        {
        }
    }
}

public static partial class Archetype
{
    public partial class CloakingDevice
    {
        public CloakingDevice(Archetype.ICliObj? cli = null) : base(cli)
        {
            powerUsage = 0.0f;
            cloakinTime = 0.0f;
            cloakoutTime = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("power_usage"))
            {
                powerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("cloakin_time"))
            {
                cloakinTime = ini.get_value_float(0);
            }
            else if (ini.is_value("cloakout_time"))
            {
                cloakoutTime = ini.get_value_float(0);
            }
            else if (ini.is_value("cloakin_fx"))
            {
                cloakinFx = ini.get_value_string();
            }
            else if (ini.is_value("cloakout_fx"))
            {
                cloakoutFx = ini.get_value_string();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            powerUsage = ((Archetype.CloakingDevice)root).powerUsage;
        }
    }
}

public static partial class Archetype
{
    public partial class Shield
    {
        public Shield(Archetype.ICliObj? cli = null) : base(cli)
        {
            hitPoints = 0.0f;
        }
    }
}

public static partial class Archetype
{
    public partial class ShieldGenerator
    {
        public ShieldGenerator(Archetype.ICliObj? cli = null) : base(cli)
        {
            hpType = HP_SHIELD_GENERATOR;
            regenerationRate = 0.0f;
            maxCapacity = 0.0f;
            constantPowerDraw = 0.0f;
            rebuildPowerDraw = 0.0f;
            offlineThreshold = 0.0f;
            offlineRebuildTime = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("hp_type"))
            {
                hpType = DecodeHpType(ini.get_value_string(0));
                if (hpType == HP_NONE)
                {
                    hpType = HP_ELITE_SHIELD_GENERATOR;
                }
            }
            else if (ini.is_value("shield_type"))
            {
                shieldType = ini.get_value_string(0);
            }
            else if (ini.is_value("regeneration_rate"))
            {
                regenerationRate = ini.get_value_float(0);
            }
            else if (ini.is_value("max_capacity"))
            {
                maxCapacity = ini.get_value_float(0);
            }
            else if (ini.is_value("constant_power_draw"))
            {
                constantPowerDraw = ini.get_value_float(0);
            }
            else if (ini.is_value("rebuild_power_draw"))
            {
                rebuildPowerDraw = ini.get_value_float(0);
            }
            else if (ini.is_value("offline_rebuild_time"))
            {
                offlineRebuildTime = ini.get_value_float(0);
            }
            else if (ini.is_value("offline_threshold"))
            {
                offlineThreshold = ini.get_value_float(0);
            }
            else if (ini.is_value("hp_shield_type"))
            {
                for (uint i = 0; !ini.is_value_empty(i); i++)
                {
                    HpAttachmentType type = DecodeHpType(ini.get_value_string(i));
                    if (type != HP_NONE)
                    {
                        hpShieldTypes.push_back(type);
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.ShieldGenerator other = (Archetype.ShieldGenerator)root;

            base.redefine(root);
            shieldType = other.shieldType;
            regenerationRate = other.regenerationRate;
            constantPowerDraw = other.constantPowerDraw;
            rebuildPowerDraw = other.rebuildPowerDraw;
            offlineRebuildTime = other.offlineRebuildTime;
            offlineThreshold = other.offlineThreshold;
        }

        public int get_number_of_hp_types()
        {
            int count = hpShieldTypes.size();
            return count != 0 ? count : NUM_SHIELD_HP_TYPES;
        }

        public HpAttachmentType get_hp_type_by_index(int index)
        {
            int count = hpShieldTypes.size();
            if (count == 0)
            {
                if (index >= 0 && index < NUM_SHIELD_HP_TYPES)
                {
                    return SHIELD_HP_TYPES[index];
                }
            }
            else if (index >= 0 && index < count)
            {
                return hpShieldTypes[index];
            }
            return HP_NONE;
        }
    }
}

public static partial class Archetype
{
    public partial class Thruster
    {
        public Thruster(Archetype.ICliObj? cli = null) : base(cli)
        {
            powerUsage = 0.0f;
            maxForce = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("power_usage"))
            {
                powerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("max_force"))
            {
                maxForce = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Thruster other = (Archetype.Thruster)root;

            base.redefine(root);
            powerUsage = other.powerUsage;
            maxForce = other.maxForce;
        }
    }
}

public static partial class Archetype
{
    public partial class Launcher
    {
        public Launcher(Archetype.ICliObj? cli = null) : base(cli)
        {
            damagePerFire = 0.0f;
            powerUsage = 0.0f;
            refireDelay = 0.0f;
            muzzleVelocity = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("damage_per_fire"))
            {
                damagePerFire = ini.get_value_float(0);
            }
            else if (ini.is_value("power_usage"))
            {
                powerUsage = ini.get_value_float(0);
            }
            else if (ini.is_value("refire_delay"))
            {
                refireDelay = ini.get_value_float(0);
            }
            else if (ini.is_value("muzzle_velocity"))
            {
                muzzleVelocity = ini.get_value_float(0);
            }
            else if (ini.is_value("projectile_archetype"))
            {
                projectileArchID = ini.get_value_string();
            }
            else if (ini.is_value("use_animation"))
            {
                useAnimation = ini.get_value_string();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Launcher other = (Archetype.Launcher)root;

            base.redefine(root);
            powerUsage = other.powerUsage;
            muzzleVelocity = other.muzzleVelocity;
            projectileArchID = other.projectileArchID;
            refireDelay = other.refireDelay;
        }
    }
}

public static partial class Archetype
{
    public partial class Gun
    {
        public Gun(Archetype.ICliObj? cli = null) : base(cli)
        {
            dispersionAngle = 0.0f;
            turnRate = 15.0f * MathConstants.DegreesToRadians;
            turretLimits[0] = 0.0f;
            turretLimits[1] = 0.0f;
            turretLimits[2] = 0.0f;
            turretLimits[3] = 0.0f;
            limitedAzimuth = false;
            limitedElevation = false;
            autoTurret = false;
            munitionRangeValid = false;
            munitionRange = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("dispersion_angle"))
            {
                dispersionAngle = ini.get_value_float(0) * MathConstants.DegreesToRadians;
            }
            else if (ini.is_value("auto_turret"))
            {
                autoTurret = ini.get_value_bool(0);
            }
            else if (ini.is_value("turn_rate"))
            {
                turnRate = ini.get_value_float(0) * MathConstants.DegreesToRadians;
            }
            else if (ini.is_value("gun_azimuth"))
            {
                turretLimits[0] = ini.get_value_float(0);
                turretLimits[1] = ini.get_value_float(1);
                float span = turretLimits[1] - turretLimits[0];
                if (!(span < 0.0f || span > 360.0f || span < 1.0f))
                {
                    limitedAzimuth = true;
                }
            }
            else if (ini.is_value("gun_elevation"))
            {
                turretLimits[2] = ini.get_value_float(0);
                turretLimits[3] = ini.get_value_float(1);
                float span = turretLimits[3] - turretLimits[2];
                if (!(span < 0.0f || span > 360.0f || span < 1.0f))
                {
                    limitedElevation = true;
                }
            }
            else if (ini.is_value("hp_gun_type"))
            {
                for (uint i = 0; !ini.is_value_empty(i); i++)
                {
                    HpAttachmentType type = DecodeHpType(ini.get_value_string(i));
                    if (type != HP_NONE)
                    {
                        hpGunTypes.push_back(type);
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Gun other = (Archetype.Gun)root;

            base.redefine(root);
            dispersionAngle = other.dispersionAngle;
            turnRate = other.turnRate;
        }

        public override HpAttachmentType get_hp_type()
        {
            if (autoTurret)
            {
                return HP_TURRET;
            }
            if (!projectileArchID.IsEmpty())
            {
                Archetype.Equipment? projectile = equipment.Get(projectileArchID.id);
                if (projectile != null && projectile.get_class_type() == AClassType.MUNITION)
                {
                    return ((Archetype.Munition)projectile).hpType;
                }
            }
            return HP_NONE;
        }

        public int get_number_of_hp_types()
        {
            int count = hpGunTypes.size();
            return count != 0 ? count : NUM_GUN_HP_TYPES;
        }

        public HpAttachmentType get_hp_type_by_index(int index)
        {
            int count = hpGunTypes.size();
            if (count == 0)
            {
                if (index >= 0 && index < NUM_GUN_HP_TYPES)
                {
                    return GUN_HP_TYPES[index];
                }
            }
            else if (index >= 0 && index < count)
            {
                return hpGunTypes[index];
            }
            return HP_NONE;
        }

        public float get_munition_range()
        {
            if (munitionRangeValid)
            {
                return munitionRange;
            }

            munitionRange = 0.0f;

            Archetype.Equipment? projectile = equipment.Get(projectileArchID.id);
            if (projectile == null || projectile.get_class_type() != AClassType.MUNITION)
            {
                COMMON_ERROR("Common/Archetype.cpp", 2861, "Gun::get_munition_range() failed: Couldn't find [Munition] %s for [Gun] %s", projectileArchID.get_string(), archID.get_string());
                return munitionRange;
            }

            Archetype.Munition munition = (Archetype.Munition)projectile;
            if (munition.motorID.IsEmpty())
            {
                munitionRange = munition.lifeTime * muzzleVelocity;
                munitionRangeValid = true;
                return munitionRange;
            }

            Archetype.MotorData? motor = motors.Get(munition.motorID.id);
            if (motor == null)
            {
                COMMON_ERROR("Common/Archetype.cpp", 2877, "Gun::get_munition_range() failed: Couldn't find [Motor] %s for [Munition] %s for [Gun] %s",
                    munition.motorID.get_string(), projectileArchID.get_string(), archID.get_string());
                return munitionRange;
            }

            munitionRange = motor.delay * muzzleVelocity;
            munitionRange += motor.lifetime * motor.lifetime * motor.accel * 0.5f;
            munitionRange += muzzleVelocity * motor.lifetime;
            munitionRange += (motor.lifetime * motor.accel + muzzleVelocity) * (munition.lifeTime - motor.lifetime);
            munitionRangeValid = true;
            return munitionRange;
        }
    }
}

public static partial class Archetype
{
    public partial class MineDropper
    {
        public MineDropper(Archetype.ICliObj? cli = null) : base(cli)
        {
        }
    }
}

public static partial class Archetype
{
    public partial class CounterMeasureDropper
    {
        public CounterMeasureDropper(Archetype.ICliObj? cli = null) : base(cli)
        {
            aiRangeSq = 0.0f;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("ai_range"))
            {
                float range = ini.get_value_float(0);
                aiRangeSq = range * range;
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            base.redefine(root);
            aiRangeSq = ((Archetype.CounterMeasureDropper)root).aiRangeSq;
        }
    }
}

public static partial class Archetype
{
    public partial class Projectile
    {
        public Projectile(Archetype.ICliObj? cli = null) : base(cli)
        {
            lifeTime = 0.0f;
            ownerSafeTime = -1.0f;
            requiresAmmo = false;
            forceGunOri = false;
            lootAppearance = null;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("lifetime"))
            {
                lifeTime = ini.get_value_float(0);
            }
            else if (ini.is_value("owner_safe_time"))
            {
                ownerSafeTime = ini.get_value_float(0);
            }
            else if (ini.is_value("requires_ammo"))
            {
                requiresAmmo = ini.get_value_bool(0);
            }
            else if (ini.is_value("force_gun_ori"))
            {
                forceGunOri = ini.get_value_bool(0);
            }
            else if (ini.is_value("loot_appearance"))
            {
                lootAppearance = equipment.Get(new ID_String(ini.get_value_string()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Projectile other = (Archetype.Projectile)root;

            base.redefine(root);
            lifeTime = other.lifeTime;
            ownerSafeTime = other.ownerSafeTime;
            requiresAmmo = other.requiresAmmo;
            forceGunOri = other.forceGunOri;
        }

        public override Archetype.Equipment? get_loot_appearance()
        {
            return lootAppearance != null ? lootAppearance : this;
        }
    }
}

public static partial class Archetype
{
    public partial class Munition
    {
        public Munition(Archetype.ICliObj? cli = null) : base(cli)
        {
            hullDamage = 0.0f;
            energyDamage = 0.0f;
            seeker = SeekerType.None;
            timeToLock = 0.0f;
            seekerRange = 0.0f;
            seekerFovDeg = 1.0f;
            maxAngularVelocity = 100.0f;
            detonationDist = 0.0f;
            hpType = HP_GUN;
            cruiseDisruptor = false;
            type = (uint)ObjectTypeBits.OBJECT_BULLET;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("damage") || ini.is_value("hull_damage"))
            {
                hullDamage = ini.get_value_float(0);
            }
            else if (ini.is_value("energy_damage"))
            {
                energyDamage = ini.get_value_float(0);
            }
            else if (ini.is_value("weapon_type"))
            {
                weaponType = ini.get_value_string();
            }
            else if (ini.is_value("motor"))
            {
                motorID = ini.get_value_string();
            }
            else if (ini.is_value("seeker"))
            {
                string? value = ini.get_value_string();
                if (CRuntime.StrICmp("dumb", value) == 0)
                {
                    seeker = SeekerType.Dumb;
                }
                else if (CRuntime.StrICmp("lock", value) == 0)
                {
                    seeker = SeekerType.Lock;
                }
                else
                {
                    seeker = SeekerType.None;
                }
                type = seeker != SeekerType.None ? (uint)ObjectTypeBits.OBJECT_GUIDED : (uint)ObjectTypeBits.OBJECT_BULLET;
            }
            else if (ini.is_value("time_to_lock"))
            {
                timeToLock = ini.get_value_float(0);
            }
            else if (ini.is_value("seeker_range"))
            {
                seekerRange = ini.get_value_float(0);
            }
            else if (ini.is_value("seeker_fov_deg"))
            {
                seekerFovDeg = (float)global::System.Math.Cos((double)(ini.get_value_float(0) * MathConstants.DegreesToRadians));
            }
            else if (ini.is_value("max_angular_velocity"))
            {
                maxAngularVelocity = ini.get_value_float(0);
            }
            else if (ini.is_value("detonation_dist"))
            {
                float dist = ini.get_value_float(0);
                detonationDist = dist * dist;
            }
            else if (ini.is_value("hp_type"))
            {
                hpType = DecodeHpType(ini.get_value_string());
                if (hpType == HP_NONE)
                {
                    hpType = HP_GUN;
                }
            }
            else if (ini.is_value("cruise_disruptor"))
            {
                cruiseDisruptor = ini.get_value_bool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Munition other = (Archetype.Munition)root;

            base.redefine(root);
            hullDamage = other.hullDamage;
            energyDamage = other.energyDamage;
            weaponType = other.weaponType;
            motorID = other.motorID;
            timeToLock = other.timeToLock;
            seekerRange = other.seekerRange;
            seekerFovDeg = other.seekerFovDeg;
            maxAngularVelocity = other.maxAngularVelocity;
        }

        public override bool load()
        {
            if (archName.value.Length == 0)
            {
                engineIndex = BEAM_ARCH_INDEX;
                DALib.Engine.HoldArchetype(engineIndex);
                refCount++;
                return true;
            }
            return base.load();
        }

        protected override void free_resources()
        {
            if (archName.value.Length != 0)
            {
                base.free_resources();
                return;
            }

            if (engineIndex != -1)
            {
                DALib.Engine.ReleaseArchetype(engineIndex);
                engineIndex = -1;
            }
            if (cliObj != null)
            {
                cliObj.free_resources();
            }
        }

        public static void LoadBeamArchIdx()
        {
            if (BEAM_ARCH_INDEX == -1)
            {
                BEAM_ARCH_INDEX = DALib.Engine.AllocateArchetype(global::Liberty.Engine.Scene.PartName.Of("BEAM_ARCH"));
            }
        }

        public static void FreeBeamArchIdx()
        {
            if (BEAM_ARCH_INDEX != -1)
            {
                DALib.Engine.ReleaseArchetype(BEAM_ARCH_INDEX);
                BEAM_ARCH_INDEX = -1;
            }
        }
    }
}

public static partial class Archetype
{
    public partial class Mine
    {
        public Mine(Archetype.ICliObj? cli = null) : base(cli)
        {
            linearDrag = 0.0f;
            detonationDist = 0.0f;
            seekDist = 0.0f;
            acceleration = -1.0f;
            topSpeed = 40.0f;
            type = (uint)ObjectTypeBits.OBJECT_MINE;
            requiresAmmo = true;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("linear_drag"))
            {
                linearDrag = ini.get_value_float(0);
            }
            else if (ini.is_value("detonation_dist"))
            {
                detonationDist = ini.get_value_float(0);
            }
            else if (ini.is_value("seek_dist"))
            {
                seekDist = ini.get_value_float(0);
            }
            else if (ini.is_value("acceleration"))
            {
                acceleration = ini.get_value_float(0);
            }
            else if (ini.is_value("top_speed"))
            {
                topSpeed = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.Mine other = (Archetype.Mine)root;

            base.redefine(root);
            linearDrag = other.linearDrag;
            detonationDist = other.detonationDist;
            seekDist = other.seekDist;
            topSpeed = other.topSpeed;
            acceleration = other.acceleration;
        }
    }
}

public static partial class Archetype
{
    public partial class CounterMeasure
    {
        public CounterMeasure(Archetype.ICliObj? cli = null) : base(cli)
        {
            linearDrag = 0.0f;
            range = 0.0f;
            diversionPctg = 0;
            requiresAmmo = true;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("linear_drag"))
            {
                linearDrag = ini.get_value_float(0);
            }
            else if (ini.is_value("range"))
            {
                range = ini.get_value_float(0);
            }
            else if (ini.is_value("diversion_pctg"))
            {
                diversionPctg = FloatToInt(ini.get_value_float(0));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void redefine(Archetype.Root root)
        {
            Archetype.CounterMeasure other = (Archetype.CounterMeasure)root;

            base.redefine(root);
            linearDrag = other.linearDrag;
            range = other.range;
            diversionPctg = other.diversionPctg;
        }
    }
}

public static partial class Archetype
{
    public partial class MotorData
    {
        public virtual bool read(INI_Reader ini)
        {
            if (ini.is_value("nickname"))
            {
                archID = ini.get_value_string();
            }
            else if (ini.is_value("accel"))
            {
                accel = ini.get_value_float(0);
            }
            else if (ini.is_value("lifetime"))
            {
                lifetime = ini.get_value_float(0);
            }
            else if (ini.is_value("delay"))
            {
                delay = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public virtual void redefine(Archetype.MotorData other)
        {
            accel = other.accel;
            lifetime = other.lifetime;
            delay = other.delay;
        }
    }
}

public static partial class Archetype
{
    public partial class CollisionGroup
    {
        public CollisionGroup()
        {
            next = null;
            id = SUBOBJ_ID_NONE;
            type = 1;
            hitPts = 0;
            separable = false;
            destroyParent = false;
            rootHealthProxy = false;
            parentImpulse = 0.0f;
            childImpulse = 0.0f;
            mass = 1.0f;
            hasRotationInertia = false;
            rotationInertia = new Vector(0.0f, 0.0f, 0.0f);
            explosionResistance = 1.0f;
            linkedEquipType = 0;
            linkedEquipDamage = 0.0f;
        }

        protected virtual void Destruct()
        {
            groupDmgObjs.Delete();
            parentDmgObjs.Delete();
        }

        public void Delete() => Destruct();
    }
}

public static partial class Archetype
{
    public partial class Asteroid
    {
        public Asteroid(Archetype.ICliObj? cli = null) : base(cli)
        {
            detectRadius = 25.0f;
            offsetDist = 0.0f;
            rechargeTime = 1000.0f;
            type = (uint)ObjectTypeBits.OBJECT_ASTEROID;
        }

        public override bool read(INI_Reader ini)
        {
            if (base.read(ini))
            {
            }
            else if (ini.is_value("detect_radius"))
            {
                detectRadius = ini.get_value_float(0);
            }
            else if (ini.is_value("explosion_offset"))
            {
                offsetDist = ini.get_value_float(0);
            }
            else if (ini.is_value("recharge_time"))
            {
                rechargeTime = ini.get_value_float(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public float get_detect_radius()
        {
            return detectRadius;
        }

        public float get_offset_dist()
        {
            return offsetDist;
        }

        public float get_recharge_time()
        {
            return rechargeTime;
        }
    }
}

public static partial class Archetype
{
    public partial class DynamicAsteroid
    {
        public DynamicAsteroid(Archetype.ICliObj? cli = null) : base(cli)
        {
            type = (uint)ObjectTypeBits.OBJECT_DYNAMIC_ASTEROID;
        }

        public override bool read(INI_Reader ini)
        {
            return base.read(ini);
        }
    }

    public static int LoadAsteroids(string? file_name, Archetype.ICliObjFactory? factory)
    {
        int asteroidCount = asteroids.map.size();
        int dynamicCount = dynamicAsteroids.map.size();

        using INI_Reader ini = new();
        if (ini.open(file_name, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header("Asteroid") || ini.is_header("AsteroidMine"))
                {
                    Archetype.ICliObj? cli = null;
                    if (factory != null)
                    {
                        factory.create(AClassType.ASTEROID, ref cli);
                    }

                    Archetype.Asteroid arch = new Archetype.Asteroid(cli);
                    while (ini.read_value())
                    {
                        if (ini.is_value("inherit"))
                        {
                            ID_String id = ini.get_value_string();
                            Archetype.Asteroid? @base = GetAsteroid(id.id);
                            if (@base != null)
                            {
                                ID_String nickname = arch.archID;
                                if (cli != null)
                                {
                                    cli.AddRef();
                                    cli.copy(@base.cliObj);
                                }
                                Archetype.Asteroid copy = @base.Clone();
                                arch.CopyFrom(copy);
                                copy.Delete();
                                if (arch.cliObj != null)
                                {
                                    arch.cliObj.Release();
                                }
                                arch.cliObj = cli;
                                arch.archID = nickname;
                            }
                            else
                            {
                                COMMON_WARNING("Common/Archetype.cpp", 3377, "'inherit' failed. couldn't find %s", id.get_string());
                            }
                        }
                        else
                        {
                            arch.read(ini);
                        }
                    }
                    if (!AddArchetype(asteroids, arch, "Asteroid"))
                    {
                        arch.Delete();
                    }
                }
                else if (ini.is_header("DynamicAsteroid"))
                {
                    Archetype.ICliObj? cli = null;
                    if (factory != null)
                    {
                        factory.create(AClassType.DYNAMIC_ASTEROID, ref cli);
                    }

                    Archetype.DynamicAsteroid arch = new Archetype.DynamicAsteroid(cli);
                    while (ini.read_value())
                    {
                        arch.read(ini);
                    }
                    if (!AddArchetype(dynamicAsteroids, arch, "DynamicAsteroid"))
                    {
                        arch.Delete();
                    }
                }
            }
        }
        return asteroids.map.size() - asteroidCount + dynamicAsteroids.map.size() - dynamicCount;
    }

    public static Archetype.Asteroid? GetAsteroid(uint id)
    {
        return asteroids.Get(id);
    }

    public static Archetype.Asteroid? GetAsteroidByName(in ID_String nickname)
    {
        return asteroids.Get(nickname);
    }

    public static uint GetAsteroidID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static Archetype.DynamicAsteroid? GetDynamicAsteroid(uint id)
    {
        return dynamicAsteroids.Get(id);
    }

    public static Archetype.DynamicAsteroid? GetDynamicAsteroidByName(in ID_String nickname)
    {
        return dynamicAsteroids.Get(nickname);
    }

    public static uint GetDynamicAsteroidID(in ID_String nickname)
    {
        return nickname.id;
    }

    public static void EnumAsteroids(Archetype.ArchEnumerator? enumerator)
    {
        asteroids.Enum(enumerator);
    }

    public static void EnumDynamicAsteroids(Archetype.ArchEnumerator? enumerator)
    {
        dynamicAsteroids.Enum(enumerator);
    }
}

public static partial class Archetype
{
    public static void Free()
    {
        FreeArchetypes(solars, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3464, "Archetype::Solar %s has %d dangling references.\n", arch.archID.get_string(), count);
        });
        FreeArchetypes(ships, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3468, "Archetype::Ship %s has %d dangling references.", arch.archID.get_string(), count);
        });
        FreeArchetypes(equipment, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3472, "Archetype::Equipment %s has %d dangling references.\n", arch.archID.get_string(), count);
        });

        motors.map.clear();

        Munition.FreeBeamArchIdx();

        FreeArchetypes(simples, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3485, "Archetype::SimpleDB %s has %d dangling references.\n", arch.archID.get_string(), count);
        });
        FreeArchetypes(asteroids, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3489, "Archetype::Asteroid %s has %d dangling references.", arch.archID.get_string(), count);
        });
        FreeArchetypes(dynamicAsteroids, (arch, count) =>
        {
            COMMON_WARNING("Common/Archetype.cpp", 3493, "Archetype::DynamicAsteroid %s has %d dangling references.", arch.archID.get_string(), count);
        });
    }
}

internal static partial class Archetype_cpp
{
    public enum ObjectTypeBits : uint
    {
        OBJECT_MOON = 0x1,
        OBJECT_PLANET = 0x2,
        OBJECT_SUN = 0x4,
        OBJECT_BLACKHOLE = 0x8,
        OBJECT_SATELLITE = 0x10,
        OBJECT_DOCKING_RING = 0x20,
        OBJECT_JUMP_GATE = 0x40,
        OBJECT_TRADELANE_RING = 0x80,
        OBJECT_STATION = 0x100,
        OBJECT_WAYPOINT = 0x200,
        OBJECT_AIRLOCK_GATE = 0x400,
        OBJECT_JUMP_HOLE = 0x800,
        OBJECT_WEAPONS_PLATFORM = 0x1000,
        OBJECT_DESTROYABLE_DEPOT = 0x2000,
        OBJECT_NON_TARGETABLE = 0x4000,
        OBJECT_MISSION_SATELLITE = 0x8000,
        OBJECT_FIGHTER = 0x10000,
        OBJECT_FREIGHTER = 0x20000,
        OBJECT_GUNBOAT = 0x40000,
        OBJECT_CRUISER = 0x80000,
        OBJECT_TRANSPORT = 0x100000,
        OBJECT_CAPITAL = 0x200000,
        OBJECT_MINING = 0x400000,
        OBJECT_GUIDED = 0x1000000,
        OBJECT_BULLET = 0x2000000,
        OBJECT_MINE = 0x4000000,
        OBJECT_LOOT = 0x10000000,
        OBJECT_ASTEROID = 0x20000000,
        OBJECT_DYNAMIC_ASTEROID = 0x40000000,
    }

    public partial class NameValue<T>
    {
        public string? name;
        public T value;
    }

    internal static bool FindName<T>(NameValue<T>[] table, string? name, ref T value)
    {
        foreach (NameValue<T> entry in table)
        {
            if (entry.name != null && CRuntime.StrICmp(name, entry.name) == 0)
            {
                value = entry.value;
                return true;
            }
        }
        return false;
    }

    internal static readonly NameValue<uint>[] OBJECT_TYPES =
    [
        new() { name = "NONE", value = 0 },
        new() { name = "MOON", value = (uint)ObjectTypeBits.OBJECT_MOON },
        new() { name = "PLANET", value = (uint)ObjectTypeBits.OBJECT_PLANET },
        new() { name = "SUN", value = (uint)ObjectTypeBits.OBJECT_SUN },
        new() { name = "ASTEROID", value = (uint)ObjectTypeBits.OBJECT_ASTEROID },
        new() { name = "BLACKHOLE", value = (uint)ObjectTypeBits.OBJECT_BLACKHOLE },
        new() { name = "SATELLITE", value = (uint)ObjectTypeBits.OBJECT_SATELLITE },
        new() { name = "DOCKING_RING", value = (uint)ObjectTypeBits.OBJECT_DOCKING_RING },
        new() { name = "JUMP_GATE", value = (uint)ObjectTypeBits.OBJECT_JUMP_GATE },
        new() { name = "JUMP_HOLE", value = (uint)ObjectTypeBits.OBJECT_JUMP_HOLE },
        new() { name = "WEAPONS_PLATFORM", value = (uint)ObjectTypeBits.OBJECT_WEAPONS_PLATFORM },
        new() { name = "DESTROYABLE_DEPOT", value = (uint)ObjectTypeBits.OBJECT_DESTROYABLE_DEPOT },
        new() { name = "NON_TARGETABLE", value = (uint)ObjectTypeBits.OBJECT_NON_TARGETABLE },
        new() { name = "MISSION_SATELLITE", value = (uint)ObjectTypeBits.OBJECT_MISSION_SATELLITE },
        new() { name = "AIRLOCK_GATE", value = (uint)ObjectTypeBits.OBJECT_AIRLOCK_GATE },
        new() { name = "TRADELANE_RING", value = (uint)ObjectTypeBits.OBJECT_TRADELANE_RING },
        new() { name = "STATION", value = (uint)ObjectTypeBits.OBJECT_STATION },
        new() { name = "WAYPOINT", value = (uint)ObjectTypeBits.OBJECT_WAYPOINT },
        new() { name = "FIGHTER", value = (uint)ObjectTypeBits.OBJECT_FIGHTER },
        new() { name = "FREIGHTER", value = (uint)ObjectTypeBits.OBJECT_FREIGHTER },
        new() { name = "GUNBOAT", value = (uint)ObjectTypeBits.OBJECT_GUNBOAT },
        new() { name = "CRUISER", value = (uint)ObjectTypeBits.OBJECT_CRUISER },
        new() { name = "TRANSPORT", value = (uint)ObjectTypeBits.OBJECT_TRANSPORT },
        new() { name = "CAPITAL", value = (uint)ObjectTypeBits.OBJECT_CAPITAL },
        new() { name = "MINING", value = (uint)ObjectTypeBits.OBJECT_MINING },
        new() { name = "GUIDED", value = (uint)ObjectTypeBits.OBJECT_GUIDED },
        new() { name = "MINE", value = (uint)ObjectTypeBits.OBJECT_MINE },
        new() { name = "LOOT", value = (uint)ObjectTypeBits.OBJECT_LOOT },
        new() { name = "BULLET", value = (uint)ObjectTypeBits.OBJECT_BULLET },
    ];
    internal static readonly NameValue<uint>[] EQUIPMENT_TYPES =
    [
        new() { name = "scanner", value = 0x80000 },
        new() { name = "engine", value = 0x20000 },
        new() { name = "weapon", value = 0x80 },
        new() { name = "shield", value = 0x100 },
        new() { name = "thruster", value = 0x400 },
        new() { name = "power", value = 0x40000 },
        new() { name = "light", value = 0x1 },
        new() { name = "tractor", value = 0x100000 },
        new() { name = "attached_fx", value = 0x2 },
        new() { name = "internal_fx", value = 0x400000 },
        new() { name = "tradelane", value = 0x800000 },
        new() { name = "repairdroid", value = 0x200000 },
        new() { name = "cloaking_device", value = 0x1000 },
        new() { name = "armor", value = 0x1000000 },
    ];
    internal static readonly NameValue<uint>[] PART_TYPES =
    [
        new() { name = "Fin", value = 0x2 },
        new() { name = "Top_Fin", value = 0x4 },
        new() { name = "Port_Fin", value = 0x8 },
        new() { name = "Starboard_Fin", value = 0x10 },
        new() { name = "Port_Wing", value = 0x20 },
        new() { name = "Starboard_Wing", value = 0x40 },
        new() { name = "Middle_Wing", value = 0x80 },
        new() { name = "Engine", value = 0x100 },
        new() { name = "Port_Engine", value = 0x200 },
        new() { name = "Middle_Engine", value = 0x400 },
        new() { name = "Starboard_Engine", value = 0x800 },
        new() { name = "Top_Engine", value = 0x1000 },
        new() { name = "Bottom_Engine", value = 0x2000 },
        new() { name = "Spoiler", value = 0x4000 },
        new() { name = "Tail", value = 0x8000 },
        new() { name = "Port_Side_Panel", value = 0x10000 },
        new() { name = "Starboard_Side_Panel", value = 0x20000 },
        new() { name = "Port_Arm", value = 0x40000 },
        new() { name = "Starboard_Arm", value = 0x80000 },
    ];
    internal static readonly NameValue<int>[] DOCK_TYPES =
    [
        new() { name = "berth", value = (int)TERMINAL_BERTH },
        new() { name = "moor_small", value = (int)TERMINAL_MOOR_SMALL },
        new() { name = "moor_medium", value = (int)TERMINAL_MOOR_MEDIUM },
        new() { name = "moor_large", value = (int)TERMINAL_MOOR_LARGE },
        new() { name = "ring", value = (int)TERMINAL_RING },
        new() { name = "pad", value = (int)TERMINAL_RING },
        new() { name = "jump", value = (int)TERMINAL_JUMP },
        new() { name = "airlock", value = (int)TERMINAL_AIRLOCK },
    ];
    internal static readonly NameValue<HpAttachmentType>[] HP_TYPES =
    [
        new() { name = "hp_gun", value = HP_GUN },
        new() { name = "hp_shield_generator", value = HP_SHIELD_GENERATOR },
        new() { name = "hp_fighter_shield_generator", value = HP_FIGHTER_SHIELD_GENERATOR },
        new() { name = "hp_elite_shield_generator", value = HP_ELITE_SHIELD_GENERATOR },
        new() { name = "hp_freighter_shield_generator", value = HP_FREIGHTER_SHIELD_GENERATOR },
        new() { name = "hp_thruster", value = HP_THRUSTER },
        new() { name = "hp_torpedo", value = HP_TORPEDO },
        new() { name = "hp_mine_dropper", value = HP_MINE_DROPPER },
        new() { name = "hp_turret", value = HP_TURRET },
        new() { name = "hp_countermeasure_dropper", value = HP_COUNTERMEASURE_DROPPER },
        new() { name = "hp_cargo_pod", value = HP_CARGO_POD },
        new() { name = "hp_gun_special_1", value = HP_GUN_SPECIAL_1 },
        new() { name = "hp_gun_special_2", value = HP_GUN_SPECIAL_2 },
        new() { name = "hp_gun_special_3", value = HP_GUN_SPECIAL_3 },
        new() { name = "hp_gun_special_4", value = HP_GUN_SPECIAL_4 },
        new() { name = "hp_gun_special_5", value = HP_GUN_SPECIAL_5 },
        new() { name = "hp_gun_special_6", value = HP_GUN_SPECIAL_6 },
        new() { name = "hp_gun_special_7", value = HP_GUN_SPECIAL_7 },
        new() { name = "hp_gun_special_8", value = HP_GUN_SPECIAL_8 },
        new() { name = "hp_gun_special_9", value = HP_GUN_SPECIAL_9 },
        new() { name = "hp_gun_special_10", value = HP_GUN_SPECIAL_10 },
        new() { name = "hp_turret_special_1", value = HP_TURRET_SPECIAL_1 },
        new() { name = "hp_turret_special_2", value = HP_TURRET_SPECIAL_2 },
        new() { name = "hp_turret_special_3", value = HP_TURRET_SPECIAL_3 },
        new() { name = "hp_turret_special_4", value = HP_TURRET_SPECIAL_4 },
        new() { name = "hp_turret_special_5", value = HP_TURRET_SPECIAL_5 },
        new() { name = "hp_turret_special_6", value = HP_TURRET_SPECIAL_6 },
        new() { name = "hp_turret_special_7", value = HP_TURRET_SPECIAL_7 },
        new() { name = "hp_turret_special_8", value = HP_TURRET_SPECIAL_8 },
        new() { name = "hp_turret_special_9", value = HP_TURRET_SPECIAL_9 },
        new() { name = "hp_turret_special_10", value = HP_TURRET_SPECIAL_10 },
        new() { name = "hp_torpedo_special_1", value = HP_TORPEDO_SPECIAL_1 },
        new() { name = "hp_torpedo_special_2", value = HP_TORPEDO_SPECIAL_2 },
        new() { name = "hp_fighter_shield_special_1", value = HP_FIGHTER_SHIELD_SPECIAL_1 },
        new() { name = "hp_fighter_shield_special_2", value = HP_FIGHTER_SHIELD_SPECIAL_2 },
        new() { name = "hp_fighter_shield_special_3", value = HP_FIGHTER_SHIELD_SPECIAL_3 },
        new() { name = "hp_fighter_shield_special_4", value = HP_FIGHTER_SHIELD_SPECIAL_4 },
        new() { name = "hp_fighter_shield_special_5", value = HP_FIGHTER_SHIELD_SPECIAL_5 },
        new() { name = "hp_fighter_shield_special_6", value = HP_FIGHTER_SHIELD_SPECIAL_6 },
        new() { name = "hp_fighter_shield_special_7", value = HP_FIGHTER_SHIELD_SPECIAL_7 },
        new() { name = "hp_fighter_shield_special_8", value = HP_FIGHTER_SHIELD_SPECIAL_8 },
        new() { name = "hp_fighter_shield_special_9", value = HP_FIGHTER_SHIELD_SPECIAL_9 },
        new() { name = "hp_fighter_shield_special_10", value = HP_FIGHTER_SHIELD_SPECIAL_10 },
        new() { name = "hp_elite_shield_special_1", value = HP_ELITE_SHIELD_SPECIAL_1 },
        new() { name = "hp_elite_shield_special_2", value = HP_ELITE_SHIELD_SPECIAL_2 },
        new() { name = "hp_elite_shield_special_3", value = HP_ELITE_SHIELD_SPECIAL_3 },
        new() { name = "hp_elite_shield_special_4", value = HP_ELITE_SHIELD_SPECIAL_4 },
        new() { name = "hp_elite_shield_special_5", value = HP_ELITE_SHIELD_SPECIAL_5 },
        new() { name = "hp_elite_shield_special_6", value = HP_ELITE_SHIELD_SPECIAL_6 },
        new() { name = "hp_elite_shield_special_7", value = HP_ELITE_SHIELD_SPECIAL_7 },
        new() { name = "hp_elite_shield_special_8", value = HP_ELITE_SHIELD_SPECIAL_8 },
        new() { name = "hp_elite_shield_special_9", value = HP_ELITE_SHIELD_SPECIAL_9 },
        new() { name = "hp_elite_shield_special_10", value = HP_ELITE_SHIELD_SPECIAL_10 },
        new() { name = "hp_freighter_shield_special_1", value = HP_FREIGHTER_SHIELD_SPECIAL_1 },
        new() { name = "hp_freighter_shield_special_2", value = HP_FREIGHTER_SHIELD_SPECIAL_2 },
        new() { name = "hp_freighter_shield_special_3", value = HP_FREIGHTER_SHIELD_SPECIAL_3 },
        new() { name = "hp_freighter_shield_special_4", value = HP_FREIGHTER_SHIELD_SPECIAL_4 },
        new() { name = "hp_freighter_shield_special_5", value = HP_FREIGHTER_SHIELD_SPECIAL_5 },
        new() { name = "hp_freighter_shield_special_6", value = HP_FREIGHTER_SHIELD_SPECIAL_6 },
        new() { name = "hp_freighter_shield_special_7", value = HP_FREIGHTER_SHIELD_SPECIAL_7 },
        new() { name = "hp_freighter_shield_special_8", value = HP_FREIGHTER_SHIELD_SPECIAL_8 },
        new() { name = "hp_freighter_shield_special_9", value = HP_FREIGHTER_SHIELD_SPECIAL_9 },
        new() { name = "hp_freighter_shield_special_10", value = HP_FREIGHTER_SHIELD_SPECIAL_10 },
    ];
    internal static readonly HpAttachmentType[] GUN_HP_TYPES =
    [
        HP_GUN,
        HP_GUN_SPECIAL_1, HP_GUN_SPECIAL_2, HP_GUN_SPECIAL_3, HP_GUN_SPECIAL_4, HP_GUN_SPECIAL_5,
        HP_GUN_SPECIAL_6, HP_GUN_SPECIAL_7, HP_GUN_SPECIAL_8, HP_GUN_SPECIAL_9, HP_GUN_SPECIAL_10,
        HP_TURRET_SPECIAL_1, HP_TURRET_SPECIAL_2, HP_TURRET_SPECIAL_3, HP_TURRET_SPECIAL_4, HP_TURRET_SPECIAL_5,
        HP_TURRET_SPECIAL_6, HP_TURRET_SPECIAL_7, HP_TURRET_SPECIAL_8, HP_TURRET_SPECIAL_9, HP_TURRET_SPECIAL_10,
        HP_TORPEDO_SPECIAL_1, HP_TORPEDO_SPECIAL_2,
    ];
    internal const int NUM_GUN_HP_TYPES = 23;
    internal static readonly HpAttachmentType[] SHIELD_HP_TYPES =
    [
        HP_SHIELD_GENERATOR, HP_FIGHTER_SHIELD_GENERATOR, HP_ELITE_SHIELD_GENERATOR, HP_FREIGHTER_SHIELD_GENERATOR,
        HP_FIGHTER_SHIELD_SPECIAL_1, HP_FIGHTER_SHIELD_SPECIAL_2, HP_FIGHTER_SHIELD_SPECIAL_3,
        HP_FIGHTER_SHIELD_SPECIAL_4, HP_FIGHTER_SHIELD_SPECIAL_5, HP_FIGHTER_SHIELD_SPECIAL_6,
        HP_FIGHTER_SHIELD_SPECIAL_7, HP_FIGHTER_SHIELD_SPECIAL_8, HP_FIGHTER_SHIELD_SPECIAL_9,
        HP_FIGHTER_SHIELD_SPECIAL_10,
        HP_ELITE_SHIELD_SPECIAL_1, HP_ELITE_SHIELD_SPECIAL_2, HP_ELITE_SHIELD_SPECIAL_3,
        HP_ELITE_SHIELD_SPECIAL_4, HP_ELITE_SHIELD_SPECIAL_5, HP_ELITE_SHIELD_SPECIAL_6,
        HP_ELITE_SHIELD_SPECIAL_7, HP_ELITE_SHIELD_SPECIAL_8, HP_ELITE_SHIELD_SPECIAL_9,
        HP_ELITE_SHIELD_SPECIAL_10,
        HP_FREIGHTER_SHIELD_SPECIAL_1, HP_FREIGHTER_SHIELD_SPECIAL_2, HP_FREIGHTER_SHIELD_SPECIAL_3,
        HP_FREIGHTER_SHIELD_SPECIAL_4, HP_FREIGHTER_SHIELD_SPECIAL_5, HP_FREIGHTER_SHIELD_SPECIAL_6,
        HP_FREIGHTER_SHIELD_SPECIAL_7, HP_FREIGHTER_SHIELD_SPECIAL_8, HP_FREIGHTER_SHIELD_SPECIAL_9,
        HP_FREIGHTER_SHIELD_SPECIAL_10,
    ];
    internal const int NUM_SHIELD_HP_TYPES = 34;

    internal static HpAttachmentType DecodeHpType(string? name)
    {
        HpAttachmentType type = default;
        return FindName(HP_TYPES, name, ref type) ? type : HP_NONE;
    }

    internal const float SHIP_LINEAR_DRAG = 100.0f;
    internal const float SHIP_ANGULAR_DRAG = 0.75f;
    internal const float SHIP_STEERING_TORQUE = 2000.0f;
    internal static StdMap<uint, ushort> largeToSmall = new();
    internal static StdVector<uint> smallToLarge = new();

    public partial class ArchDB<T>
    {
        public T? Get(uint id, bool report = true)
        {
            StdMap<uint, T?>.Iterator it = map.find(id);
            if (it == map.end())
            {
                if (report)
                {
                    COMMON_ERROR("Common/Archetype.cpp", 325, "ArchDB::Get(%u) failed", id);
                }
                return default;
            }
            return it.Value.second;
        }

        public T? Get(in ID_String name)
        {
            uint id = name.get_id();
            StdMap<uint, T?>.Iterator it = map.find(id);
            if (it == map.end())
            {
                COMMON_ERROR("Common/Archetype.cpp", 339, "ArchDB::Get(%s) failed. ID=%d", name.get_string(), id);
                return default;
            }
            return it.Value.second;
        }

        public uint Count()
        {
            return (uint)map.size();
        }

        public uint GetId(uint index)
        {
            if (index >= (uint)map.size())
            {
                return 0;
            }
            return Std.next(map.begin(), (int)index).Value.first;
        }

        public bool Add(T? arch, in ID_String name, string? kind)
        {
            uint id = name.id;
            if (id == 0)
            {
                COMMON_ERROR("Common/Archetype.cpp", 369, "Loaded '%s' has no nickname .. not adding to database.\n", kind);
                return false;
            }
            if (!map.insert(new StdPair<uint, T?>(id, arch)).second)
            {
                return false;
            }
            if (largeToSmall.find(id) == largeToSmall.end())
            {
                smallToLarge.push_back(id);
                largeToSmall.insert(new StdPair<uint, ushort>(id, (ushort)smallToLarge.size()));
            }
            return true;
        }

        public void Enum(Archetype.ArchEnumerator? enumerator)
        {
            foreach (ref StdPair<uint, T?> entry in map)
            {
                if (!enumerator!.enumerate((Archetype.Root?)(object?)entry.second))
                {
                    break;
                }
            }
        }

        public StdMap<uint, T?> map = new();
    }

    internal static ArchDB<Archetype.Root> simples = new();
    internal static ArchDB<Archetype.Equipment> equipment = new();
    internal static ArchDB<Archetype.Ship> ships = new();
    internal static ArchDB<Archetype.Solar> solars = new();
    internal static ArchDB<Archetype.Asteroid> asteroids = new();
    internal static ArchDB<Archetype.DynamicAsteroid> dynamicAsteroids = new();
    internal static ArchDB<Archetype.MotorData> motors = new();

    internal static bool AddArchetype<T>(ArchDB<T> db, T arch, string? kind) where T : Archetype.Root
    {
        if (!db.Add(arch, arch.archID, kind))
        {
            return false;
        }
        if (arch.cliObj != null)
        {
            arch.cliObj.set_archetype(arch);
        }
        return true;
    }

    internal static void FreeArchetypes<T>(ArchDB<T> db, global::System.Action<T, int> warn) where T : Archetype.Root
    {
        foreach (ref StdPair<uint, T?> entry in db.map)
        {
            T? arch = entry.second;
            if (arch == null)
            {
                continue;
            }
            int count = 0;
            while (arch.is_loaded())
            {
                arch.Release();
                count++;
            }
            if (count != 0)
            {
                warn(arch, count);
            }
            arch.Delete();
        }
        db.map.clear();
    }

    internal static void LoadSimple(INI_Reader ini, bool redefine, Archetype.ICliObjFactory? factory)
    {
        Archetype.ICliObj? cli = null;
        if (factory != null)
        {
            factory.create(Archetype.AClassType.ROOT, ref cli);
        }

        Archetype.Root arch = new Archetype.Root(cli);
        while (ini.read_value())
        {
            arch.read(ini);
        }

        if (AddArchetype(simples, arch, "Simple"))
        {
            return;
        }
        if (arch.archID.id == 0)
        {
        }
        else if (redefine)
        {
            simples.Get(arch.archID)!.redefine(arch);
        }
        else
        {
            COMMON_WARNING("Common/Archetype.cpp", 481, "[Simple] nickname = %s value is not unique. Aborted second version.", arch.archID.get_string());
        }
        arch.Delete();
    }

    internal static void AddDamageHp(Archetype.DamageObjInfoList list, string? hardpoint)
    {
        if (!list.empty() && list.back().dmgHp.value.Length == 0)
        {
            list.back().dmgHp = hardpoint;
        }
        else
        {
            Archetype.DamageObjInfo info = new();
            info.dmgHp = hardpoint;
            list.push_back(info);
        }
    }

    internal static void AddDamageObj(Archetype.DamageObjInfoList list, string? arch)
    {
        if (!list.empty() && list.back().dmgObj.IsEmpty())
        {
            list.back().dmgObj = arch;
        }
        else
        {
            Archetype.DamageObjInfo info = new();
            info.dmgObj = arch;
            list.push_back(info);
        }
    }

    internal static bool ReadDamageObj(INI_Reader ini, Archetype.DamageObjInfoList parent_objs, Archetype.DamageObjInfoList group_objs)
    {
        if (ini.is_value("dmg_hp"))
        {
            AddDamageHp(parent_objs, ini.get_value_string());
        }
        else if (ini.is_value("dmg_obj"))
        {
            AddDamageObj(parent_objs, ini.get_value_string());
        }
        else if (ini.is_value("group_dmg_hp"))
        {
            AddDamageHp(group_objs, ini.get_value_string());
        }
        else if (ini.is_value("group_dmg_obj"))
        {
            AddDamageObj(group_objs, ini.get_value_string());
        }
        else
        {
            return false;
        }
        return true;
    }

    internal static void ReadCollisionGroup(INI_Reader ini, Archetype.EqObj? arch, ushort id)
    {
        Archetype.CollisionGroup group = new Archetype.CollisionGroup();
        group.id = id;

        while (ini.read_value())
        {
            if (ini.is_value("obj"))
            {
                group.obj = ini.get_value_string();
            }
            else if (ini.is_value("type"))
            {
                uint type = default;
                group.type = FindName(PART_TYPES, ini.get_value_string(), ref type) ? type : 1;
            }
            else if (ini.is_value("hit_pts"))
            {
                group.hitPts = ini.get_value_int(0);
            }
            else if (ini.is_value("separable"))
            {
                group.separable = true;
            }
            else if (ini.is_value("destroy_parent"))
            {
                group.destroyParent = ini.is_value_empty(0) ? true : ini.get_value_bool(0);
            }
            else if (ini.is_value("root_health_proxy"))
            {
                group.rootHealthProxy = ini.get_value_bool(0);
            }
            else if (ini.is_value("parent_impulse"))
            {
                group.parentImpulse = ini.get_value_float(0);
            }
            else if (ini.is_value("child_impulse"))
            {
                group.childImpulse = ini.get_value_float(0);
            }
            else if (ini.is_value("mass"))
            {
                group.mass = ini.get_value_float(0);
            }
            else if (ini.is_value("rotation_inertia"))
            {
                group.rotationInertia = ini.get_vector();
                group.hasRotationInertia = true;
            }
            else if (ini.is_value("separation_explosion"))
            {
                group.separationExplosion = ini.get_value_string();
            }
            else if (ini.is_value("debris_type"))
            {
                group.debrisType = ini.get_value_string();
            }
            else if (ReadDamageObj(ini, group.parentDmgObjs, group.groupDmgObjs))
            {
            }
            else if (ini.is_value("explosion_resistance"))
            {
                group.explosionResistance = ini.get_value_float(0);
            }
            else if (ini.is_value("fuse"))
            {
                Archetype.FuseIgnition fuse = new();
                fuse.fuse = ini.get_value_string(0);
                fuse.fuseT = ini.get_value_float(1);
                fuse.hitPts = ini.get_value_float(2);
                group.fuses.push_back(fuse);
            }
            else if (ini.is_value("linked_equip"))
            {
                uint type = default;
                group.linkedEquipType = FindName(EQUIPMENT_TYPES, ini.get_value_string(0), ref type) ? type : 0;
                group.linkedEquipDamage = ini.get_value_float(1);
            }
        }

        if (!group.parentDmgObjs.IsValid())
        {
            COMMON_WARNING("Common/Archetype.cpp", 629, "Unmatched dmg_obj or dmg_hp values for Group[%s].  No damage objects will be attached.", group.obj.get_string());
            group.parentDmgObjs.clear();
        }
        if (!group.groupDmgObjs.IsValid())
        {
            COMMON_WARNING("Common/Archetype.cpp", 634, "Unmatched group_dmg_obj or group_dmg_hp values for Group[%s].  No damage objects will be attached.", group.obj.get_string());
            group.groupDmgObjs.clear();
        }

        Archetype.CollisionGroup? link = arch!.collisionGroups;
        if (link == null)
        {
            arch.collisionGroups = group;
        }
        else
        {
            while (link.next != null)
            {
                link = link.next;
            }
            link.next = group;
        }
    }

    internal static void InheritEquipment(Archetype.Equipment arch, Archetype.Equipment @base)
    {
        Archetype.AClassType type = arch.get_class_type();
        if (type != @base.get_class_type())
        {
            return;
        }

        Archetype.ICliObj? cli = arch.cliObj;
        if (cli != null)
        {
            cli.AddRef();
            cli.copy(@base.cliObj);
        }

        ID_String nickname = arch.archID;

        switch (type)
        {
            case Archetype.AClassType.LOOT_CRATE:
                ((Archetype.LootCrate)arch).CopyFrom((Archetype.LootCrate)@base);
                break;
            case Archetype.AClassType.COMMODITY:
                ((Archetype.Commodity)arch).CopyFrom((Archetype.Commodity)@base);
                break;
            case Archetype.AClassType.POWER:
                ((Archetype.Power)arch).CopyFrom((Archetype.Power)@base);
                break;
            case Archetype.AClassType.ENGINE:
                ((Archetype.Engine)arch).CopyFrom((Archetype.Engine)@base);
                break;
            case Archetype.AClassType.ARMOR:
                ((Archetype.Armor)arch).CopyFrom((Archetype.Armor)@base);
                break;
            case Archetype.AClassType.SHIELD:
                ((Archetype.Shield)arch).CopyFrom((Archetype.Shield)@base);
                break;
            case Archetype.AClassType.CARGO_POD:
                ((Archetype.CargoPod)arch).CopyFrom((Archetype.CargoPod)@base);
                break;
            case Archetype.AClassType.SHIELD_GENERATOR:
                ((Archetype.ShieldGenerator)arch).CopyFrom((Archetype.ShieldGenerator)@base);
                break;
            case Archetype.AClassType.THRUSTER:
                ((Archetype.Thruster)arch).CopyFrom((Archetype.Thruster)@base);
                break;
            case Archetype.AClassType.LAUNCHER:
                ((Archetype.Launcher)arch).CopyFrom((Archetype.Launcher)@base);
                break;
            case Archetype.AClassType.GUN:
                ((Archetype.Gun)arch).CopyFrom((Archetype.Gun)@base);
                break;
            case Archetype.AClassType.MINE_DROPPER:
                ((Archetype.MineDropper)arch).CopyFrom((Archetype.MineDropper)@base);
                break;
            case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
                ((Archetype.CounterMeasureDropper)arch).CopyFrom((Archetype.CounterMeasureDropper)@base);
                break;
            case Archetype.AClassType.SCANNER:
                ((Archetype.Scanner)arch).CopyFrom((Archetype.Scanner)@base);
                break;
            case Archetype.AClassType.LIGHT:
                ((Archetype.Light)arch).CopyFrom((Archetype.Light)@base);
                break;
            case Archetype.AClassType.TRACTOR:
                ((Archetype.Tractor)arch).CopyFrom((Archetype.Tractor)@base);
                break;
            case Archetype.AClassType.ATTACHED_FX_EQUIP:
                ((Archetype.AttachedFXEquip)arch).CopyFrom((Archetype.AttachedFXEquip)@base);
                break;
            case Archetype.AClassType.INTERNAL_FX_EQUIP:
                ((Archetype.InternalFXEquip)arch).CopyFrom((Archetype.InternalFXEquip)@base);
                break;
            case Archetype.AClassType.TRADE_LANE_EQUIP:
                ((Archetype.TradeLaneEquip)arch).CopyFrom((Archetype.TradeLaneEquip)@base);
                break;
            case Archetype.AClassType.REPAIR_DROID:
                ((Archetype.RepairDroid)arch).CopyFrom((Archetype.RepairDroid)@base);
                break;
            case Archetype.AClassType.REPAIR_KIT:
                ((Archetype.RepairKit)arch).CopyFrom((Archetype.RepairKit)@base);
                break;
            case Archetype.AClassType.SHIELD_BATTERY:
                ((Archetype.ShieldBattery)arch).CopyFrom((Archetype.ShieldBattery)@base);
                break;
            case Archetype.AClassType.CLOAKING_DEVICE:
                ((Archetype.CloakingDevice)arch).CopyFrom((Archetype.CloakingDevice)@base);
                break;
            case Archetype.AClassType.MUNITION:
                ((Archetype.Munition)arch).CopyFrom((Archetype.Munition)@base);
                break;
            case Archetype.AClassType.MINE:
                ((Archetype.Mine)arch).CopyFrom((Archetype.Mine)@base);
                break;
            case Archetype.AClassType.COUNTER_MEASURE:
                ((Archetype.CounterMeasure)arch).CopyFrom((Archetype.CounterMeasure)@base);
                break;
            default:
                break;
        }

        arch.archID = nickname;
        if (arch.cliObj != null)
        {
            arch.cliObj.Release();
        }
        arch.cliObj = cli;
    }

    public partial class EquipmentSection
    {
        public string? header;
        public Archetype.AClassType type;
        public global::System.Func<Archetype.ICliObj?, Archetype.Equipment?>? create;
    }

    internal static readonly EquipmentSection[] EQUIPMENT_SECTIONS =
    [
        new() { header = "LootCrate", type = Archetype.AClassType.LOOT_CRATE, create = cli => new Archetype.LootCrate(cli) },
        new() { header = "Commodity", type = Archetype.AClassType.COMMODITY, create = cli => new Archetype.Commodity(cli) },
        new() { header = "Power", type = Archetype.AClassType.POWER, create = cli => new Archetype.Power(cli) },
        new() { header = "Engine", type = Archetype.AClassType.ENGINE, create = cli => new Archetype.Engine(cli) },
        new() { header = "Armor", type = Archetype.AClassType.ARMOR, create = cli => new Archetype.Armor(cli) },
        new() { header = "Shield", type = Archetype.AClassType.SHIELD, create = cli => new Archetype.Shield(cli) },
        new() { header = "ShieldGenerator", type = Archetype.AClassType.SHIELD_GENERATOR, create = cli => new Archetype.ShieldGenerator(cli) },
        new() { header = "Thruster", type = Archetype.AClassType.THRUSTER, create = cli => new Archetype.Thruster(cli) },
        new() { header = "Gun", type = Archetype.AClassType.GUN, create = cli => new Archetype.Gun(cli) },
        new() { header = "MineDropper", type = Archetype.AClassType.MINE_DROPPER, create = cli => new Archetype.MineDropper(cli) },
        new() { header = "CounterMeasureDropper", type = Archetype.AClassType.COUNTER_MEASURE_DROPPER, create = cli => new Archetype.CounterMeasureDropper(cli) },
        new() { header = "Scanner", type = Archetype.AClassType.SCANNER, create = cli => new Archetype.Scanner(cli) },
        new() { header = "Light", type = Archetype.AClassType.LIGHT, create = cli => new Archetype.Light(cli) },
        new() { header = "Tractor", type = Archetype.AClassType.TRACTOR, create = cli => new Archetype.Tractor(cli) },
        new() { header = "CargoPod", type = Archetype.AClassType.CARGO_POD, create = cli => new Archetype.CargoPod(cli) },
        new() { header = "AttachedFX", type = Archetype.AClassType.ATTACHED_FX_EQUIP, create = cli => new Archetype.AttachedFXEquip(cli) },
        new() { header = "InternalFX", type = Archetype.AClassType.INTERNAL_FX_EQUIP, create = cli => new Archetype.InternalFXEquip(cli) },
        new() { header = "TradeLane", type = Archetype.AClassType.TRADE_LANE_EQUIP, create = cli => new Archetype.TradeLaneEquip(cli) },
        new() { header = "RepairDroid", type = Archetype.AClassType.REPAIR_DROID, create = cli => new Archetype.RepairDroid(cli) },
        new() { header = "RepairKit", type = Archetype.AClassType.REPAIR_KIT, create = cli => new Archetype.RepairKit(cli) },
        new() { header = "ShieldBattery", type = Archetype.AClassType.SHIELD_BATTERY, create = cli => new Archetype.ShieldBattery(cli) },
        new() { header = "CloakingDevice", type = Archetype.AClassType.CLOAKING_DEVICE, create = cli => new Archetype.CloakingDevice(cli) },
        new() { header = "Munition", type = Archetype.AClassType.MUNITION, create = cli => new Archetype.Munition(cli) },
        new() { header = "Mine", type = Archetype.AClassType.MINE, create = cli => new Archetype.Mine(cli) },
        new() { header = "CounterMeasure", type = Archetype.AClassType.COUNTER_MEASURE, create = cli => new Archetype.CounterMeasure(cli) },
    ];
}
