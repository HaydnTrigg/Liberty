using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace Liberty.Game.Common;

public static class Archetype
{
    public enum ClassType
    {
        Root,
        EquippedObject,
        Solar,
        Ship,
        Asteroid,
        DynamicAsteroid,
        Equipment,
        AttachedEquipment,
        LootCrate,
        CargoPod,
        Commodity,
        Power,
        Engine,
        Shield,
        ShieldGenerator,
        Thruster,
        Launcher,
        Gun,
        MineDropper,
        CounterMeasureDropper,
        Scanner,
        Light,
        Tractor,
        AttachedFxEquip,
        InternalFxEquip,
        RepairDroid,
        RepairKit,
        ShieldBattery,
        CloakingDevice,
        TradeLaneEquip,
        Projectile,
        Munition,
        Mine,
        CounterMeasure,
        Armor,
    }

    public interface IClientObject
    {
        void AddReference();

        void Release();

        bool Read(IniFileReader ini);

        void ReadLod(IniFileReader ini);

        void Redefine(Archetype.IClientObject? other);

        void SetArchetype(Archetype.Root? archetype);

        void FreeResources();

        void Copy(Archetype.IClientObject? other);

        void Load();
    }

    public interface IClientObjectFactory
    {
        void Create(Archetype.ClassType type, ref Archetype.IClientObject? clientObject);
    }

    public interface IArchetypeEnumerator
    {
        bool Enumerate(Archetype.Root archetype);
    }

    public class Root
    {
        public virtual Archetype.ClassType GetClassType()
        {
            return ClassType.Root;
        }

        public int GetReferenceCount()
        {
            return ReferenceCount;
        }

        public ArchetypeId GetId()
        {
            return new ArchetypeId(Nickname.Id);
        }

        public Liberty.Engine.Scene.Animation.ScriptSet? GetScriptSet()
        {
            return ScriptSet;
        }

        public Archetype.IClientObject RequiredClientObject => ClientObject ?? throw new InvalidOperationException($"Archetype '{Nickname.GetString()}' has no client object.");
        public Archetype.IClientObject? ClientObject;
        public IdString Nickname = new();
        public CacheString ArchetypeFile = new();
        public ObjectType Type;
        public StringId IdsName;
        public StringId IdsInfo;
        public float HitPoints;
        public float Mass;
        public IdString ExplosionArchetype = new();
        public float ExplosionResistance;
        public Vector RotationInertia;
        public bool HasRotationInertia;
        public bool PhantomPhysics;
        public int ReferenceCount;
        public int EngineIndex;
        public Liberty.Engine.Scene.Animation.ScriptSet? ScriptSet;
        public Dictionary<uint, PhysicsArchetype.Part> PhysicalParts = [];

        public void CopyFrom(Root other)
        {
            if (ClientObject != null)
            {
                ClientObject.Release();
            }
            ClientObject = other.ClientObject;
            if (ClientObject != null)
            {
                ClientObject.AddReference();
            }

            if (!ReferenceEquals(PhysicalParts, other.PhysicalParts))
            {
                foreach (PhysicsArchetype.Part part in PhysicalParts.Values)
                {
                    part.Delete();
                }
                PhysicalParts.Clear();
                foreach ((uint id, PhysicsArchetype.Part part) in other.PhysicalParts)
                {
                    PhysicalParts.Add(id, part.Clone());
                }
            }
            Nickname = other.Nickname;
            ArchetypeFile = other.ArchetypeFile;
            Type = other.Type;
            IdsName = other.IdsName;
            IdsInfo = other.IdsInfo;
            HitPoints = other.HitPoints;
            Mass = other.Mass;
            PhantomPhysics = other.PhantomPhysics;
            ExplosionArchetype = other.ExplosionArchetype;
            ExplosionResistance = other.ExplosionResistance;
            RotationInertia = other.RotationInertia;
            HasRotationInertia = other.HasRotationInertia;
            ReferenceCount = other.ReferenceCount;
            EngineIndex = other.EngineIndex;
            ScriptSet = other.ScriptSet;
        }

        public Root(Archetype.IClientObject? clientObject = null)
        {
            ClientObject = clientObject;
            Type = ObjectType.None;
            IdsName = StringId.None;
            IdsInfo = StringId.None;
            HitPoints = 100.0f;
            Mass = 1.0f;
            ExplosionResistance = 1.0f;
            RotationInertia = new Vector(0.0f, 0.0f, 0.0f);
            HasRotationInertia = false;
            PhantomPhysics = false;
            ReferenceCount = 0;
            EngineIndex = -1;
            ScriptSet = null;
        }

        protected virtual void Destruct()
        {
            if (ClientObject != null)
            {
                ClientObject.Release();
            }
            foreach (PhysicsArchetype.Part part in PhysicalParts.Values)
            {
                part.Delete();
            }
        }

        public void Delete() => Destruct();

        public int CreateInstance(global::Liberty.Engine.Scene.IInstanceHandler? handler)
        {
            if (EngineIndex == -1)
            {
                if (ArchetypeFile.Value.Length == 0)
                {
                    GameLog.Error($"Cannot create an instance: archetype ({Nickname.GetString()}) has no file assigned. NOT IGNORABLE!");
                }
                else
                {
                    GameLog.Error($"Cannot create an instance: archetype ({Nickname.GetString()}) file isn't loaded/valid: {ArchetypeFile.Value}.  NOT IGNORABLE!");
                }
                return -1;
            }
            return EngineHost.Engine.CreateInstance(EngineIndex, handler);
        }

        public virtual bool Read(IniFileReader ini)
        {
            if (ini.IsValue("nickname"))
            {
                Nickname = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("DA_archetype") || ini.IsValue("attachment_archetype"))
            {
                ArchetypeFile = new UniqueCacheString(ini.GetValueString(0));
            }
            else if (ini.IsValue("type"))
            {
                Type = DecodeType(ini.GetValueString(0));
            }
            else if (ini.IsValue("ids_name"))
            {
                IdsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info"))
            {
                IdsInfo = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("explosion_arch"))
            {
                ExplosionArchetype = new IdString(ini.GetValueString(0));
            }
            else if (ini.IsValue("explosion_resistance"))
            {
                ExplosionResistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("hit_pts"))
            {
                HitPoints = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("mass"))
            {
                Mass = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("rotation_inertia"))
            {
                RotationInertia = ini.GetVector();
                HasRotationInertia = true;
            }
            else if (ini.IsValue("phantom_physics"))
            {
                PhantomPhysics = ini.GetValueBool(0);
            }
            else if (ini.IsValue("mission_property"))
            {
            }
            else
            {
                return ClientObject != null ? ClientObject.Read(ini) : false;
            }
            return true;
        }

        public virtual void Redefine(Archetype.Root other)
        {
            if (ClientObject != null)
            {
                ClientObject.Redefine(other.ClientObject);
            }

            IdsName = other.IdsName;
            IdsInfo = other.IdsInfo;
            HitPoints = other.HitPoints;
            ExplosionArchetype = other.ExplosionArchetype;
            ExplosionResistance = other.ExplosionResistance;
            Mass = other.Mass;
            RotationInertia = other.RotationInertia;
        }

        public bool IsLoaded()
        {
            return EngineIndex != -1;
        }

        public virtual bool Load()
        {
            bool loaded = false;
            if (EngineIndex == -1 && ArchetypeFile.Value.Length != 0)
            {
                if (Archetype.Load(ArchetypeFile.Value, ref EngineIndex, ref ScriptSet))
                {
                    InitializePhysicalRepresentation();
                    loaded = true;
                }
                else
                {
                    GameLog.Warning($"missing Archetype file {ArchetypeFile.Value}");
                }
            }
            AddReference();
            return loaded;
        }

        protected virtual void FreeResources()
        {
            ScriptSet = null;
            if (EngineIndex != -1)
            {
                EngineHost.Engine.ReleaseArchetype(EngineIndex);
            }
            FreePhysicalRepresentation();
            EngineIndex = -1;

            if (ClientObject != null)
            {
                ClientObject.FreeResources();
            }
        }

        protected void InitializePhysicalRepresentation()
        {
            if (EngineIndex == -1)
            {
                return;
            }

            if (string.Equals(Path.GetExtension(ArchetypeFile.Value), ".sph", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            PhysicsArchetype.LoadSurfaces(Path.ChangeExtension(ArchetypeFile.Value, ".sur"), PhysicalParts);
        }

        protected void FreePhysicalRepresentation()
        {
            foreach (PhysicsArchetype.Part part in PhysicalParts.Values)
            {
                part.Delete();
            }
            PhysicalParts.Clear();
        }

        public void AddReference()
        {
            ReferenceCount++;
        }

        public void Release()
        {
            int count = --ReferenceCount;
            if (count == 0)
            {
                FreeResources();
            }
        }

        public PhysicsArchetype.Part? GetPhysicalPart(uint part)
        {
            return PhysicalParts.GetValueOrDefault(part);
        }
    }

    public class FuseIgnition
    {
        public IdString Fuse = new();
        public float StartTime;
        public float HitPoints;

        public FuseIgnition Clone()
        {
            return new FuseIgnition { Fuse = Fuse, StartTime = StartTime, HitPoints = HitPoints };
        }
    }

    public class FuseIgnitionList : List<Archetype.FuseIgnition>
    {
        public void CopyFrom(FuseIgnitionList other)
        {
            if (other != this)
            {
                Clear();
                foreach (Archetype.FuseIgnition ignition in other)
                {
                    Add(ignition.Clone());
                }
            }
        }
    }

    public class DockHardpointInfo
    {
        public float Radius;
        public CacheString Hardpoint = new();
        public CacheString Animation = new();
        public TerminalType Type;

        public DockHardpointInfo Clone()
        {
            DockHardpointInfo copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(DockHardpointInfo other)
        {
            Radius = other.Radius;
            Hardpoint = other.Hardpoint;
            Animation = other.Animation;
            Type = other.Type;
        }
    }

    public class ShieldLink
    {
        public ShieldLink()
        {
            ShieldId = SubObjectIds.None;
        }

        public IdString ShieldArchetype = new();
        public ushort ShieldId;
        public CacheString Hardpoint = new();
        public List<CacheString> LinkedHardpoints = [];

        public ShieldLink Clone()
        {
            ShieldLink copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(ShieldLink other)
        {
            ShieldArchetype = other.ShieldArchetype;
            ShieldId = other.ShieldId;
            Hardpoint = other.Hardpoint;
            LinkedHardpoints.Clear();
            LinkedHardpoints.AddRange(other.LinkedHardpoints);
        }
    }

    public class EquippedObject : Archetype.Root
    {
        public bool DockTerminalValid(int terminal)
        {
            return terminal != -1 && (uint)terminal < (uint)DockInfo.Count;
        }

        public override Archetype.ClassType GetClassType()
        {
            return ClassType.EquippedObject;
        }

        public Archetype.CollisionGroup? CollisionGroups;
        public SubObjectIds.ShieldIdMaker ShieldIdMaker = new();
        public List<Archetype.ShieldLink> ShieldLinks = [];
        public Archetype.FuseIgnitionList FuseIgnitions = new();
        public bool Nomad;
        public bool DockingCamera;
        public List<Archetype.DockHardpointInfo> DockInfo = [];

        public void CopyFrom(EquippedObject other)
        {
            if (ReferenceEquals(this, other))
            {
                return;
            }

            base.CopyFrom(other);
            ShieldIdMaker = other.ShieldIdMaker;
            ShieldLinks.Clear();
            ShieldLinks.AddRange(other.ShieldLinks.Select(element => element.Clone()));
            FuseIgnitions.CopyFrom(other.FuseIgnitions);
            Nomad = other.Nomad;
            DockingCamera = other.DockingCamera;
            DockInfo.Clear();
            DockInfo.AddRange(other.DockInfo.Select(element => element.Clone()));

            while (CollisionGroups != null)
            {
                Archetype.CollisionGroup? next = CollisionGroups.Next;
                CollisionGroups.Delete();
                CollisionGroups = next;
            }
            Archetype.CollisionGroup? link = null;
            for (Archetype.CollisionGroup? group = other.CollisionGroups; group != null; group = group.Next)
            {
                Archetype.CollisionGroup copy = group.Clone();
                if (link == null)
                {
                    CollisionGroups = copy;
                }
                else
                {
                    link.Next = copy;
                }
                link = copy;
            }
            if (link == null)
            {
                CollisionGroups = null;
            }
            else
            {
                link.Next = null;
            }
        }

        public EquippedObject(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            CollisionGroups = null;
            Nomad = false;
            DockingCamera = true;
        }

        protected override void Destruct()
        {
            Archetype.CollisionGroup? group = CollisionGroups;
            while (group != null)
            {
                Archetype.CollisionGroup? next = group.Next;
                group.Delete();
                group = next;
            }
            base.Destruct();
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("docking_camera"))
            {
                DockingCamera = ini.GetValueBool(0);
            }
            else if (ini.IsValue("docking_sphere"))
            {
                Archetype.DockHardpointInfo dock = new();
                TerminalType type = default;
                dock.Type = FindName(s_dockTypes, ini.GetValueString(0), ref type) ? type : TerminalType.None;
                dock.Hardpoint = new CacheString(ini.GetValueString(1).ToLowerInvariant());
                dock.Radius = ini.GetValueFloat(2);
                if (!ini.IsValueEmpty(3))
                {
                    dock.Animation = new CacheString(ini.GetValueString(3));
                }
                DockInfo.Add(dock);
            }
            else if (ini.IsValue("fuse"))
            {
                Archetype.FuseIgnition fuse = new();
                fuse.Fuse = new IdString(ini.GetValueString(0));
                fuse.StartTime = ini.GetValueFloat(1);
                fuse.HitPoints = ini.GetValueFloat(2);
                FuseIgnitions.Add(fuse);
            }
            else if (ini.IsValue("shield_link"))
            {
                Archetype.ShieldLink link = new();
                ShieldLinks.Add(link);
                link.ShieldArchetype = new IdString(ini.GetValueString(0));
                link.ShieldId = ShieldIdMaker.CreateShieldId();
                link.Hardpoint = new CacheString(ini.GetValueString(1));
                for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    link.LinkedHardpoints.Add(new CacheString(ini.GetValueString(valueIndex)));
                }
            }
            else if (ini.IsValue("nomad"))
            {
                Nomad = ini.GetValueBool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root other)
        {
            base.Redefine(other);
        }

        public bool TraverseGroups([NotNullWhen(true)] ref Archetype.CollisionGroup? group)
        {
            group = group != null ? group.Next : CollisionGroups;
            return group != null;
        }

        public Archetype.CollisionGroup? GetGroupById(ushort id)
        {
            Archetype.CollisionGroup? group = null;
            while (TraverseGroups(ref group))
            {
                if (group.Id == id)
                {
                    return group;
                }
            }
            return null;
        }

        public Archetype.CollisionGroup? GetGroupByName(in CacheString name)
        {
            Archetype.CollisionGroup? group = null;
            while (TraverseGroups(ref group))
            {
                if (group.Part.Value == name.Value)
                {
                    return group;
                }
            }
            return null;
        }

        public void GetUndamagedCollisionGroupList(List<CollisionGroupState> groups)
        {
            groups.Clear();

            Archetype.CollisionGroup? group = null;
            while (TraverseGroups(ref group))
            {
                CollisionGroupState state = default;
                state.Id = group.Id;
                state.Health = 1.0f;
                groups.Add(state);
            }
        }
    }

    public class Ship : Archetype.EquippedObject, ICommReferrable
    {
        public class HardpointsOfType
        {
            public HardpointType Type;
            public List<CacheString> Hardpoints = [];

            public HardpointsOfType Clone()
            {
                return new HardpointsOfType { Type = Type, Hardpoints = [.. Hardpoints] };
            }
        }

        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Ship;
        }

        public const int MaxExhaustNozzles = 9;
        public CacheString BayDoorAnimation = new();
        public CacheString BaySurfaceHardpoint = new();
        public CacheString BayExternalHardpoint = new();
        public CacheString TractorSourceHardpoint = new();
        public StringId IdsInfo1;
        public StringId IdsInfo2;
        public StringId IdsInfo3;
        public uint ShipClass;
        public int ExhaustNozzleCount;
        public float HoldSize;
        public float LinearDrag;
        public Vector AngularDrag;
        public Vector SteeringTorque;
        public float NudgeForce;
        public float StrafeForce;
        public float StrafePowerUsage;
        public float MaxBankAngle;
        public List<Archetype.Ship.HardpointsOfType> HardpointTypes = [];
        public int NanobotLimit;
        public int ShieldBatteryLimit;

        public CommReferrableState CommReferrableState { get; } = new();

        public new Ship Clone()
        {
            Ship copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Ship other)
        {
            base.CopyFrom(other);
            CommReferrableState.MessageIdPrefix = other.CommReferrableState.MessageIdPrefix;
            BayDoorAnimation = other.BayDoorAnimation;
            BaySurfaceHardpoint = other.BaySurfaceHardpoint;
            BayExternalHardpoint = other.BayExternalHardpoint;
            TractorSourceHardpoint = other.TractorSourceHardpoint;
            IdsInfo1 = other.IdsInfo1;
            IdsInfo2 = other.IdsInfo2;
            IdsInfo3 = other.IdsInfo3;
            ShipClass = other.ShipClass;
            ExhaustNozzleCount = other.ExhaustNozzleCount;
            HoldSize = other.HoldSize;
            LinearDrag = other.LinearDrag;
            AngularDrag = other.AngularDrag;
            SteeringTorque = other.SteeringTorque;
            NudgeForce = other.NudgeForce;
            StrafeForce = other.StrafeForce;
            StrafePowerUsage = other.StrafePowerUsage;
            MaxBankAngle = other.MaxBankAngle;
            HardpointTypes.Clear();
            HardpointTypes.AddRange(other.HardpointTypes.Select(element => element.Clone()));
            NanobotLimit = other.NanobotLimit;
            ShieldBatteryLimit = other.ShieldBatteryLimit;
        }

        public Ship(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            TractorSourceHardpoint = new CacheString("HpHeadlight");
            IdsInfo1 = StringId.None;
            IdsInfo2 = StringId.None;
            IdsInfo3 = StringId.None;
            ShipClass = 0;
            ExhaustNozzleCount = MaxExhaustNozzles;
            HoldSize = 0.0f;
            LinearDrag = ShipLinearDrag;
            AngularDrag = new Vector(ShipAngularDrag, ShipAngularDrag, ShipAngularDrag);
            SteeringTorque = new Vector(ShipSteeringTorque, ShipSteeringTorque, ShipSteeringTorque);
            NudgeForce = 0.0f;
            StrafeForce = 0.0f;
            StrafePowerUsage = 0.0f;
            MaxBankAngle = 0.0f;
            NanobotLimit = -1;
            ShieldBatteryLimit = -1;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("bay_door_anim"))
            {
                BayDoorAnimation = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("HP_bay_surface"))
            {
                BaySurfaceHardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("HP_bay_external"))
            {
                BayExternalHardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("HP_tractor_source"))
            {
                TractorSourceHardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("num_exhaust_nozzles"))
            {
                ExhaustNozzleCount = ini.GetValueInt(0);
            }
            else if (ini.IsValue("hold_size"))
            {
                HoldSize = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("linear_drag"))
            {
                LinearDrag = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("angular_drag"))
            {
                AngularDrag = ini.GetVector();
            }
            else if (ini.IsValue("steering_torque"))
            {
                SteeringTorque = ini.GetVector();
            }
            else if (ini.IsValue("nudge_force"))
            {
                NudgeForce = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("strafe_force"))
            {
                StrafeForce = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("strafe_power_usage"))
            {
                StrafePowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("ids_info1"))
            {
                IdsInfo1 = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info2"))
            {
                IdsInfo2 = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info3"))
            {
                IdsInfo3 = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ship_class"))
            {
                ShipClass = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("nanobot_limit"))
            {
                NanobotLimit = ini.GetValueInt(0);
            }
            else if (ini.IsValue("shield_battery_limit"))
            {
                ShieldBatteryLimit = ini.GetValueInt(0);
            }
            else if (ini.IsValue("max_bank_angle"))
            {
                float angle = ini.GetValueFloat(0);
                MaxBankAngle = (angle > 180.0f ? 180.0f : angle) * 0.017453292f;
            }
            else if (((ICommReferrable)this).ReadCommIniData(ini))
            {
            }
            else if (ini.IsValue("hp_type"))
            {
                HardpointType type = DecodeHardpointType(ini.GetValueString(0));
                if (type != HardpointType.None)
                {
                    HardpointsOfType line = new();
                    HardpointTypes.Add(line);
                    line.Type = type;
                    for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        line.Hardpoints.Add(new CacheString(ini.GetValueString(valueIndex)));
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Ship other = (Archetype.Ship)root;

            base.Redefine(root);
            BaySurfaceHardpoint = other.BaySurfaceHardpoint;
            BayExternalHardpoint = other.BayExternalHardpoint;
            TractorSourceHardpoint = other.TractorSourceHardpoint;
            HoldSize = other.HoldSize;
            LinearDrag = other.LinearDrag;
            AngularDrag = other.AngularDrag;
            SteeringTorque = other.SteeringTorque;
            NudgeForce = other.NudgeForce;
            StrafeForce = other.StrafeForce;
            MaxBankAngle = other.MaxBankAngle;
        }

        public List<CacheString>? GetLegalHardpoints(HardpointType type)
        {
            foreach (HardpointsOfType line in HardpointTypes)
            {
                if (line.Type == type)
                {
                    return line.Hardpoints;
                }
            }
            return null;
        }
    }

    public class Solar : Archetype.EquippedObject
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Solar;
        }

        public bool Destructible;
        public float SolarRadius;
        public int Toughness;
        public CacheString OpenAnimation = new();
        public CacheString JumpOutHardpoint = new();
        public IdString LoadoutId = new();

        public new Solar Clone()
        {
            Solar copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Solar other)
        {
            base.CopyFrom(other);
            Destructible = other.Destructible;
            SolarRadius = other.SolarRadius;
            Toughness = other.Toughness;
            OpenAnimation = other.OpenAnimation;
            JumpOutHardpoint = other.JumpOutHardpoint;
            LoadoutId = other.LoadoutId;
        }

        public Solar(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            Destructible = false;
            SolarRadius = 500.0f;
            Toughness = 0;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("toughness"))
            {
                Toughness = ini.GetValueInt(0);
            }
            else if (ini.IsValue("destructible"))
            {
                Destructible = ini.GetValueBool(0);
            }
            else if (ini.IsValue("open_anim"))
            {
                OpenAnimation = ini.GetValueString();
            }
            else if (ini.IsValue("loadout"))
            {
                LoadoutId = ini.GetValueString();
            }
            else if (ini.IsValue("jump_out_hp"))
            {
                JumpOutHardpoint = ini.GetValueString();
            }
            else if (ini.IsValue("solar_radius"))
            {
                SolarRadius = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            Toughness = ((Archetype.Solar)root).Toughness;
        }
    }

    public class Equipment : Archetype.Root
    {
        public virtual HardpointType GetHardpointType()
        {
            return HardpointType.None;
        }

        public virtual Archetype.Equipment? GetLootAppearance()
        {
            return this;
        }

        public virtual Archetype.CargoPod? GetPodAppearance()
        {
            return null;
        }

        public virtual bool IsAttached()
        {
            return false;
        }

        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Equipment;
        }

        public float Volume;
        public uint UnitsPerContainer;
        public IdString TractoredExplosion = new();
        public bool Lootable;

        public void CopyFrom(Archetype.Equipment other)
        {
            base.CopyFrom(other);
            Volume = other.Volume;
            UnitsPerContainer = other.UnitsPerContainer;
            TractoredExplosion = other.TractoredExplosion;
            Lootable = other.Lootable;
        }

        public Equipment(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            Volume = 0.0f;
            UnitsPerContainer = 1;
            Lootable = true;
            HitPoints = 1.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("inherit"))
            {
                Archetype.Equipment? @base = s_equipment.Get(ArchetypeId.FromNickname(ini.GetValueString()));
                if (@base != null)
                {
                    InheritEquipment(this, @base);
                }
                else
                {
                    GameLog.Warning($"'inherit' failed. couldn't find {ini.GetValueString()}");
                }
            }
            else if (ini.IsValue("use_count"))
            {
            }
            else if (ini.IsValue("units_per_container"))
            {
                UnitsPerContainer = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("hit_pts"))
            {
                HitPoints = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("volume"))
            {
                Volume = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("tractored_explosion"))
            {
                TractoredExplosion = ini.GetValueString();
            }
            else if (ini.IsValue("lootable"))
            {
                Lootable = ini.GetValueBool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Equipment other = (Archetype.Equipment)root;

            base.Redefine(root);
            UnitsPerContainer = other.UnitsPerContainer;
            Volume = other.Volume;
            Lootable = other.Lootable;
        }
    }

    public class LootCrate : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.LootCrate;
        }

        public LootCrate(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            Type = ObjectType.Loot;
        }
    }

    public class Commodity : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Commodity;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Cargo;
        }

        public float DecayPerSecond;
        public Archetype.Equipment? LootAppearance;
        public Archetype.CargoPod? PodAppearance;

        public void CopyFrom(Archetype.Commodity other)
        {
            base.CopyFrom(other);
            DecayPerSecond = other.DecayPerSecond;
            LootAppearance = other.LootAppearance;
            PodAppearance = other.PodAppearance;
        }

        public Commodity(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            DecayPerSecond = 0.0f;
            LootAppearance = null;
            PodAppearance = null;
            Type = ObjectType.Loot;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("decay_per_second"))
            {
                DecayPerSecond = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("loot_appearance"))
            {
                LootAppearance = s_equipment.Get(new IdString(ini.GetValueString()));
            }
            else if (ini.IsValue("pod_appearance"))
            {
                Archetype.Equipment? pod = s_equipment.Get(new IdString(ini.GetValueString()));
                if (pod != null && pod.GetClassType() == ClassType.CargoPod)
                {
                    PodAppearance = (Archetype.CargoPod)pod;
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            DecayPerSecond = ((Archetype.Commodity)root).DecayPerSecond;
        }

        public override Archetype.Equipment? GetLootAppearance()
        {
            return LootAppearance != null ? LootAppearance : this;
        }

        public override Archetype.CargoPod? GetPodAppearance()
        {
            return PodAppearance;
        }

        public float GetDecayPerSecond()
        {
            float limit = HitPoints * 0.25f;
            return DecayPerSecond < limit ? DecayPerSecond : limit;
        }
    }

    public class Power : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Power;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float Capacity;
        public float ChargeRate;
        public float ThrustCapacity;
        public float ThrustChargeRate;

        public void CopyFrom(Archetype.Power other)
        {
            base.CopyFrom(other);
            Capacity = other.Capacity;
            ChargeRate = other.ChargeRate;
            ThrustCapacity = other.ThrustCapacity;
            ThrustChargeRate = other.ThrustChargeRate;
        }

        public Power(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            Capacity = 0.0f;
            ChargeRate = 0.0f;
            ThrustCapacity = 0.0f;
            ThrustChargeRate = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("capacity"))
            {
                Capacity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("charge_rate"))
            {
                ChargeRate = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("thrust_capacity"))
            {
                ThrustCapacity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("thrust_charge_rate"))
            {
                ThrustChargeRate = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Power other = (Archetype.Power)root;

            base.Redefine(root);
            Capacity = other.Capacity;
            ChargeRate = other.ChargeRate;
            ThrustCapacity = other.ThrustCapacity;
            ThrustChargeRate = other.ThrustChargeRate;
        }
    }

    public class Scanner : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Scanner;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float PowerUsage;
        public float Range;
        public float CargoScanRange;

        public void CopyFrom(Archetype.Scanner other)
        {
            base.CopyFrom(other);
            PowerUsage = other.PowerUsage;
            Range = other.Range;
            CargoScanRange = other.CargoScanRange;
        }

        public Scanner(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            PowerUsage = 0.0f;
            Range = 1000.0f;
            CargoScanRange = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("power_usage"))
            {
                PowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("range"))
            {
                Range = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("cargo_scan_range"))
            {
                CargoScanRange = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Scanner other = (Archetype.Scanner)root;

            base.Redefine(root);
            PowerUsage = other.PowerUsage;
            Range = other.Range;
            CargoScanRange = other.CargoScanRange;
        }
    }

    public class Light : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Light;
        }

        public bool AlwaysOn;
        public bool DockingLight;

        public void CopyFrom(Archetype.Light other)
        {
            base.CopyFrom(other);
            AlwaysOn = other.AlwaysOn;
            DockingLight = other.DockingLight;
        }

        public Light(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            AlwaysOn = true;
            DockingLight = false;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("always_on"))
            {
                AlwaysOn = ini.GetValueBool(0);
            }
            else if (ini.IsValue("docking_light"))
            {
                DockingLight = ini.GetValueBool(0);
            }
            else
            {
                return false;
            }
            return true;
        }
    }

    public class Tractor : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Tractor;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float MaxLength;
        public float ReachSpeed;

        public void CopyFrom(Archetype.Tractor other)
        {
            base.CopyFrom(other);
            MaxLength = other.MaxLength;
            ReachSpeed = other.ReachSpeed;
        }

        public Tractor(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            MaxLength = 0.0f;
            ReachSpeed = 100.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("max_length"))
            {
                MaxLength = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("reach_speed"))
            {
                ReachSpeed = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Tractor other = (Archetype.Tractor)root;

            base.Redefine(root);
            MaxLength = other.MaxLength;
            ReachSpeed = other.ReachSpeed;
        }
    }

    public class RepairDroid : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.RepairDroid;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float RepairRate;

        public void CopyFrom(Archetype.RepairDroid other)
        {
            base.CopyFrom(other);
            RepairRate = other.RepairRate;
        }

        public RepairDroid(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            RepairRate = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("repair_rate"))
            {
                RepairRate = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            RepairRate = ((Archetype.RepairDroid)root).RepairRate;
        }
    }

    public class RepairKit : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.RepairKit;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public Archetype.Equipment? LootAppearance;

        public void CopyFrom(Archetype.RepairKit other)
        {
            base.CopyFrom(other);
            LootAppearance = other.LootAppearance;
        }

        public RepairKit(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            LootAppearance = null;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("loot_appearance"))
            {
                LootAppearance = s_equipment.Get(new IdString(ini.GetValueString()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override Archetype.Equipment? GetLootAppearance()
        {
            return LootAppearance != null ? LootAppearance : this;
        }
    }

    public class ShieldBattery : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.ShieldBattery;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public Archetype.Equipment? LootAppearance;

        public void CopyFrom(Archetype.ShieldBattery other)
        {
            base.CopyFrom(other);
            LootAppearance = other.LootAppearance;
        }

        public ShieldBattery(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            LootAppearance = null;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("loot_appearance"))
            {
                LootAppearance = s_equipment.Get(new IdString(ini.GetValueString()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override Archetype.Equipment? GetLootAppearance()
        {
            return LootAppearance != null ? LootAppearance : this;
        }
    }

    public class AttachedFxEquip : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.AttachedFxEquip;
        }

        public AttachedFxEquip(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
        }
    }

    public class InternalFxEquip : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.InternalFxEquip;
        }

        public CacheString UseAnimation = new();

        public void CopyFrom(Archetype.InternalFxEquip other)
        {
            base.CopyFrom(other);
            UseAnimation = other.UseAnimation;
        }

        public InternalFxEquip(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("use_animation"))
            {
                UseAnimation = ini.GetValueString();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            UseAnimation = ((Archetype.InternalFxEquip)root).UseAnimation;
        }
    }

    public class TradeLaneEquip : Archetype.Equipment
    {
        public TradeLaneEquip(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
        }

        public override Archetype.ClassType GetClassType()
        {
            return ClassType.TradeLaneEquip;
        }
    }

    public class Engine : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Engine;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float MaxForce;
        public float LinearDrag;
        public float PowerUsage;
        public float CruisePowerUsage;
        public float CruiseChargeTime;
        public bool Indestructible;
        public float ReverseFraction;

        public void CopyFrom(Archetype.Engine other)
        {
            base.CopyFrom(other);
            MaxForce = other.MaxForce;
            LinearDrag = other.LinearDrag;
            PowerUsage = other.PowerUsage;
            CruisePowerUsage = other.CruisePowerUsage;
            CruiseChargeTime = other.CruiseChargeTime;
            Indestructible = other.Indestructible;
            ReverseFraction = other.ReverseFraction;
        }

        public Engine(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            MaxForce = 0.0f;
            LinearDrag = 0.0f;
            PowerUsage = 0.0f;
            CruisePowerUsage = 0.0f;
            CruiseChargeTime = 0.0f;
            Indestructible = false;
            ReverseFraction = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("power_usage"))
            {
                PowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("cruise_power_usage"))
            {
                CruisePowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("cruise_charge_time"))
            {
                CruiseChargeTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_force"))
            {
                MaxForce = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("linear_drag"))
            {
                LinearDrag = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("indestructible"))
            {
                Indestructible = ini.GetValueBool(0);
            }
            else if (ini.IsValue("reverse_fraction"))
            {
                ReverseFraction = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Engine other = (Archetype.Engine)root;

            base.Redefine(root);
            PowerUsage = other.PowerUsage;
            CruisePowerUsage = other.CruisePowerUsage;
            CruiseChargeTime = other.CruiseChargeTime;
            MaxForce = other.MaxForce;
            LinearDrag = other.LinearDrag;
            ReverseFraction = other.ReverseFraction;
        }
    }

    public class Armor : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Armor;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Internal;
        }

        public float HitPointsScale;

        public void CopyFrom(Archetype.Armor other)
        {
            base.CopyFrom(other);
            HitPointsScale = other.HitPointsScale;
        }

        public Armor(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            HitPointsScale = 1.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("hit_pts_scale"))
            {
                HitPointsScale = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            HitPointsScale = ((Archetype.Armor)root).HitPointsScale;
        }
    }

    public class AttachedEquipment : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.AttachedEquipment;
        }

        public override bool IsAttached()
        {
            return true;
        }

        public IdString SeparationExplosion = new();
        public IdString DebrisType = new();
        public float ChildImpulse;
        public float ParentImpulse;
        public CacheString ChildHardpoint = new();
        public int Toughness;

        public void CopyFrom(Archetype.AttachedEquipment other)
        {
            base.CopyFrom(other);
            SeparationExplosion = other.SeparationExplosion;
            DebrisType = other.DebrisType;
            ChildImpulse = other.ChildImpulse;
            ParentImpulse = other.ParentImpulse;
            ChildHardpoint = other.ChildHardpoint;
            Toughness = other.Toughness;
        }

        public AttachedEquipment(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            ChildImpulse = 0.0f;
            ParentImpulse = 0.0f;
            Toughness = 0;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("separation_explosion"))
            {
                SeparationExplosion = ini.GetValueString(0);
            }
            else if (ini.IsValue("debris_type"))
            {
                DebrisType = ini.GetValueString(0);
            }
            else if (ini.IsValue("child_impulse"))
            {
                ChildImpulse = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("parent_impulse"))
            {
                ParentImpulse = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("HP_child"))
            {
                ChildHardpoint = ini.GetValueString(0);
            }
            else if (ini.IsValue("toughness"))
            {
                Toughness = ini.GetValueInt(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.AttachedEquipment other = (Archetype.AttachedEquipment)root;

            base.Redefine(root);
            SeparationExplosion = other.SeparationExplosion;
            DebrisType = other.DebrisType;
            ChildImpulse = other.ChildImpulse;
            ParentImpulse = other.ParentImpulse;
            ChildHardpoint = other.ChildHardpoint;
        }
    }

    public class CargoPod : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.CargoPod;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.CargoPod;
        }

        public CargoPod(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
        }
    }

    public class CloakingDevice : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.CloakingDevice;
        }

        public float CloakinTime;
        public float CloakoutTime;
        public IdString CloakinFx = new();
        public IdString CloakoutFx = new();

        public void CopyFrom(Archetype.CloakingDevice other)
        {
            base.CopyFrom(other);
            CloakinTime = other.CloakinTime;
            CloakoutTime = other.CloakoutTime;
            CloakinFx = other.CloakinFx;
            CloakoutFx = other.CloakoutFx;
        }

        public CloakingDevice(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            CloakinTime = 0.0f;
            CloakoutTime = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("power_usage"))
            {
            }
            else if (ini.IsValue("cloakin_time"))
            {
                CloakinTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("cloakout_time"))
            {
                CloakoutTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("cloakin_fx"))
            {
                CloakinFx = ini.GetValueString();
            }
            else if (ini.IsValue("cloakout_fx"))
            {
                CloakoutFx = ini.GetValueString();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
        }
    }

    public class Shield : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Shield;
        }

        public Shield(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            HitPoints = 0.0f;
        }
    }

    public class ShieldGenerator : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.ShieldGenerator;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType;
        }

        public HardpointType HardpointType;
        public IdString ShieldType = new();
        public float RegenerationRate;
        public float MaxCapacity;
        public float ConstantPowerDraw;
        public float RebuildPowerDraw;
        public float OfflineThreshold;
        public float OfflineRebuildTime;
        public List<HardpointType> ShieldHardpointTypes = [];

        public void CopyFrom(Archetype.ShieldGenerator other)
        {
            base.CopyFrom(other);
            HardpointType = other.HardpointType;
            ShieldType = other.ShieldType;
            RegenerationRate = other.RegenerationRate;
            MaxCapacity = other.MaxCapacity;
            ConstantPowerDraw = other.ConstantPowerDraw;
            RebuildPowerDraw = other.RebuildPowerDraw;
            OfflineThreshold = other.OfflineThreshold;
            OfflineRebuildTime = other.OfflineRebuildTime;
            ShieldHardpointTypes.Clear();
            ShieldHardpointTypes.AddRange(other.ShieldHardpointTypes);
        }

        public ShieldGenerator(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            HardpointType = HardpointType.ShieldGenerator;
            RegenerationRate = 0.0f;
            MaxCapacity = 0.0f;
            ConstantPowerDraw = 0.0f;
            RebuildPowerDraw = 0.0f;
            OfflineThreshold = 0.0f;
            OfflineRebuildTime = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("hp_type"))
            {
                HardpointType = DecodeHardpointType(ini.GetValueString(0));
                if (HardpointType == HardpointType.None)
                {
                    HardpointType = HardpointType.EliteShieldGenerator;
                }
            }
            else if (ini.IsValue("shield_type"))
            {
                ShieldType = ini.GetValueString(0);
            }
            else if (ini.IsValue("regeneration_rate"))
            {
                RegenerationRate = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_capacity"))
            {
                MaxCapacity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("constant_power_draw"))
            {
                ConstantPowerDraw = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("rebuild_power_draw"))
            {
                RebuildPowerDraw = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("offline_rebuild_time"))
            {
                OfflineRebuildTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("offline_threshold"))
            {
                OfflineThreshold = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("hp_shield_type"))
            {
                for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    HardpointType type = DecodeHardpointType(ini.GetValueString(valueIndex));
                    if (type != HardpointType.None)
                    {
                        ShieldHardpointTypes.Add(type);
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.ShieldGenerator other = (Archetype.ShieldGenerator)root;

            base.Redefine(root);
            ShieldType = other.ShieldType;
            RegenerationRate = other.RegenerationRate;
            ConstantPowerDraw = other.ConstantPowerDraw;
            RebuildPowerDraw = other.RebuildPowerDraw;
            OfflineRebuildTime = other.OfflineRebuildTime;
            OfflineThreshold = other.OfflineThreshold;
        }

        public int GetHardpointTypeCount()
        {
            int count = ShieldHardpointTypes.Count;
            return count != 0 ? count : ShieldHardpointTypeCount;
        }

        public HardpointType GetHardpointTypeByIndex(int index)
        {
            int count = ShieldHardpointTypes.Count;
            if (count == 0)
            {
                if (index >= 0 && index < ShieldHardpointTypeCount)
                {
                    return s_shieldHardpointTypes[index];
                }
            }
            else if (index >= 0 && index < count)
            {
                return ShieldHardpointTypes[index];
            }
            return HardpointType.None;
        }
    }

    public class Thruster : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Thruster;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Thruster;
        }

        public float PowerUsage;
        public float MaxForce;

        public void CopyFrom(Archetype.Thruster other)
        {
            base.CopyFrom(other);
            PowerUsage = other.PowerUsage;
            MaxForce = other.MaxForce;
        }

        public Thruster(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            PowerUsage = 0.0f;
            MaxForce = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("power_usage"))
            {
                PowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("max_force"))
            {
                MaxForce = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Thruster other = (Archetype.Thruster)root;

            base.Redefine(root);
            PowerUsage = other.PowerUsage;
            MaxForce = other.MaxForce;
        }
    }

    public class Launcher : Archetype.AttachedEquipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Launcher;
        }

        public float PowerUsage;
        public float RefireDelay;
        public float MuzzleVelocity;
        public IdString ProjectileArchetype = new();
        public CacheString UseAnimation = new();

        public void CopyFrom(Archetype.Launcher other)
        {
            base.CopyFrom(other);
            PowerUsage = other.PowerUsage;
            RefireDelay = other.RefireDelay;
            MuzzleVelocity = other.MuzzleVelocity;
            ProjectileArchetype = other.ProjectileArchetype;
            UseAnimation = other.UseAnimation;
        }

        public Launcher(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            PowerUsage = 0.0f;
            RefireDelay = 0.0f;
            MuzzleVelocity = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("damage_per_fire"))
            {
            }
            else if (ini.IsValue("power_usage"))
            {
                PowerUsage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("refire_delay"))
            {
                RefireDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("muzzle_velocity"))
            {
                MuzzleVelocity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("projectile_archetype"))
            {
                ProjectileArchetype = ini.GetValueString();
            }
            else if (ini.IsValue("use_animation"))
            {
                UseAnimation = ini.GetValueString();
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Launcher other = (Archetype.Launcher)root;

            base.Redefine(root);
            PowerUsage = other.PowerUsage;
            MuzzleVelocity = other.MuzzleVelocity;
            ProjectileArchetype = other.ProjectileArchetype;
            RefireDelay = other.RefireDelay;
        }
    }

    public class Gun : Archetype.Launcher
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Gun;
        }

        public float DispersionAngle;
        public float TurnRate;
        public float[] TurretLimits = new float[4];
        public bool AutoTurret;
        public List<HardpointType> GunHardpointTypes = [];
        public bool MunitionRangeValid;
        public float MunitionRange;

        public void CopyFrom(Archetype.Gun other)
        {
            base.CopyFrom(other);
            DispersionAngle = other.DispersionAngle;
            TurnRate = other.TurnRate;
            global::System.Array.Copy(other.TurretLimits, TurretLimits, TurretLimits.Length);
            AutoTurret = other.AutoTurret;
            GunHardpointTypes.Clear();
            GunHardpointTypes.AddRange(other.GunHardpointTypes);
            MunitionRangeValid = other.MunitionRangeValid;
            MunitionRange = other.MunitionRange;
        }

        public Gun(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            DispersionAngle = 0.0f;
            TurnRate = 15.0f * MathConstants.DegreesToRadians;
            TurretLimits[0] = 0.0f;
            TurretLimits[1] = 0.0f;
            TurretLimits[2] = 0.0f;
            TurretLimits[3] = 0.0f;
            AutoTurret = false;
            MunitionRangeValid = false;
            MunitionRange = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("dispersion_angle"))
            {
                DispersionAngle = ini.GetValueFloat(0) * MathConstants.DegreesToRadians;
            }
            else if (ini.IsValue("auto_turret"))
            {
                AutoTurret = ini.GetValueBool(0);
            }
            else if (ini.IsValue("turn_rate"))
            {
                TurnRate = ini.GetValueFloat(0) * MathConstants.DegreesToRadians;
            }
            else if (ini.IsValue("gun_azimuth"))
            {
                TurretLimits[0] = ini.GetValueFloat(0);
                TurretLimits[1] = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("gun_elevation"))
            {
                TurretLimits[2] = ini.GetValueFloat(0);
                TurretLimits[3] = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("hp_gun_type"))
            {
                for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    HardpointType type = DecodeHardpointType(ini.GetValueString(valueIndex));
                    if (type != HardpointType.None)
                    {
                        GunHardpointTypes.Add(type);
                    }
                }
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Gun other = (Archetype.Gun)root;

            base.Redefine(root);
            DispersionAngle = other.DispersionAngle;
            TurnRate = other.TurnRate;
        }

        public override HardpointType GetHardpointType()
        {
            if (AutoTurret)
            {
                return HardpointType.Turret;
            }
            if (!ProjectileArchetype.IsEmpty())
            {
                Archetype.Equipment? projectile = s_equipment.Get(new ArchetypeId(ProjectileArchetype.Id));
                if (projectile != null && projectile.GetClassType() == ClassType.Munition)
                {
                    return ((Archetype.Munition)projectile).HardpointType;
                }
            }
            return HardpointType.None;
        }

        public int GetHardpointTypeCount()
        {
            int count = GunHardpointTypes.Count;
            return count != 0 ? count : GunHardpointTypeCount;
        }

        public HardpointType GetHardpointTypeByIndex(int index)
        {
            int count = GunHardpointTypes.Count;
            if (count == 0)
            {
                if (index >= 0 && index < GunHardpointTypeCount)
                {
                    return s_gunHardpointTypes[index];
                }
            }
            else if (index >= 0 && index < count)
            {
                return GunHardpointTypes[index];
            }
            return HardpointType.None;
        }

        public float GetMunitionRange()
        {
            if (MunitionRangeValid)
            {
                return MunitionRange;
            }

            MunitionRange = 0.0f;

            Archetype.Equipment? projectile = s_equipment.Get(new ArchetypeId(ProjectileArchetype.Id));
            if (projectile == null || projectile.GetClassType() != ClassType.Munition)
            {
                GameLog.Error($"Gun.GetMunitionRange failed: Couldn't find [Munition] {ProjectileArchetype.GetString()} for [Gun] {Nickname.GetString()}");
                return MunitionRange;
            }

            Archetype.Munition munition = (Archetype.Munition)projectile;
            if (munition.MotorId.IsEmpty())
            {
                MunitionRange = munition.LifeTime * MuzzleVelocity;
                MunitionRangeValid = true;
                return MunitionRange;
            }

            Archetype.MotorData? motor = s_motors.Get(new ArchetypeId(munition.MotorId.Id));
            if (motor == null)
            {
                GameLog.Error($"Gun.GetMunitionRange failed: Couldn't find [Motor] {munition.MotorId.GetString()} for [Munition] {ProjectileArchetype.GetString()} for [Gun] {Nickname.GetString()}");
                return MunitionRange;
            }

            MunitionRange = motor.Delay * MuzzleVelocity;
            MunitionRange += motor.Lifetime * motor.Lifetime * motor.Acceleration * 0.5f;
            MunitionRange += MuzzleVelocity * motor.Lifetime;
            MunitionRange += (motor.Lifetime * motor.Acceleration + MuzzleVelocity) * (munition.LifeTime - motor.Lifetime);
            MunitionRangeValid = true;
            return MunitionRange;
        }
    }

    public class MineDropper : Archetype.Launcher
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.MineDropper;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.MineDropper;
        }

        public MineDropper(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
        }
    }

    public class CounterMeasureDropper : Archetype.Launcher
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.CounterMeasureDropper;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.CountermeasureDropper;
        }

        public float AiRangeSquared;

        public void CopyFrom(Archetype.CounterMeasureDropper other)
        {
            base.CopyFrom(other);
            AiRangeSquared = other.AiRangeSquared;
        }

        public CounterMeasureDropper(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            AiRangeSquared = 0.0f;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("ai_range"))
            {
                float range = ini.GetValueFloat(0);
                AiRangeSquared = range * range;
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            base.Redefine(root);
            AiRangeSquared = ((Archetype.CounterMeasureDropper)root).AiRangeSquared;
        }
    }

    public class Projectile : Archetype.Equipment
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Projectile;
        }

        public float LifeTime;
        public float OwnerSafeTime;
        public bool RequiresAmmo;
        public bool ForceGunOrientation;
        public Archetype.Equipment? LootAppearance;

        public void CopyFrom(Archetype.Projectile other)
        {
            base.CopyFrom(other);
            LifeTime = other.LifeTime;
            OwnerSafeTime = other.OwnerSafeTime;
            RequiresAmmo = other.RequiresAmmo;
            ForceGunOrientation = other.ForceGunOrientation;
            LootAppearance = other.LootAppearance;
        }

        public Projectile(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            LifeTime = 0.0f;
            OwnerSafeTime = -1.0f;
            RequiresAmmo = false;
            ForceGunOrientation = false;
            LootAppearance = null;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("lifetime"))
            {
                LifeTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("owner_safe_time"))
            {
                OwnerSafeTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("requires_ammo"))
            {
                RequiresAmmo = ini.GetValueBool(0);
            }
            else if (ini.IsValue("force_gun_ori"))
            {
                ForceGunOrientation = ini.GetValueBool(0);
            }
            else if (ini.IsValue("loot_appearance"))
            {
                LootAppearance = s_equipment.Get(new IdString(ini.GetValueString()));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Projectile other = (Archetype.Projectile)root;

            base.Redefine(root);
            LifeTime = other.LifeTime;
            OwnerSafeTime = other.OwnerSafeTime;
            RequiresAmmo = other.RequiresAmmo;
            ForceGunOrientation = other.ForceGunOrientation;
        }

        public override Archetype.Equipment? GetLootAppearance()
        {
            return LootAppearance != null ? LootAppearance : this;
        }
    }

    public class Munition : Archetype.Projectile
    {
        public enum SeekerType
        {
            None,
            Dumb,
            Lock,
        }

        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Munition;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Ammo;
        }

        public bool IsGuided()
        {
            return Seeker == SeekerType.Lock;
        }

        protected static int BeamArchetypeIndex = -1;
        public float HullDamage;
        public float EnergyDamage;
        public IdString WeaponType = new();
        public IdString MotorId = new();
        public Archetype.Munition.SeekerType Seeker;
        public float TimeToLock;
        public float SeekerRange;
        public float SeekerFovCosine;
        public float MaxAngularVelocity;
        public float DetonationDistanceSquared;
        public HardpointType HardpointType;
        public bool CruiseDisruptor;

        public void CopyFrom(Archetype.Munition other)
        {
            base.CopyFrom(other);
            HullDamage = other.HullDamage;
            EnergyDamage = other.EnergyDamage;
            WeaponType = other.WeaponType;
            MotorId = other.MotorId;
            Seeker = other.Seeker;
            TimeToLock = other.TimeToLock;
            SeekerRange = other.SeekerRange;
            SeekerFovCosine = other.SeekerFovCosine;
            MaxAngularVelocity = other.MaxAngularVelocity;
            DetonationDistanceSquared = other.DetonationDistanceSquared;
            HardpointType = other.HardpointType;
            CruiseDisruptor = other.CruiseDisruptor;
        }

        public Munition(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            HullDamage = 0.0f;
            EnergyDamage = 0.0f;
            Seeker = SeekerType.None;
            TimeToLock = 0.0f;
            SeekerRange = 0.0f;
            SeekerFovCosine = 1.0f;
            MaxAngularVelocity = 100.0f;
            DetonationDistanceSquared = 0.0f;
            HardpointType = HardpointType.Gun;
            CruiseDisruptor = false;
            Type = ObjectType.Bullet;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("damage") || ini.IsValue("hull_damage"))
            {
                HullDamage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("energy_damage"))
            {
                EnergyDamage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("weapon_type"))
            {
                WeaponType = ini.GetValueString();
            }
            else if (ini.IsValue("motor"))
            {
                MotorId = ini.GetValueString();
            }
            else if (ini.IsValue("seeker"))
            {
                string? value = ini.GetValueString();
                if (string.Equals("dumb", value, StringComparison.OrdinalIgnoreCase))
                {
                    Seeker = SeekerType.Dumb;
                }
                else if (string.Equals("lock", value, StringComparison.OrdinalIgnoreCase))
                {
                    Seeker = SeekerType.Lock;
                }
                else
                {
                    Seeker = SeekerType.None;
                }
                Type = Seeker != SeekerType.None ? ObjectType.Guided : ObjectType.Bullet;
            }
            else if (ini.IsValue("time_to_lock"))
            {
                TimeToLock = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("seeker_range"))
            {
                SeekerRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("seeker_fov_deg"))
            {
                SeekerFovCosine = (float)global::System.Math.Cos((double)(ini.GetValueFloat(0) * MathConstants.DegreesToRadians));
            }
            else if (ini.IsValue("max_angular_velocity"))
            {
                MaxAngularVelocity = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("detonation_dist"))
            {
                float distance = ini.GetValueFloat(0);
                DetonationDistanceSquared = distance * distance;
            }
            else if (ini.IsValue("hp_type"))
            {
                HardpointType = DecodeHardpointType(ini.GetValueString());
                if (HardpointType == HardpointType.None)
                {
                    HardpointType = HardpointType.Gun;
                }
            }
            else if (ini.IsValue("cruise_disruptor"))
            {
                CruiseDisruptor = ini.GetValueBool(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Munition other = (Archetype.Munition)root;

            base.Redefine(root);
            HullDamage = other.HullDamage;
            EnergyDamage = other.EnergyDamage;
            WeaponType = other.WeaponType;
            MotorId = other.MotorId;
            TimeToLock = other.TimeToLock;
            SeekerRange = other.SeekerRange;
            SeekerFovCosine = other.SeekerFovCosine;
            MaxAngularVelocity = other.MaxAngularVelocity;
        }

        public override bool Load()
        {
            if (ArchetypeFile.Value.Length == 0)
            {
                EngineIndex = BeamArchetypeIndex;
                EngineHost.Engine.HoldArchetype(EngineIndex);
                ReferenceCount++;
                return true;
            }
            return base.Load();
        }

        protected override void FreeResources()
        {
            if (ArchetypeFile.Value.Length != 0)
            {
                base.FreeResources();
                return;
            }

            if (EngineIndex != -1)
            {
                EngineHost.Engine.ReleaseArchetype(EngineIndex);
                EngineIndex = -1;
            }
            if (ClientObject != null)
            {
                ClientObject.FreeResources();
            }
        }

        public static void LoadBeamArchetype()
        {
            if (BeamArchetypeIndex == -1)
            {
                BeamArchetypeIndex = EngineHost.Engine.AllocateArchetype(global::Liberty.Engine.Scene.PartName.FromName("BEAM_ARCH"));
            }
        }

        public static void FreeBeamArchetype()
        {
            if (BeamArchetypeIndex != -1)
            {
                EngineHost.Engine.ReleaseArchetype(BeamArchetypeIndex);
                BeamArchetypeIndex = -1;
            }
        }
    }

    public class Mine : Archetype.Projectile
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Mine;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Ammo;
        }

        public float LinearDrag;
        public float DetonationDistance;
        public float SeekDistance;
        public float Acceleration;
        public float TopSpeed;

        public void CopyFrom(Archetype.Mine other)
        {
            base.CopyFrom(other);
            LinearDrag = other.LinearDrag;
            DetonationDistance = other.DetonationDistance;
            SeekDistance = other.SeekDistance;
            Acceleration = other.Acceleration;
            TopSpeed = other.TopSpeed;
        }

        public Mine(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            LinearDrag = 0.0f;
            DetonationDistance = 0.0f;
            SeekDistance = 0.0f;
            Acceleration = -1.0f;
            TopSpeed = 40.0f;
            Type = ObjectType.Mine;
            RequiresAmmo = true;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("linear_drag"))
            {
                LinearDrag = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("detonation_dist"))
            {
                DetonationDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("seek_dist"))
            {
                SeekDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("acceleration"))
            {
                Acceleration = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("top_speed"))
            {
                TopSpeed = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.Mine other = (Archetype.Mine)root;

            base.Redefine(root);
            LinearDrag = other.LinearDrag;
            DetonationDistance = other.DetonationDistance;
            SeekDistance = other.SeekDistance;
            TopSpeed = other.TopSpeed;
            Acceleration = other.Acceleration;
        }
    }

    public class CounterMeasure : Archetype.Projectile
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.CounterMeasure;
        }

        public override HardpointType GetHardpointType()
        {
            return HardpointType.Ammo;
        }

        public float LinearDrag;
        public float Range;
        public int DiversionPercentage;

        public void CopyFrom(Archetype.CounterMeasure other)
        {
            base.CopyFrom(other);
            LinearDrag = other.LinearDrag;
            Range = other.Range;
            DiversionPercentage = other.DiversionPercentage;
        }

        public CounterMeasure(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            LinearDrag = 0.0f;
            Range = 0.0f;
            DiversionPercentage = 0;
            RequiresAmmo = true;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("linear_drag"))
            {
                LinearDrag = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("range"))
            {
                Range = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("diversion_pctg"))
            {
                DiversionPercentage = FloatToInt(ini.GetValueFloat(0));
            }
            else
            {
                return false;
            }
            return true;
        }

        public override void Redefine(Archetype.Root root)
        {
            Archetype.CounterMeasure other = (Archetype.CounterMeasure)root;

            base.Redefine(root);
            LinearDrag = other.LinearDrag;
            Range = other.Range;
            DiversionPercentage = other.DiversionPercentage;
        }
    }

    public class DamageObjectInfo
    {
        public DamageObjectInfo Clone()
        {
            return new DamageObjectInfo { Hardpoint = Hardpoint, ArchetypeNickname = ArchetypeNickname };
        }

        public DamageObjectInfo()
        {
        }

        public CacheString Hardpoint = new();
        public IdString ArchetypeNickname = new();
    }

    public class DamageObjectInfoList : List<Archetype.DamageObjectInfo>
    {
        public bool IsValid()
        {
            foreach (Archetype.DamageObjectInfo entry in this)
            {
                if (entry.Hardpoint.Value.Length == 0 || NicknameId.IsNull(entry.ArchetypeNickname.Id))
                {
                    return false;
                }
            }
            return true;
        }

        public void CopyFrom(DamageObjectInfoList other)
        {
            if (other != this)
            {
                Clear();
                foreach (Archetype.DamageObjectInfo entry in other)
                {
                    Add(entry.Clone());
                }
            }
        }

        public DamageObjectInfoList()
        {
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();
    }

    public class CollisionGroup
    {
        public Archetype.CollisionGroup? Next;
        public ushort Id;
        public CacheString Part = new();
        public CollisionGroupType Type;
        public int HitPoints;
        public bool Separable;
        public bool DestroyParent;
        public bool RootHealthProxy;
        public float ParentImpulse;
        public float ChildImpulse;
        public float Mass;
        public bool HasRotationInertia;
        public Vector RotationInertia;
        public IdString SeparationExplosion = new();
        public IdString DebrisType = new();
        public float ExplosionResistance;
        public Archetype.DamageObjectInfoList ParentDamageObjects = new();
        public Archetype.DamageObjectInfoList GroupDamageObjects = new();
        public Archetype.FuseIgnitionList Fuses = new();
        public EquipType LinkedEquipmentType;
        public float LinkedEquipmentDamage;

        public CollisionGroup Clone()
        {
            CollisionGroup copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CollisionGroup other)
        {
            Next = other.Next;
            Id = other.Id;
            Part = other.Part;
            Type = other.Type;
            HitPoints = other.HitPoints;
            Separable = other.Separable;
            DestroyParent = other.DestroyParent;
            RootHealthProxy = other.RootHealthProxy;
            ParentImpulse = other.ParentImpulse;
            ChildImpulse = other.ChildImpulse;
            Mass = other.Mass;
            HasRotationInertia = other.HasRotationInertia;
            RotationInertia = other.RotationInertia;
            SeparationExplosion = other.SeparationExplosion;
            DebrisType = other.DebrisType;
            ExplosionResistance = other.ExplosionResistance;
            ParentDamageObjects.CopyFrom(other.ParentDamageObjects);
            GroupDamageObjects.CopyFrom(other.GroupDamageObjects);
            Fuses.CopyFrom(other.Fuses);
            LinkedEquipmentType = other.LinkedEquipmentType;
            LinkedEquipmentDamage = other.LinkedEquipmentDamage;
        }

        public CollisionGroup()
        {
            Next = null;
            Id = SubObjectIds.None;
            Type = CollisionGroupType.Component;
            HitPoints = 0;
            Separable = false;
            DestroyParent = false;
            RootHealthProxy = false;
            ParentImpulse = 0.0f;
            ChildImpulse = 0.0f;
            Mass = 1.0f;
            HasRotationInertia = false;
            RotationInertia = new Vector(0.0f, 0.0f, 0.0f);
            ExplosionResistance = 1.0f;
            LinkedEquipmentType = EquipType.None;
            LinkedEquipmentDamage = 0.0f;
        }

        protected virtual void Destruct()
        {
            GroupDamageObjects.Delete();
            ParentDamageObjects.Delete();
        }

        public void Delete() => Destruct();
    }

    public class Asteroid : Archetype.Root
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.Asteroid;
        }

        public float DetectRadius;
        public float ExplosionOffset;
        public float RechargeTime;

        public new Asteroid Clone()
        {
            Asteroid copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Asteroid other)
        {
            base.CopyFrom(other);
            DetectRadius = other.DetectRadius;
            ExplosionOffset = other.ExplosionOffset;
            RechargeTime = other.RechargeTime;
        }

        public Asteroid(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            DetectRadius = 25.0f;
            ExplosionOffset = 0.0f;
            RechargeTime = 1000.0f;
            Type = ObjectType.Asteroid;
        }

        public override bool Read(IniFileReader ini)
        {
            if (base.Read(ini))
            {
            }
            else if (ini.IsValue("detect_radius"))
            {
                DetectRadius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("explosion_offset"))
            {
                ExplosionOffset = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("recharge_time"))
            {
                RechargeTime = ini.GetValueFloat(0);
            }
            else
            {
                return false;
            }
            return true;
        }

        public float GetDetectRadius()
        {
            return DetectRadius;
        }

        public float GetExplosionOffset()
        {
            return ExplosionOffset;
        }

        public float GetRechargeTime()
        {
            return RechargeTime;
        }
    }

    public class DynamicAsteroid : Archetype.Root
    {
        public override Archetype.ClassType GetClassType()
        {
            return ClassType.DynamicAsteroid;
        }

        public DynamicAsteroid(Archetype.IClientObject? clientObject = null) : base(clientObject)
        {
            Type = ObjectType.DynamicAsteroid;
        }

        public override bool Read(IniFileReader ini)
        {
            return base.Read(ini);
        }
    }

    public class MotorData
    {
        public MotorData()
        {
            Delay = 0.0f;
            Acceleration = 15.0f;
            Lifetime = 1.5f;
        }

        public IdString Nickname = new();
        public float Delay;
        public float Acceleration;
        public float Lifetime;

        public virtual void Read(IniFileReader ini)
        {
            if (ini.IsValue("nickname"))
            {
                Nickname = ini.GetValueString();
            }
            else if (ini.IsValue("accel"))
            {
                Acceleration = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("lifetime"))
            {
                Lifetime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("delay"))
            {
                Delay = ini.GetValueFloat(0);
            }
            else
            {
                return;
            }
        }

        public virtual void Redefine(Archetype.MotorData other)
        {
            Acceleration = other.Acceleration;
            Lifetime = other.Lifetime;
            Delay = other.Delay;
        }
    }

    public class Explosion
    {
        public class Effect
        {
            public IdString EffectId = new();
            public float Time;
        }

        public class Debris
        {
            public Debris()
            {
                Count = 0;
            }

            public IdString Type = new();
            public float Count;
        }

        public IdString Id = new();
        public float Radius;
        public float Impulse;
        public float HullDamage;
        public float EnergyDamage;
        public ExplosionProcess Process;
        public float LifetimeMin;
        public float LifetimeMax;
        public List<Archetype.Explosion.Effect> Effects = [];
        public int ChildPieceCount;
        public float DebrisImpulse;
        public float InnardsDebrisStartTime;
        public float InnardsDebrisCount;
        public float InnardsDebrisRadius;
        public List<IdString> InnardsDebrisObjects = [];
        public List<Archetype.Explosion.Debris> DebrisTypes = [];

        public Explosion(in IdString nickname)
        {
            Id = nickname;
            Radius = 0;
            Impulse = 0;
            HullDamage = 0;
            EnergyDamage = 0;
            Process = ExplosionProcess.Disappear;
            LifetimeMin = 0;
            LifetimeMax = 10000.0f;
            ChildPieceCount = 0;
            DebrisImpulse = 5.0f;
            InnardsDebrisStartTime = -1.0f;
            InnardsDebrisCount = 0;
            InnardsDebrisRadius = 0;
        }

        public void Read(IniFileReader ini)
        {
            if (ini.IsValue("radius"))
            {
                Radius = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("impulse"))
            {
                Impulse = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("hull_damage"))
            {
                HullDamage = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("energy_damage"))
            {
                EnergyDamage = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("lifetime"))
            {
                LifetimeMin = (float)ini.GetValueNumber(0);
                LifetimeMax = ini.IsValueEmpty(1) ? LifetimeMin : (float)ini.GetValueNumber(1);
            }
            else if (ini.IsValue("effect"))
            {
                Effects.Add(new Effect
                {
                    EffectId = new IdString(ini.GetValueString(0)),
                    Time = ini.IsValueEmpty(1) ? -1.0f : (float)ini.GetValueNumber(1),
                });
            }
            else if (ini.IsValue("process"))
            {
                FindName(s_processNames, ini.GetValueString(), ref Process);
            }
            else if (ini.IsValue("debris_type"))
            {
                Debris entry = new Debris { Type = new IdString(ini.GetValueString(0)) };
                if (!ini.IsValueEmpty(1))
                {
                    entry.Count = (float)ini.GetValueInt(1);
                }
                DebrisTypes.Add(entry);
            }
            else if (ini.IsValue("num_child_pieces"))
            {
                ChildPieceCount = DoubleToInt(ini.GetValueNumber(0));
            }
            else if (ini.IsValue("debris_impulse"))
            {
                DebrisImpulse = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("innards_debris_object"))
            {
                InnardsDebrisObjects.Add(new IdString(ini.GetValueString()));
            }
            else if (ini.IsValue("innards_debris_radius"))
            {
                InnardsDebrisRadius = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("innards_debris_start_time"))
            {
                InnardsDebrisStartTime = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("innards_debris_num"))
            {
                InnardsDebrisCount = (float)ini.GetValueNumber(0);
            }
        }

        public void Reset()
        {
            Radius = 0;
            Impulse = 0;
            HullDamage = 0;
            EnergyDamage = 0;
            LifetimeMin = 0;
            LifetimeMax = 10000.0f;
            Process = ExplosionProcess.Disappear;
            DebrisImpulse = 5.0f;
            ChildPieceCount = 0;
            InnardsDebrisStartTime = -1.0f;
            InnardsDebrisCount = 0;
            InnardsDebrisRadius = 0;
            Effects.Clear();
            InnardsDebrisObjects.Clear();
            DebrisTypes.Clear();
        }

        internal static readonly Archetype.NameValue<ExplosionProcess>[] s_processNames =
        [
            new() { Name = "none", Value = ExplosionProcess.None },
            new() { Name = "shatter", Value = ExplosionProcess.Shatter },
            new() { Name = "disappear", Value = ExplosionProcess.Disappear },
        ];
    }

    public static ushort LargeIdToSmallId(ArchetypeId id)
    {
        return s_largeToSmall.GetValueOrDefault(id);
    }

    public static ArchetypeId SmallIdToLargeId(ushort id)
    {
        if (id != 0 && id <= s_smallToLarge.Count)
        {
            return s_smallToLarge[id - 1];
        }
        return ArchetypeId.None;
    }

    public static int GetMaxHitPoints(ArchetypeId id)
    {
        Archetype.Root? archetype;
        if ((archetype = s_ships.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(archetype.HitPoints);
        }
        if ((archetype = s_solars.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(archetype.HitPoints);
        }
        if ((archetype = s_equipment.Get(id, false)) != null)
        {
            return global::Liberty.Platform.FloatConversion.FloatToInt(archetype.HitPoints);
        }
        return 1;
    }

    public static bool Load(global::Liberty.Files.FileSystems.FileSystem fileSystem, ref int archetype, ref Liberty.Engine.Scene.Animation.ScriptSet? script)
    {
        if (EngineHost.HasAnimation && script == null)
        {
            script = EngineHost.Animation.CreateScriptSetArchetype(fileSystem);
        }
        return Load(fileSystem, ref archetype);
    }

    public static bool Load(global::Liberty.Files.FileSystems.FileSystem fileSystem, ref int archetype)
    {
        string name = fileSystem.GetFileName();
        archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.FromName(name));
        if (archetype == -1)
        {
            archetype = EngineHost.Engine.CreateArchetype(global::Liberty.Engine.Scene.PartName.FromName(name), fileSystem);
        }
        return true;
    }

    public static bool Load(string? file, ref int archetype, ref Liberty.Engine.Scene.Animation.ScriptSet? script)
    {
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = OpenFileSystem(file);
        try
        {
            return fileSystem != null && Load(fileSystem, ref archetype, ref script);
        }
        finally
        {
            fileSystem?.Release();
        }
    }

    public static bool Load(string? file, ref int archetype)
    {
        archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.FromName(file));
        if (archetype != -1)
        {
            return true;
        }

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = OpenFileSystem(file);
        try
        {
            return fileSystem != null && Load(fileSystem, ref archetype);
        }
        finally
        {
            fileSystem?.Release();
        }
    }

    private static global::Liberty.Files.FileSystems.FileSystem? OpenFileSystem(string? file)
    {
        var description = new global::Liberty.Files.FileSystems.OpenDescription(file);
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = GamePaths.CreateDataFileSystem(description);
        if (fileSystem == null)
        {
            GameLog.Warning($"failed to open archetype ({file}) file system");
        }
        return fileSystem;
    }

    internal sealed class NameValue<T>
    {
        public string? Name { get; init; }
        public required T Value { get; init; }
    }

    internal static bool FindName<T>(ReadOnlySpan<Archetype.NameValue<T>> table, string? name, ref T value)
    {
        foreach (Archetype.NameValue<T> entry in table)
        {
            if (entry.Name != null && string.Equals(name, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }
        return false;
    }

    internal static readonly Archetype.NameValue<ObjectType>[] s_objectTypes =
    [
        new() { Name = "NONE", Value = ObjectType.None },
        new() { Name = "MOON", Value = ObjectType.Moon },
        new() { Name = "PLANET", Value = ObjectType.Planet },
        new() { Name = "SUN", Value = ObjectType.Sun },
        new() { Name = "ASTEROID", Value = ObjectType.Asteroid },
        new() { Name = "BLACKHOLE", Value = ObjectType.BlackHole },
        new() { Name = "SATELLITE", Value = ObjectType.Satellite },
        new() { Name = "DOCKING_RING", Value = ObjectType.DockingRing },
        new() { Name = "JUMP_GATE", Value = ObjectType.JumpGate },
        new() { Name = "JUMP_HOLE", Value = ObjectType.JumpHole },
        new() { Name = "WEAPONS_PLATFORM", Value = ObjectType.WeaponsPlatform },
        new() { Name = "DESTROYABLE_DEPOT", Value = ObjectType.DestroyableDepot },
        new() { Name = "NON_TARGETABLE", Value = ObjectType.NonTargetable },
        new() { Name = "MISSION_SATELLITE", Value = ObjectType.MissionSatellite },
        new() { Name = "AIRLOCK_GATE", Value = ObjectType.AirlockGate },
        new() { Name = "TRADELANE_RING", Value = ObjectType.TradelaneRing },
        new() { Name = "STATION", Value = ObjectType.Station },
        new() { Name = "WAYPOINT", Value = ObjectType.Waypoint },
        new() { Name = "FIGHTER", Value = ObjectType.Fighter },
        new() { Name = "FREIGHTER", Value = ObjectType.Freighter },
        new() { Name = "GUNBOAT", Value = ObjectType.Gunboat },
        new() { Name = "CRUISER", Value = ObjectType.Cruiser },
        new() { Name = "TRANSPORT", Value = ObjectType.Transport },
        new() { Name = "CAPITAL", Value = ObjectType.Capital },
        new() { Name = "MINING", Value = ObjectType.Mining },
        new() { Name = "GUIDED", Value = ObjectType.Guided },
        new() { Name = "MINE", Value = ObjectType.Mine },
        new() { Name = "LOOT", Value = ObjectType.Loot },
        new() { Name = "BULLET", Value = ObjectType.Bullet },
    ];

    internal static readonly Archetype.NameValue<EquipType>[] s_equipmentTypes =
    [
        new() { Name = "scanner", Value = EquipType.Scanner },
        new() { Name = "engine", Value = EquipType.Engine },
        new() { Name = "weapon", Value = EquipType.Gun },
        new() { Name = "shield", Value = EquipType.Shield },
        new() { Name = "thruster", Value = EquipType.Thruster },
        new() { Name = "power", Value = EquipType.Power },
        new() { Name = "light", Value = EquipType.Light },
        new() { Name = "tractor", Value = EquipType.Tractor },
        new() { Name = "attached_fx", Value = EquipType.AttachedFx },
        new() { Name = "internal_fx", Value = EquipType.InternalFx },
        new() { Name = "tradelane", Value = EquipType.TradeLaneEquip },
        new() { Name = "repairdroid", Value = EquipType.RepairDroid },
        new() { Name = "cloaking_device", Value = EquipType.CloakingDevice },
        new() { Name = "armor", Value = EquipType.Armor },
    ];

    internal static readonly Archetype.NameValue<CollisionGroupType>[] s_collisionGroupTypes =
    [
        new() { Name = "Fin", Value = CollisionGroupType.Fin },
        new() { Name = "Top_Fin", Value = CollisionGroupType.TopFin },
        new() { Name = "Port_Fin", Value = CollisionGroupType.PortFin },
        new() { Name = "Starboard_Fin", Value = CollisionGroupType.StarboardFin },
        new() { Name = "Port_Wing", Value = CollisionGroupType.PortWing },
        new() { Name = "Starboard_Wing", Value = CollisionGroupType.StarboardWing },
        new() { Name = "Middle_Wing", Value = CollisionGroupType.MiddleWing },
        new() { Name = "Engine", Value = CollisionGroupType.Engine },
        new() { Name = "Port_Engine", Value = CollisionGroupType.PortEngine },
        new() { Name = "Middle_Engine", Value = CollisionGroupType.MiddleEngine },
        new() { Name = "Starboard_Engine", Value = CollisionGroupType.StarboardEngine },
        new() { Name = "Top_Engine", Value = CollisionGroupType.TopEngine },
        new() { Name = "Bottom_Engine", Value = CollisionGroupType.BottomEngine },
        new() { Name = "Spoiler", Value = CollisionGroupType.Spoiler },
        new() { Name = "Tail", Value = CollisionGroupType.Tail },
        new() { Name = "Port_Side_Panel", Value = CollisionGroupType.PortSidePanel },
        new() { Name = "Starboard_Side_Panel", Value = CollisionGroupType.StarboardSidePanel },
        new() { Name = "Port_Arm", Value = CollisionGroupType.PortArm },
        new() { Name = "Starboard_Arm", Value = CollisionGroupType.StarboardArm },
    ];

    internal static readonly Archetype.NameValue<TerminalType>[] s_dockTypes =
    [
        new() { Name = "berth", Value = TerminalType.Berth },
        new() { Name = "moor_small", Value = TerminalType.MoorSmall },
        new() { Name = "moor_medium", Value = TerminalType.MoorMedium },
        new() { Name = "moor_large", Value = TerminalType.MoorLarge },
        new() { Name = "ring", Value = TerminalType.Ring },
        new() { Name = "pad", Value = TerminalType.Ring },
        new() { Name = "jump", Value = TerminalType.Jump },
        new() { Name = "airlock", Value = TerminalType.Airlock },
    ];

    internal static readonly Archetype.NameValue<HardpointType>[] s_hardpointTypes =
    [
        new() { Name = "hp_gun", Value = HardpointType.Gun },
        new() { Name = "hp_shield_generator", Value = HardpointType.ShieldGenerator },
        new() { Name = "hp_fighter_shield_generator", Value = HardpointType.FighterShieldGenerator },
        new() { Name = "hp_elite_shield_generator", Value = HardpointType.EliteShieldGenerator },
        new() { Name = "hp_freighter_shield_generator", Value = HardpointType.FreighterShieldGenerator },
        new() { Name = "hp_thruster", Value = HardpointType.Thruster },
        new() { Name = "hp_torpedo", Value = HardpointType.Torpedo },
        new() { Name = "hp_mine_dropper", Value = HardpointType.MineDropper },
        new() { Name = "hp_turret", Value = HardpointType.Turret },
        new() { Name = "hp_countermeasure_dropper", Value = HardpointType.CountermeasureDropper },
        new() { Name = "hp_cargo_pod", Value = HardpointType.CargoPod },
        new() { Name = "hp_gun_special_1", Value = HardpointType.GunSpecial1 },
        new() { Name = "hp_gun_special_2", Value = HardpointType.GunSpecial2 },
        new() { Name = "hp_gun_special_3", Value = HardpointType.GunSpecial3 },
        new() { Name = "hp_gun_special_4", Value = HardpointType.GunSpecial4 },
        new() { Name = "hp_gun_special_5", Value = HardpointType.GunSpecial5 },
        new() { Name = "hp_gun_special_6", Value = HardpointType.GunSpecial6 },
        new() { Name = "hp_gun_special_7", Value = HardpointType.GunSpecial7 },
        new() { Name = "hp_gun_special_8", Value = HardpointType.GunSpecial8 },
        new() { Name = "hp_gun_special_9", Value = HardpointType.GunSpecial9 },
        new() { Name = "hp_gun_special_10", Value = HardpointType.GunSpecial10 },
        new() { Name = "hp_turret_special_1", Value = HardpointType.TurretSpecial1 },
        new() { Name = "hp_turret_special_2", Value = HardpointType.TurretSpecial2 },
        new() { Name = "hp_turret_special_3", Value = HardpointType.TurretSpecial3 },
        new() { Name = "hp_turret_special_4", Value = HardpointType.TurretSpecial4 },
        new() { Name = "hp_turret_special_5", Value = HardpointType.TurretSpecial5 },
        new() { Name = "hp_turret_special_6", Value = HardpointType.TurretSpecial6 },
        new() { Name = "hp_turret_special_7", Value = HardpointType.TurretSpecial7 },
        new() { Name = "hp_turret_special_8", Value = HardpointType.TurretSpecial8 },
        new() { Name = "hp_turret_special_9", Value = HardpointType.TurretSpecial9 },
        new() { Name = "hp_turret_special_10", Value = HardpointType.TurretSpecial10 },
        new() { Name = "hp_torpedo_special_1", Value = HardpointType.TorpedoSpecial1 },
        new() { Name = "hp_torpedo_special_2", Value = HardpointType.TorpedoSpecial2 },
        new() { Name = "hp_fighter_shield_special_1", Value = HardpointType.FighterShieldSpecial1 },
        new() { Name = "hp_fighter_shield_special_2", Value = HardpointType.FighterShieldSpecial2 },
        new() { Name = "hp_fighter_shield_special_3", Value = HardpointType.FighterShieldSpecial3 },
        new() { Name = "hp_fighter_shield_special_4", Value = HardpointType.FighterShieldSpecial4 },
        new() { Name = "hp_fighter_shield_special_5", Value = HardpointType.FighterShieldSpecial5 },
        new() { Name = "hp_fighter_shield_special_6", Value = HardpointType.FighterShieldSpecial6 },
        new() { Name = "hp_fighter_shield_special_7", Value = HardpointType.FighterShieldSpecial7 },
        new() { Name = "hp_fighter_shield_special_8", Value = HardpointType.FighterShieldSpecial8 },
        new() { Name = "hp_fighter_shield_special_9", Value = HardpointType.FighterShieldSpecial9 },
        new() { Name = "hp_fighter_shield_special_10", Value = HardpointType.FighterShieldSpecial10 },
        new() { Name = "hp_elite_shield_special_1", Value = HardpointType.EliteShieldSpecial1 },
        new() { Name = "hp_elite_shield_special_2", Value = HardpointType.EliteShieldSpecial2 },
        new() { Name = "hp_elite_shield_special_3", Value = HardpointType.EliteShieldSpecial3 },
        new() { Name = "hp_elite_shield_special_4", Value = HardpointType.EliteShieldSpecial4 },
        new() { Name = "hp_elite_shield_special_5", Value = HardpointType.EliteShieldSpecial5 },
        new() { Name = "hp_elite_shield_special_6", Value = HardpointType.EliteShieldSpecial6 },
        new() { Name = "hp_elite_shield_special_7", Value = HardpointType.EliteShieldSpecial7 },
        new() { Name = "hp_elite_shield_special_8", Value = HardpointType.EliteShieldSpecial8 },
        new() { Name = "hp_elite_shield_special_9", Value = HardpointType.EliteShieldSpecial9 },
        new() { Name = "hp_elite_shield_special_10", Value = HardpointType.EliteShieldSpecial10 },
        new() { Name = "hp_freighter_shield_special_1", Value = HardpointType.FreighterShieldSpecial1 },
        new() { Name = "hp_freighter_shield_special_2", Value = HardpointType.FreighterShieldSpecial2 },
        new() { Name = "hp_freighter_shield_special_3", Value = HardpointType.FreighterShieldSpecial3 },
        new() { Name = "hp_freighter_shield_special_4", Value = HardpointType.FreighterShieldSpecial4 },
        new() { Name = "hp_freighter_shield_special_5", Value = HardpointType.FreighterShieldSpecial5 },
        new() { Name = "hp_freighter_shield_special_6", Value = HardpointType.FreighterShieldSpecial6 },
        new() { Name = "hp_freighter_shield_special_7", Value = HardpointType.FreighterShieldSpecial7 },
        new() { Name = "hp_freighter_shield_special_8", Value = HardpointType.FreighterShieldSpecial8 },
        new() { Name = "hp_freighter_shield_special_9", Value = HardpointType.FreighterShieldSpecial9 },
        new() { Name = "hp_freighter_shield_special_10", Value = HardpointType.FreighterShieldSpecial10 },
    ];

    internal static readonly HardpointType[] s_gunHardpointTypes =
    [
        HardpointType.Gun,
        HardpointType.GunSpecial1, HardpointType.GunSpecial2, HardpointType.GunSpecial3, HardpointType.GunSpecial4, HardpointType.GunSpecial5,
        HardpointType.GunSpecial6, HardpointType.GunSpecial7, HardpointType.GunSpecial8, HardpointType.GunSpecial9, HardpointType.GunSpecial10,
        HardpointType.TurretSpecial1, HardpointType.TurretSpecial2, HardpointType.TurretSpecial3, HardpointType.TurretSpecial4, HardpointType.TurretSpecial5,
        HardpointType.TurretSpecial6, HardpointType.TurretSpecial7, HardpointType.TurretSpecial8, HardpointType.TurretSpecial9, HardpointType.TurretSpecial10,
        HardpointType.TorpedoSpecial1, HardpointType.TorpedoSpecial2,
    ];

    internal const int GunHardpointTypeCount = 23;

    internal static readonly HardpointType[] s_shieldHardpointTypes =
    [
        HardpointType.ShieldGenerator, HardpointType.FighterShieldGenerator, HardpointType.EliteShieldGenerator, HardpointType.FreighterShieldGenerator,
        HardpointType.FighterShieldSpecial1, HardpointType.FighterShieldSpecial2, HardpointType.FighterShieldSpecial3,
        HardpointType.FighterShieldSpecial4, HardpointType.FighterShieldSpecial5, HardpointType.FighterShieldSpecial6,
        HardpointType.FighterShieldSpecial7, HardpointType.FighterShieldSpecial8, HardpointType.FighterShieldSpecial9,
        HardpointType.FighterShieldSpecial10,
        HardpointType.EliteShieldSpecial1, HardpointType.EliteShieldSpecial2, HardpointType.EliteShieldSpecial3,
        HardpointType.EliteShieldSpecial4, HardpointType.EliteShieldSpecial5, HardpointType.EliteShieldSpecial6,
        HardpointType.EliteShieldSpecial7, HardpointType.EliteShieldSpecial8, HardpointType.EliteShieldSpecial9,
        HardpointType.EliteShieldSpecial10,
        HardpointType.FreighterShieldSpecial1, HardpointType.FreighterShieldSpecial2, HardpointType.FreighterShieldSpecial3,
        HardpointType.FreighterShieldSpecial4, HardpointType.FreighterShieldSpecial5, HardpointType.FreighterShieldSpecial6,
        HardpointType.FreighterShieldSpecial7, HardpointType.FreighterShieldSpecial8, HardpointType.FreighterShieldSpecial9,
        HardpointType.FreighterShieldSpecial10,
    ];

    internal const int ShieldHardpointTypeCount = 34;

    internal static HardpointType DecodeHardpointType(string? name)
    {
        HardpointType type = default;
        return Archetype.FindName(Archetype.s_hardpointTypes, name, ref type) ? type : HardpointType.None;
    }

    internal const float ShipLinearDrag = 100.0f;

    internal const float ShipAngularDrag = 0.75f;

    internal const float ShipSteeringTorque = 2000.0f;

    internal static Dictionary<ArchetypeId, ushort> s_largeToSmall = [];

    internal static List<ArchetypeId> s_smallToLarge = [];

    internal class ArchetypeDatabase<T> where T : class
    {
        public T? Get(ArchetypeId id, bool report = true)
        {
            if (!Map.TryGetValue(id, out T? archetype))
            {
                if (report)
                {
                    GameLog.Error($"ArchetypeDatabase.Get({id}) failed");
                }
                return default;
            }
            return archetype;
        }

        public T? Get(in IdString name)
        {
            ArchetypeId id = new ArchetypeId(name.GetId());
            if (!Map.TryGetValue(id, out T? archetype))
            {
                GameLog.Error($"ArchetypeDatabase.Get({name.GetString()}) failed. ID={id}");
                return default;
            }
            return archetype;
        }

        public T Require(in IdString name)
        {
            return Get(name) ?? throw new InvalidOperationException("The database has no archetype of the name.");
        }

        public uint Count()
        {
            return (uint)Map.Count;
        }

        public bool Add(T archetype, in IdString name, string? kind)
        {
            ArchetypeId id = new ArchetypeId(name.Id);
            if (id == ArchetypeId.None)
            {
                GameLog.Error($"Loaded '{kind}' has no nickname .. not adding to database.");
                return false;
            }
            if (!Map.TryAdd(id, archetype))
            {
                return false;
            }
            if (!Archetype.s_largeToSmall.ContainsKey(id))
            {
                Archetype.s_smallToLarge.Add(id);
                Archetype.s_largeToSmall.Add(id, (ushort)Archetype.s_smallToLarge.Count);
            }
            return true;
        }

        public void Enumerate(Archetype.IArchetypeEnumerator enumerator)
        {
            foreach (T archetype in Map.Values)
            {
                if (!enumerator.Enumerate((Archetype.Root)(object)archetype))
                {
                    break;
                }
            }
        }

        public SortedDictionary<ArchetypeId, T> Map = [];
    }

    internal static Archetype.ArchetypeDatabase<Archetype.Root> s_simples = new();

    internal static Archetype.ArchetypeDatabase<Archetype.Equipment> s_equipment = new();

    internal static Archetype.ArchetypeDatabase<Archetype.Ship> s_ships = new();

    internal static Archetype.ArchetypeDatabase<Archetype.Solar> s_solars = new();

    internal static Archetype.ArchetypeDatabase<Archetype.Asteroid> s_asteroids = new();

    internal static Archetype.ArchetypeDatabase<Archetype.DynamicAsteroid> s_dynamicAsteroids = new();

    internal static Archetype.ArchetypeDatabase<Archetype.MotorData> s_motors = new();

    internal static bool AddArchetype<T>(Archetype.ArchetypeDatabase<T> database, T archetype, string? kind) where T : Archetype.Root
    {
        if (!database.Add(archetype, archetype.Nickname, kind))
        {
            return false;
        }
        if (archetype.ClientObject != null)
        {
            archetype.ClientObject.SetArchetype(archetype);
        }
        return true;
    }

    internal static void FreeArchetypes<T>(Archetype.ArchetypeDatabase<T> database, global::System.Action<T, int> warn) where T : Archetype.Root
    {
        foreach (T? archetype in database.Map.Values)
        {
            if (archetype == null)
            {
                continue;
            }
            int count = 0;
            while (archetype.IsLoaded())
            {
                archetype.Release();
                count++;
            }
            if (count != 0)
            {
                warn(archetype, count);
            }
            archetype.Delete();
        }
        database.Map.Clear();
    }

    internal static void LoadSimple(IniFileReader ini, bool redefine, Archetype.IClientObjectFactory? factory)
    {
        Archetype.IClientObject? clientObject = null;
        if (factory != null)
        {
            factory.Create(Archetype.ClassType.Root, ref clientObject);
        }

        Archetype.Root simple = new Archetype.Root(clientObject);
        while (ini.ReadValue())
        {
            simple.Read(ini);
        }

        if (Archetype.AddArchetype(Archetype.s_simples, simple, "Simple"))
        {
            return;
        }
        if (simple.Nickname.Id == 0)
        {
        }
        else if (redefine)
        {
            Archetype.s_simples.Require(simple.Nickname).Redefine(simple);
        }
        else
        {
            GameLog.Warning($"[Simple] nickname = {simple.Nickname.GetString()} value is not unique. Aborted second version.");
        }
        simple.Delete();
    }

    internal static void AddDamageHardpoint(Archetype.DamageObjectInfoList list, string? hardpoint)
    {
        if (list.Count != 0 && list[^1].Hardpoint.Value.Length == 0)
        {
            list[^1].Hardpoint = hardpoint;
        }
        else
        {
            Archetype.DamageObjectInfo entry = new();
            entry.Hardpoint = hardpoint;
            list.Add(entry);
        }
    }

    internal static void AddDamageArchetype(Archetype.DamageObjectInfoList list, string? archetype)
    {
        if (list.Count != 0 && list[^1].ArchetypeNickname.IsEmpty())
        {
            list[^1].ArchetypeNickname = archetype;
        }
        else
        {
            Archetype.DamageObjectInfo entry = new();
            entry.ArchetypeNickname = archetype;
            list.Add(entry);
        }
    }

    internal static bool ReadDamageObjects(IniFileReader ini, Archetype.DamageObjectInfoList parentObjects, Archetype.DamageObjectInfoList groupObjects)
    {
        if (ini.IsValue("dmg_hp"))
        {
            Archetype.AddDamageHardpoint(parentObjects, ini.GetValueString());
        }
        else if (ini.IsValue("dmg_obj"))
        {
            Archetype.AddDamageArchetype(parentObjects, ini.GetValueString());
        }
        else if (ini.IsValue("group_dmg_hp"))
        {
            Archetype.AddDamageHardpoint(groupObjects, ini.GetValueString());
        }
        else if (ini.IsValue("group_dmg_obj"))
        {
            Archetype.AddDamageArchetype(groupObjects, ini.GetValueString());
        }
        else
        {
            return false;
        }
        return true;
    }

    internal static void ReadCollisionGroup(IniFileReader ini, Archetype.EquippedObject archetype, ushort id)
    {
        Archetype.CollisionGroup group = new Archetype.CollisionGroup();
        group.Id = id;

        while (ini.ReadValue())
        {
            if (ini.IsValue("obj"))
            {
                group.Part = ini.GetValueString();
            }
            else if (ini.IsValue("type"))
            {
                CollisionGroupType type = CollisionGroupType.None;
                group.Type = Archetype.FindName(Archetype.s_collisionGroupTypes, ini.GetValueString(), ref type) ? type : CollisionGroupType.Component;
            }
            else if (ini.IsValue("hit_pts"))
            {
                group.HitPoints = ini.GetValueInt(0);
            }
            else if (ini.IsValue("separable"))
            {
                group.Separable = true;
            }
            else if (ini.IsValue("destroy_parent"))
            {
                group.DestroyParent = ini.IsValueEmpty(0) ? true : ini.GetValueBool(0);
            }
            else if (ini.IsValue("root_health_proxy"))
            {
                group.RootHealthProxy = ini.GetValueBool(0);
            }
            else if (ini.IsValue("parent_impulse"))
            {
                group.ParentImpulse = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("child_impulse"))
            {
                group.ChildImpulse = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("mass"))
            {
                group.Mass = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("rotation_inertia"))
            {
                group.RotationInertia = ini.GetVector();
                group.HasRotationInertia = true;
            }
            else if (ini.IsValue("separation_explosion"))
            {
                group.SeparationExplosion = ini.GetValueString();
            }
            else if (ini.IsValue("debris_type"))
            {
                group.DebrisType = ini.GetValueString();
            }
            else if (Archetype.ReadDamageObjects(ini, group.ParentDamageObjects, group.GroupDamageObjects))
            {
            }
            else if (ini.IsValue("explosion_resistance"))
            {
                group.ExplosionResistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fuse"))
            {
                Archetype.FuseIgnition fuse = new();
                fuse.Fuse = ini.GetValueString(0);
                fuse.StartTime = ini.GetValueFloat(1);
                fuse.HitPoints = ini.GetValueFloat(2);
                group.Fuses.Add(fuse);
            }
            else if (ini.IsValue("linked_equip"))
            {
                EquipType type = EquipType.None;
                group.LinkedEquipmentType = Archetype.FindName(Archetype.s_equipmentTypes, ini.GetValueString(0), ref type) ? type : EquipType.None;
                group.LinkedEquipmentDamage = ini.GetValueFloat(1);
            }
        }

        if (!group.ParentDamageObjects.IsValid())
        {
            GameLog.Warning($"Unmatched dmg_obj or dmg_hp values for Group[{group.Part.GetString()}].  No damage objects will be attached.");
            group.ParentDamageObjects.Clear();
        }
        if (!group.GroupDamageObjects.IsValid())
        {
            GameLog.Warning($"Unmatched group_dmg_obj or group_dmg_hp values for Group[{group.Part.GetString()}].  No damage objects will be attached.");
            group.GroupDamageObjects.Clear();
        }

        Archetype.CollisionGroup? link = archetype.CollisionGroups;
        if (link == null)
        {
            archetype.CollisionGroups = group;
        }
        else
        {
            while (link.Next != null)
            {
                link = link.Next;
            }
            link.Next = group;
        }
    }

    internal static void InheritEquipment(Archetype.Equipment equipment, Archetype.Equipment @base)
    {
        Archetype.ClassType type = equipment.GetClassType();
        if (type != @base.GetClassType())
        {
            return;
        }

        Archetype.IClientObject? clientObject = equipment.ClientObject;
        if (clientObject != null)
        {
            clientObject.AddReference();
            clientObject.Copy(@base.ClientObject);
        }

        IdString nickname = equipment.Nickname;

        switch (type)
        {
            case Archetype.ClassType.LootCrate:
                ((Archetype.LootCrate)equipment).CopyFrom((Archetype.LootCrate)@base);
                break;
            case Archetype.ClassType.Commodity:
                ((Archetype.Commodity)equipment).CopyFrom((Archetype.Commodity)@base);
                break;
            case Archetype.ClassType.Power:
                ((Archetype.Power)equipment).CopyFrom((Archetype.Power)@base);
                break;
            case Archetype.ClassType.Engine:
                ((Archetype.Engine)equipment).CopyFrom((Archetype.Engine)@base);
                break;
            case Archetype.ClassType.Armor:
                ((Archetype.Armor)equipment).CopyFrom((Archetype.Armor)@base);
                break;
            case Archetype.ClassType.Shield:
                ((Archetype.Shield)equipment).CopyFrom((Archetype.Shield)@base);
                break;
            case Archetype.ClassType.CargoPod:
                ((Archetype.CargoPod)equipment).CopyFrom((Archetype.CargoPod)@base);
                break;
            case Archetype.ClassType.ShieldGenerator:
                ((Archetype.ShieldGenerator)equipment).CopyFrom((Archetype.ShieldGenerator)@base);
                break;
            case Archetype.ClassType.Thruster:
                ((Archetype.Thruster)equipment).CopyFrom((Archetype.Thruster)@base);
                break;
            case Archetype.ClassType.Launcher:
                ((Archetype.Launcher)equipment).CopyFrom((Archetype.Launcher)@base);
                break;
            case Archetype.ClassType.Gun:
                ((Archetype.Gun)equipment).CopyFrom((Archetype.Gun)@base);
                break;
            case Archetype.ClassType.MineDropper:
                ((Archetype.MineDropper)equipment).CopyFrom((Archetype.MineDropper)@base);
                break;
            case Archetype.ClassType.CounterMeasureDropper:
                ((Archetype.CounterMeasureDropper)equipment).CopyFrom((Archetype.CounterMeasureDropper)@base);
                break;
            case Archetype.ClassType.Scanner:
                ((Archetype.Scanner)equipment).CopyFrom((Archetype.Scanner)@base);
                break;
            case Archetype.ClassType.Light:
                ((Archetype.Light)equipment).CopyFrom((Archetype.Light)@base);
                break;
            case Archetype.ClassType.Tractor:
                ((Archetype.Tractor)equipment).CopyFrom((Archetype.Tractor)@base);
                break;
            case Archetype.ClassType.AttachedFxEquip:
                ((Archetype.AttachedFxEquip)equipment).CopyFrom((Archetype.AttachedFxEquip)@base);
                break;
            case Archetype.ClassType.InternalFxEquip:
                ((Archetype.InternalFxEquip)equipment).CopyFrom((Archetype.InternalFxEquip)@base);
                break;
            case Archetype.ClassType.TradeLaneEquip:
                ((Archetype.TradeLaneEquip)equipment).CopyFrom((Archetype.TradeLaneEquip)@base);
                break;
            case Archetype.ClassType.RepairDroid:
                ((Archetype.RepairDroid)equipment).CopyFrom((Archetype.RepairDroid)@base);
                break;
            case Archetype.ClassType.RepairKit:
                ((Archetype.RepairKit)equipment).CopyFrom((Archetype.RepairKit)@base);
                break;
            case Archetype.ClassType.ShieldBattery:
                ((Archetype.ShieldBattery)equipment).CopyFrom((Archetype.ShieldBattery)@base);
                break;
            case Archetype.ClassType.CloakingDevice:
                ((Archetype.CloakingDevice)equipment).CopyFrom((Archetype.CloakingDevice)@base);
                break;
            case Archetype.ClassType.Munition:
                ((Archetype.Munition)equipment).CopyFrom((Archetype.Munition)@base);
                break;
            case Archetype.ClassType.Mine:
                ((Archetype.Mine)equipment).CopyFrom((Archetype.Mine)@base);
                break;
            case Archetype.ClassType.CounterMeasure:
                ((Archetype.CounterMeasure)equipment).CopyFrom((Archetype.CounterMeasure)@base);
                break;
            default:
                break;
        }

        equipment.Nickname = nickname;
        if (equipment.ClientObject != null)
        {
            equipment.ClientObject.Release();
        }
        equipment.ClientObject = clientObject;
    }

    internal class EquipmentSection
    {
        public string? Header;
        public Archetype.ClassType Type;
        public required global::System.Func<Archetype.IClientObject?, Archetype.Equipment> Create;
    }

    internal static readonly Archetype.EquipmentSection[] s_equipmentSections =
    [
        new() { Header = "LootCrate", Type = Archetype.ClassType.LootCrate, Create = clientObject => new Archetype.LootCrate(clientObject) },
        new() { Header = "Commodity", Type = Archetype.ClassType.Commodity, Create = clientObject => new Archetype.Commodity(clientObject) },
        new() { Header = "Power", Type = Archetype.ClassType.Power, Create = clientObject => new Archetype.Power(clientObject) },
        new() { Header = "Engine", Type = Archetype.ClassType.Engine, Create = clientObject => new Archetype.Engine(clientObject) },
        new() { Header = "Armor", Type = Archetype.ClassType.Armor, Create = clientObject => new Archetype.Armor(clientObject) },
        new() { Header = "Shield", Type = Archetype.ClassType.Shield, Create = clientObject => new Archetype.Shield(clientObject) },
        new() { Header = "ShieldGenerator", Type = Archetype.ClassType.ShieldGenerator, Create = clientObject => new Archetype.ShieldGenerator(clientObject) },
        new() { Header = "Thruster", Type = Archetype.ClassType.Thruster, Create = clientObject => new Archetype.Thruster(clientObject) },
        new() { Header = "Gun", Type = Archetype.ClassType.Gun, Create = clientObject => new Archetype.Gun(clientObject) },
        new() { Header = "MineDropper", Type = Archetype.ClassType.MineDropper, Create = clientObject => new Archetype.MineDropper(clientObject) },
        new() { Header = "CounterMeasureDropper", Type = Archetype.ClassType.CounterMeasureDropper, Create = clientObject => new Archetype.CounterMeasureDropper(clientObject) },
        new() { Header = "Scanner", Type = Archetype.ClassType.Scanner, Create = clientObject => new Archetype.Scanner(clientObject) },
        new() { Header = "Light", Type = Archetype.ClassType.Light, Create = clientObject => new Archetype.Light(clientObject) },
        new() { Header = "Tractor", Type = Archetype.ClassType.Tractor, Create = clientObject => new Archetype.Tractor(clientObject) },
        new() { Header = "CargoPod", Type = Archetype.ClassType.CargoPod, Create = clientObject => new Archetype.CargoPod(clientObject) },
        new() { Header = "AttachedFX", Type = Archetype.ClassType.AttachedFxEquip, Create = clientObject => new Archetype.AttachedFxEquip(clientObject) },
        new() { Header = "InternalFX", Type = Archetype.ClassType.InternalFxEquip, Create = clientObject => new Archetype.InternalFxEquip(clientObject) },
        new() { Header = "TradeLane", Type = Archetype.ClassType.TradeLaneEquip, Create = clientObject => new Archetype.TradeLaneEquip(clientObject) },
        new() { Header = "RepairDroid", Type = Archetype.ClassType.RepairDroid, Create = clientObject => new Archetype.RepairDroid(clientObject) },
        new() { Header = "RepairKit", Type = Archetype.ClassType.RepairKit, Create = clientObject => new Archetype.RepairKit(clientObject) },
        new() { Header = "ShieldBattery", Type = Archetype.ClassType.ShieldBattery, Create = clientObject => new Archetype.ShieldBattery(clientObject) },
        new() { Header = "CloakingDevice", Type = Archetype.ClassType.CloakingDevice, Create = clientObject => new Archetype.CloakingDevice(clientObject) },
        new() { Header = "Munition", Type = Archetype.ClassType.Munition, Create = clientObject => new Archetype.Munition(clientObject) },
        new() { Header = "Mine", Type = Archetype.ClassType.Mine, Create = clientObject => new Archetype.Mine(clientObject) },
        new() { Header = "CounterMeasure", Type = Archetype.ClassType.CounterMeasure, Create = clientObject => new Archetype.CounterMeasure(clientObject) },
    ];

    public static ObjectType DecodeType(string? name)
    {
        ObjectType type = ObjectType.None;
        if (Archetype.FindName(Archetype.s_objectTypes, name, ref type))
        {
            return type;
        }
        GameLog.Warning($"unknown OBJECT_TYPE = '{name}'");
        return ObjectType.None;
    }

    public static int LoadSimples(string fileName, bool redefine, Archetype.IClientObjectFactory? factory)
    {
        uint count = s_simples.Count();

        IniFileReader ini = new();
        if (ini.Open(fileName))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Simple"))
                {
                    LoadSimple(ini, redefine, factory);
                }
                else if (ini.IsHeader("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
            }
        }
        return (int)(s_simples.Count() - count);
    }

    public static Archetype.Root? GetSimple(ArchetypeId id)
    {
        return s_simples.Get(id);
    }

    public static ArchetypeId GetSimpleId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static Archetype.Root? GetSimpleByName(in IdString nickname)
    {
        return s_simples.Get(nickname);
    }

    public static void EnumerateSimples(Archetype.IArchetypeEnumerator enumerator)
    {
        s_simples.Enumerate(enumerator);
    }

    public static int LoadShips(string fileName, bool redefine, Archetype.IClientObjectFactory? factory)
    {
        int count = s_ships.Map.Count;

        IniFileReader ini = new();
        if (ini.Open(fileName))
        {
            Archetype.Ship? ship = null;
            SubObjectIds.CollisionGroupIdMaker groupIds = new();

            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Ship"))
                {
                    Archetype.IClientObject? clientObject = null;
                    if (factory != null)
                    {
                        factory.Create(ClassType.Ship, ref clientObject);
                    }

                    ship = new Archetype.Ship(clientObject);
                    groupIds.Reset();

                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("inherit"))
                        {
                            IdString id = ini.GetValueString();
                            Archetype.Ship? @base = GetShip(new ArchetypeId(id.Id));
                            if (@base != null)
                            {
                                IdString nickname = ship.Nickname;
                                if (clientObject != null)
                                {
                                    clientObject.AddReference();
                                    clientObject.Copy(@base.ClientObject);
                                }
                                Archetype.Ship copy = @base.Clone();
                                ship.CopyFrom(copy);
                                copy.Delete();
                                if (ship.ClientObject != null)
                                {
                                    ship.ClientObject.Release();
                                }
                                ship.ClientObject = clientObject;
                                ship.Nickname = nickname;
                                for (Archetype.CollisionGroup? group = ship.CollisionGroups; group != null; group = group.Next)
                                {
                                    groupIds.CreateGroupId();
                                }
                            }
                            else
                            {
                                GameLog.Warning($"'inherit' failed. couldn't find {id.GetString()}");
                            }
                        }
                        else
                        {
                            ship.Read(ini);
                        }
                    }

                    if (!AddArchetype(s_ships, ship, "Ship"))
                    {
                        if (ship.Nickname.Id == 0)
                        {
                        }
                        else if (redefine)
                        {
                            s_ships.Require(ship.Nickname).Redefine(ship);
                        }
                        else
                        {
                            GameLog.Warning($"[Ship] nickname = {ship.Nickname.GetString()} value is not unique. Aborted second version.");
                        }
                        ship.Delete();
                        ship = null;
                    }
                }
                else if (ini.IsHeader("CollisionGroup"))
                {
                    if (ship != null)
                    {
                        ushort id = groupIds.CreateGroupId();
                        if (id != SubObjectIds.None)
                        {
                            ReadCollisionGroup(ini, ship, id);
                        }
                        else
                        {
                            GameLog.Warning($"[Ship] nickname = {ship.Nickname.GetString()}: Exceeds maximum collision group");
                        }
                    }
                }
                else if (ini.IsHeader("LOD"))
                {
                    if (ship != null && ship.ClientObject != null)
                    {
                        ship.ClientObject.ReadLod(ini);
                    }
                }
                else if (ini.IsHeader("Simple"))
                {
                    LoadSimple(ini, redefine, factory);
                }
                else if (ini.IsHeader("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
            }
        }
        return s_ships.Map.Count - count;
    }

    public static Archetype.Ship? GetShip(ArchetypeId id)
    {
        return s_ships.Get(id);
    }

    public static Archetype.Ship RequireShip(ArchetypeId id)
    {
        return GetShip(id) ?? throw new global::System.InvalidOperationException("There is no such ship archetype.");
    }

    public static Archetype.Ship? GetShipByName(in IdString nickname)
    {
        return s_ships.Get(nickname);
    }

    public static ArchetypeId GetShipId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static void EnumerateShips(Archetype.IArchetypeEnumerator enumerator)
    {
        s_ships.Enumerate(enumerator);
    }

    public static int LoadSolar(string fileName, bool redefine, Archetype.IClientObjectFactory? factory)
    {
        int count = s_solars.Map.Count;

        IniFileReader ini = new();
        if (ini.Open(fileName))
        {
            Archetype.Solar? solar = null;
            SubObjectIds.CollisionGroupIdMaker groupIds = new();

            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Solar"))
                {
                    Archetype.IClientObject? clientObject = null;
                    if (factory != null)
                    {
                        factory.Create(ClassType.Solar, ref clientObject);
                    }

                    solar = new Archetype.Solar(clientObject);
                    groupIds.Reset();

                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("inherit"))
                        {
                            IdString id = ini.GetValueString();
                            Archetype.Solar? @base = GetSolarByName(id);
                            if (@base != null)
                            {
                                IdString nickname = solar.Nickname;
                                if (clientObject != null)
                                {
                                    clientObject.AddReference();
                                    if (@base.ClientObject != null)
                                    {
                                        clientObject.Copy(@base.ClientObject);
                                    }
                                }
                                Archetype.Solar copy = @base.Clone();
                                solar.CopyFrom(copy);
                                copy.Delete();
                                if (solar.ClientObject != null)
                                {
                                    solar.ClientObject.Release();
                                }
                                solar.ClientObject = clientObject;
                                solar.Nickname = nickname;
                                for (Archetype.CollisionGroup? group = solar.CollisionGroups; group != null; group = group.Next)
                                {
                                    groupIds.CreateGroupId();
                                }
                            }
                        }
                        else
                        {
                            solar.Read(ini);
                        }
                    }

                    if (!AddArchetype(s_solars, solar, "Solar"))
                    {
                        if (solar.Nickname.Id != 0)
                        {
                            s_solars.Require(solar.Nickname).Redefine(solar);
                        }
                        solar.Delete();
                        solar = null;
                    }
                }
                else if (ini.IsHeader("CollisionGroup"))
                {
                    if (solar != null)
                    {
                        ushort id = groupIds.CreateGroupId();
                        if (id != SubObjectIds.None)
                        {
                            ReadCollisionGroup(ini, solar, id);
                        }
                        else
                        {
                            GameLog.Warning($"[Solar] nickname = {solar.Nickname.GetString()}: Exceeds maximum collision group");
                        }
                    }
                    else
                    {
                        GameLog.Error("Attempt to load a solar group into a solar that wasn't loaded.");
                    }
                }
                else if (ini.IsHeader("Explosion"))
                {
                    LoadExplosion(ini, redefine);
                }
                else if (ini.IsHeader("LOD") && solar != null)
                {
                    if (solar.ClientObject != null)
                    {
                        solar.ClientObject.ReadLod(ini);
                    }
                }
            }
        }
        return s_solars.Map.Count - count;
    }

    public static Archetype.Solar? GetSolar(ArchetypeId id)
    {
        return s_solars.Get(id);
    }

    public static Archetype.Solar RequireSolar(ArchetypeId id)
    {
        return GetSolar(id) ?? throw new InvalidOperationException("There is no such solar archetype.");
    }

    public static Archetype.Solar? GetSolarByName(in IdString nickname)
    {
        return s_solars.Get(nickname);
    }

    public static ArchetypeId GetSolarId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static void EnumerateSolars(Archetype.IArchetypeEnumerator enumerator)
    {
        s_solars.Enumerate(enumerator);
    }

    public static int LoadEquipment(string fileName, bool redefine, Archetype.IClientObjectFactory? factory)
    {
        int count = s_equipment.Map.Count + s_motors.Map.Count;

        IniFileReader ini = new();
        if (ini.Open(fileName))
        {
            Archetype.Equipment? current = null;

            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Motor"))
                {
                    current = null;

                    Archetype.MotorData motor = new Archetype.MotorData();
                    while (ini.ReadValue())
                    {
                        motor.Read(ini);
                    }
                    if (!s_motors.Add(motor, motor.Nickname, "Motor"))
                    {
                        if (motor.Nickname.Id != 0)
                        {
                            s_motors.Require(motor.Nickname).Redefine(motor);
                        }
                    }
                    continue;
                }
                if (ini.IsHeader("Explosion"))
                {
                    current = null;
                    LoadExplosion(ini, redefine);
                    continue;
                }

                EquipmentSection? section = null;
                foreach (EquipmentSection entry in s_equipmentSections)
                {
                    if (ini.IsHeader(entry.Header))
                    {
                        section = entry;
                        break;
                    }
                }

                if (section == null)
                {
                    if (ini.IsHeader("LOD") && current != null && current.ClientObject != null)
                    {
                        current.ClientObject.ReadLod(ini);
                    }
                    continue;
                }

                Archetype.IClientObject? clientObject = null;
                if (factory != null)
                {
                    factory.Create(section.Type, ref clientObject);
                }

                Archetype.Equipment equipment = section.Create(clientObject);
                while (ini.ReadValue())
                {
                    equipment.Read(ini);
                }

                if (AddArchetype(s_equipment, equipment, "Equipment"))
                {
                    current = equipment;
                }
                else
                {
                    if (redefine && equipment.Nickname.Id != 0)
                    {
                        s_equipment.Require(equipment.Nickname).Redefine(equipment);
                    }
                    equipment.Delete();
                    current = null;
                }
            }
        }

        Munition.LoadBeamArchetype();
        return s_equipment.Map.Count + s_motors.Map.Count - count;
    }

    public static Archetype.Equipment? GetEquipment(ArchetypeId id)
    {
        return s_equipment.Get(id);
    }

    public static Archetype.Equipment RequireEquipment(ArchetypeId id)
    {
        return GetEquipment(id) ?? throw new global::System.InvalidOperationException("There is no such equipment archetype.");
    }

    public static Archetype.Equipment? GetEquipmentByName(in IdString nickname)
    {
        return s_equipment.Get(nickname);
    }

    public static ArchetypeId GetEquipmentId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static void EnumerateEquipment(Archetype.IArchetypeEnumerator enumerator)
    {
        s_equipment.Enumerate(enumerator);
    }

    public static Archetype.MotorData? GetMotor(ArchetypeId id)
    {
        return s_motors.Get(id);
    }

    public static int LoadAsteroids(string fileName, Archetype.IClientObjectFactory? factory)
    {
        int asteroidCount = s_asteroids.Map.Count;
        int dynamicCount = s_dynamicAsteroids.Map.Count;

        IniFileReader ini = new();
        if (ini.Open(fileName))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Asteroid") || ini.IsHeader("AsteroidMine"))
                {
                    Archetype.IClientObject? clientObject = null;
                    if (factory != null)
                    {
                        factory.Create(ClassType.Asteroid, ref clientObject);
                    }

                    Archetype.Asteroid asteroid = new Archetype.Asteroid(clientObject);
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("inherit"))
                        {
                            IdString id = ini.GetValueString();
                            Archetype.Asteroid? @base = GetAsteroid(new ArchetypeId(id.Id));
                            if (@base != null)
                            {
                                IdString nickname = asteroid.Nickname;
                                if (clientObject != null)
                                {
                                    clientObject.AddReference();
                                    clientObject.Copy(@base.ClientObject);
                                }
                                Archetype.Asteroid copy = @base.Clone();
                                asteroid.CopyFrom(copy);
                                copy.Delete();
                                if (asteroid.ClientObject != null)
                                {
                                    asteroid.ClientObject.Release();
                                }
                                asteroid.ClientObject = clientObject;
                                asteroid.Nickname = nickname;
                            }
                            else
                            {
                                GameLog.Warning($"'inherit' failed. couldn't find {id.GetString()}");
                            }
                        }
                        else
                        {
                            asteroid.Read(ini);
                        }
                    }
                    if (!AddArchetype(s_asteroids, asteroid, "Asteroid"))
                    {
                        asteroid.Delete();
                    }
                }
                else if (ini.IsHeader("DynamicAsteroid"))
                {
                    Archetype.IClientObject? clientObject = null;
                    if (factory != null)
                    {
                        factory.Create(ClassType.DynamicAsteroid, ref clientObject);
                    }

                    Archetype.DynamicAsteroid dynamicAsteroid = new Archetype.DynamicAsteroid(clientObject);
                    while (ini.ReadValue())
                    {
                        dynamicAsteroid.Read(ini);
                    }
                    if (!AddArchetype(s_dynamicAsteroids, dynamicAsteroid, "DynamicAsteroid"))
                    {
                        dynamicAsteroid.Delete();
                    }
                }
            }
        }
        return s_asteroids.Map.Count - asteroidCount + s_dynamicAsteroids.Map.Count - dynamicCount;
    }

    public static Archetype.Asteroid? GetAsteroid(ArchetypeId id)
    {
        return s_asteroids.Get(id);
    }

    public static Archetype.Asteroid? GetAsteroidByName(in IdString nickname)
    {
        return s_asteroids.Get(nickname);
    }

    public static ArchetypeId GetAsteroidId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static Archetype.DynamicAsteroid? GetDynamicAsteroid(ArchetypeId id)
    {
        return s_dynamicAsteroids.Get(id);
    }

    public static ArchetypeId GetDynamicAsteroidId(in IdString nickname)
    {
        return new ArchetypeId(nickname.Id);
    }

    public static void EnumerateAsteroids(Archetype.IArchetypeEnumerator enumerator)
    {
        s_asteroids.Enumerate(enumerator);
    }

    public static void EnumerateDynamicAsteroids(Archetype.IArchetypeEnumerator enumerator)
    {
        s_dynamicAsteroids.Enumerate(enumerator);
    }

    public static void Free()
    {
        FreeArchetypes(s_solars, (solar, count) =>
        {
            GameLog.Warning($"Solar archetype {solar.Nickname.GetString()} has {count} dangling references.");
        });
        FreeArchetypes(s_ships, (ship, count) =>
        {
            GameLog.Warning($"Ship archetype {ship.Nickname.GetString()} has {count} dangling references.");
        });
        FreeArchetypes(s_equipment, (equipment, count) =>
        {
            GameLog.Warning($"Equipment archetype {equipment.Nickname.GetString()} has {count} dangling references.");
        });

        s_motors.Map.Clear();

        Munition.FreeBeamArchetype();

        FreeArchetypes(s_simples, (simple, count) =>
        {
            GameLog.Warning($"Simple archetype {simple.Nickname.GetString()} has {count} dangling references.");
        });
        FreeArchetypes(s_asteroids, (asteroid, count) =>
        {
            GameLog.Warning($"Asteroid archetype {asteroid.Nickname.GetString()} has {count} dangling references.");
        });
        FreeArchetypes(s_dynamicAsteroids, (dynamicAsteroid, count) =>
        {
            GameLog.Warning($"Dynamic asteroid archetype {dynamicAsteroid.Nickname.GetString()} has {count} dangling references.");
        });
    }

    internal static SortedDictionary<uint, Archetype.Explosion> s_explosions = [];

    public static SortedDictionary<uint, Archetype.Explosion> CensusExplosions()
    {
        return Archetype.s_explosions;
    }

    public static Archetype.Explosion? GetExplosion(in IdString id)
    {
        return s_explosions.GetValueOrDefault(id.Id);
    }

    public static void LoadExplosion(IniFileReader ini, bool reset)
    {
        Explosion? explosion = null;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                if (explosion == null)
                {
                    IdString id = new IdString(ini.GetValueString());
                    if (!s_explosions.TryGetValue(id.Id, out explosion))
                    {
                        explosion = new Explosion(id);
                        s_explosions.Add(id.Id, explosion);
                    }
                    else if (reset)
                    {
                        explosion.Reset();
                        explosion.Id = id;
                    }
                }
            }
            else if (explosion != null)
            {
                explosion.Read(ini);
            }
        }
    }

    public static void FreeExplosions()
    {
        s_explosions.Clear();
    }
}
