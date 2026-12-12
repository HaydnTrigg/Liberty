using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class Ship : EquippedObject, PhysicsSystem.IController
{
    public new class CreateParameters : EquippedObject.CreateParameters
    {
        public CreateParameters()
        {
            Rank = 0;
            UsingTradelane = false;
        }

        public uint Rank;

        public bool UsingTradelane;
    }

    public bool IsPlayer()
    {
        return Player;
    }

    public float GetThrottle()
    {
        return Throttle;
    }

    public ref readonly Vector GetAxisThrottle()
    {
        return ref Steering.GetAxisThrottle();
    }

    public float GetMaxBankAngle()
    {
        return ShipArchetype().MaxBankAngle;
    }

    public float GetThrustPower()
    {
        return ThrustPower;
    }

    public void SetThrustPower(float power)
    {
        ThrustPower = power;
    }

    public float GetMaxThrustPower()
    {
        return MaxThrustPower;
    }

    public float GetThrustPowerRatio()
    {
        if (MaxThrustPower <= 0.0f)
        {
            return 0.0f;
        }

        return ThrustPower / MaxThrustPower;
    }

    public void SetGunStatsDirty()
    {
        GunStatsDirty = true;
    }

    public Archetype.Ship? ShipArchetype()
    {
        return (Archetype.Ship?)archetype;
    }

    public const float JettisonClearanceTime = 4.0f;

    public virtual void Simulate(float delta)
    {
    }

    public new static Ship? Cast(GameObject? @object)
    {
        return @object != null && ((int)@object.ObjectClass & (int)GameObject.Class.Ship) == (int)GameObject.Class.Ship ? (Ship)@object : null;
    }

    public new static Ship? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public uint PlayerGroupId;
    public Watcher<SpaceObject> FormationLeader = new();
    public Vector FormationOffset;
    public List<Watcher<SpaceObject>> FormationFollowers = [];
    public Watcher<SpaceObject> FollowLeader = new();
    public Vector FollowOffset;
    public List<Watcher<SpaceObject>> Followers = [];

    public List<Watcher<Ship>> TargetedBy = [];

    public bool LaunchClear;

    public Solar? AtmosphereSolar;
    public Watcher<SpaceObject> Target = new();

    public ushort SubTarget;

    public ContinualAnimHandle BayAnimation = new();
    public Steering Steering = new();
    public NudgeEngine NudgeEngine = new();
    public StrafeEngine StrafeEngine = new();
    public float Throttle;
    public float ThrustPower;
    public float MaxThrustPower;

    public uint BayOpenCount;
    public BayState BayState;

    public ActionDatabase Actions = new();
    public float TradelaneSpeed;
    public bool UsingTradelane;
    public bool Player;

    public float AngularDragFactor;

    public bool GunStatsDirty;

    public ShipGunStats GunStats = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public Ship() : base(GameObject.Class.Ship)
    {
        PlayerGroupId = 0;
        LaunchClear = false;
        AtmosphereSolar = null;
        SubTarget = SubObjectIds.None;
        Throttle = 0.0f;
        ThrustPower = 0.0f;
        MaxThrustPower = 0.0f;
        BayOpenCount = 0;
        BayState = BayState.Closed;
        TradelaneSpeed = 0.0f;
        UsingTradelane = false;
        Player = false;
        AngularDragFactor = 1.0f;
        GunStatsDirty = true;
        FormationOffset = default;
        FollowOffset = default;
        Steering.SetOwner(this);
        NudgeEngine.SetOwner(this);
        StrafeEngine.SetOwner(this);
    }

    protected override void Destruct()
    {
        Actions.Free();
        FlushAnimations();
        Actions.Delete();
        StrafeEngine.Delete();
        NudgeEngine.Delete();
        Steering.Delete();
        BayAnimation.Destruct();
        Target.Delete();
        foreach (var watcher in TargetedBy)
        {
            watcher.Delete();
        }
        foreach (var watcher in Followers)
        {
            watcher.Delete();
        }
        FollowLeader.Delete();
        foreach (var watcher in FormationFollowers)
        {
            watcher.Delete();
        }
        FormationLeader.Delete();
        ControllerState.Delete();
        base.Destruct();
    }

    protected override Equip? AllocEquip(ushort id, Archetype.Equipment? equipmentArchetype, bool temporary)
    {
        switch (equipmentArchetype.GetClassType())
        {
            case Archetype.ClassType.Engine:
                return new EngineEquip(this, id, (Archetype.Engine?)equipmentArchetype, temporary);
            case Archetype.ClassType.Thruster:
                return new ThrusterEquip(this, id, (Archetype.Thruster?)equipmentArchetype, temporary);
            case Archetype.ClassType.Tractor:
                return new TractorEquip(this, id, (Archetype.Tractor?)equipmentArchetype, temporary);
            default:
                return base.AllocEquip(id, equipmentArchetype, temporary);
        }
    }

    public override void DisableControllers()
    {
        base.DisableControllers();
        ((ISwitchableController)Steering).DisableController();
        ((ISwitchableController)NudgeEngine).DisableController();
        ((ISwitchableController)StrafeEngine).DisableController();
        PhysicsSystem.IController.UnRegister(this);
    }

    public override void EnableControllers()
    {
        base.EnableControllers();
        Steering.EnableController();
        NudgeEngine.EnableController();
        StrafeEngine.EnableController();
        PhysicsSystem.IController.Register(this, this);
    }

    public override void FlushAnimations()
    {
        AnimationDatabase.Remove(BayAnimation.Handle);
        if (BayAnimation.Handle != -1)
        {
            EngineHost.Animation.ScriptStop(BayAnimation.Handle);
            EngineHost.Animation.ReleaseScriptInstance(BayAnimation.Handle);
            BayAnimation.Handle = -1;
        }
        base.FlushAnimations();
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        if ((flags & UpdateFlags.NoActions) == 0)
        {
            Actions.Update(delta);
        }
        UpdateZones();
        base.Update(delta, flags);
        if ((flags & UpdateFlags.NoDynamics) == 0)
        {
            PhysicsSystem.Wakeup(this);
            float linear = GetLinearDrag() / GetMass();
            Vector angular = GetAngularDrag();
            Vector inertia = PhysicsSystem.GetMomentOfInertia(this);
            Vector damping = new Vector(angular.X / inertia.X, angular.Y / inertia.Y, angular.Z / inertia.Z);
            PhysicsSystem.SetDamping(this, linear, damping);
        }

        if (BayState == BayState.Opening)
        {
            float duration = EngineHost.Animation.GetDuration(BayAnimation.Handle);
            if (EngineHost.Animation.GetCurrentTime(BayAnimation.Handle) >= duration)
            {
                BayState = BayState.Open;
            }
        }
        else if (BayState == BayState.Closing)
        {
            if (EngineHost.Animation.GetCurrentTime(BayAnimation.Handle) <= 0.0f)
            {
                BayState = BayState.Closed;
            }
        }

        AtmosphereSolar = null;
        if (ObjectDatabase != null && PhysicsSystem.GetCollisionState(this))
        {
            SpatialPartition? spatial = ObjectDatabase.GetSpatial(AtmosphereObjectTypes);
            if (spatial != null)
            {
                SpatialPartition.QueryResult found = new SpatialPartition.QueryResult();
                if (spatial.Query(new Geometry.Sphere(GetPosition(), AtmosphereSearchRadius), found) > 0)
                {
                    for (uint resultIndex = 0; resultIndex < found.Count; resultIndex++)
                    {
                        Solar? solar = Solar.Cast(ObjectOf((SpaceObject?)found[resultIndex]));
                        if (solar != null && solar.GetAtmosphereImmersion(GetPosition()) > 0.0f)
                        {
                            AtmosphereSolar = solar;
                            break;
                        }
                    }
                }
            }
        }

        if (Target.Get() != null && !Target.Get().IsTargetable())
        {
            SetTarget(null);
            SubTarget = SubObjectIds.None;
        }
        return 0;
    }

    public void VerifyTarget()
    {
        if (Target.Get() == null)
        {
            SubTarget = SubObjectIds.None;
        }
        else if (SubTarget != SubObjectIds.None && !Hierarchy.IsDescendant(Target.Get().GetIndex(), GetRenderableSubtarget()))
        {
            SubTarget = SubObjectIds.None;
        }
    }

    public bool GetTargetLeadFirePosition(ReadOnlySpaceObject? targetObject, ref Vector position)
    {
        if (targetObject == null)
        {
            return false;
        }
        bool led = false;
        ref readonly ShipGunStats stats = ref GetGunStats();
        float rangeSquared = 0.0f;
        if (stats.GunCount > 0)
        {
            Vector targetVelocity = targetObject.GetVelocity();
            Vector targetPosition = default;
            if (targetObject.GetSubObjectCenterOfMass(SubTarget, ref targetPosition) != 0)
            {
                targetPosition = targetObject.GetCenterOfMass();
            }
            Vector relativePosition = targetPosition - GetPosition();
            Vector relativeVelocity = targetVelocity - GetVelocity();
            float time = 0.0f;
            if (GunEquip.ComputeTimeToTarget(relativePosition, relativeVelocity, stats.MeanMuzzleVelocity, ref time))
            {
                position = targetPosition + relativeVelocity * time;
                led = true;
            }
            rangeSquared = stats.LongestGunRange * stats.LongestGunRange;
        }
        else if (stats.MissileLauncherCount > 0)
        {
            rangeSquared = stats.LongestMissileRange * stats.LongestMissileRange;
        }
        if (!led)
        {
            position = targetObject.GetPosition();
        }
        return (position - GetPosition()).MagnitudeSquared() < rangeSquared;
    }

    public bool GetTargetLeadFirePosition(ref Vector position)
    {
        return GetTargetLeadFirePosition(Target.Get(), ref position);
    }

    public bool GetFarthestActiveGunRange(ref float range)
    {
        ref readonly ShipGunStats stats = ref GetGunStats();
        if (stats.GunCount != 0)
        {
            range = stats.LongestGunRange;
            return true;
        }
        if (stats.MissileLauncherCount != 0)
        {
            range = stats.LongestMissileRange;
            return true;
        }
        range = 0.0f;
        return false;
    }

    public ref readonly ShipGunStats GetGunStats()
    {
        if (!GunStatsDirty)
        {
            return ref GunStats;
        }
        Ship self = this;
        self.GunStatsDirty = false;
        self.GunStats.Clear();

        EquipTraverser traverser = new EquipTraverser(EquipType.Gun);
        GunEquip? gun;
        while ((gun = (GunEquip?)EquipManager.Traverse(traverser)) != null)
        {
            if (!gun.IsFunctioning() || (!Player && gun.GunArchetype().AutoTurret))
            {
                continue;
            }
            float range = gun.GetMunitionRange();
            if (gun.MunitionArchetype().IsGuided())
            {
                self.GunStats.MissileLauncherCount++;
                if (range > GunStats.LongestMissileRange)
                {
                    self.GunStats.LongestMissileRange = range;
                }
            }
            else
            {
                self.GunStats.GunCount++;
                if (range > GunStats.LongestGunRange)
                {
                    self.GunStats.LongestGunRange = range;
                }
                self.GunStats.MeanMuzzleVelocity += gun.GunArchetype().MuzzleVelocity;
            }
        }
        if (GunStats.GunCount != 0)
        {
            self.GunStats.MeanMuzzleVelocity /= GunStats.GunCount;
        }
        else
        {
            self.GunStats.MeanMuzzleVelocity = 0.0f;
        }
        return ref GunStats;
    }

    public bool AnyThrustersOn()
    {
        EquipTraverser traverser = new EquipTraverser(EquipType.Thruster);
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            if (equip.IsActive())
            {
                return true;
            }
        }
        return false;
    }

    public void SetThrottle(float newThrottle)
    {
        Throttle = newThrottle;

        EquipTraverser traverser = new EquipTraverser(EquipType.Engine);
        EngineEquip? engine;
        while ((engine = EngineEquip.Cast(EquipManager.Traverse(traverser))) != null)
        {
            if (!engine.IsActive())
            {
                engine.Activate(true);
            }
        }
    }

    public override uint GetName()
    {
        return archetype.IdsName;
    }

    public Vector GetNudgeVector()
    {
        return NudgeEngine.GetNudgeVector();
    }

    public void SetNudgeVector(in Vector nudge)
    {
        NudgeEngine.SetNudgeVector(nudge);
    }

    public StrafeDirection GetStrafeDirection()
    {
        return StrafeEngine.GetStrafe();
    }

    public void SetStrafeDirection(StrafeDirection direction)
    {
        StrafeEngine.SetStrafe(direction);
    }

    public bool IsCruiseActive()
    {
        EngineEquip? engine = EngineEquip.Cast(EquipManager.FindFirst(EquipType.Engine));
        return engine != null && engine.IsCruiseEngaged();
    }

    public bool IsUsingTradelane()
    {
        return UsingTradelane;
    }

    public void UseTradelane(bool usingLane)
    {
        UsingTradelane = usingLane;
    }

    public void SetTradelaneSpeed(float speed)
    {
        TradelaneSpeed = speed;
    }

    public float GetTradelaneSpeed()
    {
        return UsingTradelane ? TradelaneSpeed : 0.0f;
    }

    public void StopTradelane()
    {
        LaneAction? lane = (LaneAction?)Actions.Find("LaneAction");
        if (lane != null)
        {
            UsingTradelane = false;
            lane.Finish(true);
        }
    }

    public uint GetTradelaneEntranceRing()
    {
        LaneAction? lane = (LaneAction?)Actions.Find("LaneAction");
        return lane != null ? lane.GetEntranceRing() : 0;
    }

    public uint GetTradelaneExitRing()
    {
        LaneAction? lane = (LaneAction?)Actions.Find("LaneAction");
        return lane != null ? lane.GetExitRing() : 0;
    }

    public void RequestExitTradelane()
    {
        LaneAction? lane = (LaneAction?)Actions.Find("LaneAction");
        if (lane == null)
        {
            return;
        }
        lane.RequestExit();
        foreach (var follower in Followers)
        {
            if (follower.Get() == null)
            {
                continue;
            }
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(follower.Get());
            if (behavior != null)
            {
                TradelaneEvent laneEvent = new TradelaneEvent();
                laneEvent.Instant = false;
                laneEvent.Ship = Id;
                laneEvent.EntryRing = 0;
                laneEvent.NextRing = 0;
                laneEvent.ExitLane = true;
                laneEvent.Enter = false;
                GameLog.Warning("RequestExitTradelane");
                BehaviorEvent @event = new BehaviorEvent();
                @event.Type = TradelaneEventType;
                @event.Data = laneEvent;
                behavior.Receive(@event);
            }
        }
    }

    public int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, SpaceObject? self, bool instant)
    {
        UsingTradelane = true;
        Actions.Add(new LaneAction(entrance, exit, self, instant));
        return 0;
    }

    public bool IsLaunching()
    {
        return Actions.Find("Launch") != null;
    }

    public bool IsJumping()
    {
        return Actions.Find("JumpIn") != null;
    }

    public bool IsEnemy(ReadOnlySpaceObject? @object)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(@object.GetCommonObject());
        if (equippedObject == null)
        {
            return false;
        }
        float attitude = default;
        return Reputation.Vibe.AttitudeTowards(equippedObject.GetVibe(), GetVibe(), ref attitude) == 0 &&
            attitude <= Reputation.HostileReputation;
    }

    public SpaceObject? NextEnemy()
    {
        SpaceObject? best = null;
        float bestDistance = 1.0e9f;
        float currentDistance = -1.0f;
        if (Target.Get() != null && IsEnemy(Target.Get()))
        {
            currentDistance = (Target.Get().GetPosition() - GetPosition()).Magnitude();
        }

        ScannerEquip? scanner = ScannerOf(EquipManager);
        if (scanner == null)
        {
            return null;
        }
        ScanList list = scanner.ScanList;
        for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
        {
            SpaceObject? @object = list.Objects[entryIndex].Get();
            if (@object != null && IsEnemy(@object) && !@object.IsDying())
            {
                float distance = (@object.GetPosition() - GetPosition()).Magnitude();
                if (distance < bestDistance && distance > currentDistance)
                {
                    bestDistance = distance;
                    best = @object;
                }
            }
        }

        if (best == null)
        {
            float nearest = 1.0e9f;
            for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
            {
                SpaceObject? @object = list.Objects[entryIndex].Get();
                if (@object != null && IsEnemy(@object) && !@object.IsDying())
                {
                    float distance = (@object.GetPosition() - GetPosition()).Magnitude();
                    if (distance < nearest)
                    {
                        nearest = distance;
                        best = @object;
                    }
                }
            }
        }
        return best;
    }

    public SpaceObject? PreviousEnemy()
    {
        SpaceObject? best = null;
        float bestDistance = -1.0f;
        float currentDistance = 1.0e9f;
        if (Target.Get() != null && IsEnemy(Target.Get()))
        {
            currentDistance = (Target.Get().GetPosition() - GetPosition()).Magnitude();
        }

        ScannerEquip? scanner = ScannerOf(EquipManager);
        if (scanner == null)
        {
            return null;
        }
        ScanList list = scanner.ScanList;
        for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
        {
            SpaceObject? @object = list.Objects[entryIndex].Get();
            if (@object != null && IsEnemy(@object) && !@object.IsDying())
            {
                float distance = (@object.GetPosition() - GetPosition()).Magnitude();
                if (distance > bestDistance && distance < currentDistance)
                {
                    bestDistance = distance;
                    best = @object;
                }
            }
        }

        if (best == null)
        {
            float farthest = -1.0f;
            for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
            {
                SpaceObject? @object = list.Objects[entryIndex].Get();
                if (@object != null && IsEnemy(@object) && !@object.IsDying())
                {
                    float distance = (@object.GetPosition() - GetPosition()).Magnitude();
                    if (distance > farthest)
                    {
                        farthest = distance;
                        best = @object;
                    }
                }
            }
        }
        return best;
    }

    public void SetSubTarget(ushort subObjectId)
    {
        SubTarget = subObjectId;
    }

    public ushort GetSubTarget()
    {
        return SubTarget;
    }

    public int GetRenderableSubtarget()
    {
        if (Target.Get() == null || SubTarget == SubObjectIds.None)
        {
            return -1;
        }
        EquippedObject? @object = EquippedObject.Cast(ObjectOf(Target.Get()));
        return @object != null ? @object.SubObjectIdToInstance(SubTarget) : -1;
    }

    public SpaceObject? GetTarget()
    {
        return Target.Get();
    }

    public void SetTarget(SpaceObject? newTarget)
    {
        if (Target.Get() == newTarget)
        {
            return;
        }
        if (Target.Get() != null)
        {
            Ship? ship = ShipOf(Target.Get());
            if (ship != null)
            {
                ship.NotifySetTarget(this, false);
            }
        }
        if (newTarget != null)
        {
            Ship? ship = ShipOf(newTarget);
            if (ship != null)
            {
                ship.NotifySetTarget(this, true);
            }
        }
        Target.Set(newTarget);
    }

    public int GetTargetedEnemyCount()
    {
        int count = 0;
        foreach (var enemy in TargetedBy)
        {
            if (enemy.Get() != null)
            {
                count++;
            }
        }
        return count;
    }

    public void NotifySetTarget(Ship? ship, bool targeting)
    {
        uint shipId = ship.Id;
        if ((ship.Type & TargetingShipTypes) == 0)
        {
            return;
        }
        if (targeting)
        {
            foreach (var watcher in TargetedBy)
            {
                if (watcher.Get() == null)
                {
                    watcher.CopyFrom(ship);
                    return;
                }
            }
            TargetedBy.Add(new Watcher<Ship>(ship));
        }
        else
        {
            foreach (var watcher in TargetedBy)
            {
                if (watcher.Get() != null && watcher.Get().Id == shipId)
                {
                    watcher.CopyFrom((Ship?)null);
                }
            }
        }
    }

    public uint GetGroupName()
    {
        uint affiliation = default;
        if (Reputation.Vibe.GetAffiliation(GetVibe(), ref affiliation, false) == 0)
        {
            return Reputation.GetName(affiliation);
        }
        return 0;
    }

    public virtual void Initialize(Ship.CreateParameters parms)
    {
        base.Initialize(parms);
        UsingTradelane = parms.UsingTradelane;

        Universe.Base? universeBase = Universe.GetBase(Base);
        if (universeBase != null)
        {
            universeBase.SetSystem(ObjectDatabase.GetSystem().GetId());
        }
        EnableControllers();

        Archetype.Ship? shipArchetype = ShipArchetype();
        if (shipArchetype.BayDoorAnimation.Value.Length != 0)
        {
            BayAnimation.Handle = EngineHost.Animation.CreateScriptInstance(shipArchetype.GetScriptSet(), GetIndex(), shipArchetype.BayDoorAnimation.Value);
        }

        EquipTraverser guns = new EquipTraverser(EquipType.Gun);
        GunEquip? gun;
        while ((gun = GunEquip.Cast(EquipManager.Traverse(guns))) != null)
        {
            if (!gun.ProjectileArchetype().RequiresAmmo)
            {
                gun.Activate(true);
            }
        }

        EquipTraverser powers = new EquipTraverser(EquipType.Power);
        Equip? plant;
        while ((plant = EquipManager.Traverse(powers)) != null)
        {
            MaxThrustPower += plant.IsDestroyed() ? 0.0f : ((Archetype.Power?)plant.GetArchetype()).ThrustCapacity;
        }
        ThrustPower = MaxThrustPower;
        Steering.Activate(true);
        NudgeEngine.Activate(true);
        Base = parms.Base;
        InitializeDockingPoints(parms.Base);
        Reputation.Vibe.SetRank(Vibe, parms.Rank);
        Player = OwnerPlayer != 0;
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parms = new PhysicsSystem.CreateParameters();
        parms.CollisionGroup = PhysicsSystem.CollisionGroupOf(Id);
        parms.Unmovable = false;
        parms.Mass = ShipArchetype().Mass;
        parms.AnimTechnique = GameObject.AnimAttached;
        parms.System = ObjectDatabase.GetSystem().GetId();
        parms.CollisionState = false;
        if (ShipArchetype().HasRotationInertia)
        {
            parms.HasInertia = true;
            parms.MomentOfInertia = ShipArchetype().RotationInertia;
        }
        PhysicsSystem.MakePhysical(this, parms);
        if (Physical != null)
        {
            PhysicsSystem.AddToVelocity(this, velocity);
            PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
        }
        else
        {
            GameLog.Error($"Ship.InitializePhysics: Failed to create the physics object for {ShipArchetype().ArchetypeFile.Value}. Expect a crash.");
        }
    }

    public void Launch(SpaceObject? self, EquippedObject? from, int index)
    {
        Launch action = new Launch(self, from, index);
        Actions.Add(action);
        action.Start();
    }

    public float OpenBay()
    {
        if (BayOpenCount++ != 0)
        {
            return EngineHost.Animation.GetDuration(BayAnimation.Handle) - EngineHost.Animation.GetCurrentTime(BayAnimation.Handle);
        }
        float result = 0.0f;
        if (BayState == BayState.Closing || BayState == BayState.Closed)
        {
            if (BayAnimation.Handle != -1)
            {
                BayState = BayState.Opening;
                EngineHost.Animation.ScriptStart(BayAnimation.Handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward);
                AnimationDatabase.Add(BayAnimation.Handle);
                float time = EngineHost.Animation.GetCurrentTime(BayAnimation.Handle);
                result = EngineHost.Animation.GetDuration(BayAnimation.Handle) - time;
                if (Notifier != null)
                {
                    bool open = true;
                    Notify(INotify.Event.BayDoors, open);
                }
                EquipTraverser traverser = new EquipTraverser(EquipType.Shield);
                Equip? shield;
                while ((shield = EquipManager.Traverse(traverser)) != null)
                {
                    shield.Activate(false);
                }
            }
            else
            {
                BayState = BayState.Open;
            }
        }
        return result;
    }

    public void CloseBay()
    {
        if (--BayOpenCount != 0)
        {
            return;
        }
        if (BayState == BayState.Opening || BayState == BayState.Open)
        {
            if (BayAnimation.Handle != -1)
            {
                BayState = BayState.Closing;
                EngineHost.Animation.ScriptStart(BayAnimation.Handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards);
                AnimationDatabase.Add(BayAnimation.Handle);
                if (Notifier != null)
                {
                    bool open = false;
                    Notify(INotify.Event.BayDoors, open);
                }
                EquipTraverser traverser = new EquipTraverser(EquipType.Shield);
                Equip? shield;
                while ((shield = EquipManager.Traverse(traverser)) != null)
                {
                    shield.Activate(true);
                }
            }
            else
            {
                BayState = BayState.Closed;
            }
        }
    }

    public void JumpIn(SpaceObject? self, in Vector position, in Matrix3 orientation, float delay)
    {
        Actions.Add(new JumpIn(self, position, orientation, delay));
    }

    public void AirlockIn(in Vector position, in Matrix3 orientation)
    {
        SetThrottle(1.0f);
        BeamObject(position, orientation, false);
    }

    public float GetCargoHoldRemaining()
    {
        float used = 0.0f;
        EquipTraverser traverser = new EquipTraverser(EquipType.Internal);
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            if (equip.GetType() == EquipType.Cargo)
            {
                used += ((CargoEquip)equip).GetCount() * equip.GetArchetype().Volume;
            }
            else
            {
                used += equip.GetArchetype().Volume;
            }
        }
        float hold = ShipArchetype().HoldSize;
        return used <= hold ? hold - used : 0.0f;
    }

    public int GetRepairKitCapacityRemaining()
    {
        return CapacityRemaining(EquipManager, ShipArchetype().NanobotLimit, Archetype.ClassType.RepairKit);
    }

    public int GetShieldBatteryCapacityRemaining()
    {
        return CapacityRemaining(EquipManager, ShipArchetype().ShieldBatteryLimit, Archetype.ClassType.ShieldBattery);
    }

    public int GetAmmoCapacityRemaining(Archetype.Equipment? equipment)
    {
        return GetAmmoCapacityRemaining(equipment.GetId());
    }

    public int GetAmmoCapacityRemaining(uint archetypeId)
    {
        int limit = GameConstants.MaxPlayerAmmo;
        if (archetypeId == 0)
        {
            return -1;
        }
        EquipTraverser traverser = new EquipTraverser(EquipType.Cargo);
        Equip? equip;
        while ((equip = EquipManager.Traverse(traverser)) != null)
        {
            if (equip.GetArchetype().Nickname.Id == archetypeId)
            {
                Archetype.ClassType type = equip.GetArchetype().GetClassType();
                if (type != Archetype.ClassType.Munition && type != Archetype.ClassType.Mine && type != Archetype.ClassType.CounterMeasure)
                {
                    return -1;
                }
                int count = (int)((CargoEquip)equip).GetCount();
                return count <= limit ? limit - count : 0;
            }
        }
        return limit;
    }

    public int GetSpaceForCargoType(Archetype.Equipment? equipment)
    {
        int space = 0x7FFFFFFF;
        float volume = equipment.Volume;
        if (volume > 0.0f)
        {
            space = FloatToInt(global::System.MathF.Floor(GetCargoHoldRemaining() / volume));
        }
        switch (equipment.GetClassType())
        {
            case Archetype.ClassType.RepairKit:
                space = global::System.Math.Min(space, GetRepairKitCapacityRemaining());
                break;
            case Archetype.ClassType.ShieldBattery:
                space = global::System.Math.Min(space, GetShieldBatteryCapacityRemaining());
                break;
            case Archetype.ClassType.Munition:
            case Archetype.ClassType.Mine:
            case Archetype.ClassType.CounterMeasure:
                space = global::System.Math.Min(space, GetAmmoCapacityRemaining(equipment));
                break;
            default:
                break;
        }
        return space;
    }

    public string? GetPilotName()
    {
        string? name = null;
        FormattedText first = new FormattedText();
        FormattedText last = new FormattedText();
        Reputation.Vibe.GetName(Vibe, first, last, ref name);
        return name;
    }

    public float GetLinearDrag()
    {
        float drag = ShipArchetype().LinearDrag;
        EquipTraverser traverser = new EquipTraverser(EquipType.Engine);
        EngineEquip? engine;
        while ((engine = EngineEquip.Cast(EquipManager.Traverse(traverser))) != null)
        {
            if (engine.IsActive())
            {
                drag += engine.IsCruiseEngaged() ? engine.GetCruiseDrag() : engine.GetLinearDrag();
            }
        }

        if (CurrentFlightZone != null)
        {
            drag *= CurrentFlightZone.GetDragModifier();
        }

        return drag;
    }

    public Vector GetAngularDrag()
    {
        return ShipArchetype().AngularDrag * AngularDragFactor;
    }

    public float GetTimeToAccelerate(float throttleValue, float startSpeed, float endSpeed, MotionEstimate.ThrustEquipType type)
    {
        if (startSpeed < 0.0f)
        {
            startSpeed = 0.0f;
        }
        if (endSpeed < 0.0f)
        {
            endSpeed = 0.0f;
        }
        if (throttleValue > 1.0f)
        {
            throttleValue = 1.0f;
        }
        else if (throttleValue < -1.0f)
        {
            throttleValue = -1.0f;
        }
        if (startSpeed == 0.0f && throttleValue == 0.0f)
        {
            return 0.0f;
        }
        float mass = GetMass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            CollectForceComponents(throttleValue, type, ref thrust, ref drag);
            return GetTimeToAccelerate(thrust / mass, mass, drag, startSpeed, endSpeed);
        }
        return 0.0f;
    }

    public float GetDistanceTraveled(float throttleValue, float startSpeed, float time, MotionEstimate.ThrustEquipType type)
    {
        if (time < 0.0f)
        {
            return 0.0f;
        }
        if (startSpeed < 0.0f)
        {
            startSpeed = 0.0f;
        }
        if (throttleValue > 1.0f)
        {
            throttleValue = 1.0f;
        }
        else if (throttleValue < -1.0f)
        {
            throttleValue = -1.0f;
        }
        float mass = GetMass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            CollectForceComponents(throttleValue, type, ref thrust, ref drag);
            return GetDistanceTraveled(thrust / mass, mass, drag, startSpeed, time);
        }
        return 0.0f;
    }

    public float GetInitialSpeedToCoastDistance(float distance, bool engine)
    {
        if (distance <= 0.0f)
        {
            return 0.0f;
        }
        float mass = GetMass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            CollectForceComponents(0.0f, engine ? MotionEstimate.ThrustEquipType.Normal : (MotionEstimate.ThrustEquipType)0, ref thrust, ref drag);
            return GetInitialSpeedToCoastDistance(distance, mass, drag);
        }
        return 0.0f;
    }

    public float GetProjectedThrottle(float speed, MotionEstimate.ThrustEquipType type)
    {
        float direction = speed > 0.0f ? 1.0f : -1.0f;
        float thrust = 0.0f;
        float drag = 0.0f;
        CollectForceComponents(direction, type, ref thrust, ref drag);
        if (drag < 0.0f || global::System.Math.Abs(thrust) <= 0.01f)
        {
            return 0.0f;
        }
        float result = global::System.Math.Abs(speed) * drag / thrust;
        return result > 1.0f ? 1.0f : result;
    }

    public float GetSpeed(float throttleValue, MotionEstimate.ThrustEquipType type)
    {
        if (throttleValue > 1.0f)
        {
            throttleValue = 1.0f;
        }
        else if (throttleValue < -1.0f)
        {
            throttleValue = -1.0f;
        }
        if (GetMass() > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            CollectForceComponents(throttleValue, type, ref thrust, ref drag);
            if (drag > 0.001f)
            {
                return thrust / drag;
            }
        }
        return 0.0f;
    }

    public float GetTimeToAccelerateAngularly(float throttleX, float throttleY, float startSpeed, float endSpeed)
    {
        Vector inertia = GetMomentOfInertia();
        float torqueX = default;
        float dragX = default;
        CollectAngularForceComponents(0, throttleX, ref torqueX, ref dragX);
        float accelerationX = torqueX / inertia.X;
        float torqueY = default;
        float dragY = default;
        CollectAngularForceComponents(1, throttleY, ref torqueY, ref dragY);
        float accelerationY = torqueY / inertia.Y;
        float moment = global::System.MathF.Sqrt(inertia.X * inertia.X + inertia.Y * inertia.Y);
        return GetTimeToAccelerate(global::System.MathF.Sqrt(accelerationX * accelerationX + accelerationY * accelerationY), moment, dragY, startSpeed, endSpeed);
    }

    public float GetAngularDistanceTraveled(float throttleX, float throttleY, float startSpeed, float time)
    {
        Vector inertia = GetMomentOfInertia();
        float torqueX = default;
        float dragX = default;
        CollectAngularForceComponents(0, throttleX, ref torqueX, ref dragX);
        float accelerationX = torqueX / inertia.X;
        float torqueY = default;
        float dragY = default;
        CollectAngularForceComponents(1, throttleY, ref torqueY, ref dragY);
        float accelerationY = torqueY / inertia.Y;
        float acceleration = global::System.MathF.Sqrt(accelerationX * accelerationX + accelerationY * accelerationY);
        float moment = global::System.MathF.Sqrt(inertia.X * inertia.X + inertia.Y * inertia.Y);
        return GetDistanceTraveled(acceleration, moment, dragY, startSpeed, time);
    }

    public float GetAngularDistanceTraveled(float throttleZ, float startSpeed, float time)
    {
        Vector inertia = GetMomentOfInertia();
        float torque = default;
        float drag = default;
        CollectAngularForceComponents(2, throttleZ, ref torque, ref drag);
        return GetDistanceTraveled(torque / inertia.Z, inertia.Z, drag, startSpeed, time);
    }

    public float GetProjectedAxisThrottleXY(float speed)
    {
        Vector inertia = GetMomentOfInertia();
        float torqueX = default;
        float dragX = default;
        CollectAngularForceComponents(0, 1.0f, ref torqueX, ref dragX);
        float accelerationX = torqueX / inertia.X;
        float torqueY = default;
        float dragY = default;
        CollectAngularForceComponents(1, 1.0f, ref torqueY, ref dragY);
        float accelerationY = torqueY / inertia.Y;
        float acceleration = global::System.MathF.Sqrt(accelerationX * accelerationX + accelerationY * accelerationY);
        if (global::System.Math.Abs(acceleration) > 0.01f)
        {
            return dragY * speed / (inertia.Y * acceleration);
        }
        return 0.0f;
    }

    public float GetAngularSpeedXY(float throttleX, float throttleY)
    {
        float torqueX = default;
        float dragX = default;
        CollectAngularForceComponents(0, throttleX, ref torqueX, ref dragX);
        float speedX = torqueX / dragX;
        float torqueY = default;
        float dragY = default;
        CollectAngularForceComponents(1, throttleY, ref torqueY, ref dragY);
        float speedY = torqueY / dragY;
        return global::System.MathF.Sqrt(speedX * speedX + speedY * speedY);
    }

    public float GetAngularSpeedZ(float throttleZ)
    {
        float torque = default;
        float drag = default;
        CollectAngularForceComponents(2, throttleZ, ref torque, ref drag);
        return torque / drag;
    }

    private float GetTimeToAccelerate(float acceleration, float mass, float drag, float startSpeed, float endSpeed)
    {
        if (startSpeed * endSpeed < 0.0f || startSpeed < 0.0f || endSpeed < 0.0f)
        {
            return 0.0f;
        }
        acceleration *= mass;
        if (drag == 0.0f)
        {
            return mass / acceleration * (endSpeed - startSpeed);
        }
        acceleration /= drag;
        if (acceleration > 0.0f)
        {
            float limit = acceleration * 0.99f;
            if (endSpeed > limit)
            {
                endSpeed = limit;
            }
        }
        else if (endSpeed < 0.01)
        {
            endSpeed = 0.01f;
        }
        startSpeed -= acceleration;
        if (startSpeed == 0.0f)
        {
            return 0.0f;
        }
        float ratio = (endSpeed - acceleration) / startSpeed;
        if (ratio > 0.0f)
        {
            return -(global::System.MathF.Log(ratio) * mass / drag);
        }
        return 0.0f;
    }

    private float GetDistanceTraveled(float acceleration, float mass, float drag, float startSpeed, float time)
    {
        if (time < 0.0f || drag < 0.01f)
        {
            return 0.0f;
        }
        if (startSpeed < 0.0f)
        {
            startSpeed = 0.0f;
        }
        if (time > MaxMotionTime)
        {
            time = MaxMotionTime;
        }
        float terminal = mass * acceleration / drag;
        return (float)((1.0 - global::System.MathF.Exp(-1.0f / mass * drag * time)) * ((startSpeed - terminal) * mass) / drag + terminal * time);
    }

    private float GetInitialSpeedToCoastDistance(float distance, float mass, float drag)
    {
        if (distance <= 0.0f || drag < 0.01f || mass < 0.0f)
        {
            return 0.0f;
        }
        return distance / mass * drag;
    }

    private void CollectForceComponents(float throttleValue, MotionEstimate.ThrustEquipType type, ref float thrust, ref float drag)
    {
        thrust = 0.0f;
        drag = 0.0f;

        bool hasEngine = false;
        EquipTraverser traverser = new EquipTraverser(EquipType.Engine);
        EngineEquip? engine;
        while ((engine = EngineEquip.Cast(EquipManager.Traverse(traverser))) != null)
        {
            switch (type)
            {
                case MotionEstimate.ThrustEquipType.Normal:
                case MotionEstimate.ThrustEquipType.Thruster:
                    thrust += engine.GetThrust(throttleValue);
                    drag += engine.GetLinearDrag();
                    break;
                case MotionEstimate.ThrustEquipType.Cruise:
                    if (!hasEngine)
                    {
                        thrust += engine.GetCruiseThrust(throttleValue);
                    }
                    drag += engine.GetCruiseDrag();
                    break;
                case MotionEstimate.ThrustEquipType.Nudge:
                    drag += engine.GetLinearDrag();
                    break;
                default:
                    break;
            }
            hasEngine = true;
        }

        if (type == MotionEstimate.ThrustEquipType.Thruster)
        {
            traverser = new EquipTraverser(EquipType.Thruster);
            ThrusterEquip? thruster;
            while ((thruster = ThrusterEquip.Cast(EquipManager.Traverse(traverser))) != null)
            {
                thrust += thruster.GetThrust();
            }
        }
        else if (type == MotionEstimate.ThrustEquipType.Nudge)
        {
            thrust += throttleValue * ShipArchetype().NudgeForce;
        }

        drag += ShipArchetype().LinearDrag;
        float total = drag;
        if (CurrentFlightZone != null)
        {
            drag += CurrentFlightZone.GetDragModifier() * ZoneImmersionFactor * total;
        }
    }

    private void CollectAngularForceComponents(uint axis, float throttleValue, ref float torque, ref float drag)
    {
        torque = Steering.GetAxisSteeringTorque(axis, throttleValue);
        Vector angular = GetAngularDrag();
        if (axis == 0)
        {
            drag = angular.X;
        }
        else if (axis == 1)
        {
            drag = angular.Y;
        }
        else if (axis == 2)
        {
            drag = angular.Z;
        }
    }

    public void AddFormationFollower(SpaceObject? follower)
    {
        if (FormationLeader.Get() == null || FormationLeader.Get().GetId() != Id)
        {
            return;
        }
        bool present = false;
        Watcher<SpaceObject>? slot = follower != null ? FollowerSlot(FormationFollowers, follower, ref present) : null;
        if (slot == null)
        {
            FormationFollowers.Add(new Watcher<SpaceObject>(follower));
        }
        else if (!present)
        {
            slot.CopyFrom(follower);
        }
    }

    public void RemoveFormationFollower(SpaceObject? follower)
    {
        RemoveFollower(FormationFollowers, follower);
    }

    public int GetFormationFollowerCount()
    {
        int count = 0;
        foreach (var follower in FormationFollowers)
        {
            if (follower.Get() != null)
            {
                count++;
            }
        }
        return count;
    }

    public int GetFormationFollowers(global::System.Span<SpaceObject?> followers, uint capacity)
    {
        uint count = 0;
        foreach (var follower in FormationFollowers)
        {
            if (follower.Get() != null)
            {
                if (count < capacity)
                {
                    followers[(int)count] = follower.Get();
                }
                count++;
            }
        }
        return (int)count;
    }

    public void LeavingSystemUpdate(ref uint objectId)
    {
        foreach (var follower in FormationFollowers)
        {
            if (follower.Get() != null && follower.Get().GetId() == objectId)
            {
                follower.CopyFrom((SpaceObject?)null);
            }
        }
        foreach (var follower in Followers)
        {
            if (follower.Get() != null && follower.Get().GetId() == objectId)
            {
                follower.CopyFrom((SpaceObject?)null);
            }
        }
        foreach (var enemy in TargetedBy)
        {
            if (enemy.Get() != null && enemy.Get().Id == objectId)
            {
                enemy.CopyFrom((Ship?)null);
            }
        }
    }

    public void AddFollowFollower(SpaceObject? follower)
    {
        if (follower.GetId() == Id)
        {
            return;
        }
        bool present = false;
        Watcher<SpaceObject>? slot = FollowerSlot(Followers, follower, ref present);
        if (slot == null)
        {
            Followers.Add(new Watcher<SpaceObject>(follower));
        }
        else if (!present)
        {
            slot.CopyFrom(follower);
        }
    }

    public void RemoveFollowFollower(SpaceObject? follower)
    {
        RemoveFollower(Followers, follower);
    }

    public void SetFollowLeader(SpaceObject? leader)
    {
        FollowLeader.Set(leader);
    }

    public void SetFollowOffset(in Vector offset)
    {
        FollowOffset = offset;
    }

    public SpaceObject? GetFollowLeader()
    {
        return FollowLeader.Get();
    }

    public ref readonly Vector GetFollowOffset()
    {
        return ref FollowOffset;
    }

    public bool GenerateFollowOffset(ReadOnlySpaceObject? leader, ref Transform offset)
    {
        if (leader == null)
        {
            return false;
        }
        int index = 1;
        foreach (var follower in Followers)
        {
            if (follower.Get() != null && follower.Get().GetId() == leader.GetId())
            {
                float rank = (float)((index - 1) / FollowersPerRank + 1);
                Vector place = new Vector(FollowerSideSpacing * rank, 0.0f * rank, rank * FollowerBackSpacing);
                Matrix3 turn = default;
                turn.SetZRotation((float)((index - 1) % FollowersPerRank * MathConstants.Pi * 0.5));
                offset.Translation = turn * place;
                Vector center = default;
                GetPhysicalRadius(ref center);
                Matrix3 orientation = GetOrientation();
                offset.Translation = orientation * offset.Translation + center;
                offset.Orientation = orientation;
                return true;
            }
            index++;
        }
        return false;
    }

    internal const float MaxMotionTime = 1000.0f;

    internal const ObjectType TargetingShipTypes = ObjectType.Fighter | ObjectType.Freighter;

    internal const ObjectType AtmosphereObjectTypes = ObjectType.Solars;

    internal const float AtmosphereSearchRadius = 14000.0f;

    private const int FollowersPerRank = 4;

    private const float FollowerSideSpacing = 50.0f;

    private const float FollowerBackSpacing = 20.0f;

    internal const int TradelaneEventType = 4;

    internal static Ship? ShipOf(SpaceObject? @object)
    {
        return Ship.Cast(@object.GetCommonObject());
    }

    internal static GameObject? ObjectOf(SpaceObject? @object)
    {
        return @object.GetCommonObject();
    }

    internal static ScannerEquip? ScannerOf(EquipManager equipment)
    {
        return (ScannerEquip?)equipment.FindFirst(EquipType.Scanner);
    }

    internal static int CapacityRemaining(EquipManager equipment, int limit, Archetype.ClassType type)
    {
        if (limit == -1)
        {
            return limit;
        }
        EquipTraverser traverser = new EquipTraverser(EquipType.Cargo);
        Equip? equip;
        while ((equip = equipment.Traverse(traverser)) != null)
        {
            if (equip.GetArchetype().GetClassType() == type)
            {
                int count = (int)((CargoEquip)equip).GetCount();
                return count <= limit ? limit - count : 0;
            }
        }
        return limit;
    }

    internal static Watcher<SpaceObject>? FollowerSlot(List<Watcher<SpaceObject>> watchers, SpaceObject? follower, ref bool present)
    {
        present = false;
        foreach (var watcher in watchers)
        {
            if (watcher.Get() == null)
            {
                return watcher;
            }
            if (watcher.Get().GetId() == follower.GetId())
            {
                present = true;
                return watcher;
            }
        }
        return null;
    }

    internal static void RemoveFollower(List<Watcher<SpaceObject>> watchers, SpaceObject? follower)
    {
        if (follower != null)
        {
            foreach (var watcher in watchers)
            {
                if (watcher.Get() != null && watcher.Get().GetId() == follower.GetId())
                {
                    watcher.CopyFrom((SpaceObject?)null);
                    return;
                }
            }
        }
    }
}
