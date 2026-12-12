using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public class ServerShip : ServerEquippedObject
{
    public Ship? CommonShip()
    {
        return (Ship?)Link.CommonObject;
    }

    public uint JumpGate;

    public float JumpTimer;

    public bool RequestPending;

    public IRequestCallback? RequestCallback;

    public global::System.Collections.Generic.List<EquipmentItem> Jettisoned = new();

    public float JettisonTimer;

    public int OpenBays;

    public bool LaunchInvulnerable;

    public float PendingZoneDamage;

    public float TimeInSpace;

    public SubObjectIds.EquipmentIdMaker EquipmentIdMaker = new();

    public ServerShip()
    {
        JumpGate = 0;
        JumpTimer = 0.0f;
        RequestPending = false;
        RequestCallback = null;
        JettisonTimer = 0.0f;
        OpenBays = 0;
        LaunchInvulnerable = false;
        PendingZoneDamage = 0.0f;
        TimeInSpace = 0.0f;
    }

    protected override void Destruct()
    {
        ServerSpace.RemoveJumpedShip(this);
        base.Kill();
        base.Destruct();
    }

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Ship);
        archetype.CreateInstance(Link.CommonObject);
        EngineHost.Engine.UpdateInstance(Link.CommonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        Link.CommonObject.Open(archetype);
    }

    public override void LinkCommonObject(uint id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Ship);
    }

    public void InitializeEquipmentIds(SubObjectIds.EquipmentIdMaker maker)
    {
        InitializeEquipment();
        EquipmentIdMaker.CopyFrom(maker);
    }

    public void SetLaunchInvulnerable()
    {
        if (LaunchInvulnerable)
        {
            return;
        }
        LaunchInvulnerable = true;

        Invulnerability invulnerability = default;
        invulnerability.Id = Invulnerability.Launch;
        invulnerability.Invulnerable = true;
        invulnerability.PlayerProof = true;
        invulnerability.MaxHitPointsLoss = 0.0f;
        SetInvulnerability(invulnerability);
    }

    public void UpdateZoneDamage(float delta)
    {
        if (IsInvulnerable())
        {
            return;
        }

        Ship? ship = CommonShip();
        if (ship.CurrentFlightZone != null)
        {
            float damage = ship.CurrentFlightZone.GetDamage();
            if (damage > 0.0f)
            {
                PendingZoneDamage += damage * ship.ZoneImmersionFactor * delta;
            }
        }

        TimeInSpace += delta;
        if (PendingZoneDamage != 0.0f && TimeInSpace > ZoneDamageDelay)
        {
            float fraction = PendingZoneDamage / ship.GetTotalMaxHitPoints();
            if (fraction > ZoneDamageMinimum)
            {
                DamageList damage = new();
                damage.SetCause(DamageCause.Suicide);
                DamageRelative(fraction, damage);
                ApplyDamageList(damage);
                PendingZoneDamage = 0.0f;
            }
        }
    }

    public void DamageRelative(float fraction, DamageList damage)
    {
        Ship? ship = CommonShip();
        if (fraction > 1.0f)
        {
            DamageHull(CommonEquippedObject().GetHitPoints(), damage);
            damage.SetDestroyed(true);
            return;
        }

        DamageHull(ship.GetMaxHitPoints() * fraction, damage);

        if (!damage.IsDestroyed())
        {
            EquipTraverser traverser = new((EquipType.Attached & ~EquipType.Shield));
            for (Equip? equipment = ship.EquipManager.Traverse(traverser); equipment != null; equipment = ship.EquipManager.Traverse(traverser))
            {
                DamageEquipment(equipment, equipment.GetMaxHitPoints() * fraction, damage);
            }
        }

        if (!damage.IsDestroyed())
        {
            CollisionGroupTraverser traverser = new();
            for (CollisionGroupInstance? group = ship.CollisionGroupManager.Traverse(traverser); group != null;
                group = ship.CollisionGroupManager.Traverse(traverser))
            {
                DamageCollisionGroup(group, group.GetMaxHitPoints() * fraction, damage);
            }
        }
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        if (JumpGate == 0)
        {
            if (CommonSimpleObject().GetOwnerPlayer() == 0)
            {
                Link.CommonObject.Update(delta, UpdateFlags.NoScanner);
            }
            else if (!GameMode.IsSinglePlayer())
            {
                Link.CommonObject.Update(delta, UpdateFlags.Dumb);
            }

            UpdateJettison(delta);
            UpdateZoneDamage(delta);
            return true;
        }

        if (GameMode.IsSinglePlayer())
        {
            if (CommonShip().LaunchClear)
            {
                ServerSpace.AddJumpedShip(this);
                JumpGate = 0;
            }
        }
        else if (!CommonShip().Player)
        {
            JumpTimer -= delta;
            if (JumpTimer <= 0.0f)
            {
                Link.CommonObject.EnableCollisions(true);
                ServerSpace.AddJumpedShip(this);
                JumpTimer = 0.0f;
                JumpGate = 0;
            }
        }
        return true;
    }

    public void UpdateJettison(float delta)
    {
        if (Jettisoned.Count == 0)
        {
            if (JettisonTimer != 0.0f)
            {
                JettisonTimer -= delta;
                if (JettisonTimer <= 0.0f)
                {
                    for (; OpenBays > 0; OpenBays--)
                    {
                        CommonShip().CloseBay();
                    }
                    JettisonTimer = 0.0f;
                }
            }
            return;
        }

        if (JettisonTimer != 0.0f)
        {
            JettisonTimer -= delta;
            if (JettisonTimer <= 0.0f)
            {
                JettisonTimer = 0.0f;
            }
        }

        if (JettisonTimer != 0.0f || CommonShip().BayState != BayState.Open)
        {
            return;
        }

        EquipmentItem item = Jettisoned[0];

        LootLaunch loot = new();
        loot.Id = IdMaker.GetInstance().AllocateObjectId();
        loot.Contents = Archetype.GetEquipment(item.GetArchetypeId());
        loot.ContentsHitPoints = item.GetStatus() * loot.Contents.HitPoints;
        loot.Crate = loot.Contents.GetLootAppearance();
        if (loot.Crate.GetId() != loot.Contents.GetId())
        {
            loot.HitPoints = loot.Crate.HitPoints;
        }
        else
        {
            loot.HitPoints = loot.ContentsHitPoints;
        }

        int count = item.GetCount();
        loot.Units = (uint)count;
        GetJettisonLaunch(ref loot.Position, ref loot.Orientation, ref loot.Velocity);

        Vector spin = loot.Orientation.GetI() * (float)(GameRandom.NextSingle() * 0.8 - 0.4);
        loot.AngularVelocity = loot.Orientation.GetK() * (float)(GameRandom.NextSingle() * 0.8 - 0.4) + spin;

        StarSystem.CreateLoot(GetId(), LootKind.Jettisoned, [loot], 1);
        item.SetCount((int)((uint)count - loot.Units));
        if (item.GetCount() == 0)
        {
            OpenBays++;
            Jettisoned.RemoveAt(0);
        }
        JettisonTimer = Ship.JettisonClearanceTime;
    }

    public void GetJettisonLaunch(ref Vector position, ref Matrix3 orientation, ref Vector velocity)
    {
        Archetype.Ship? archetype = (Archetype.Ship?)Link.CommonObject.archetype;
        int surface = 0;
        int external = 0;
        if (Hierarchy.FindHardpoint(GetIndex(), archetype.BaySurfaceHardpoint, ref surface) && Hierarchy.FindHardpoint(GetIndex(), archetype.BayExternalHardpoint, ref external))
        {
            Hierarchy.HardpointPosition(surface, archetype.BaySurfaceHardpoint, ref position, ref orientation);
            Vector outside = default;
            Hierarchy.HardpointPosition(external, archetype.BayExternalHardpoint, ref outside);
            velocity = outside - position;
        }
        else
        {
            position = Link.CommonObject.GetPosition();
            orientation = Link.CommonObject.GetOrientation();
            velocity = -orientation.GetJ();
        }

        velocity.Resize((float)((GameRandom.NextSingle() * 0.5 + 0.75) * GameConstants.JettisonedCargoVelocity));
        velocity = velocity + GetVelocity();
    }

    public override void ApplyDamageList(DamageList damage)
    {
        if (damage.GetCause() == DamageCause.CruiseDisruptor && CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            ToggleCruise(false, true, 0);
        }

        base.ApplyDamageList(damage);
    }

    public override void Connect(StarSystem? system, PhysicsSystem.CreateParameters? parameters)
    {
        base.Connect(system, parameters);
        JumpGate = 0;
    }

    public override bool LightFuse(uint inflictor, in IdString fuse, ushort subObject, float startTime, float lifetime)
    {
        bool lit = base.LightFuse(inflictor, fuse, subObject, startTime, lifetime);
        if (lit && fuse.Id == GameConstants.DeathCommFuse.Id)
        {
            Ship? ship = CommonShip();
            TellFollowers(ship.FormationFollowers, GetId());
            TellFollowers(ship.Followers, GetId());
        }
        return lit;
    }

    public ushort AllocateEquipmentId()
    {
        if (CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            return EquipmentIdMaker.CreateEquipmentId();
        }

        GameLog.Error("ServerShip.AllocateEquipmentId: Player tried to allocate id!");
        return SubObjectIds.None;
    }

    public override void GetLoot(EquipmentItemVector loot)
    {
        base.GetLoot(loot);
        foreach (EquipmentItem item in Jettisoned)
        {
            loot.Equip.Add(item.Clone());
        }
    }

    public void RequestResponse(uint type, uint response, uint parameter)
    {
        if (RequestCallback != null)
        {
            if (!RequestCallback.Response(type, response, parameter))
            {
                RequestCallback = null;
                RequestPending = false;
            }
            return;
        }

        uint client = CommonSimpleObject().GetOwnerPlayer();
        ServerModule.Current._client!.SendRequestReturned(client, GetId(), type, (int)response, (int)parameter);
        RequestPending = type == ShipRequest.Dock && response == 3;
    }

    public override void SetThrottle(float throttle)
    {
        CommonShip().SetThrottle(throttle);
    }

    public override void SetAxisThrottle(in Vector throttle)
    {
        CommonShip().Steering.SetAxisThrottle(throttle);
    }

    public override void SetNudgeVector(in Vector nudge)
    {
        CommonShip().SetNudgeVector(nudge);
    }

    public override void SetStrafeDirection(StrafeDirection direction)
    {
        if (CommonShip().GetStrafeDirection() != direction)
        {
            EquipTraverser traverser = new(EquipType.Engine);
            EngineEquip? engine;
            while ((engine = EngineEquip.Cast(CommonShip().EquipManager.Traverse(traverser))) != null)
            {
                if (!engine.IsActive())
                {
                    ToggleItem(engine.GetId(), true, 0);
                }
            }
            CommonShip().SetStrafeDirection(direction);
        }
    }

    public override void ReportLaunchComplete(uint @base)
    {
        if (LaunchInvulnerable)
        {
            LaunchInvulnerable = false;

            Invulnerability invulnerability = default;
            invulnerability.Id = Invulnerability.Launch;
            invulnerability.Invulnerable = false;
            invulnerability.PlayerProof = false;
            invulnerability.MaxHitPointsLoss = 1.0f;
            SetInvulnerability(invulnerability);

            ShipEventMessage message = new();
            message.Parameter = @base;
            message.Ship = GetId();
            Controllers.SendToAll((int)ControllerMessage.LaunchComplete, message);
        }
    }

    public override void ReportJumpInComplete(uint message)
    {
        ShipEventMessage @event = new();
        @event.Parameter = message;
        @event.Ship = GetId();
        Controllers.SendToAll((int)ControllerMessage.JumpInComplete, @event);

        Invulnerability invulnerability = default;
        invulnerability.Id = Invulnerability.Docking;
        invulnerability.Invulnerable = false;
        invulnerability.PlayerProof = false;
        invulnerability.MaxHitPointsLoss = 1.0f;
        SetInvulnerability(invulnerability);
    }

    public override void JettisonCargo(ushort id, uint count, uint client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        CargoEquip? cargo = CargoEquip.Cast(CommonShip().EquipManager.FindById(id));
        if (cargo == null)
        {
            return;
        }

        uint units = count < cargo.GetCount() ? count : cargo.GetCount();

        JettisonMessage message = new();
        message.Ship = GetId();
        message.Good = GoodList.GetGoodId(cargo.GetArchetype().GetId());
        message.Count = units;
        Controllers.SendToAll((int)ControllerMessage.Jettison, message);

        CargoPodEquip? container = cargo.GetContainer();
        if (container != null)
        {
            DamageList damage = new();
            damage.SetCause(DamageCause.Tractor);
            damage.SetInflictorId(GetId());
            damage.SetInflictorOwnerPlayer(CommonSimpleObject().GetOwnerPlayer());
            DestroyEquipment(container, DamageEntry.SubObjectFate.Loot, damage);
            ApplyDamageList(damage);
            return;
        }

        EquipmentItem item = new();
        if (!cargo.GetEquipmentItem(item))
        {
            return;
        }
        item.SetCount((int)units);
        Jettisoned.Add(item);
        CommonShip().OpenBay();
        if (!GameMode.IsSinglePlayer())
        {
            cargo.RemoveFromStack(units);
        }
        StarSystem.JettisonCargo(this, id, units);
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, int client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == 0)
        {
            Ship? ship = CommonShip();
            if (ship.GetTarget() != target || ship.GetSubTarget() != subObject)
            {
                changed = true;
                ship.SetTarget(target);
                ship.SetSubTarget(subObject);
            }
        }

        if (client != 0 || changed)
        {
            StarSystem.SetGunTarget(GetId(), SubObjectIds.None, target, subObject, client);
        }
    }

    public override void ToggleCruise(bool active, bool disrupted, int client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == 0)
        {
            EquipTraverser traverser = new(EquipType.Engine);
            EngineEquip? engine;
            while ((engine = EngineEquip.Cast(CommonShip().EquipManager.Traverse(traverser))) != null)
            {
                if (engine.IsCruiseEngaged() == active)
                {
                    continue;
                }

                changed = true;
                if (active && client == 0)
                {
                    ToggleThrusters(false, 0);
                }
                engine.EngageCruise(active, disrupted);
            }
        }

        if (client != 0 || changed)
        {
            StarSystem.ToggleCruise(GetId(), active, disrupted, client);
        }
    }

    public override void ToggleThrusters(bool active, int client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == 0)
        {
            bool cruise = false;
            EquipTraverser engineTraverser = new(EquipType.Engine);
            EngineEquip? engine;
            while ((engine = EngineEquip.Cast(CommonShip().EquipManager.Traverse(engineTraverser))) != null)
            {
                cruise = cruise || engine.IsCruiseEngaged();
            }
            if (!(client == 0 && active && cruise))
            {
                if (client == 0 && active)
                {
                    engineTraverser = new EquipTraverser(EquipType.Engine);
                    Equip? equippedEngine;
                    while ((equippedEngine = CommonShip().EquipManager.Traverse(engineTraverser)) != null)
                    {
                        if (!equippedEngine.IsActive())
                        {
                            ToggleItem(equippedEngine.GetId(), true, 0);
                        }
                    }
                }

                EquipTraverser traverser = new(EquipType.Thruster);
                Equip? thruster;
                while ((thruster = CommonShip().EquipManager.Traverse(traverser)) != null)
                {
                    if (thruster.IsActive() != active)
                    {
                        changed = true;
                        thruster.Activate(active);
                    }
                }
            }
        }

        if (client != 0 || changed)
        {
            StarSystem.ToggleThrusters(GetId(), active, client);
        }
    }

    public override void RequestEvent(uint type, uint target, uint parameter, bool noTimeout, IRequestCallback? callback)
    {
        if (RequestPending)
        {
            return;
        }

        RequestCallback = callback;
        RequestPending = true;
        switch (type)
        {
            case ShipRequest.Dock:
            {
                DockRequestMessage message = new();
                message.Ship = GetId();
                message.Target = target;
                message.System = StarSystem.GetId();
                message.NoTimeout = noTimeout;
                Controllers.SendToAll((int)ControllerMessage.DockRequest, message);
            }
                break;

            case ShipRequest.Formation:
            {
                ShipRequestMessage message = new();
                message.Ship = GetId();
                message.Target = target;
                message.System = StarSystem.GetId();
                Controllers.SendToAll((int)ControllerMessage.FormationRequest, message);
            }
                break;

            case ShipRequest.Lane:
            {
                LaneRequestMessage message = new();
                message.Ship = GetId();
                message.Target = target;
                message.Parameter = parameter;
                message.System = StarSystem.GetId();
                Controllers.SendToAll((int)ControllerMessage.LaneRequest, message);
            }
                break;

            default:
                RequestPending = false;
                break;
        }
    }

    public override void RequestCancel(uint type, uint target, uint parameter)
    {
        RequestCallback = null;
        RequestPending = false;

        ShipRequestMessage message = new();
        message.Ship = GetId();
        message.Target = target;
        switch (type)
        {
            case ShipRequest.Dock:
                message.System = parameter;
                Controllers.SendToAll((int)ControllerMessage.DockCancel, message);
                break;

            case ShipRequest.Formation:
                message.System = StarSystem.GetId();
                Controllers.SendToAll((int)ControllerMessage.FormationCancel, message);
                break;

            case ShipRequest.Lane:
                message.System = StarSystem.GetId();
                Controllers.SendToAll((int)ControllerMessage.LaneCancel, message);
                break;
        }

        Invulnerability invulnerability = default;
        invulnerability.Id = Invulnerability.Docking;
        invulnerability.Invulnerable = false;
        invulnerability.PlayerProof = false;
        invulnerability.MaxHitPointsLoss = 1.0f;
        SetInvulnerability(invulnerability);
    }

    public override void StopTradelane()
    {
        CommonShip().StopTradelane();
        Ship? ship = CommonShip();
        uint exitRing = ship.GetTradelaneExitRing();
        uint entranceRing = ship.GetTradelaneEntranceRing();
        uint id = GetId();
        StarSystem.StopTradelane(id, entranceRing, exitRing);
    }

    public override int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        if (CommonShip().GoTradelane(entrance, exit, this, instant) != 0)
        {
            return -5;
        }
        StarSystem.GoTradelane(GetId(), entrance.GetId(), exit != null ? exit.GetId() : 0, instant);
        return 0;
    }

    public override void SetFormationOffset(in Vector offset)
    {
        CommonShip().FormationOffset = offset;

        uint client = CommonSimpleObject().GetOwnerPlayer();
        if (client != 0)
        {
            SpaceObject? leader = null;
            GetFormationLeader(ref leader);
            Vector sent = offset;
            ServerModule.Current._client!.SendFormationUpdate(client, leader != null ? leader.GetId() : 0, ref sent);
        }
    }

    public override void SetFormationLeader(SpaceObject? leader)
    {
        CommonShip().FormationLeader.CopyFrom(leader);

        uint client = CommonSimpleObject().GetOwnerPlayer();
        if (client != 0)
        {
            Vector offset = default;
            GetFormationOffset(ref offset);
            ServerModule.Current._client!.SendFormationUpdate(client, leader != null ? leader.GetId() : 0, ref offset);
        }
    }

    public override void AddFormationFollower(SpaceObject? follower)
    {
        CommonShip().AddFormationFollower(follower);
    }

    public override void RemoveFormationFollower(SpaceObject? follower)
    {
        CommonShip().RemoveFormationFollower(follower);
    }

    public override int GetFormationFollowerCount()
    {
        return CommonShip().GetFormationFollowerCount();
    }

    public override void SetFollowOffset(in Vector offset)
    {
        CommonShip().SetFollowOffset(offset);
    }

    public override void SetFollowLeader(SpaceObject? leader)
    {
        CommonShip().SetFollowLeader(leader);
    }

    public override void AddFollowFollower(SpaceObject? follower)
    {
        CommonShip().AddFollowFollower(follower);
    }

    public override void RemoveFollowFollower(SpaceObject? follower)
    {
        CommonShip().RemoveFollowFollower(follower);
    }

    internal const float ZoneDamageDelay = 1.0f;

    internal const float ZoneDamageMinimum = 0.01f;

    internal static void TellFollowers(List<Watcher<SpaceObject>> followers, uint leader)
    {
        foreach (Watcher<SpaceObject> watcher in followers)
        {
            SpaceObject? follower = watcher.Get();
            if (follower == null || follower.IsPlayer())
            {
                continue;
            }

            BehaviorManager? behavior = ObjectCast.To<Ship>(follower.GetCommonObject()).GetBehaviorInterface();
            if (behavior != null)
            {
                BehaviorEvent message = new();
                message.Type = BehaviorMessage.Dying;
                message.Data = leader;
                behavior.Receive(message);
            }
        }
    }
}
