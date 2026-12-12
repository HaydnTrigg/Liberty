using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public abstract class EquippedObject : SimpleObject
{
    public new class CreateParameters : SimpleObject.CreateParameters
    {
        public CreateParameters()
        {
            Base = 0;
            Vibe = -1;
            VoiceId = 0;
        }

        public uint Base;
        public int Vibe;
        public Costume Costume = new();
        public uint VoiceId;
        public EquipmentItemVector Equipment = new();
        public List<CollisionGroupState> CollisionGroups = new();
    }

    public bool IsCloaked()
    {
        return CloakPercentage >= 1.0f;
    }

    public float GetCloakPercentage()
    {
        return CloakPercentage;
    }

    public override bool IsTargetable()
    {
        return Targetable && !IsCloaked();
    }

    public class DockAnimation
    {
        public DockAnimation()
        {
            Active = false;
            Index = -1;
            Time = 0.0f;
        }

        public bool Active;
        public int Index;
        public float Time;
    }

    public struct BehaviorId
    {
        public BehaviorId()
        {
            Id = -1;
        }

        public BehaviorId(int value)
        {
            Id = value;
        }

        public readonly int ToInt()
        {
            return Id;
        }

        public int Id;
    }

    public Archetype.EquippedObject? EquippedArchetype()
    {
        return (Archetype.EquippedObject?)archetype;
    }

    public bool IsBase()
    {
        return Base != 0;
    }

    public uint GetBase()
    {
        return Base;
    }

    public ref readonly uint GetDockTarget()
    {
        return ref DockTarget;
    }

    public float GetPower()
    {
        return Power;
    }

    public void SetPower(float value)
    {
        Power = value;
    }

    public float GetMaxPower()
    {
        return MaxPower;
    }

    public float GetPowerRatio()
    {
        if (MaxPower <= 0.0f)
        {
            return 0.0f;
        }
        return Power / MaxPower;
    }

    public int GetVibe()
    {
        return Vibe;
    }

    public new static EquippedObject? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.EquippedObjectMask) == GameObject.Class.EquippedObjectMask ? (EquippedObject)@object : null;
    }

    public new static EquippedObject? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public EquipManager EquipManager = new();
    public int Vibe;
    public Costume CommCostume = new();
    public uint VoiceId;
    public float CloakPercentage;
    public CollisionGroupManager CollisionGroupManager = new();
    public bool Recovers;
    public uint Base;
    public uint DockTarget;
    public INotify? Notifier;
    public bool ExplosionSphereValid;
    public float ExplosionRadius;
    public Vector ExplosionCenter;
    public List<EquippedObject.DockAnimation> DockAnimations = [];
    public ControlExclusion ControlExclusion;
    public BehaviorManager? BehaviorManager;
    public float Power;
    public float MaxPower;
    public EquippedObject.BehaviorId OwnBehavior = new();

    protected EquippedObject(GameObject.Class objectClass = GameObject.Class.EquippedObjectMask) : base(objectClass)
    {
        Vibe = -1;
        VoiceId = 0;
        CloakPercentage = 0.0f;
        Recovers = false;
        Base = 0;
        DockTarget = 0;
        Notifier = null;
        ExplosionSphereValid = false;
        ExplosionRadius = 0.0f;
        ExplosionCenter = new Vector(0.0f, 0.0f, 0.0f);
        ControlExclusion = ControlExclusion.None;
        BehaviorManager = null;
        Power = 0.0f;
        MaxPower = 0.0f;

        EquipManager.Initialize(this);
        CollisionGroupManager.Initialize(this);
    }

    protected override void Destruct()
    {
        PhysicsSystem.SetCollisionState(this, false);

        EquipTraverser traverser = new();
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            equip.DisableController();
        }
        BehaviorManager?.Delete();
        BehaviorManager = null;
        EquipManager.Clear();
        CollisionGroupManager.Clear();

        CollisionGroupManager.Delete();
        EquipManager.Delete();
        base.Destruct();
    }

    public virtual void Connect(INotify? notify)
    {
        Notifier = notify;
    }

    public virtual void Disconnect()
    {
        Notifier = null;
    }

    public virtual void Notify(INotify.Event @event, object? data)
    {
        if (Notifier != null)
        {
            Notifier.Notify(@event, data);
        }
    }

    protected virtual void Initialize(EquippedObject.CreateParameters parameters)
    {
        base.Initialize(parameters);
        Vibe = parameters.Vibe;
        CommCostume = parameters.Costume;
        VoiceId = parameters.VoiceId;
        LoadCollisionGroups(parameters.CollisionGroups);
        LoadEquipAndCargo(parameters.Equipment, true);
        if (EquipManager.FindFirst(EquipType.ShieldGenerator) != null)
        {
            LinkShields();
        }

        MaxPower = 0.0f;
        EquipTraverser traverser = new(EquipType.Power);
        PowerEquip? plant;
        while ((plant = (PowerEquip?)EquipManager.Traverse(traverser)) != null)
        {
            MaxPower += plant.GetCapacity();
        }
        Power = MaxPower;
    }

    public void LoadCollisionGroups(List<CollisionGroupState> groups)
    {
        foreach (ref var state in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
        {
            Archetype.CollisionGroup? archetypeGroup = EquippedArchetype().GetGroupById(state.Id);
            CollisionGroupInstance group = new(archetypeGroup, this);
            group.SetRelativeHealth(state.Health);
            if (state.Health == 0.0)
            {
                group.Kill(DamageEntry.SubObjectFate.Disappear);
            }
            CollisionGroupManager.AddGroup(group);
        }
        CollisionGroupManager.DestroyDeadGroups();
    }

    public void GetCollisionGroupStates(List<CollisionGroupState> groups)
    {
        CollisionGroupTraverser traverser = new();
        CollisionGroupInstance? group;
        while ((group = CollisionGroupManager.Traverse(traverser)) != null)
        {
            CollisionGroupState state = default;
            group.GetCollisionGroupState(ref state);
            groups.Add(state);
        }
    }

    public bool IsDamagedObjectAttached(in CacheString hardpoint)
    {
        return DamagedHardpoints.Contains(hardpoint.Value);
    }

    public void AttachingDamagedObject(in CacheString hardpoint)
    {
        DamagedHardpoints.Add(hardpoint.Value);
    }

    public virtual void LoadEquipAndCargo(EquipmentItemVector equipment, bool clear)
    {
        if (clear)
        {
            ClearEquipAndCargo();
        }
        foreach (var item in equipment.Equip)
        {
            AddItem(item);
        }
    }

    public virtual void ClearEquipAndCargo()
    {
        EquipManager.Clear();
    }

    public virtual bool AddItem(EquipmentItem item)
    {
        if (item.IsEquipped())
        {
            return AddEquippedItem(item);
        }
        return AddCargoItem(item);
    }

    protected bool AddEquippedItem(EquipmentItem item)
    {
        Archetype.Equipment? equipmentArchetype = Archetype.GetEquipment(item.GetArchetypeId());
        if (equipmentArchetype == null)
        {
            GameLog.Warning($"Object({GetArchetype().Nickname.GetString()}) missing equipment archetype({item.GetArchetypeId():X})");
            return false;
        }
        Equip? equip = AllocEquip(item.GetId(), equipmentArchetype, item.GetTemporary());
        if (equip == null)
        {
            return false;
        }
        equip.SetHitPoints(item.GetStatus() * equipmentArchetype.HitPoints);
        if (!item.IsInternal())
        {
            ExternalEquip? external = ExternalEquip.Cast(equip);
            if (external != null)
            {
                external.Connect(item.GetHardpoint().GetString());
            }
            else
            {
                GameLog.Warning($"Object({GetArchetype().Nickname.GetString()}) tried to connect internal type({equipmentArchetype.Nickname.GetString()}) to hardpoint({item.GetHardpoint().GetString()}). Ignorable.");
            }
        }
        EquipManager.AddNewEquipment(equip);
        return true;
    }

    protected bool AddCargoItem(EquipmentItem item)
    {
        Archetype.Equipment? equipmentArchetype = Archetype.GetEquipment(item.GetArchetypeId());
        if (equipmentArchetype == null)
        {
            GameLog.Warning($"Object({GetArchetype().Nickname.GetString()}) missing equipment archetype({item.GetArchetypeId():X})");
            return false;
        }
        CargoEquip cargo = new(this, item.GetId(), equipmentArchetype, item.GetTemporary());
        cargo.Initialize(item.GetStatus(), (uint)item.GetCount(), item.GetHardpoint());
        EquipManager.AddNewEquipment(cargo);
        return true;
    }

    public void SyncCargo(EquipmentItemList list)
    {
        EquipTraverser traverser = new(EquipType.Cargo);
        CargoEquip? cargo;
        while ((cargo = (CargoEquip?)EquipManager.Traverse(traverser)) != null)
        {
            EquipmentItem? item = list.FindEquipmentItem(cargo.GetId());
            if (item != null)
            {
                cargo.SetCount((uint)item.GetCount());
                cargo.SetHitPoints(item.GetStatus() * cargo.GetMaxHitPoints());
            }
            else
            {
                cargo.SetCount(0);
            }
        }
        foreach (var item in list.Equip)
        {
            if (!item.IsEquipped() && EquipManager.FindById(item.GetId()) == null)
            {
                AddCargoItem(item);
            }
        }
    }

    protected virtual Equip? AllocEquip(ushort id, Archetype.Equipment? equipmentArchetype, bool temporary)
    {
        switch (equipmentArchetype.GetClassType())
        {
            case Archetype.ClassType.Light:
                return new LightEquip(this, id, (Archetype.Light?)equipmentArchetype, temporary);
            case Archetype.ClassType.AttachedFxEquip:
                return new AttachedFxEquip(this, id, (Archetype.AttachedFxEquip?)equipmentArchetype, temporary);
            case Archetype.ClassType.InternalFxEquip:
                return new InternalFxEquip(this, id, (Archetype.InternalFxEquip?)equipmentArchetype, temporary);
            case Archetype.ClassType.Gun:
                return new GunEquip(this, id, (Archetype.Gun?)equipmentArchetype, temporary);
            case Archetype.ClassType.MineDropper:
                return new MineDropperEquip(this, id, (Archetype.MineDropper?)equipmentArchetype, temporary);
            case Archetype.ClassType.CounterMeasureDropper:
                return new CounterMeasureDropperEquip(this, id, (Archetype.CounterMeasureDropper?)equipmentArchetype, temporary);
            case Archetype.ClassType.ShieldGenerator:
                return new ShieldGeneratorEquip(this, id, (Archetype.ShieldGenerator?)equipmentArchetype, temporary);
            case Archetype.ClassType.CargoPod:
                return new CargoPodEquip(this, id, (Archetype.CargoPod?)equipmentArchetype, temporary);
            case Archetype.ClassType.Power:
                return new PowerEquip(this, id, (Archetype.Power?)equipmentArchetype, temporary);
            case Archetype.ClassType.Scanner:
                return new ScannerEquip(this, id, (Archetype.Scanner?)equipmentArchetype, temporary);
            case Archetype.ClassType.RepairDroid:
                return new RepairDroidEquip(this, id, (Archetype.RepairDroid?)equipmentArchetype, temporary);
            case Archetype.ClassType.CloakingDevice:
                return new CloakingDeviceEquip(this, id, (Archetype.CloakingDevice?)equipmentArchetype, temporary);
            case Archetype.ClassType.Armor:
                return new ArmorEquip(this, id, (Archetype.Armor?)equipmentArchetype, temporary);
            default:
                GameLog.Warning($"AllocEquip: Archetype[{equipmentArchetype.Nickname.GetString()}] not supported/equippable!");
                return null;
        }
    }

    public virtual void GetEquipmentItems(EquipmentItemVector list)
    {
        EquipmentItem item = new();
        EquipTraverser traverser = new();
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            if (equip.GetEquipmentItem(item))
            {
                list.Equip.Add(item.Clone());
            }
        }
    }

    public override void Connect(SpaceObjectDatabase? database)
    {
        base.Connect(database);
        if (BehaviorManager != null)
        {
            BehaviorManager.Connect(ObjectDatabase);
        }
    }

    public override void Disconnect(SpaceObjectDatabase? database)
    {
        if (ObjectDatabase == null || ObjectDatabase != database)
        {
            return;
        }
        if (BehaviorManager != null)
        {
            BehaviorManager.Connect(null);
        }
        base.Disconnect(database);

        ScannerEquip? scanner = (ScannerEquip?)EquipManager.FindFirst(EquipType.Scanner);
        if (scanner != null)
        {
            scanner.ScanList.Reset();
            scanner.ScannedCargo.Clear();
        }
    }

    public override void EnableControllers()
    {
        EquipTraverser traverser = new();
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            equip.EnableController();
        }
    }

    public override void DisableControllers()
    {
        EquipTraverser traverser = new();
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            equip.DisableController();
        }
    }

    public virtual void Disconnect(SpaceObject? @object)
    {
        if (BehaviorManager != null && BehaviorManager.Owner.Get() == @object)
        {
            BehaviorManager.Delete();
            BehaviorManager = null;
        }
    }

    public override uint GetName()
    {
        FormattedText name = new();
        FormattedText secondName = new();
        string? text = null;
        Reputation.Vibe.GetName(Vibe, name, secondName, ref text);
        return name.StringId;
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        base.Update(delta, flags);

        bool dead = Recovers && GetRelativeHealth() <= 0.0;
        EquipTraverser traverser = new(~EquipType.Passive);
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            equip.Update(delta, flags);
        }
        if (BehaviorManager != null && !dead && (flags & UpdateFlags.NoBehavior) == 0 && (ControlExclusion & ControlExclusion.Behavior) == 0)
        {
            BehaviorManager.Update(delta);
        }
        UpdateDockingAnimations();
        return 0;
    }

    public void AttitudeTowardsSymmetrical(ref float attitude, EquippedObject? other, ref float otherAttitude)
    {
        if (Reputation.Vibe.AttitudeTowardsSymmetrical(Vibe, other.Vibe, ref attitude, ref otherAttitude) != 0)
        {
            attitude = 0.0f;
            otherAttitude = 0.0f;
        }
    }

    public float AttitudeTowards(EquippedObject? other)
    {
        float attitude = default;
        if (Reputation.Vibe.AttitudeTowards(Vibe, other.Vibe, ref attitude) != 0)
        {
            return 0.0f;
        }
        return attitude;
    }

    public void GetLaunchPoint(ref Vector position, ref Matrix3 orientation, int dock)
    {
        if (dock != -1 && (uint)dock < (uint)EquippedArchetype().DockInfo.Count)
        {
            Hierarchy.HardpointPosition(GetIndex(), EquippedArchetype().DockInfo[dock].Hardpoint.GetString(), ref position, ref orientation);
            Matrix3 rotation = new(new Quaternion(orientation.GetJ(), MathConstants.Pi));
            orientation = rotation * orientation;
            return;
        }
        position = GetPosition();
        orientation = GetOrientation();
        orientation.YRotateLeft(MathConstants.Pi);
    }

    private void UpdateDockingAnimations()
    {
        foreach (var animation in DockAnimations)
        {
            if (animation.Index == -1)
            {
                continue;
            }
            float time = EngineHost.Animation.GetCurrentTime(animation.Index);
            float duration = EngineHost.Animation.GetDuration(animation.Index);
            if (animation.Active)
            {
                if (time < duration)
                {
                    if (time == 0.0f)
                    {
                        bool opening = true;
                        Notify(INotify.Event.DockAnimation, opening);
                        EngineHost.Animation.ScriptStart(animation.Index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward,
                            global::Liberty.Engine.Scene.Animation.AnimationTime.Begin, 1.0f, 0.0f, 1.0f, 1.0f, null);
                        AnimationDatabase.Add(animation.Index);
                    }
                    else if (time <= animation.Time)
                    {
                        EngineHost.Animation.ScriptStart(animation.Index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward,
                            global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                    }
                }
            }
            else if (time > 0.0f)
            {
                if (time >= duration)
                {
                    bool opening = false;
                    Notify(INotify.Event.DockAnimation, opening);
                    EngineHost.Animation.ScriptStart(animation.Index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards,
                        global::Liberty.Engine.Scene.Animation.AnimationTime.End, 1.0f, 0.0f, 1.0f, 1.0f, null);
                    AnimationDatabase.Add(animation.Index);
                }
                else if (time >= animation.Time)
                {
                    EngineHost.Animation.ScriptStart(animation.Index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards,
                        global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                }
            }
            animation.Time = time;
        }
    }

    public virtual void FlushAnimations()
    {
        foreach (var animation in DockAnimations)
        {
            if (animation.Index != -1)
            {
                AnimationDatabase.Remove(animation.Index);
                EngineHost.Animation.ReleaseScriptInstance(animation.Index);
            }
        }
        DockAnimations.Clear();
    }

    protected void InitializeDockingPoints(uint target)
    {
        DockTarget = target;
        List<Archetype.DockHardpointInfo> docks = EquippedArchetype().DockInfo;
        foreach (var dock in docks)
        {
            DockAnimation animation = new();
            if (dock.Animation.GetString().Length != 0)
            {
                animation.Index = EngineHost.Animation.CreateScriptInstance(EquippedArchetype().GetScriptSet(), GetIndex(), dock.Animation.GetString());
                if (animation.Index == -1)
                {
                    GameLog.Error($"failed to find animation ({dock.Animation.GetString()}) in object ({archetype.Nickname.GetString()})");
                }
            }
            else
            {
                animation.Index = -1;
            }
            DockAnimations.Add(animation);
        }
    }

    public virtual ActivateResult Activate(bool activate, uint index)
    {
        if (index == unchecked((uint)-1) || index >= (uint)DockAnimations.Count)
        {
            return ActivateResult.NoDockingPoint;
        }
        DockAnimation animation = DockAnimations[(int)index];
        bool changed = activate != animation.Active;
        animation.Active = activate;
        return changed ? ActivateResult.Changed : ActivateResult.Unchanged;
    }

    public virtual bool GetActivateState(List<bool> states)
    {
        bool any = false;
        foreach (var animation in DockAnimations)
        {
            states.Add(animation.Active);
            if (animation.Active)
            {
                any = true;
            }
        }
        return any;
    }

    public virtual bool GetSubObjectVelocity(ushort subObjectId, ref Vector velocity)
    {
        velocity = GetVelocity();
        Vector own = default;
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            ExternalEquip? external = ExternalEquip.Cast(EquipManager.FindById(subObjectId));
            if (external != null && external.GetVelocity(ref own))
            {
                velocity = own;
                return true;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null && group.GetVelocity(ref own))
            {
                velocity = own;
                return true;
            }
        }
        return false;
    }

    public virtual bool GetSubObjectCenterOfMass(ushort subObjectId, ref Vector center)
    {
        Vector own = default;
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            ExternalEquip? external = ExternalEquip.Cast(EquipManager.FindById(subObjectId));
            if (external != null && external.GetCenterOfMass(ref own))
            {
                center = own;
                return true;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null && group.GetCenterOfMass(ref own))
            {
                center = own;
                return true;
            }
        }
        return false;
    }

    public virtual float GetTotalMaxHitPoints()
    {
        float total = GetMaxHitPoints();
        EquipTraverser equipTraverser = new(HealthEquipTypes);
        Equip? equip;
        while ((equip = EquipManager.Traverse(equipTraverser)) != null)
        {
            total += equip.GetMaxHitPoints();
        }
        CollisionGroupTraverser groupTraverser = new();
        CollisionGroupInstance? group;
        while ((group = CollisionGroupManager.Traverse(groupTraverser)) != null)
        {
            if (!group.IsDead())
            {
                total += group.GetMaxHitPoints();
            }
        }
        return total;
    }

    public virtual bool GetSubObjectHitPoints(ushort subObjectId, ref float hitPoints)
    {
        hitPoints = 0.0f;
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            Equip? equip = EquipManager.FindById(subObjectId);
            if (equip != null)
            {
                hitPoints = equip.GetHitPoints();
                return true;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null)
            {
                hitPoints = group.GetHitPoints();
                return true;
            }
        }
        return false;
    }

    public virtual void SetSubObjectHitPoints(ushort subObjectId, float hitPoints)
    {
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            Equip? equip = EquipManager.FindById(subObjectId);
            if (equip != null)
            {
                equip.SetHitPoints(hitPoints);
                return;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null)
            {
                group.SetHitPoints(hitPoints);
                return;
            }
        }
    }

    public virtual void GetSubObjectMaxHitPoints(ushort subObjectId, ref float hitPoints)
    {
        hitPoints = 0.0f;
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            Equip? equip = EquipManager.FindById(subObjectId);
            if (equip != null)
            {
                hitPoints = equip.GetMaxHitPoints();
                return;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null)
            {
                hitPoints = group.GetMaxHitPoints();
                return;
            }
        }
    }

    public virtual bool GetSubObjectRelativeHealth(ushort subObjectId, ref float health)
    {
        health = 0.0f;
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            Equip? equip = EquipManager.FindById(subObjectId);
            if (equip != null)
            {
                health = equip.GetRelativeHealth();
                return true;
            }
        }
        else if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            if (group != null)
            {
                health = group.GetRelativeHealth();
                return true;
            }
        }
        else if (subObjectId == SubObjectIds.Root)
        {
            health = GetRelativeHealth();
            return true;
        }
        return false;
    }

    public virtual ushort InstanceToSubObjectId(int instance)
    {
        if (instance == GetIndex())
        {
            return SubObjectIds.Root;
        }
        ushort id = EquipManager.InstanceToSubObjectId(instance);
        if (id == SubObjectIds.None)
        {
            id = CollisionGroupManager.InstanceToSubObjectId(instance);
            if (id == SubObjectIds.None)
            {
                id = SubObjectIds.Root;
            }
        }
        return id;
    }

    public virtual int SubObjectIdToInstance(ushort subObjectId)
    {
        if (SubObjectIds.IsEquipmentId(subObjectId))
        {
            Equip? equip = EquipManager.FindById(subObjectId);
            if (equip == null)
            {
                return -1;
            }
            AttachedEquip? attached = AttachedEquip.Cast(equip);
            if (attached == null)
            {
                GameLog.Warning("Tried to get inst for non-attached equipment.");
                return -1;
            }
            return attached.GetRootIndex();
        }
        if (SubObjectIds.IsCollisionGroupId(subObjectId))
        {
            CollisionGroupInstance? group = CollisionGroupManager.FindById(subObjectId);
            return group != null ? group.GetRootIndex() : -1;
        }
        if (subObjectId == SubObjectIds.Root)
        {
            return GetIndex();
        }
        return -1;
    }

    public virtual void DestroySubObjects(DamageList damage, bool explode)
    {
        DestroyEquipment(damage, explode);
        CollisionGroupManager.DestroyGroups(damage);
    }

    private void DestroyEquipment(DamageList damage, bool explode)
    {
        foreach (DamageEntry entry in damage.DamageEntries)
        {
            if (entry.Fate == DamageEntry.SubObjectFate.Alive)
            {
                continue;
            }
            if (SubObjectIds.IsEquipmentId(entry.SubObjectId))
            {
                Equip? equip = EquipManager.FindById(entry.SubObjectId);
                if (equip == null)
                {
                    continue;
                }
                if (damage.GetCause() == DamageCause.Decay)
                {
                    object id = (long)entry.SubObjectId;
                    Notify(equip.GetType() == EquipType.Cargo ? INotify.Event.CargoDecayed : INotify.Event.EquipDecayed, id);
                }
                AttachedEquip? attached = AttachedEquip.Cast(equip);
                if (attached != null)
                {
                    if (entry.Fate == DamageEntry.SubObjectFate.Debris && !explode)
                    {
                        attached.SetFate(DamageEntry.SubObjectFate.Disappear);
                    }
                    else
                    {
                        attached.SetFate(entry.Fate);
                    }
                }
                equip.Destroy();
            }
            else if (SubObjectIds.IsCollisionGroupId(entry.SubObjectId))
            {
                EquipTraverser traverser = new();
                Equip? equip;
                while ((equip = EquipManager.Traverse(traverser)) != null)
                {
                    equip.NotifyCollisionGroupDestroyed(entry.SubObjectId);
                }
            }
        }
    }

    protected virtual void LinkShields()
    {
        foreach (var link in EquippedArchetype().ShieldLinks)
        {
            ShieldEquip? shield = null;
            foreach (CacheString hardpoint in link.LinkedHardpoints)
            {
                ShieldGeneratorEquip? generator = ShieldGeneratorEquip.Cast(EquipManager.FindByHardpoint(hardpoint));
                if (generator == null || generator.IsLinked())
                {
                    continue;
                }
                if (shield == null)
                {
                    Archetype.Shield? shieldArchetype =
                        (Archetype.Shield?)Archetype.GetEquipmentByName(link.ShieldArchetype);
                    if (shieldArchetype == null)
                    {
                        GameLog.Error($"Failed to create shield({link.ShieldArchetype.GetString()}) on hardpoint({link.Hardpoint.GetString()}). (Ignorable)");
                        return;
                    }
                    shield = new ShieldEquip(this, link.ShieldId, shieldArchetype, false);
                    shield.Connect(link.Hardpoint.GetString());
                    EquipManager.AddNewEquipment(shield);
                }
                generator.LinkShield(shield);
            }
        }
    }

    public void GetExplosionDamageBoundingSphere(ref float radius, ref Vector center)
    {
        if (!ExplosionSphereValid)
        {
            ExplosionSphereValid = true;
            ComputeExplosionDamageBoundingSphere(ref ExplosionRadius, ref ExplosionCenter);
        }
        radius = ExplosionRadius;
        center = GetTransform() * ExplosionCenter;
    }

    protected void ComputeExplosionDamageBoundingSphere(ref float radius, ref Vector center)
    {
        int root = GetIndex();
        EngineHost.Engine.GetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out float rootRadius, out Vector rootCenter);
        rootCenter = GetTransform() * rootCenter;

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;
        List<Geometry.Sphere> spheres = [];

        for (int instance = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, -1); instance != -1;
            instance = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, instance))
        {
            if (InstanceToSubObjectId(instance) != SubObjectIds.Root)
            {
                continue;
            }
            EngineHost.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out float partRadius, out Vector partCenter);
            Geometry.Sphere sphere = new(EngineHost.Engine.GetTransform(instance) * partCenter, partRadius);
            spheres.Add(sphere);
            minX = global::System.Math.Min(minX, sphere.Center.X - sphere.Radius);
            maxX = global::System.Math.Max(maxX, sphere.Center.X + sphere.Radius);
            minY = global::System.Math.Min(minY, sphere.Center.Y - sphere.Radius);
            maxY = global::System.Math.Max(maxY, sphere.Center.Y + sphere.Radius);
            minZ = global::System.Math.Min(minZ, sphere.Center.Z - sphere.Radius);
            maxZ = global::System.Math.Max(maxZ, sphere.Center.Z + sphere.Radius);
        }
        center = new Vector(maxX + minX, maxY + minY, maxZ + minZ) * 0.5f;
        radius = global::System.Math.Max(global::System.Math.Max(maxX - minX, maxY - minY), maxZ - minZ) * 0.5f;

        float reach = (center - rootCenter).Magnitude() + rootRadius;
        if (reach > radius)
        {
            radius = reach;
        }
        foreach (var sphere in spheres)
        {
            reach = (sphere.Center - center).Magnitude() + sphere.Radius;
            if (reach > radius)
            {
                radius = reach;
            }
        }
        center = GetTransform().InverseRotateTranslate(center);
    }

    public BehaviorManager? GetBehaviorInterface()
    {
        return BehaviorManager;
    }

    public BehaviorManager? CreateBehaviorInterface(SpaceObject? @object, int stateGraph)
    {
        if (BehaviorManager == null)
        {
            BehaviorManager = new BehaviorManager(@object);
        }
        BehaviorManager.Connect(ObjectDatabase);
        BehaviorManager.SetStateGraph(stateGraph, false);
        return BehaviorManager;
    }

    public void SetControlExclusion(ControlExclusion flags)
    {
        ControlExclusion = flags;
    }

    public bool IsControlExcluded(ControlExclusion flags)
    {
        return (ControlExclusion & flags) != 0;
    }

    internal const EquipType HealthEquipTypes = EquipType.Attached & ~EquipType.Shield;
}
