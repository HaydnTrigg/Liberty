using System;
using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public abstract class ServerEquippedObject : ServerObject
{
    public class Docking
    {
        public int DockIndex;

        public ObjectId ShipId;
    }

    public EquippedObject CommonEquippedObject()
    {
        return Link.CommonObject as EquippedObject ?? throw new InvalidOperationException("The server object is linked to no equipped object.");
    }

    public ClientId GetOwnerPlayer()
    {
        return CommonSimpleObject().GetOwnerPlayer();
    }

    public global::System.Collections.Generic.LinkedList<ServerEquippedObject.Docking> Dockings = new();

    public float DecayTimer;

    public global::System.Collections.Generic.List<ServerEquipment> Equipment = new();

    public global::System.Collections.Generic.List<ServerFuse> Fuses = new();

    public bool Dying;

    public ServerEquippedObject()
    {
        DecayTimer = 0.0f;
        Dying = false;
    }

    protected override void Destruct()
    {
        Dockings.Clear();
        DisconnectEquipment();
        foreach (var fuse in Fuses)
        {
            fuse.Delete();
        }
        base.Destruct();
    }

    public override bool IsDying()
    {
        return IsFuseBurning();
    }

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        List<ushort> fired = new();
        SimpleObject? gunTarget = null;
        ushort gunSubTarget = SubObjectIds.None;

        for (uint gunIndex = 0; gunIndex < count; gunIndex++)
        {
            ServerEquipment? server = FindServerEquipment(guns[(int)gunIndex]);
            if (server == null)
            {
                continue;
            }

            Equip? equipment = server.Equipment;
            if (equipment == null || LauncherEquip.Cast(equipment) == null)
            {
                continue;
            }
            ServerLauncher launcher = (ServerLauncher)server;

            bool launched;
            if (client == ClientId.Local || client == ClientId.None)
            {
                if (target == null || ((LauncherEquip)equipment).RequiredProjectile.ForceGunOrientation)
                {
                    launcher.FireForward(client);
                    continue;
                }
                launched = launcher.Fire(RequireTarget(target));
            }
            else
            {
                launched = launcher.FireRemote(RequireTarget(target));
            }

            GunEquip? gun = launched ? GunEquip.Cast(equipment) : null;
            if (gun != null && gun.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None)
            {
                fired.Add(gun.GetId());
                if (gunTarget == null)
                {
                    gun.GetTarget(ref gunTarget, ref gunSubTarget);
                }
            }
        }

        if (fired.Count != 0)
        {
            Vector position = RequireTarget(target);
            if (!GameMode.IsSinglePlayer() && gunTarget != null)
            {
                Transform transform = gunTarget.GetTransform();
                position = transform.InverseRotateTranslate(RequireTarget(target));
            }
            RequiredSystem.GunsFired(GetId(), fired, position, client);
        }
    }

    public override ObjectResult TractorSingle(ushort tractor, SpaceObject? @object, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return ObjectResult.Failed;
        }
        if (@object == null)
        {
            return ObjectResult.Invalid;
        }

        ObjectResult result = ObjectResult.Ok;
        if (client == ClientId.Local)
        {
            client = ClientId.None;
        }

        if (!GameMode.IsSinglePlayer() || client == ClientId.None)
        {
            TractorEquip? beam = TractorEquip.Cast(CommonEquippedObject().EquipManager.FindById(tractor));
            if (beam == null)
            {
                result = ObjectResult.NotFound;
            }
            else if (beam.AddTarget(@object.GetCommonObject() as Loot) != TractorFailureCode.Ok)
            {
                result = ObjectResult.Failed;
            }
        }

        if (client != ClientId.None || result == ObjectResult.Ok)
        {
            TractorRequest request = new();
            request.Ship = GetId();
            request.Tractor = tractor;
            request.Objects.Add(@object.GetId());
            StarSystem.TractorObjects(client, request);
        }
        return result;
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        ObjectResult result = ObjectResult.Ok;
        if (client == ClientId.Local)
        {
            client = ClientId.None;
        }

        if (!GameMode.IsSinglePlayer() || client == ClientId.None)
        {
            TractorEquip? beam = TractorEquip.Cast(CommonEquippedObject().EquipManager.FindById(tractor));
            if (beam == null)
            {
                result = ObjectResult.NotFound;
            }
            else
            {
                int count = 0;
                foreach (var @object in objects)
                {
                    if (@object != null && beam.AddTarget(@object.GetCommonObject() as Loot) == TractorFailureCode.Ok)
                    {
                        count++;
                    }
                }
                if (count == 0)
                {
                    result = ObjectResult.Invalid;
                }
            }
        }

        if (client != ClientId.None || result == ObjectResult.Ok)
        {
            TractorRequest request = new();
            request.Ship = GetId();
            request.Tractor = tractor;
            foreach (var @object in objects)
            {
                request.Objects.Add(@object.GetId());
            }
            StarSystem.TractorObjects(client, request);
        }
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        ObjectResult result = ObjectResult.Ok;
        if (client == ClientId.Local)
        {
            client = ClientId.None;
        }

        bool set = false;
        if (!GameMode.IsSinglePlayer() || client == ClientId.None)
        {
            Equip? equipment = CommonEquippedObject().EquipManager.FindById(gun);
            if (equipment == null || equipment.IsDestroyed())
            {
                result = ObjectResult.NotFound;
            }
            else
            {
                GunEquip? gunEquipment = GunEquip.Cast(equipment);
                if (gunEquipment == null)
                {
                    result = ObjectResult.Invalid;
                }
                else
                {
                    SimpleObject? simple = target?.GetCommonObject() as SimpleObject;
                    set = gunEquipment.SetTarget(simple, subObject);
                }
            }
        }

        if (client != ClientId.None || (set && result == ObjectResult.Ok))
        {
            StarSystem.SetGunTarget(GetId(), gun, target, subObject, client);
        }
    }

    public override void ToggleItem(ushort id, bool active, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return;
        }

        ObjectResult result = ObjectResult.Ok;
        if (client == ClientId.Local)
        {
            client = ClientId.None;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == ClientId.None)
        {
            Equip? equipment = CommonEquippedObject().EquipManager.FindById(id);
            if (equipment == null || equipment.IsDestroyed())
            {
                result = ObjectResult.NotFound;
            }
            else if (!active && equipment.GetType() == EquipType.Engine && IsThrusting((Ship)CommonSimpleObject()))
            {
                result = ObjectResult.Failed;
            }
            else if (equipment.IsActive() != active)
            {
                equipment.Activate(active);
                changed = true;
            }
        }

        if (client != ClientId.None || (changed && result == ObjectResult.Ok))
        {
            StarSystem.ActivateEquipment(GetId(), id, active, client);
        }
    }

    public override ObjectResult UseItem(ushort id, uint count, ClientId client)
    {
        if (StarSystem == null || IsDead())
        {
            return ObjectResult.Failed;
        }

        CargoEquip? cargo = CargoEquip.Cast(CommonEquippedObject().EquipManager.FindById(id));
        if (cargo == null)
        {
            GameLog.Warning("UseItem: the target item of the client's request was not found.");
            return ObjectResult.NotFound;
        }

        if (cargo.GetCount() < count)
        {
            count = cargo.GetCount();
        }

        int used = 0;
        switch (cargo.GetArchetype().GetClassType())
        {
            case Archetype.ClassType.RepairKit:
                used = UseRepairKits(cargo.GetArchetype(), (int)count);
                break;

            case Archetype.ClassType.ShieldBattery:
                used = UseShieldBatteries(cargo.GetArchetype(), (int)count);
                break;

            default:
                return ObjectResult.Failed;
        }

        if (used <= 0)
        {
            return ObjectResult.Failed;
        }

        cargo.RemoveFromStack((uint)used);
        StarSystem.UseItem(this, id, (uint)used);
        return ObjectResult.Ok;
    }

    public int UseRepairKits(Archetype.Equipment kit, int count)
    {
        if (CommonEquippedObject().GetRelativeHealth() >= 1.0f)
        {
            return 0;
        }

        DamageList repair = new();
        repair.SetCause(DamageCause.RepairKit);
        repair.SetInflictorId(GetId());
        repair.SetInflictorOwnerPlayer(CommonSimpleObject().GetOwnerPlayer());

        float hitPoints = CommonEquippedObject().GetHitPoints();
        float maxHitPoints = CommonEquippedObject().GetMaxHitPoints();

        float needed = (maxHitPoints - hitPoints) / kit.HitPoints;
        int used = FloatToInt(needed);
        if (needed - used > 0.05f)
        {
            used++;
        }
        if (count < used)
        {
            used = count;
        }

        if (used > 0)
        {
            float repaired = used * kit.HitPoints + hitPoints;
            repair.AddDamageEntry(SubObjectIds.Root, maxHitPoints < repaired ? maxHitPoints : repaired, DamageEntry.SubObjectFate.Alive);
            ApplyDamageList(repair);
        }
        return used;
    }

    public int UseShieldBatteries(Archetype.Equipment battery, int count)
    {
        float lowest = 1.0f;
        Equip? shield = null;

        EquipTraverser traverser = new(EquipType.Shield);
        for (Equip? equipment = CommonEquippedObject().EquipManager.Traverse(traverser); equipment != null;
            equipment = CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            float health = equipment.GetRelativeHealth();
            if (health < lowest && equipment.GetMaxHitPoints() > 0.0f)
            {
                lowest = health;
                shield = equipment;
            }
        }

        if (shield == null)
        {
            return 0;
        }

        DamageList damage = new();
        damage.SetCause(DamageCause.ShieldBattery);
        damage.SetInflictorId(GetId());
        damage.SetInflictorOwnerPlayer(GetOwnerPlayer());

        float hitPoints = shield.GetHitPoints();
        float maxHitPoints = shield.GetMaxHitPoints();
        float needed = (maxHitPoints - hitPoints) / battery.HitPoints;
        int used = FloatToInt(needed);
        if (needed - used > 0.05f)
        {
            used++;
        }
        if (count < used)
        {
            used = count;
        }

        if (used > 0)
        {
            float charged = used * battery.HitPoints + hitPoints;
            damage.AddDamageEntry(shield.GetId(), maxHitPoints < charged ? maxHitPoints : charged, DamageEntry.SubObjectFate.Alive);
            ApplyDamageList(damage);
        }
        return used;
    }

    public ActivateResult Activate(bool active, uint index)
    {
        return CommonEquippedObject().Activate(active, index);
    }

    public void AddDocking(int dock, ObjectId ship)
    {
        ServerEquippedObject.Docking docking = new();
        docking.DockIndex = dock;
        docking.ShipId = ship;
        Dockings.AddLast(docking);
        RequiredSystem.AddActive(this);
    }

    public void RemoveDocking(int dock, ObjectId ship)
    {
        for (LinkedListNode<ServerEquippedObject.Docking>? node = Dockings.First; node != null; node = node.Next)
        {
            if (node.Value.ShipId == ship && (dock < 0 || node.Value.DockIndex == dock))
            {
                Dockings.Remove(node);
                RequiredSystem.RemoveActive(this);
                return;
            }
        }
    }

    public void UpdateDocking()
    {
        EquippedObject equippedObject = CommonEquippedObject();
        LinkedListNode<ServerEquippedObject.Docking>? node = Dockings.First;
        while (node != null)
        {
            LinkedListNode<ServerEquippedObject.Docking>? next = node.Next;
            ServerObject? ship = RequiredSystem.Find(node.Value.ShipId, ObjectTypeSet.Ships);
            if (ship == null)
            {
                Dockings.Remove(node);
                node = next;
                RequiredSystem.RemoveActive(this);
                continue;
            }

            Archetype.DockHardpointInfo dock = equippedObject.EquippedArchetype().DockInfo[node.Value.DockIndex];

            Vector position = default;
            Matrix3 orientation = default;
            equippedObject.GetLaunchPoint(ref position, ref orientation, node.Value.DockIndex);

            int hardpoint = 0;
            global::Liberty.Engine.Scene.HardpointInfo mountInfo = default;
            Hierarchy.FindHardpointInObjectSpace(ship.GetIndex(), "hpmount", ref hardpoint, ref mountInfo);
            Transform mount = new(mountInfo.Orientation, mountInfo.Point);
            Transform world = EngineHost.Engine.GetTransform(ship.GetIndex()) * mount;

            Vector offset = world.Translation - position;
            if (offset.MagnitudeSquared() >= dock.Radius * dock.Radius)
            {
                node = node.Next;
                continue;
            }

            ObjectType type = GetObjectType();
            if (type is ObjectType.None or ObjectType.JumpGate or ObjectType.AirlockGate or ObjectType.JumpHole)
            {
                RequiredSystem.JumpOut(ship, this);
            }
            else
            {
                bool lands = !(dock.Type == TerminalType.MoorSmall || dock.Type == TerminalType.MoorMedium ||
                    dock.Type == TerminalType.MoorLarge);
                RequiredSystem.QueueDock(ship, this, CommonEquippedObject().GetDockTarget(), lands);
            }

            next = node.Next;
            Dockings.Remove(node);
            node = next;
            RequiredSystem.RemoveActive(this);
        }
    }

    public bool IsDocking(ObjectId ship)
    {
        foreach (var docking in Dockings)
        {
            if (docking.ShipId == ship)
            {
                return true;
            }
        }
        return false;
    }

    public override void Kill()
    {
        for (int dockingIndex = 0; dockingIndex < Dockings.Count; dockingIndex++)
        {
            RequiredSystem.RemoveActive(this);
        }

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            CommonEquippedObject().Disconnect((SpaceObject)this);
        }

        base.Kill();
    }

    public void InitializeEquipment()
    {
        ConnectEquipment();

        EquippedObject equippedObject = CommonEquippedObject();
        foreach (var fuse in equippedObject.EquippedArchetype().FuseIgnitions)
        {
            if (equippedObject.GetHitPoints() <= fuse.HitPoints)
            {
                LightFuse(ObjectId.None, fuse.Fuse, SubObjectIds.Root, fuse.StartTime, -1.0f);
            }
        }

        CollisionGroupTraverser traverser = new();
        for (CollisionGroupInstance? group = equippedObject.CollisionGroupManager.Traverse(traverser); group != null;
            group = equippedObject.CollisionGroupManager.Traverse(traverser))
        {
            foreach (var fuse in group.FuseIgnitions())
            {
                if (group.GetHitPoints() <= fuse.HitPoints)
                {
                    LightFuse(ObjectId.None, fuse.Fuse, group.GetId(), fuse.StartTime, -1.0f);
                }
            }
        }
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        if (CommonEquippedObject().Recovers)
        {
            double now = Timing.Read();

            DamageList damage = new();
            damage.SetCause(DamageCause.Recovery);
            if (CommonEquippedObject().GetRelativeHealth() <= 0.0 && now - LastDamageTime > RecoveryTime)
            {
                damage.AddDamageEntry(SubObjectIds.Root, CommonEquippedObject().GetMaxHitPoints(), DamageEntry.SubObjectFate.Alive);
            }

            foreach (var server in Equipment)
            {
                Equip? equipment = server.Equipment;
                LauncherEquip? launcher = LauncherEquip.Cast(equipment);
                if (launcher != null && launcher.IsDisabled() &&
                    now - ((ServerLauncher)server).LastDamageTime > RecoveryTime)
                {
                    damage.AddDamageEntry(launcher.GetId(), launcher.GetMaxHitPoints(), DamageEntry.SubObjectFate.Alive);
                }
            }

            if (damage.DamageEntries.Count != 0)
            {
                ApplyDamageList(damage);
            }
        }

        UpdateDocking();

        foreach (var server in Equipment)
        {
            server.Update(delta);
        }

        DecayTimer += delta;
        if (DecayTimer > CargoDecayInterval)
        {
            DecayCargo(DecayTimer);
            DecayTimer = 0.0f;
        }

        for (int index = 0; index < Fuses.Count; index++)
        {
            Fuses[index].Burn(delta);
        }

        return !IsDead();
    }

    public override bool ObjectDestroyed(DestroyType type, ObjectId killer)
    {
        if (!Dying)
        {
            Dying = true;
            if (CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
            {
                if (type == DestroyType.Fuse)
                {
                    DeathFuseMessage fuse = new();
                    fuse.System = RequiredSystem.GetId();
                    fuse.Object = GetId();
                    fuse.Time = 0.0f;
                    Controllers.SendToAll(fuse);

                    if (fuse.Time > 0.0f && LightFuse(killer, GameConstants.DeathCommFuse, SubObjectIds.None, 0.0f, fuse.Time))
                    {
                        BehaviorManager? behavior = CommonEquippedObject().GetBehaviorInterface();
                        if (behavior != null)
                        {
                            behavior.Receive(new DyingEvent { Ship = GetId() });
                        }

                        for (int dockingIndex = 0; dockingIndex < Dockings.Count; dockingIndex++)
                        {
                            RequiredSystem.RemoveActive(this);
                        }

                        CommonEquippedObject().Disconnect((SpaceObject)this);
                        return false;
                    }
                }
            }
            else if (!GameMode.IsSinglePlayer() && type == DestroyType.Fuse && IsPlayer())
            {
                ServerChat.SendGroupMessageToAll(GroupMessageType.MemberDied, GetOwnerPlayer());
            }
        }

        CommonSimpleObject().SetHitPoints(0.0f);

        ObjectDestroyedMessage destroyed = new();
        destroyed.Object = GetId();
        destroyed.Killer = killer;
        destroyed.System = RequiredSystem.GetId();
        destroyed.Type = type;
        destroyed.OwnerPlayer = CommonSimpleObject().GetOwnerPlayer();
        destroyed.Position = GetPosition();
        if (type == DestroyType.Fuse)
        {
            GetLoot(destroyed.Loot);
        }
        Controllers.SendToAll(destroyed);

        RequiredSystem.ObjectDestroyed(this, type);
        Kill();

        if (type == DestroyType.Fuse)
        {
            Explode();
            if (GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
            {
                DropLoot(destroyed.Loot);
            }
        }
        return true;
    }

    public void Explode()
    {
        Archetype.EquippedObject? archetype = CommonEquippedObject().EquippedArchetype();
        if (archetype.ExplosionArchetype.IsEmpty())
        {
            return;
        }

        Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
        if (IsDamagingExplosion(explosion))
        {
            ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
            @event.SourceId = GetId();
            @event.AttackerId = GetId();
            @event.Cause = DamageCause.Explosion;
            @event.Position = GetPosition();
            @event.CollisionGroup = PhysicsSystem.GetCollisionGroup(CommonSimpleObject());
            RequiredSystem.Explosion(@event);
        }
    }

    public virtual void GetLoot(EquipmentItemVector loot)
    {
        EquipmentItem item = new();
        EquipTraverser traverser = new();
        for (Equip? equipment = CommonEquippedObject().EquipManager.Traverse(traverser); equipment != null;
            equipment = CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            if (!equipment.IsDestroyed() && equipment.GetType() != EquipType.CargoPod && equipment.IsLootable() && equipment.GetEquipmentItem(item))
            {
                loot.Equip.Add(item.Clone());
            }
        }
    }

    public void DropLoot(EquipmentItemVector loot)
    {
        List<LootLaunch> launches = new(loot.Equip.Count);

        int count = 0;
        foreach (var item in loot.Equip)
        {
            if (count >= MaxLootPerItem)
            {
                break;
            }
            count += MakeLoot(item, launches);
        }

        if (launches.Count != 0)
        {
            RequiredSystem.CreateLoot(GetId(), LootKind.Dropped, global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(launches), (uint)launches.Count);
        }
    }

    public void ConnectEquipment()
    {
        DisconnectEquipment();

        EquipTraverser traverser = new();
        for (Equip? equipment = CommonEquippedObject().EquipManager.Traverse(traverser); equipment != null;
            equipment = CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            CreateServerEquipment(equipment.GetId());
        }
    }

    public void DisconnectEquipment()
    {
        foreach (var server in Equipment)
        {
            server.Delete();
        }
        Equipment.Clear();
    }

    public void CreateServerEquipment(ushort id)
    {
        Equip equipment = CommonEquippedObject().EquipManager.RequireById(id);
        switch (equipment.GetType())
        {
            case EquipType.Tractor:
                Equipment.Add(new ServerTractor(equipment, this));
                break;

            case EquipType.Thruster:
                Equipment.Add(new ServerThruster(equipment, this));
                break;

            case EquipType.RepairDroid:
                Equipment.Add(new ServerRepairDroid(equipment, this));
                break;

            case EquipType.Gun:
                Equipment.Add(new ServerGun(equipment, this));
                break;

            case EquipType.MineDropper:
                Equipment.Add(new ServerMineDropper(equipment, this));
                break;

            case EquipType.CountermeasureDropper:
                Equipment.Add(new ServerCounterMeasureDropper(equipment, this));
                break;
        }
    }

    public ServerEquipment? FindServerEquipment(ushort id)
    {
        Equip? equipment = CommonEquippedObject().EquipManager.FindById(id);
        foreach (var server in Equipment)
        {
            if (server.Equipment == equipment)
            {
                return server;
            }
        }
        return null;
    }

    public void DamageRoot(float hitPoints, bool relative, DamageList damage)
    {
        if (relative)
        {
            if (hitPoints >= 0.0f)
            {
                DamageHull(hitPoints, damage);
            }
        }
        else if (CommonEquippedObject().GetHitPoints() - hitPoints > 0.0f)
        {
            DamageHull(hitPoints, damage);
        }
    }

    public void DestroyGroup(string? group, DamageEntry.SubObjectFate fate, DamageList damage)
    {
        CollisionGroupInstance? archetypeGroup = CommonEquippedObject().CollisionGroupManager.FindByName(group);
        if (archetypeGroup == null)
        {
            return;
        }
        DestroyCollisionGroup(archetypeGroup, fate, damage, true);
    }

    public void DamageGroup(string? group, float hitPoints, bool relative, DamageList damage)
    {
        CollisionGroupInstance? archetypeGroup = CommonEquippedObject().CollisionGroupManager.FindByName(group);
        if (archetypeGroup == null)
        {
            return;
        }

        if (relative)
        {
            if (hitPoints >= 0.0f)
            {
                DamageCollisionGroup(archetypeGroup, hitPoints, damage);
            }
        }
        else
        {
            float loss = archetypeGroup.GetHitPoints() - hitPoints;
            if (loss > 0.0f)
            {
                DamageCollisionGroup(archetypeGroup, loss, damage);
            }
        }
    }

    public void DestroyHardpointAttachment(string? hardpoint, DamageEntry.SubObjectFate fate, DamageList damage)
    {
        ExternalEquip? equipment = CommonEquippedObject().EquipManager.FindByHardpoint(hardpoint);
        if (equipment == null)
        {
            return;
        }
        DestroyEquipment(equipment, fate, damage);
    }

    public void DamageHardpointAttachment(string? hardpoint, float hitPoints, bool relative, DamageList damage)
    {
        ExternalEquip? equipment = CommonEquippedObject().EquipManager.FindByHardpoint(hardpoint);
        if (equipment == null)
        {
            return;
        }

        if (relative)
        {
            DamageEquipment(equipment, hitPoints, damage);
        }
        else
        {
            float loss = equipment.GetHitPoints() - hitPoints;
            if (loss > 0.0f)
            {
                DamageEquipment(equipment, loss, damage);
            }
        }
    }

    public void DumpCargo(string? hardpoint, DamageList damage)
    {
        EquipTraverser traverser = new(EquipType.Cargo);
        for (CargoEquip? cargo = (CargoEquip?)CommonEquippedObject().EquipManager.Traverse(traverser); cargo != null;
            cargo = (CargoEquip?)CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            if (cargo.GetContainer() != null)
            {
                continue;
            }

            EquipmentItem item = new();
            if (!cargo.GetEquipmentItem(item))
            {
                continue;
            }

            ClientId inflictor = damage.GetInflictorOwnerPlayer();
            if (Link.CommonObject is Solar && !LootAllowed(inflictor, Link.CommonObject))
            {
                continue;
            }

            if (hardpoint != null)
            {
                item.SetHardpoint(hardpoint);
            }

            List<LootLaunch> loot = new();
            if (MakeLoot(item, loot) != 0)
            {
                RequiredSystem.CreateLoot(GetId(), LootKind.Dropped, global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(loot), (uint)loot.Count);
            }

            damage.AddDamageEntry(cargo.GetId(), 0.0f, DamageEntry.SubObjectFate.Destroyed);
            NoteLootVisit(Link.CommonObject, damage.GetInflictorOwnerPlayer());
        }
    }

    public void DestroyShields(DamageList damage)
    {
        EquipTraverser traverser = new(EquipType.Shield);
        for (Equip? shield = CommonEquippedObject().EquipManager.Traverse(traverser); shield != null;
            shield = CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            DamageShield(shield, -1.0f, damage);
        }
    }

    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        base.ProcessDamageHit(hit, damage);
        if (hit.SubObject == SubObjectIds.Root)
        {
            return;
        }

        if (SubObjectIds.IsCollisionGroupId(hit.SubObject))
        {
            CollisionGroupInstance? group = CommonEquippedObject().CollisionGroupManager.FindById(hit.SubObject);
            if (group != null)
            {
                DamageCollisionGroup(group, hit.Damage, damage);
            }
        }
        else if (SubObjectIds.IsEquipmentId(hit.SubObject))
        {
            Equip? equipment = CommonEquippedObject().EquipManager.FindById(hit.SubObject);
            if (equipment != null)
            {
                if (equipment.GetType() != EquipType.Shield)
                {
                    DamageEquipment(equipment, hit.Damage, damage);
                }
                else
                {
                    DamageShield(equipment, hit.Damage, damage);
                }
            }
        }
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        if (impact.SubObject == SubObjectIds.Root || impact.SubObject == SubObjectIds.None)
        {
            DamageHull(impact.Munition.HullDamage, damage);
            DamageEnergy(impact.Munition.EnergyDamage, damage);
        }
        else if (SubObjectIds.IsCollisionGroupId(impact.SubObject))
        {
            CollisionGroupInstance? group = equippedObject.CollisionGroupManager.FindById(impact.SubObject);
            if (group != null)
            {
                DamageCollisionGroup(group, impact.Munition.HullDamage, damage);
                DamageEnergy(impact.Munition.EnergyDamage, damage);
            }
        }
        else if (SubObjectIds.IsEquipmentId(impact.SubObject))
        {
            Equip? equipment = equippedObject.EquipManager.FindById(impact.SubObject);
            if (equipment != null)
            {
                if (equipment.GetType() != EquipType.Shield)
                {
                    DamageEquipment(equipment, impact.Munition.HullDamage, damage);
                    DamageEnergy(impact.Munition.EnergyDamage, damage);
                }
                else
                {
                    MunitionHitShield((ShieldEquip)equipment, impact.Munition, damage);
                }
            }
        }
    }

    public void MunitionHitShield(ShieldEquip shield, Archetype.Munition munition, DamageList damage)
    {
        float total = munition.HullDamage * ShieldConstants.HullDamageFactor + munition.EnergyDamage;
        DamageShield(shield, shield.GetWeaponModifier(munition.WeaponType) * total, damage);
    }

    public override void ProcessExplosionDamage(ExplosionDamageEvent explosion, DamageList damage)
    {
        if (!ProcessExplosionDamageShield(explosion, damage))
        {
            ProcessExplosionDamageHull(explosion, damage);
            ProcessExplosionDamageExternal(explosion, damage);
            ProcessExplosionDamageEnergy(explosion, damage);
        }
    }

    public virtual void ProcessExplosionDamageHull(ExplosionDamageEvent explosion, DamageList damage)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        float radius = 0.0f;
        Vector center = default;
        equippedObject.GetExplosionDamageBoundingSphere(ref radius, ref center);
        int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
        if (thirds != 0)
        {
            float hull = (thirds / 3.0f) * explosion.Explosion.HullDamage;
            DamageHull(equippedObject.GetArchetype().ExplosionResistance * hull, damage);
        }
    }

    public void ProcessExplosionDamageExternal(ExplosionDamageEvent explosion, DamageList damage)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        EquipTraverser traverser = new((EquipType.Attached & ~EquipType.Shield));
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null;
            equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            AttachedEquip attached = (AttachedEquip)equipment;
            float radius = 0.0f;
            Vector center = default;
            attached.GetRadius(ref radius);
            attached.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
            if (thirds != 0)
            {
                float hull = (thirds / 3.0f) * explosion.Explosion.HullDamage;
                DamageEquipment(attached, attached.AttachedEquipmentArchetype().ExplosionResistance * hull, damage);
            }
        }

        CollisionGroupTraverser groups = new();
        for (CollisionGroupInstance? group = equippedObject.CollisionGroupManager.Traverse(groups); group != null;
            group = equippedObject.CollisionGroupManager.Traverse(groups))
        {
            float radius = 0.0f;
            Vector center = default;
            group.GetRadius(ref radius);
            group.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
            if (thirds != 0)
            {
                float hull = (thirds / 3.0f) * explosion.Explosion.HullDamage;
                DamageCollisionGroup(group, group.ExplosionResistance() * hull, damage);
            }
        }
    }

    public void ProcessExplosionDamageEnergy(ExplosionDamageEvent explosion, DamageList damage)
    {
        EquippedObject equippedObject = CommonEquippedObject();
        if (equippedObject.GetMaxPower() < 0.0f || explosion.Explosion.EnergyDamage == 0.0f)
        {
            return;
        }

        Vector center = default;
        float radius = equippedObject.GetPhysicalRadius(ref center);
        int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
        if (thirds != 0)
        {
            float resistance = equippedObject.GetArchetype().ExplosionResistance;
            DamageEnergy((thirds / 3.0f) * explosion.Explosion.EnergyDamage * resistance, damage);
        }
    }

    public bool ProcessExplosionDamageShield(ExplosionDamageEvent explosion, DamageList damage)
    {
        bool shielded = false;
        EquippedObject equippedObject = CommonEquippedObject();

        EquipTraverser traverser = new(EquipType.Shield);
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null;
            equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            if (!equipment.IsFunctioning())
            {
                continue;
            }
            shielded = true;

            AttachedEquip shield = (AttachedEquip)equipment;
            float radius = 0.0f;
            Vector center = default;
            shield.GetRadius(ref radius);
            shield.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
            if (thirds != 0)
            {
                float total = (explosion.Explosion.HullDamage * ShieldConstants.HullDamageFactor +
                    explosion.Explosion.EnergyDamage) * (thirds / 3.0f);
                DamageShield(shield, shield.AttachedEquipmentArchetype().ExplosionResistance * total, damage);
            }
        }
        return shielded;
    }

    public void DestroyCargoPod(Equip pod, DamageEntry.SubObjectFate fate, DamageList damage)
    {
        CargoEquip? cargo = ((CargoPodEquip)pod).GetContents();
        if (cargo != null)
        {
            if (fate == DamageEntry.SubObjectFate.Loot || fate == DamageEntry.SubObjectFate.LootSilent)
            {
                ClientId inflictor = damage.GetInflictorOwnerPlayer();
                if (Link.CommonObject is not Solar || LootAllowed(inflictor, Link.CommonObject))
                {
                    EquipmentItem item = new();
                    if (fate == DamageEntry.SubObjectFate.Loot)
                    {
                        EquipmentLootMessage message = new();
                        message.System = RequiredSystem.GetId();
                        message.Object = GetId();
                        message.Inflictor = damage.GetInflictorId();
                        cargo.GetEquipmentItem(message.Item);
                        Controllers.SendToAll(message);
                        item.CopyFrom(message.Item);
                    }
                    else
                    {
                        cargo.GetEquipmentItem(item);
                    }

                    if (item.GetCount() > 0 && item.GetStatus() > 0.0f)
                    {
                        LootLaunch loot = new();
                        if (MakeEquipmentLoot(pod, loot))
                        {
                            loot.ContentsHitPoints = item.GetStatus() * loot.Contents.HitPoints;
                            loot.Units = (uint)item.GetCount();
                            RequiredSystem.CreateLoot(GetId(), damage.GetCause() == DamageCause.Tractor ? LootKind.Jettisoned : LootKind.Dropped, [loot], 1);
                            NoteLootVisit(Link.CommonObject, damage.GetInflictorOwnerPlayer());
                        }
                    }
                    else
                    {
                        fate = DamageEntry.SubObjectFate.Debris;
                    }
                }
                damage.AddDamageEntry(cargo.GetId(), 0.0f, DamageEntry.SubObjectFate.Destroyed);
            }
            else if (fate == DamageEntry.SubObjectFate.Debris)
            {
                DestroyEquipment(cargo, DamageEntry.SubObjectFate.Loot, damage);
            }
            else
            {
                damage.AddDamageEntry(cargo.GetId(), 0.0f, DamageEntry.SubObjectFate.Destroyed);
            }
        }
        damage.AddDamageEntry(pod.GetId(), 0.0f, fate);
    }

    public void DestroyEquipment(Equip equipment, DamageEntry.SubObjectFate fate, DamageList damage)
    {
        if (equipment.IsDestroyed())
        {
            return;
        }

        if (equipment.GetType() == EquipType.CargoPod)
        {
            DestroyCargoPod(equipment, fate, damage);
            return;
        }

        if (fate == DamageEntry.SubObjectFate.Loot || fate == DamageEntry.SubObjectFate.LootSilent)
        {
            ClientId inflictor = damage.GetInflictorOwnerPlayer();
            if (!equipment.IsLootable() || equipment.IsDisabled() || (Link.CommonObject is Solar && !LootAllowed(inflictor, Link.CommonObject)))
            {
                fate = DamageEntry.SubObjectFate.Debris;
            }
            else
            {
                EquipmentItem item = new();
                if (fate == DamageEntry.SubObjectFate.Loot)
                {
                    EquipmentLootMessage message = new();
                    message.System = RequiredSystem.GetId();
                    message.Object = GetId();
                    message.Inflictor = damage.GetInflictorId();
                    equipment.GetEquipmentItem(message.Item);
                    Controllers.SendToAll(message);
                    item.CopyFrom(message.Item);
                }
                else
                {
                    equipment.GetEquipmentItem(item);
                }

                if (item.GetCount() > 0 && item.GetStatus() > 0.0f)
                {
                    AttachedEquip? attached = AttachedEquip.Cast(equipment);
                    if (attached != null)
                    {
                        LootLaunch loot = new();
                        if (MakeEquipmentLoot(attached, loot))
                        {
                            loot.HitPoints = loot.ContentsHitPoints = item.GetStatus() * loot.Contents.HitPoints;
                            RequiredSystem.CreateLoot(GetId(), damage.GetCause() == DamageCause.Tractor ? LootKind.Jettisoned : LootKind.Dropped, [loot], 1);
                        }
                    }
                    else
                    {
                        List<LootLaunch> loot = new();
                        if (MakeLoot(item, loot) != 0)
                        {
                            RequiredSystem.CreateLoot(GetId(), LootKind.Dropped, global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(loot), (uint)loot.Count);
                        }
                    }
                    NoteLootVisit(Link.CommonObject, damage.GetInflictorOwnerPlayer());
                }
                else
                {
                    fate = DamageEntry.SubObjectFate.Debris;
                }
            }
        }
        damage.AddDamageEntry(equipment.GetId(), 0.0f, fate);
    }

    public override bool DamageHull(float damage, DamageList damageList)
    {
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);

            Equip? armor = CommonEquippedObject().EquipManager.FindFirst(EquipType.Armor);
            if (armor != null)
            {
                damage /= ((ArmorEquip)armor).ArmorArchetype().HitPointsScale;
            }
        }
        return base.DamageHull(damage, damageList);
    }

    public void DamageEquipment(Equip equipment, float damage, DamageList damageList)
    {
        if (damage == 0.0f || equipment.IsDestroyed())
        {
            return;
        }

        float hitPoints = damageList.GetHitPointsLeft(equipment.GetId());
        if (hitPoints < 0.0f)
        {
            hitPoints = equipment.GetHitPoints();
        }

        float newHitPoints = hitPoints;
        if (damage > 0.0f)
        {
            if (AttachedEquip.Cast(equipment) != null && CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
            {
                damage = PlayerScaled(this, damage / GameConstants.PlayerAttachedEquipmentHitPointsScale);
            }
            newHitPoints = hitPoints - damage > 0.0f ? hitPoints - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPoints = 0.0f;
        }

        if (IgnoresDamage(damageList))
        {
            float minRelative = 1.0f - GetMaxHitPointsLoss();
            float maxHitPoints = equipment.GetMaxHitPoints();
            if ((maxHitPoints != 0.0f ? hitPoints / maxHitPoints : 0.0f) < minRelative)
            {
                newHitPoints = hitPoints;
            }
            else if (newHitPoints / maxHitPoints < minRelative)
            {
                newHitPoints = maxHitPoints * minRelative;
            }
        }

        if (newHitPoints == hitPoints)
        {
            return;
        }

        if (newHitPoints > 0.0f)
        {
            damageList.AddDamageEntry(equipment.GetId(), newHitPoints, DamageEntry.SubObjectFate.Alive);
            return;
        }

        DamageEntry.SubObjectFate fate = DamageEntry.SubObjectFate.Debris;
        if (!GameMode.IsSinglePlayer() && CommonEquippedObject().Recovers && LauncherEquip.Cast(equipment) != null)
        {
            fate = DamageEntry.SubObjectFate.Alive;
        }
        DestroyEquipment(equipment, fate, damageList);
    }

    public void DamageShield(Equip shield, float damage, DamageList damageList)
    {
        if (damage == 0.0f || shield.IsDestroyed())
        {
            return;
        }

        float hitPoints = damageList.GetHitPointsLeft(shield.GetId());
        if (hitPoints < 0.0f)
        {
            hitPoints = shield.GetHitPoints();
        }

        float newHitPoints = hitPoints;
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);
            newHitPoints = hitPoints - damage > 0.0f ? hitPoints - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPoints = 0.0f;
        }

        if (IgnoresDamage(damageList))
        {
            float maxLoss = GetMaxHitPointsLoss();
            if (maxLoss > 0.0f)
            {
                float maxHitPoints = shield.GetMaxHitPoints();
                float newRelative = maxHitPoints != 0.0f ? newHitPoints / maxHitPoints : 0.0f;
                float relative = maxHitPoints != 0.0f ? hitPoints / maxHitPoints : 0.0f;
                float minRelative = 1.0f - maxLoss;
                if (newRelative < minRelative)
                {
                    newHitPoints = relative < minRelative ? hitPoints : shield.GetMaxHitPoints() * minRelative;
                }
            }
            else
            {
                newHitPoints = hitPoints;
            }
        }

        if (newHitPoints != hitPoints)
        {
            damageList.AddDamageEntry(shield.GetId(), newHitPoints, DamageEntry.SubObjectFate.Alive);
        }
    }

    public void DestroyCollisionGroup(CollisionGroupInstance group, DamageEntry.SubObjectFate fate, DamageList damage, bool contents)
    {
        if (group.State == CollisionGroupStatus.Dead || group.State == CollisionGroupStatus.Destroyed || (group.GetHitPoints() <= 0.0f && group.Fate == fate))
        {
            return;
        }

        if (group.DestroysParent())
        {
            damage.SetDestroyed(true);
            return;
        }

        DamageLinkedEquipment(group, damage);
        if (contents)
        {
            DestroyGroupContents(group, damage);
        }
        damage.AddDamageEntry(group.GetId(), 0.0f, fate);
    }

    public bool DamageCollisionGroup(CollisionGroupInstance group, float damage, DamageList damageList)
    {
        if (damage == 0.0f || group.State == CollisionGroupStatus.Dead || group.State == CollisionGroupStatus.Destroyed || group.GetHitPoints() <= 0.0f)
        {
            return false;
        }

        float hitPoints = damageList.GetHitPointsLeft(group.GetId());
        if (hitPoints < 0.0f)
        {
            hitPoints = group.GetHitPoints();
        }

        float newHitPoints = hitPoints;
        if (damage > 0.0f)
        {
            float scaled = damage;
            Equip? armor = CommonEquippedObject().EquipManager.FindFirst(EquipType.Armor);
            if (armor != null)
            {
                scaled = damage / ((ArmorEquip)armor).ArmorArchetype().HitPointsScale;
            }

            if (CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
            {
                scaled = PlayerScaled(this, scaled / GameConstants.PlayerCollisionGroupHitPointsScale);
            }
            newHitPoints = hitPoints - scaled > 0.0f ? hitPoints - scaled : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPoints = 0.0f;
        }

        if (IgnoresDamage(damageList))
        {
            float minRelative = 1.0f - GetMaxHitPointsLoss();
            float maxHitPoints = group.GetMaxHitPoints();
            if ((maxHitPoints != 0.0f ? hitPoints / maxHitPoints : 0.0f) < minRelative)
            {
                newHitPoints = hitPoints;
            }
            else if ((maxHitPoints != 0.0f ? newHitPoints / maxHitPoints : 0.0f) < minRelative)
            {
                newHitPoints = maxHitPoints * minRelative;
            }
        }

        bool destroyed = false;
        if (newHitPoints != hitPoints)
        {
            bool burning = IsFuseBurning() && damageList.GetCause() < DamageCause.NonCombat;
            if (newHitPoints <= 0.0f && !burning)
            {
                DestroyCollisionGroup(group, DamageEntry.SubObjectFate.Debris, damageList, true);
                destroyed = true;
            }
            else
            {
                damageList.AddDamageEntry(group.GetId(), newHitPoints, DamageEntry.SubObjectFate.Alive);
                destroyed = newHitPoints <= 0.0f;
            }
        }

        return (group.IsRootHealthProxy() && DamageHull(damage, damageList)) || destroyed;
    }

    public void DamageLinkedEquipment(CollisionGroupInstance group, DamageList damage)
    {
        EquipType type = group.LinkedEquipmentType();
        if (type == EquipType.None)
        {
            return;
        }

        if (type == EquipType.Shield)
        {
            GameLog.Error("Implement me!  Linked shield damage!");
            return;
        }

        EquippedObject equippedObject = CommonEquippedObject();
        EquipTraverser traverser = new(type);
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null;
            equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            DamageEquipment(equipment, group.LinkedEquipmentDamage() * equipment.GetMaxHitPoints(), damage);
        }
    }

    public void DestroyGroupContents(CollisionGroupInstance group, DamageList damage)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        EquipTraverser traverser = new(EquipType.External);
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null;
            equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            if (group.IsInstanceInGroup(((ExternalEquip)equipment).GetParentConnector(false)))
            {
                EquipType type = equipment.GetType();
                if (type != EquipType.Light && type != EquipType.AttachedFx)
                {
                    DestroyEquipment(equipment, DamageEntry.SubObjectFate.Destroyed, damage);
                }
            }
        }

        CollisionGroupTraverser groups = new();
        for (CollisionGroupInstance? other = equippedObject.CollisionGroupManager.Traverse(groups); other != null;
            other = equippedObject.CollisionGroupManager.Traverse(groups))
        {
            if (group.GetId() != other.GetId() && group.IsInstanceInGroup(other.GetRootIndex()))
            {
                DestroyCollisionGroup(other, DamageEntry.SubObjectFate.Destroyed, damage, false);
            }
        }
    }

    public void DamageEnergy(float damage, DamageList damageList)
    {
        if (damage == 0.0f)
        {
            return;
        }

        EquippedObject equippedObject = CommonEquippedObject();
        if (equippedObject.GetMaxPower() <= 0.0f)
        {
            return;
        }

        float power = damageList.GetHitPointsLeft(SubObjectIds.Power);
        if (power < 0.0f)
        {
            power = equippedObject.GetPower();
        }

        float newPower = power;
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);
            newPower = power - damage > 0.0f ? power - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newPower = 0.0f;
        }

        if (IgnoresDamage(damageList))
        {
            float maxPower = equippedObject.GetMaxPower();
            float minRelative = 1.0f - GetMaxHitPointsLoss();
            float scale = 1.0f / maxPower;
            if (power * scale < minRelative)
            {
                newPower = power;
            }
            else if (newPower * scale < minRelative)
            {
                newPower = minRelative * maxPower;
            }
        }

        if (newPower == power)
        {
            return;
        }
        damageList.AddDamageEntry(SubObjectIds.Power, newPower, DamageEntry.SubObjectFate.Alive);
    }

    public override void LimitDamage(DamageList damage, float relativeHealth)
    {
        base.LimitDamage(damage, relativeHealth);

        EquipTraverser traverser = new(EquipType.All, true);
        for (Equip? equipment = CommonEquippedObject().EquipManager.Traverse(traverser); equipment != null;
            equipment = CommonEquippedObject().EquipManager.Traverse(traverser))
        {
            if (equipment.IsDestroyed())
            {
                damage.AddDamageEntry(equipment.GetId(), 0.0f, DamageEntry.SubObjectFate.Disappear);
            }
            else if (equipment.GetRelativeHealth() < relativeHealth)
            {
                damage.AddDamageEntry(equipment.GetId(), equipment.GetHitPoints(), DamageEntry.SubObjectFate.Alive);
            }
        }

        CollisionGroupTraverser groups = new();
        for (CollisionGroupInstance? group = CommonEquippedObject().CollisionGroupManager.Traverse(groups); group != null;
            group = CommonEquippedObject().CollisionGroupManager.Traverse(groups))
        {
            if (group.GetRelativeHealth() < relativeHealth)
            {
                damage.AddDamageEntry(group.GetId(), group.GetHitPoints(), DamageEntry.SubObjectFate.Alive);
            }
        }
    }

    public override void ApplyDamageList(DamageList damage)
    {
        if (IsApplyingDamage())
        {
            GameLog.Error($"ID(0x{GetId():X}) Arch({CommonSimpleObject().GetArchetype().Nickname.GetString()}): Tried to apply damage of type {DamageList.DamageCauseToString()} within another damage callback.");
        }

        SetApplyingDamage(true);

        if (CommonEquippedObject().GetRelativeHealth() > 0.0)
        {
            LastDamageTime = Timing.Read();
        }

        if (damage.DamageEntries.Count != 0)
        {
            foreach (ref DamageEntry entry in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(damage.DamageEntries))
            {
                if (entry.SubObjectId == SubObjectIds.Root)
                {
                    ApplyHullDamage(damage, entry);
                }
                else if (entry.SubObjectId == SubObjectIds.Power)
                {
                    ApplyEnergyDamage(damage, entry);
                }
                else if (SubObjectIds.IsCollisionGroupId(entry.SubObjectId))
                {
                    ApplyGroupDamage(damage, ref entry);
                }
                else if (SubObjectIds.IsEquipmentId(entry.SubObjectId))
                {
                    ApplyEquipmentDamage(damage, entry);
                }
            }

            if (!GameMode.IsSinglePlayer())
            {
                EquippedObject equippedObject = CommonEquippedObject();
                equippedObject.DestroySubObjects(damage, false);
                equippedObject.EquipManager.CleanUp();
            }

            RequiredSystem.DamageApplied(this, damage);
        }

        if (damage.IsDestroyed() && !IgnoresDamage(damage) && (!IsFuseBurning() || damage.GetCause() >= DamageCause.NonCombat) &&
            !IsDead() && !CommonEquippedObject().Recovers)
        {
            ObjectDestroyed(DestroyType.Fuse, damage.GetInflictorId());
        }

        SetApplyingDamage(false);
    }

    public void ApplyHullDamage(DamageList damage, in DamageEntry entry)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        DamageMessage message = new();
        message.System = RequiredSystem.GetId();
        message.Inflictor = damage.GetInflictorId();
        message.Object = GetId();
        message.Cause = damage.GetCause();
        message.Damage = equippedObject.GetHitPoints() - entry.Health;
        message.RelativeDamage = message.Damage / equippedObject.EquippedArchetype().HitPoints;
        message.RelativeHealth = entry.Health / equippedObject.EquippedArchetype().HitPoints;
        SendDamage(equippedObject, message);

        if (equippedObject.GetHitPoints() != entry.Health)
        {
            ObjectId inflictor = damage.GetInflictorId();
            float hitPoints = equippedObject.GetHitPoints();
            Archetype.FuseIgnitionList fuseIgnitions = equippedObject.EquippedArchetype().FuseIgnitions;
            BurnFuses(fuseIgnitions, hitPoints, entry.Health,
                (fuse) => { LightFuse(inflictor, fuse.Fuse, SubObjectIds.Root, fuse.StartTime, -1.0f); },
                (fuse) => { UnlightFuse(fuse.Fuse, SubObjectIds.Root, fuse.StartTime); });
        }

        base.ApplyDamageEntry(entry);
    }

    public void ApplyEquipmentDamage(DamageList damage, in DamageEntry entry)
    {
        EquippedObject equippedObject = CommonEquippedObject();
        Equip? equipment = equippedObject.EquipManager.FindById(entry.SubObjectId);
        if (equipment == null || equipment.IsDestroyed())
        {
            return;
        }

        if (equipment.GetRelativeHealth() > 0.0 && LauncherEquip.Cast(equipment) != null)
        {
            ServerLauncher? launcher = (ServerLauncher?)FindServerEquipment(entry.SubObjectId);
            if (launcher != null)
            {
                launcher.LastDamageTime = Timing.Read();
            }
        }

        DamageMessage message = new();
        message.System = RequiredSystem.GetId();
        message.Inflictor = damage.GetInflictorId();
        message.Object = GetId();
        message.Cause = damage.GetCause();
        message.EquipmentType = equipment.GetType();
        message.Damage = equipment.GetHitPoints() - entry.Health;
        float maxHitPoints = equipment.GetMaxHitPoints();
        message.RelativeDamage = maxHitPoints != 0.0f ? message.Damage / maxHitPoints : 0.0f;
        message.RelativeHealth = maxHitPoints != 0.0f ? entry.Health / maxHitPoints : 0.0f;
        SendDamage(equippedObject, message);

        if (damage.GetCause() == DamageCause.ShieldBattery)
        {
            ((ShieldEquip)equipment).ShieldBatteryBoost(entry.Health);
        }
        else if (equipment.GetType() == EquipType.Cargo && ((CargoEquip)equipment).GetCount() > 1 && entry.Health == 0.0f)
        {
            ((CargoEquip)equipment).RemoveFromStack(1);
        }
        else
        {
            equipment.SetHitPoints(entry.Health);
        }
    }

    public void ApplyGroupDamage(DamageList damage, ref DamageEntry entry)
    {
        EquippedObject equippedObject = CommonEquippedObject();
        CollisionGroupInstance group = equippedObject.CollisionGroupManager.FindById(entry.SubObjectId) ??
            throw new InvalidOperationException($"The object has no collision group {entry.SubObjectId}.");
        if (entry.Fate != DamageEntry.SubObjectFate.Alive)
        {
            Dockings.Clear();
            if (entry.Fate == DamageEntry.SubObjectFate.Loot)
            {
                GameLog.Warning("Persistent collision groups not supported.");
            }
        }

        DamageMessage message = new();
        message.System = RequiredSystem.GetId();
        message.Inflictor = damage.GetInflictorId();
        message.Object = GetId();
        message.GroupType = group.GetCollisionGroupType();
        message.Cause = damage.GetCause();
        message.Damage = group.GetHitPoints() - entry.Health;
        float maxHitPoints = group.GetMaxHitPoints();
        message.RelativeDamage = maxHitPoints != 0.0f ? message.Damage / maxHitPoints : 0.0f;
        message.RelativeHealth = maxHitPoints != 0.0f ? entry.Health / maxHitPoints : 0.0f;
        SendDamage(equippedObject, message);

        if (group.GetHitPoints() != entry.Health)
        {
            ObjectId inflictor = damage.GetInflictorId();
            ushort id = group.GetId();
            float hitPoints = group.GetHitPoints();
            Archetype.FuseIgnitionList fuseIgnitions = group.FuseIgnitions();
            BurnFuses(fuseIgnitions, hitPoints, entry.Health,
                (fuse) => { LightFuse(inflictor, fuse.Fuse, id, fuse.StartTime, -1.0f); },
                (fuse) => { UnlightFuse(fuse.Fuse, id, fuse.StartTime); });
        }

        if (IsFuseBurning() && damage.GetCause() < DamageCause.NonCombat)
        {
            entry.Fate = DamageEntry.SubObjectFate.Alive;
        }

        group.SetHitPoints(entry.Health);
    }

    public void ApplyEnergyDamage(DamageList damage, in DamageEntry entry)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        DamageMessage message = new();
        message.System = RequiredSystem.GetId();
        message.Inflictor = damage.GetInflictorId();
        message.Object = GetId();
        message.EquipmentType = EquipType.Power;
        message.Cause = damage.GetCause();
        message.Damage = equippedObject.GetPower() - entry.Health;
        message.RelativeDamage = message.Damage / equippedObject.GetMaxPower();
        message.RelativeHealth = entry.Health / equippedObject.GetMaxPower();
        SendDamage(equippedObject, message);

        equippedObject.SetPower(entry.Health);
    }

    public int MakeLoot(EquipmentItem item, List<LootLaunch> loot)
    {
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
        if (equipment == null)
        {
            return 0;
        }

        LootLaunch launch = new();
        launch.Contents = equipment;
        launch.ContentsHitPoints = item.GetStatus() * launch.Contents.HitPoints;
        launch.Crate = equipment.GetLootAppearance();
        launch.HitPoints = launch.Crate.HitPoints;
        launch.Temporary = item.GetTemporary();
        launch.Orientation = GetOrientation();
        launch.Position = GetPosition();

        if (!item.IsInternal())
        {
            Equip? equipped = CommonEquippedObject().EquipManager.FindById(item.GetId());
            ExternalEquip? external = null;
            if (equipped != null)
            {
                external = equipped.GetType() == EquipType.Cargo ? (ExternalEquip?)((CargoEquip)equipped).GetContainer() : ExternalEquip.Cast(equipped);
            }

            if (external != null)
            {
                external.GetCenterOfMass(ref launch.Position);
            }
            else
            {
                Hierarchy.HardpointPosition(GetIndex(), item.GetHardpoint(), ref launch.Position);
            }
        }

        IdMaker? idMaker = IdMaker.GetInstance();
        int count = 0;
        int units = item.GetCount();
        uint perLoot = equipment.UnitsPerContainer;
        while (units > 0)
        {
            if (!item.GetTemporary() && count >= MaxLootPerItem)
            {
                break;
            }

            launch.Id = idMaker.AllocateObjectId();
            launch.Units = (uint)units <= perLoot ? (uint)units : perLoot;

            launch.Velocity = GetVelocity();
            double speed = GameRandom.NextSingle();
            launch.Velocity += RandomPoints.OnUnitSphere() * (float)(speed + speed) * LootLaunchSpeed;

            Vector spin = launch.Orientation.GetI() * (float)(GameRandom.NextSingle() * 0.8 - 0.4);
            launch.AngularVelocity = launch.Orientation.GetK() * (float)(GameRandom.NextSingle() * 0.8 - 0.4) + spin;

            loot.Add(launch.Clone());
            count++;
            units -= (int)launch.Units;
        }
        return count;
    }

    public bool MakeEquipmentLoot(Equip equipment, LootLaunch loot)
    {
        AttachedEquip attached = (AttachedEquip)equipment;

        loot.Id = IdMaker.GetInstance().AllocateObjectId();
        loot.Crate = equipment.GetArchetype();
        loot.HitPoints = equipment.GetHitPoints();
        if (equipment.GetType() == EquipType.CargoPod)
        {
            CargoEquip cargo = ((CargoPodEquip)equipment).GetContents() ?? throw new InvalidOperationException("The cargo pod is empty.");
            loot.Contents = cargo.GetArchetype();
            loot.ContentsHitPoints = cargo.GetHitPoints();
            loot.Units = cargo.GetCount();
        }
        else
        {
            loot.ContentsHitPoints = loot.HitPoints;
            loot.Contents = loot.Crate;
            loot.Units = 1;
        }

        attached.GetCenterOfMass(ref loot.Position);
        int index = attached.GetRootIndex();
        loot.Position = EngineHost.Engine.GetPosition(index);
        loot.Orientation = EngineHost.Engine.GetOrientation(index);

        Vector linear = default;
        Vector impulse = default;
        Vector angular = default;
        ExplosiveImpulses.Compute(index, ref linear, ref impulse, ref angular);
        impulse *= attached.AttachedEquipmentArchetype().ChildImpulse / attached.AttachedEquipmentArchetype().Mass;
        impulse *= (float)(GameRandom.NextSingle() * 0.5 + 0.75);

        attached.GetVelocity(ref loot.Velocity);
        loot.Velocity += impulse;

        float spinZ = GameRandom.NextSingle();
        float spinY = GameRandom.NextSingle();
        float spinX = GameRandom.NextSingle();
        loot.AngularVelocity = new Vector(spinX, spinY, spinZ);
        loot.AngularVelocity *= (float)((GameRandom.NextSingle() * 3.0 + 2.0) / loot.AngularVelocity.Magnitude());
        loot.Temporary = equipment.IsTemporary();
        return true;
    }

    public virtual bool LightFuse(ObjectId inflictor, in IdString fuse, ushort subObject, float startTime, float lifetime)
    {
        bool lit = false;
        bool burning = false;

        foreach (var lighted in Fuses)
        {
            if (lighted.GetName().Id == fuse.Id)
            {
                lit = true;
                burning = lighted.IgniteAt(inflictor, subObject, startTime);
                lifetime = -1.0f;
                break;
            }
        }

        if (!lit)
        {
            ServerFuse? original = ServerFuseDatabase.GetFuses().GetValueOrDefault(fuse.Id);
            if (original == null)
            {
                GameLog.Warning($"Fuse({fuse.GetString()}) not found in FuseDatabase. Aborting.");
            }
            else
            {
                lit = true;
                burning = true;
                ServerFuse added = original.Clone();
                Fuses.Add(added);
                added.SetOwner(this);
                added.RandomizeActions();
                if (!Dying && added.DestroysRoot())
                {
                    Dying = true;

                    DeathFuseMessage message = new();
                    message.System = RequiredSystem.GetId();
                    message.Object = GetId();
                    message.Time = 0.0f;
                    Controllers.SendToAll(message);

                    if (added.GetLifetime() < message.Time)
                    {
                        lifetime = message.Time;
                        added.OverrideLifetime(message.Time);
                    }
                }
                else if (lifetime != -1.0f)
                {
                    added.OverrideLifetime(lifetime);
                }

                added.IgniteAt(inflictor, subObject, startTime);
            }
        }

        if (StarSystem != null && burning)
        {
            BurnFusePacket packet = new();
            packet.Inflictor = inflictor;
            packet.Object = GetId();
            packet.FuseId = fuse.Id;
            packet.SubObject = subObject;
            packet.Time = startTime;
            packet.Lifetime = lifetime;
            packet.Ignite = true;
            StarSystem.BurnFuse(packet);
        }
        return lit;
    }

    public void UnlightFuse(in IdString fuse, ushort subObject, float startTime)
    {
        foreach (var lighted in Fuses)
        {
            if (lighted.GetName().Id == fuse.Id)
            {
                if (lighted.UnBurn(subObject, startTime) && StarSystem != null)
                {
                    BurnFusePacket packet = new();
                    packet.Object = GetId();
                    packet.FuseId = fuse.Id;
                    packet.SubObject = subObject;
                    packet.Time = startTime;
                    packet.Ignite = false;
                    StarSystem.BurnFuse(packet);
                }
                return;
            }
        }
    }

    public bool IsFuseBurning()
    {
        foreach (var fuse in Fuses)
        {
            if (fuse.IsDeathFuse() && !fuse.IsSpent())
            {
                return true;
            }
        }
        return false;
    }

    public void DecayCargo(float delta)
    {
        EquippedObject equippedObject = CommonEquippedObject();

        if (equippedObject is Solar || !equippedObject.EquipManager.HasDecayingCargo())
        {
            return;
        }
        ClientId owner = CommonSimpleObject().GetOwnerPlayer();
        if (ServerModule.Current.Players.IsLoggedIn(owner) && ServerModule.Current.Players[owner].TradeOffer != null)
        {
            return;
        }

        DamageList damage = new();
        damage.SetCause(DamageCause.Decay);

        EquipTraverser traverser = new(EquipType.Cargo);
        for (CargoEquip? cargo = (CargoEquip?)equippedObject.EquipManager.Traverse(traverser); cargo != null;
            cargo = (CargoEquip?)equippedObject.EquipManager.Traverse(traverser))
        {
            if (cargo.GetCount() == 0)
            {
                continue;
            }

            float loss = cargo.GetDecayDamagePerSecond() * delta;
            if (loss > 0.0f)
            {
                float hitPoints = cargo.GetHitPoints() - loss > 0.0f ? cargo.GetHitPoints() - loss : 0.0f;
                DamageEntry.SubObjectFate fate = hitPoints == 0.0f && cargo.GetCount() == 1 ? DamageEntry.SubObjectFate.Destroyed :
                    DamageEntry.SubObjectFate.Alive;
                damage.AddDamageEntry(cargo.GetId(), hitPoints, fate);
            }
        }

        if (damage.DamageEntries.Count != 0)
        {
            ApplyDamageList(damage);
        }
    }

    internal const float CargoDecayInterval = 1.0f;

    internal const float LootLaunchSpeed = 15.0f;

    internal const int MaxLootPerItem = 6;

    internal const double RecoveryTime = 60.0;

    private static Vector RequireTarget(Vector? target)
    {
        return target ?? throw new InvalidOperationException("A shot that needs a target has none.");
    }

    internal static bool LootAllowed(ClientId client, GameObject @object)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return true;
        }
        Solar solar = (Solar)@object;
        return ServerModule.Current.Players[client].VisitAllowed(solar.GetId().Value, solar.GetVisitValue());
    }

    internal static void NoteLootVisit(GameObject? @object, ClientId client)
    {
        Solar? solar = @object as Solar;
        if (solar != null && ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].AddVisit(solar.GetId().Value, solar.GetVisitValue());
        }
    }

    internal static bool IsThrusting(Ship ship)
    {
        return ship.GetStrafeDirection() != StrafeDirection.None || ship.AnyThrustersOn();
    }

    internal static float PlayerScaled(ServerEquippedObject @object, float damage)
    {
        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
        ObjectId ship = @object.GetId();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, ship))
        {
            return ServerModule.Current.Players[client].GetDamageScale() * damage;
        }
        return damage;
    }

    internal static void SendDamage(EquippedObject equippedObject, DamageMessage message)
    {
        Controllers.SendToAll(message);

        BehaviorManager? behavior = equippedObject.GetBehaviorInterface();
        if (behavior != null)
        {
            DamageNotice notice = new();
            notice.Object = message.Object;
            notice.Cause = message.Cause;
            notice.Damage = message.Damage;

            DamageEvent @event = new();
            @event.Ship = notice.Object;
            @event.Cause = notice.Cause;
            @event.Amount = notice.Damage;

            behavior.Receive(@event);
        }
    }

    internal static void BurnFuses(Archetype.FuseIgnitionList fuses, float hitPoints, float newHitPoints, global::System.Action<Archetype.FuseIgnition> light, global::System.Action<Archetype.FuseIgnition> unlight)
    {
        foreach (Archetype.FuseIgnition fuse in fuses)
        {
            if (hitPoints > newHitPoints)
            {
                if (hitPoints > fuse.HitPoints && fuse.HitPoints >= newHitPoints)
                {
                    light(fuse);
                }
            }
            else if (fuse.HitPoints < newHitPoints && hitPoints <= fuse.HitPoints)
            {
                unlight(fuse);
            }
        }
    }
}
