global using static Liberty.Game.Common.HpAttachmentType;

namespace Liberty.Game.Common;

public enum HpAttachmentType
{
    HP_NONE = 0,
    HP_CARGO = 1,
    HP_INTERNAL = 2,
    HP_AMMO = 3,
    HP_GUN = 4,
    HP_SHIELD_GENERATOR = 5,
    HP_FIGHTER_SHIELD_GENERATOR = 6,
    HP_ELITE_SHIELD_GENERATOR = 7,
    HP_FREIGHTER_SHIELD_GENERATOR = 8,
    HP_THRUSTER = 9,
    HP_TORPEDO = 10,
    HP_MINE_DROPPER = 11,
    HP_COUNTERMEASURE_DROPPER = 12,
    HP_TURRET = 13,
    HP_CARGO_POD = 14,
    HP_GUN_SPECIAL_1 = 15,
    HP_GUN_SPECIAL_2 = 16,
    HP_GUN_SPECIAL_3 = 17,
    HP_GUN_SPECIAL_4 = 18,
    HP_GUN_SPECIAL_5 = 19,
    HP_GUN_SPECIAL_6 = 20,
    HP_GUN_SPECIAL_7 = 21,
    HP_GUN_SPECIAL_8 = 22,
    HP_GUN_SPECIAL_9 = 23,
    HP_GUN_SPECIAL_10 = 24,
    HP_TURRET_SPECIAL_1 = 25,
    HP_TURRET_SPECIAL_2 = 26,
    HP_TURRET_SPECIAL_3 = 27,
    HP_TURRET_SPECIAL_4 = 28,
    HP_TURRET_SPECIAL_5 = 29,
    HP_TURRET_SPECIAL_6 = 30,
    HP_TURRET_SPECIAL_7 = 31,
    HP_TURRET_SPECIAL_8 = 32,
    HP_TURRET_SPECIAL_9 = 33,
    HP_TURRET_SPECIAL_10 = 34,
    HP_TORPEDO_SPECIAL_2 = 35,
    HP_TORPEDO_SPECIAL_1 = 36,
    HP_FIGHTER_SHIELD_SPECIAL_1 = 37,
    HP_FIGHTER_SHIELD_SPECIAL_2 = 38,
    HP_FIGHTER_SHIELD_SPECIAL_3 = 39,
    HP_FIGHTER_SHIELD_SPECIAL_4 = 40,
    HP_FIGHTER_SHIELD_SPECIAL_5 = 41,
    HP_FIGHTER_SHIELD_SPECIAL_6 = 42,
    HP_FIGHTER_SHIELD_SPECIAL_7 = 43,
    HP_FIGHTER_SHIELD_SPECIAL_8 = 44,
    HP_FIGHTER_SHIELD_SPECIAL_9 = 45,
    HP_FIGHTER_SHIELD_SPECIAL_10 = 46,
    HP_ELITE_SHIELD_SPECIAL_1 = 47,
    HP_ELITE_SHIELD_SPECIAL_2 = 48,
    HP_ELITE_SHIELD_SPECIAL_3 = 49,
    HP_ELITE_SHIELD_SPECIAL_4 = 50,
    HP_ELITE_SHIELD_SPECIAL_5 = 51,
    HP_ELITE_SHIELD_SPECIAL_6 = 52,
    HP_ELITE_SHIELD_SPECIAL_7 = 53,
    HP_ELITE_SHIELD_SPECIAL_8 = 54,
    HP_ELITE_SHIELD_SPECIAL_9 = 55,
    HP_ELITE_SHIELD_SPECIAL_10 = 56,
    HP_FREIGHTER_SHIELD_SPECIAL_1 = 57,
    HP_FREIGHTER_SHIELD_SPECIAL_2 = 58,
    HP_FREIGHTER_SHIELD_SPECIAL_3 = 59,
    HP_FREIGHTER_SHIELD_SPECIAL_4 = 60,
    HP_FREIGHTER_SHIELD_SPECIAL_5 = 61,
    HP_FREIGHTER_SHIELD_SPECIAL_6 = 62,
    HP_FREIGHTER_SHIELD_SPECIAL_7 = 63,
    HP_FREIGHTER_SHIELD_SPECIAL_8 = 64,
    HP_FREIGHTER_SHIELD_SPECIAL_9 = 65,
    HP_FREIGHTER_SHIELD_SPECIAL_10 = 66,
}

public static partial class Archetype
{
    public enum AClassType
    {
        ROOT = 0,
        EQOBJ = 1,
        SOLAR = 2,
        SHIP = 3,
        ASTEROID = 4,
        DYNAMIC_ASTEROID = 5,
        EQUIPMENT = 6,
        ATTACHED_EQUIPMENT = 7,
        LOOT_CRATE = 8,
        CARGO_POD = 9,
        COMMODITY = 10,
        POWER = 11,
        ENGINE = 12,
        SHIELD = 13,
        SHIELD_GENERATOR = 14,
        THRUSTER = 15,
        LAUNCHER = 16,
        GUN = 17,
        MINE_DROPPER = 18,
        COUNTER_MEASURE_DROPPER = 19,
        SCANNER = 20,
        LIGHT = 21,
        TRACTOR = 22,
        ATTACHED_FX_EQUIP = 23,
        INTERNAL_FX_EQUIP = 24,
        REPAIR_DROID = 25,
        REPAIR_KIT = 26,
        SHIELD_BATTERY = 27,
        CLOAKING_DEVICE = 28,
        TRADE_LANE_EQUIP = 29,
        PROJECTILE = 30,
        MUNITION = 31,
        MINE = 32,
        COUNTER_MEASURE = 33,
        ARMOR = 34,
    }

    public abstract partial class ICliObj
    {
        public abstract void AddRef();

        public abstract void Release();

        public abstract bool read(INI_Reader ini);

        public abstract bool read_lod(INI_Reader ini);

        public abstract void redefine(Archetype.ICliObj? other);

        public abstract void set_archetype(Archetype.Root? arch);

        public abstract void free_resources();

        public abstract void copy(Archetype.ICliObj? other);

        public abstract void load(bool param);
    }

    public abstract partial class ICliObjFactory
    {
        public abstract int create(Archetype.AClassType type, ref Archetype.ICliObj? obj);
    }

    public partial interface ArchEnumerator
    {
        bool enumerate(Archetype.Root? arch);
    }

    public partial class Root : IClone<Root>
    {
        public virtual Archetype.AClassType get_class_type()
        {
            return AClassType.ROOT;
        }

        public int GetRef()
        {
            return refCount;
        }

        public uint get_id()
        {
            return archID.id;
        }

        public Liberty.Engine.Scene.Animation.ScriptSet? get_script_index()
        {
            return scriptIndex;
        }

        public Archetype.ICliObj? cliObj;
        public ID_String archID = new();
        public CacheString archName = new();
        public uint type;
        public uint idsName;
        public uint idsInfo;
        public float hitPoints;
        public float mass;
        public ID_String explosionArch = new();
        public float explosionResistance;
        public Vector rotationInertia;
        public bool hasRotationInertia;
        public bool phantomPhysics;
        public int refCount;
        public int engineIndex;
        public Liberty.Engine.Scene.Animation.ScriptSet? scriptIndex;
        public StdMap<uint, PhyArch.Part> phyParts = new(() => new PhyArch.Part());

        public Root Clone()
        {
            Root copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Root other)
        {
            if (cliObj != null)
            {
                cliObj.Release();
            }
            cliObj = other.cliObj;
            if (cliObj != null)
            {
                cliObj.AddRef();
            }

            if (!ReferenceEquals(phyParts, other.phyParts))
            {
                foreach (ref StdPair<uint, PhyArch.Part> entry in phyParts)
                {
                    entry.second.Delete();
                }
                phyParts.CopyFrom(other.phyParts.CloneDeep());
            }
            archID = other.archID;
            archName = other.archName;
            type = other.type;
            idsName = other.idsName;
            idsInfo = other.idsInfo;
            hitPoints = other.hitPoints;
            mass = other.mass;
            phantomPhysics = other.phantomPhysics;
            explosionArch = other.explosionArch;
            explosionResistance = other.explosionResistance;
            rotationInertia = other.rotationInertia;
            hasRotationInertia = other.hasRotationInertia;
            refCount = other.refCount;
            engineIndex = other.engineIndex;
            scriptIndex = other.scriptIndex;
        }
    }

    public partial class FuseIgnition : IClone<FuseIgnition>
    {
        public ID_String fuse = new();
        public float fuseT;
        public float hitPts;

        public FuseIgnition Clone()
        {
            return new FuseIgnition { fuse = fuse, fuseT = fuseT, hitPts = hitPts };
        }
    }

    public partial class FuseIgnitionList : StdList<Archetype.FuseIgnition>
    {
        public new FuseIgnitionList Clone()
        {
            FuseIgnitionList copy = new();
            copy.CopyFromDeep(this);
            return copy;
        }

        public void CopyFrom(FuseIgnitionList other)
        {
            CopyFromDeep(other);
        }
    }

    public partial class DockHardpointInfo : IClone<DockHardpointInfo>
    {
        public float radius;
        public CacheString hardpoint = new();
        public CacheString animation = new();
        public int type;

        public DockHardpointInfo Clone()
        {
            DockHardpointInfo copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(DockHardpointInfo other)
        {
            radius = other.radius;
            hardpoint = other.hardpoint;
            animation = other.animation;
            type = other.type;
        }
    }

    public partial class ShieldLink : IClone<ShieldLink>
    {
        public ShieldLink()
        {
            shieldID = SUBOBJ_ID_NONE;
        }

        public ID_String shieldArch = new();
        public ushort shieldID;
        public CacheString hardpoint = new();
        public StdVector<CacheString> linkedHardpoints = new();

        public ShieldLink Clone()
        {
            ShieldLink copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(ShieldLink other)
        {
            shieldArch = other.shieldArch;
            shieldID = other.shieldID;
            hardpoint = other.hardpoint;
            linkedHardpoints.CopyFrom(other.linkedHardpoints);
        }
    }

    public partial class EqObj : Archetype.Root
    {
        public bool dock_terminal_valid(int terminal)
        {
            return terminal != -1 && (uint)terminal < (uint)dockInfo.size();
        }

        public override Archetype.AClassType get_class_type()
        {
            return AClassType.EQOBJ;
        }

        public Archetype.CollisionGroup? collisionGroups;
        public SubObjectID.ShieldIdMaker shieldIDMaker = new();
        public StdVector<Archetype.ShieldLink> shieldLinks = new(() => new Archetype.ShieldLink());
        public Archetype.FuseIgnitionList fuseIgnitions = new();
        public bool nomad;
        public bool dockingCamera;
        public StdVector<Archetype.DockHardpointInfo> dockInfo = new(() => new Archetype.DockHardpointInfo());

        public new EqObj Clone()
        {
            EqObj copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(EqObj other)
        {
            if (ReferenceEquals(this, other))
            {
                return;
            }

            base.CopyFrom(other);
            shieldIDMaker = other.shieldIDMaker;
            shieldLinks.CopyFromDeep(other.shieldLinks);
            fuseIgnitions.CopyFrom(other.fuseIgnitions);
            nomad = other.nomad;
            dockingCamera = other.dockingCamera;
            dockInfo.CopyFromDeep(other.dockInfo);

            while (collisionGroups != null)
            {
                Archetype.CollisionGroup? next = collisionGroups.next;
                collisionGroups.Delete();
                collisionGroups = next;
            }
            Archetype.CollisionGroup? link = null;
            for (Archetype.CollisionGroup? group = other.collisionGroups; group != null; group = group.next)
            {
                Archetype.CollisionGroup copy = group.Clone();
                if (link == null)
                {
                    collisionGroups = copy;
                }
                else
                {
                    link.next = copy;
                }
                link = copy;
            }
            if (link == null)
            {
                collisionGroups = null;
            }
            else
            {
                link.next = null;
            }
        }
    }

    public partial class Ship : Archetype.EqObj, CommReferrable
    {
        public partial class HpType : IClone<HpType>
        {
            public HpAttachmentType type;
            public StdVector<CacheString> hardpoints = new();

            public HpType Clone()
            {
                return new HpType { type = type, hardpoints = hardpoints.Clone() };
            }
        }

        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SHIP;
        }

        public const int MAX_EXHAUST_NOZZLES = 9;
        public CacheString bayDoorAnim = new();
        public CacheString hpBaySurface = new();
        public CacheString hpBayExternal = new();
        public CacheString hpTractorSource = new();
        public uint idsInfo1;
        public uint idsInfo2;
        public uint idsInfo3;
        public uint shipClass;
        public int numExhaustNozzles;
        public float holdSize;
        public float linearDrag;
        public Vector angularDrag;
        public Vector steeringTorque;
        public float nudgeForce;
        public float strafeForce;
        public float strafePowerUsage;
        public float maxBankAngle;
        public StdVector<Archetype.Ship.HpType> hpTypes = new(() => new Archetype.Ship.HpType());
        public int nanobotLimit;
        public int shieldBatteryLimit;

        public CommReferrable_State CommReferrable_state { get; } = new();

        public new Ship Clone()
        {
            Ship copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Ship other)
        {
            base.CopyFrom(other);
            CommReferrable_state.msgIdPrefix = other.CommReferrable_state.msgIdPrefix;
            bayDoorAnim = other.bayDoorAnim;
            hpBaySurface = other.hpBaySurface;
            hpBayExternal = other.hpBayExternal;
            hpTractorSource = other.hpTractorSource;
            idsInfo1 = other.idsInfo1;
            idsInfo2 = other.idsInfo2;
            idsInfo3 = other.idsInfo3;
            shipClass = other.shipClass;
            numExhaustNozzles = other.numExhaustNozzles;
            holdSize = other.holdSize;
            linearDrag = other.linearDrag;
            angularDrag = other.angularDrag;
            steeringTorque = other.steeringTorque;
            nudgeForce = other.nudgeForce;
            strafeForce = other.strafeForce;
            strafePowerUsage = other.strafePowerUsage;
            maxBankAngle = other.maxBankAngle;
            hpTypes.CopyFromDeep(other.hpTypes);
            nanobotLimit = other.nanobotLimit;
            shieldBatteryLimit = other.shieldBatteryLimit;
        }
    }

    public partial class Solar : Archetype.EqObj
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SOLAR;
        }

        public bool destructible;
        public bool unknown95;
        public float solarRadius;
        public int toughness;
        public CacheString openAnim = new();
        public CacheString jumpOutHp = new();
        public ID_String loadoutID = new();

        public new Solar Clone()
        {
            Solar copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Solar other)
        {
            base.CopyFrom(other);
            destructible = other.destructible;
            unknown95 = other.unknown95;
            solarRadius = other.solarRadius;
            toughness = other.toughness;
            openAnim = other.openAnim;
            jumpOutHp = other.jumpOutHp;
            loadoutID = other.loadoutID;
        }
    }

    public partial class Equipment : Archetype.Root
    {
        public virtual HpAttachmentType get_hp_type()
        {
            return HP_NONE;
        }

        public virtual Archetype.Equipment? get_loot_appearance()
        {
            return this;
        }

        public virtual Archetype.CargoPod? get_pod_appearance()
        {
            return null;
        }

        public virtual bool is_attached()
        {
            return false;
        }

        public override Archetype.AClassType get_class_type()
        {
            return AClassType.EQUIPMENT;
        }

        public float volume;
        public bool useCount;
        public uint unitsPerContainer;
        public ID_String tractoredExplosion = new();
        public bool lootable;

        public void CopyFrom(Archetype.Equipment other)
        {
            base.CopyFrom(other);
            volume = other.volume;
            useCount = other.useCount;
            unitsPerContainer = other.unitsPerContainer;
            tractoredExplosion = other.tractoredExplosion;
            lootable = other.lootable;
        }
    }

    public partial class LootCrate : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.LOOT_CRATE;
        }
    }

    public partial class Commodity : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.COMMODITY;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_CARGO;
        }

        public float decayPerSecond;
        public Archetype.Equipment? lootAppearance;
        public Archetype.CargoPod? podAppearance;

        public void CopyFrom(Archetype.Commodity other)
        {
            base.CopyFrom(other);
            decayPerSecond = other.decayPerSecond;
            lootAppearance = other.lootAppearance;
            podAppearance = other.podAppearance;
        }
    }

    public partial class Power : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.POWER;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float capacity;
        public float chargeRate;
        public float thrustCapacity;
        public float thrustChargeRate;

        public void CopyFrom(Archetype.Power other)
        {
            base.CopyFrom(other);
            capacity = other.capacity;
            chargeRate = other.chargeRate;
            thrustCapacity = other.thrustCapacity;
            thrustChargeRate = other.thrustChargeRate;
        }
    }

    public partial class Scanner : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SCANNER;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float powerUsage;
        public float range;
        public float cargoScanRange;

        public void CopyFrom(Archetype.Scanner other)
        {
            base.CopyFrom(other);
            powerUsage = other.powerUsage;
            range = other.range;
            cargoScanRange = other.cargoScanRange;
        }
    }

    public partial class Light : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.LIGHT;
        }

        public bool alwaysOn;
        public bool dockingLight;

        public void CopyFrom(Archetype.Light other)
        {
            base.CopyFrom(other);
            alwaysOn = other.alwaysOn;
            dockingLight = other.dockingLight;
        }
    }

    public partial class Tractor : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.TRACTOR;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float maxLength;
        public float reachSpeed;

        public void CopyFrom(Archetype.Tractor other)
        {
            base.CopyFrom(other);
            maxLength = other.maxLength;
            reachSpeed = other.reachSpeed;
        }
    }

    public partial class RepairDroid : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.REPAIR_DROID;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float repairRate;

        public void CopyFrom(Archetype.RepairDroid other)
        {
            base.CopyFrom(other);
            repairRate = other.repairRate;
        }
    }

    public partial class RepairKit : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.REPAIR_KIT;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public Archetype.Equipment? lootAppearance;

        public void CopyFrom(Archetype.RepairKit other)
        {
            base.CopyFrom(other);
            lootAppearance = other.lootAppearance;
        }
    }

    public partial class ShieldBattery : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SHIELD_BATTERY;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public Archetype.Equipment? lootAppearance;

        public void CopyFrom(Archetype.ShieldBattery other)
        {
            base.CopyFrom(other);
            lootAppearance = other.lootAppearance;
        }
    }

    public partial class AttachedFXEquip : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.ATTACHED_FX_EQUIP;
        }
    }

    public partial class InternalFXEquip : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.INTERNAL_FX_EQUIP;
        }

        public CacheString useAnimation = new();

        public void CopyFrom(Archetype.InternalFXEquip other)
        {
            base.CopyFrom(other);
            useAnimation = other.useAnimation;
        }
    }

    public partial class TradeLaneEquip : Archetype.Equipment
    {
        public TradeLaneEquip(Archetype.ICliObj? cli = null) : base(cli)
        {
        }

        public override Archetype.AClassType get_class_type()
        {
            return AClassType.TRADE_LANE_EQUIP;
        }
    }

    public partial class Engine : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.ENGINE;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float maxForce;
        public float linearDrag;
        public float powerUsage;
        public float cruisePowerUsage;
        public float cruiseChargeTime;
        public bool indestructible;
        public float reverseFraction;

        public void CopyFrom(Archetype.Engine other)
        {
            base.CopyFrom(other);
            maxForce = other.maxForce;
            linearDrag = other.linearDrag;
            powerUsage = other.powerUsage;
            cruisePowerUsage = other.cruisePowerUsage;
            cruiseChargeTime = other.cruiseChargeTime;
            indestructible = other.indestructible;
            reverseFraction = other.reverseFraction;
        }
    }

    public partial class Armor : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.ARMOR;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_INTERNAL;
        }

        public float hitPtsScale;

        public void CopyFrom(Archetype.Armor other)
        {
            base.CopyFrom(other);
            hitPtsScale = other.hitPtsScale;
        }
    }

    public partial class AttachedEquipment : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.ATTACHED_EQUIPMENT;
        }

        public override bool is_attached()
        {
            return true;
        }

        public ID_String separationExplosion = new();
        public ID_String debrisType = new();
        public float childImpulse;
        public float parentImpulse;
        public CacheString hpChild = new();
        public int toughness;

        public void CopyFrom(Archetype.AttachedEquipment other)
        {
            base.CopyFrom(other);
            separationExplosion = other.separationExplosion;
            debrisType = other.debrisType;
            childImpulse = other.childImpulse;
            parentImpulse = other.parentImpulse;
            hpChild = other.hpChild;
            toughness = other.toughness;
        }
    }

    public partial class CargoPod : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.CARGO_POD;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_CARGO_POD;
        }
    }

    public partial class CloakingDevice : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.CLOAKING_DEVICE;
        }

        public float powerUsage;
        public float cloakinTime;
        public float cloakoutTime;
        public ID_String cloakinFx = new();
        public ID_String cloakoutFx = new();

        public void CopyFrom(Archetype.CloakingDevice other)
        {
            base.CopyFrom(other);
            powerUsage = other.powerUsage;
            cloakinTime = other.cloakinTime;
            cloakoutTime = other.cloakoutTime;
            cloakinFx = other.cloakinFx;
            cloakoutFx = other.cloakoutFx;
        }
    }

    public partial class Shield : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SHIELD;
        }
    }

    public partial class ShieldGenerator : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.SHIELD_GENERATOR;
        }

        public override HpAttachmentType get_hp_type()
        {
            return hpType;
        }

        public HpAttachmentType hpType;
        public ID_String shieldType = new();
        public float regenerationRate;
        public float maxCapacity;
        public float constantPowerDraw;
        public float rebuildPowerDraw;
        public float offlineThreshold;
        public float offlineRebuildTime;
        public StdVector<HpAttachmentType> hpShieldTypes = new();

        public void CopyFrom(Archetype.ShieldGenerator other)
        {
            base.CopyFrom(other);
            hpType = other.hpType;
            shieldType = other.shieldType;
            regenerationRate = other.regenerationRate;
            maxCapacity = other.maxCapacity;
            constantPowerDraw = other.constantPowerDraw;
            rebuildPowerDraw = other.rebuildPowerDraw;
            offlineThreshold = other.offlineThreshold;
            offlineRebuildTime = other.offlineRebuildTime;
            hpShieldTypes.CopyFrom(other.hpShieldTypes);
        }
    }

    public partial class Thruster : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.THRUSTER;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_THRUSTER;
        }

        public float powerUsage;
        public float maxForce;

        public void CopyFrom(Archetype.Thruster other)
        {
            base.CopyFrom(other);
            powerUsage = other.powerUsage;
            maxForce = other.maxForce;
        }
    }

    public partial class Launcher : Archetype.AttachedEquipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.LAUNCHER;
        }

        public float damagePerFire;
        public float powerUsage;
        public float refireDelay;
        public float muzzleVelocity;
        public ID_String projectileArchID = new();
        public CacheString useAnimation = new();

        public void CopyFrom(Archetype.Launcher other)
        {
            base.CopyFrom(other);
            damagePerFire = other.damagePerFire;
            powerUsage = other.powerUsage;
            refireDelay = other.refireDelay;
            muzzleVelocity = other.muzzleVelocity;
            projectileArchID = other.projectileArchID;
            useAnimation = other.useAnimation;
        }
    }

    public partial class Gun : Archetype.Launcher
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.GUN;
        }

        public float dispersionAngle;
        public float turnRate;
        public float[] turretLimits = new float[4];
        public bool limitedAzimuth;
        public bool limitedElevation;
        public bool autoTurret;
        public StdVector<HpAttachmentType> hpGunTypes = new();
        public bool munitionRangeValid;
        public float munitionRange;

        public void CopyFrom(Archetype.Gun other)
        {
            base.CopyFrom(other);
            dispersionAngle = other.dispersionAngle;
            turnRate = other.turnRate;
            global::System.Array.Copy(other.turretLimits, turretLimits, turretLimits.Length);
            limitedAzimuth = other.limitedAzimuth;
            limitedElevation = other.limitedElevation;
            autoTurret = other.autoTurret;
            hpGunTypes.CopyFrom(other.hpGunTypes);
            munitionRangeValid = other.munitionRangeValid;
            munitionRange = other.munitionRange;
        }
    }

    public partial class MineDropper : Archetype.Launcher
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.MINE_DROPPER;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_MINE_DROPPER;
        }
    }

    public partial class CounterMeasureDropper : Archetype.Launcher
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.COUNTER_MEASURE_DROPPER;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_COUNTERMEASURE_DROPPER;
        }

        public float aiRangeSq;

        public void CopyFrom(Archetype.CounterMeasureDropper other)
        {
            base.CopyFrom(other);
            aiRangeSq = other.aiRangeSq;
        }
    }

    public partial class Projectile : Archetype.Equipment
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.PROJECTILE;
        }

        public float lifeTime;
        public float ownerSafeTime;
        public bool requiresAmmo;
        public bool forceGunOri;
        public Archetype.Equipment? lootAppearance;

        public void CopyFrom(Archetype.Projectile other)
        {
            base.CopyFrom(other);
            lifeTime = other.lifeTime;
            ownerSafeTime = other.ownerSafeTime;
            requiresAmmo = other.requiresAmmo;
            forceGunOri = other.forceGunOri;
            lootAppearance = other.lootAppearance;
        }
    }

    public partial class Munition : Archetype.Projectile
    {
        public enum SeekerType
        {
            None = 0,
            Dumb = 1,
            Lock = 2,
        }

        public override Archetype.AClassType get_class_type()
        {
            return AClassType.MUNITION;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_AMMO;
        }

        public bool is_guided()
        {
            return seeker == SeekerType.Lock;
        }

        protected static int BEAM_ARCH_INDEX = -1;
        public float hullDamage;
        public float energyDamage;
        public ID_String weaponType = new();
        public ID_String motorID = new();
        public Archetype.Munition.SeekerType seeker;
        public float timeToLock;
        public float seekerRange;
        public float seekerFovDeg;
        public float maxAngularVelocity;
        public float detonationDist;
        public HpAttachmentType hpType;
        public bool cruiseDisruptor;

        public void CopyFrom(Archetype.Munition other)
        {
            base.CopyFrom(other);
            hullDamage = other.hullDamage;
            energyDamage = other.energyDamage;
            weaponType = other.weaponType;
            motorID = other.motorID;
            seeker = other.seeker;
            timeToLock = other.timeToLock;
            seekerRange = other.seekerRange;
            seekerFovDeg = other.seekerFovDeg;
            maxAngularVelocity = other.maxAngularVelocity;
            detonationDist = other.detonationDist;
            hpType = other.hpType;
            cruiseDisruptor = other.cruiseDisruptor;
        }
    }

    public partial class Mine : Archetype.Projectile
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.MINE;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_AMMO;
        }

        public float linearDrag;
        public float detonationDist;
        public float seekDist;
        public float acceleration;
        public float topSpeed;

        public void CopyFrom(Archetype.Mine other)
        {
            base.CopyFrom(other);
            linearDrag = other.linearDrag;
            detonationDist = other.detonationDist;
            seekDist = other.seekDist;
            acceleration = other.acceleration;
            topSpeed = other.topSpeed;
        }
    }

    public partial class CounterMeasure : Archetype.Projectile
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.COUNTER_MEASURE;
        }

        public override HpAttachmentType get_hp_type()
        {
            return HP_AMMO;
        }

        public float linearDrag;
        public float range;
        public int diversionPctg;

        public void CopyFrom(Archetype.CounterMeasure other)
        {
            base.CopyFrom(other);
            linearDrag = other.linearDrag;
            range = other.range;
            diversionPctg = other.diversionPctg;
        }
    }

    public partial class DamageObjInfo : IClone<DamageObjInfo>
    {
        public DamageObjInfo Clone()
        {
            return new DamageObjInfo { dmgHp = dmgHp, dmgObj = dmgObj };
        }

        public bool Equal(Archetype.DamageObjInfo other)
        {
            return dmgObj.id == other.dmgObj.id;
        }

        public bool CompareTo(Archetype.DamageObjInfo other)
        {
            return dmgObj.id < other.dmgObj.id;
        }

        public bool NotEqual(Archetype.DamageObjInfo other)
        {
            return !Equal(other);
        }

        public bool Greater(Archetype.DamageObjInfo other)
        {
            return !CompareTo(other) && !Equal(other);
        }

        public DamageObjInfo()
        {
        }

        public CacheString dmgHp = new();
        public ID_String dmgObj = new();
    }

    public partial class DamageObjInfoList : StdList<Archetype.DamageObjInfo>
    {
        public bool IsValid()
        {
            for (StdList<Archetype.DamageObjInfo>.Iterator it = begin(); it != end(); ++it)
            {
                if (it.Value.dmgHp.value.Length == 0 || (it.Value.dmgObj.id & 0x3FFFFFFF) == 0)
                {
                    return false;
                }
            }
            return true;
        }

        public DamageObjInfoList()
        {
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();
    }

    public partial class CollisionGroup : IClone<CollisionGroup>
    {
        public Archetype.CollisionGroup? next;
        public ushort id;
        public CacheString obj = new();
        public uint type;
        public int hitPts;
        public bool separable;
        public bool destroyParent;
        public bool rootHealthProxy;
        public float parentImpulse;
        public float childImpulse;
        public float mass;
        public bool hasRotationInertia;
        public Vector rotationInertia;
        public ID_String separationExplosion = new();
        public ID_String debrisType = new();
        public float explosionResistance;
        public Archetype.DamageObjInfoList parentDmgObjs = new();
        public Archetype.DamageObjInfoList groupDmgObjs = new();
        public Archetype.FuseIgnitionList fuses = new();
        public uint linkedEquipType;
        public float linkedEquipDamage;

        public CollisionGroup Clone()
        {
            CollisionGroup copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CollisionGroup other)
        {
            next = other.next;
            id = other.id;
            obj = other.obj;
            type = other.type;
            hitPts = other.hitPts;
            separable = other.separable;
            destroyParent = other.destroyParent;
            rootHealthProxy = other.rootHealthProxy;
            parentImpulse = other.parentImpulse;
            childImpulse = other.childImpulse;
            mass = other.mass;
            hasRotationInertia = other.hasRotationInertia;
            rotationInertia = other.rotationInertia;
            separationExplosion = other.separationExplosion;
            debrisType = other.debrisType;
            explosionResistance = other.explosionResistance;
            parentDmgObjs.CopyFromDeep(other.parentDmgObjs);
            groupDmgObjs.CopyFromDeep(other.groupDmgObjs);
            fuses.CopyFrom(other.fuses);
            linkedEquipType = other.linkedEquipType;
            linkedEquipDamage = other.linkedEquipDamage;
        }
    }

    public partial class Asteroid : Archetype.Root
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.ASTEROID;
        }

        public float detectRadius;
        public float offsetDist;
        public float rechargeTime;

        public new Asteroid Clone()
        {
            Asteroid copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Asteroid other)
        {
            base.CopyFrom(other);
            detectRadius = other.detectRadius;
            offsetDist = other.offsetDist;
            rechargeTime = other.rechargeTime;
        }
    }

    public partial class DynamicAsteroid : Archetype.Root
    {
        public override Archetype.AClassType get_class_type()
        {
            return AClassType.DYNAMIC_ASTEROID;
        }
    }

    public partial class MotorData
    {
        public MotorData()
        {
            delay = 0.0f;
            accel = 15.0f;
            lifetime = 1.5f;
        }

        public ID_String archID = new();
        public float delay;
        public float accel;
        public float lifetime;
    }
}
