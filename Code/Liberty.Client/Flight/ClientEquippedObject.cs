using System;
using System.Collections.Generic;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public abstract class ClientEquippedObject : ClientSimple, INotify
{
    public struct GunTarget
    {
        public GunTarget()
        {
        }

        public ObjectId Target = ObjectId.None;
        public ushort SubObject = SubObjectIds.None;
    }

    public List<ClientEquip> ClientEquipment = [];
    public List<ClientFuse> Fuses = [];
    public Dictionary<ushort, ClientEquippedObject.GunTarget> GunTargets = [];
    public bool CloakAppearanceApplied;

    public ClientEquippedObject(ObjectKind kind) : base(kind)
    {
        CloakAppearanceApplied = false;
    }

    protected override void Destruct()
    {
        ReleaseEquipment();

        EquippedObject commonObject = CommonEquippedObject();
        LoadFuses(commonObject.EquippedArchetype().FuseIgnitions, false);

        CollisionGroupTraverser traverser = new();
        CollisionGroupManager groups = commonObject.CollisionGroupManager;
        for (CollisionGroupInstance? group = groups.Traverse(traverser); group != null; group = groups.Traverse(traverser))
        {
            LoadFuses(group.FuseIgnitions(), false);
        }

        foreach (ClientFuse fuse in Fuses)
        {
            fuse.Delete();
        }
        base.Destruct();
    }

    public void ReleaseEquipment()
    {
        foreach (ClientEquip clientEquip in ClientEquipment)
        {
            clientEquip.Delete();
        }
        ClientEquipment.Clear();
    }

    public ClientEquip? GetClientEquip(ushort subObject)
    {
        Equip? equipment = CommonEquippedObject().EquipManager.FindById(subObject);
        if (equipment == null)
        {
            return null;
        }
        foreach (ClientEquip? clientEquip in ClientEquipment)
        {
            if (clientEquip.Equipment == equipment)
            {
                return clientEquip;
            }
        }
        return null;
    }

    public void CreateClientEquip(uint id)
    {
        Equip equipment = CommonEquippedObject().EquipManager.RequireById((ushort)id);
        ClientEquip? clientEquip = null;
        switch (equipment.GetType())
        {
            case EquipType.Engine:
                clientEquip = new ClientEngine(equipment, this);
                break;
            case EquipType.Light:
                clientEquip = new ClientRunningLight(equipment, this);
                break;
            case EquipType.Gun:
                clientEquip = new ClientGun(equipment, this);
                break;
            case EquipType.MineDropper:
                clientEquip = new ClientMineDropper(equipment, this);
                break;
            case EquipType.CountermeasureDropper:
                clientEquip = new ClientCounterMeasureDropper(equipment, this);
                break;
            case EquipType.Tractor:
                clientEquip = new ClientTractor(equipment, this);
                break;
            case EquipType.Thruster:
                clientEquip = new ClientThruster(equipment, this);
                break;
            case EquipType.Shield:
                clientEquip = new ClientShield(equipment, this);
                break;
            case EquipType.ShieldGenerator:
                clientEquip = new ClientShieldGenerator(equipment, this);
                break;
            case EquipType.AttachedFx:
                clientEquip = new ClientAttachedEffect(equipment, this);
                break;
            case EquipType.InternalFx:
                clientEquip = new ClientInternalEffect(equipment, this);
                break;
            case EquipType.TradeLaneEquip:
                clientEquip = new ClientTradeLaneEquip(equipment, this);
                break;
            case EquipType.CloakingDevice:
                clientEquip = new ClientCloakingDevice(equipment, this);
                break;
            case EquipType.RepairDroid:
                clientEquip = new ClientRepairDroid(equipment, this);
                break;
            default:
                return;
        }
        ClientEquipment.Add(clientEquip);
    }

    public override ObjectLod GetLod(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod? forced)
    {
        if (CommonEquippedObject().CloakPercentage >= 1.0f)
        {
            return new ObjectLod(global::Liberty.Engine.Cameras.Visibility.NotVisible, LodLevel.NotDrawn);
        }
        return base.GetLod(camera, forced);
    }

    public override void PreDraw()
    {
        base.PreDraw();
    }

    public override ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        float cloak = CommonEquippedObject().CloakPercentage;
        if (cloak > 0.0f)
        {
            float opacity = (float)(1.0 - cloak);
            CloakAppearanceApplied = true;
            EngineAppearance.SetValue(GetIndex(), new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(global::System.BitConverter.SingleToUInt32Bits(opacity), null));
            EquippedObject? commonObject = EquippedObject.Cast(Link.CommonObject);
            if (commonObject != null)
            {
                Archetype.EquippedObject? archetype = (Archetype.EquippedObject?)commonObject.archetype;
                if (archetype != null && !archetype.Nomad)
                {
                    EngineAppearance.GetMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Cloak, ref appearance);
                }
            }
        }
        else if (CloakAppearanceApplied)
        {
            CloakAppearanceApplied = false;
            int index = GetIndex();
            if (index != -1)
            {
                InstanceAppearance.Restore(index);
            }
        }
        return base.Draw(camera, lod, appearance);
    }

    public override void ApplyDamage(DamageList damage)
    {
        EquippedObject commonObject = CommonEquippedObject();
        if (!GameMode.IsSinglePlayer())
        {
            foreach (DamageEntry entry in damage.DamageEntries)
            {
                if (entry.SubObjectId == SubObjectIds.Root)
                {
                    commonObject.SetHitPoints(entry.Health);
                }
                else if (entry.SubObjectId == SubObjectIds.Power)
                {
                    commonObject.SetPower(entry.Health);
                }
                else if (SubObjectIds.IsEquipmentId(entry.SubObjectId))
                {
                    Equip? equipment = commonObject.EquipManager.FindById(entry.SubObjectId);
                    if (equipment != null)
                    {
                        if (damage.Cause == DamageCause.ShieldBattery)
                        {
                            ((ShieldEquip)equipment).ShieldBatteryBoost(entry.Health);
                        }
                        else if (equipment.GetType() == EquipType.Cargo && ((CargoEquip)equipment).GetCount() > 1 &&
                            entry.Health == 0.0f)
                        {
                            ((CargoEquip)equipment).RemoveFromStack(1);
                        }
                        else
                        {
                            equipment.SetHitPoints(entry.Health);
                        }
                    }
                }
                else
                {
                    commonObject.SetSubObjectHitPoints(entry.SubObjectId, entry.Health);
                }
            }
        }

        commonObject.DestroySubObjects(damage, true);
        commonObject.EquipManager.CleanUp();
    }

    public override void Explode(Vector? position)
    {
        EquippedObject commonObject = CommonEquippedObject();

        EquipTraverser traverser = new();
        while (commonObject.EquipManager.Traverse(traverser) is Equip equipment)
        {
            if (AttachedEquip.Cast(equipment) != null && equipment.GetType() != EquipType.Shield)
            {
                ((AttachedEquip)equipment).SetFate(DamageEntry.SubObjectFate.Debris);
            }
            equipment.Destroy();
        }

        CollisionGroupTraverser groups = new();
        while (commonObject.CollisionGroupManager.Traverse(groups) is CollisionGroupInstance group)
        {
            if (!group.IsDestroyed())
            {
                group.Kill(DamageEntry.SubObjectFate.Destroyed);
            }
        }
        commonObject.CollisionGroupManager.DestroyDeadGroups();

        base.Explode(position);
    }

    public void MakeDebris(GameObject? part, in IdString debrisType, IdString? explosion)
    {
        GameObject broken = part ?? throw new InvalidOperationException("There is no object to make debris of.");
        DebrisType? type = DebrisType.Find(debrisType.Id);
        if (type == null)
        {
            GameLog.Warning(
                $"ID(0x{GetId():X}) Exploding: Couldn't find debris_type[{debrisType.GetString()}] with archetype[{broken.GetArchetype().Nickname.GetString()}], using default.");
            type = DebrisType.GetDefault();
        }

        ClientGameObject debris = Debris.Create(broken, type);
        Effects.Transfer(broken.Index, debris);

        if (explosion is IdString name && !name.IsEmpty())
        {
            Archetype.Explosion? explosionArchetype = Archetype.GetExplosion(name);
            if (explosionArchetype != null)
            {
                debris.Actions.Add(ExplosionAction.Create(explosionArchetype, debris, GetPosition()));
            }
            else
            {
                GameLog.Warning(
                    $"Couldn't find separation_explosion[{name.GetString()}], skipping.");
            }
        }
    }

    public override void OnCreated()
    {
        ReleaseEquipment();

        EquippedObject commonObject = CommonEquippedObject();

        EquipTraverser traverser = new();
        while (commonObject.EquipManager.Traverse(traverser) is Equip equipment)
        {
            CreateClientEquip(equipment.GetId());
        }

        Archetype.EquippedObject archetype = commonObject.EquippedArchetype();
        foreach (Archetype.FuseIgnition ignition in archetype.FuseIgnitions)
        {
            if (commonObject.GetHitPoints() <= ignition.HitPoints)
            {
                LightFuse(ObjectId.None, ignition.Fuse, SubObjectIds.Root, ignition.StartTime, -1.0f);
            }
            ClientFuse? fuse = ClientFuseDatabase.Find(ignition.Fuse);
            if (fuse != null)
            {
                fuse.Load();
            }
        }

        CollisionGroupTraverser groups = new();
        CollisionGroupManager manager = commonObject.CollisionGroupManager;
        for (CollisionGroupInstance? group = manager.Traverse(groups); group != null; group = manager.Traverse(groups))
        {
            foreach (Archetype.FuseIgnition ignition in group.FuseIgnitions())
            {
                if (group.GetHitPoints() <= ignition.HitPoints)
                {
                    LightFuse(ObjectId.None, ignition.Fuse, group.Group.Id, ignition.StartTime, -1.0f);
                }
                ClientFuse? fuse = ClientFuseDatabase.Find(ignition.Fuse);
                if (fuse != null)
                {
                    fuse.Load();
                }
            }
        }

        base.OnCreated();
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);

        for (int equipmentIndex = 0; equipmentIndex < ClientEquipment.Count;)
        {
            ClientEquip clientEquip = ClientEquipment[equipmentIndex];
            if (clientEquip.Update(deltaTime))
            {
                equipmentIndex++;
            }
            else
            {
                clientEquip.Delete();
                ClientEquipment.RemoveAt(equipmentIndex);
            }
        }

        foreach (ClientFuse fuse in Fuses)
        {
            fuse.Burn(deltaTime);
        }
    }

    public override void HitByObject(CollisionContact collision, ushort subObject, ClientGameObject other)
    {
        if (SubObjectIds.IsShieldId(subObject))
        {
            ClientEquip? shield = GetClientEquip(subObject);
            if (shield != null && shield.RequiredEquipment.GetType() == EquipType.Shield)
            {
                ((ClientShield)shield).Hit(collision, other);
                return;
            }
        }
        base.HitByObject(collision, subObject, other);
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject munition)
    {
        if (SubObjectIds.IsShieldId(subObject))
        {
            ClientEquip? shield = GetClientEquip(subObject);
            if (shield != null && shield.RequiredEquipment.GetType() == EquipType.Shield)
            {
                ((ClientShield)shield).HitByMunition(collision, munition);
                return;
            }
        }
        base.HitByMunition(collision, subObject, munition);
    }

    public virtual bool LightFuse(ObjectId inflictor, in IdString fuse, ushort subObject, float fuseTime, float lifetime)
    {
        foreach (ClientFuse burning in Fuses)
        {
            if (burning.GetName().Id == fuse.Id)
            {
                burning.IgniteAt(inflictor, subObject, fuseTime);
                return true;
            }
        }

        ClientFuse? prototype = ClientFuseDatabase.Find(fuse);
        if (prototype == null)
        {
            GameLog.Warning($"Fuse({fuse.GetString()}) not found in FuseDatabase. Aborting.");
            return false;
        }

        ClientFuse lit = prototype.Clone();
        Fuses.Add(lit);
        lit.SetOwner(this);
        lit.RandomizeActions();
        if (lifetime != -1.0f)
        {
            lit.OverrideLifetime(lifetime);
        }
        lit.IgniteAt(inflictor, subObject, fuseTime);
        return true;
    }

    public virtual void UnlightFuse(in IdString fuse, ushort subObject, float fuseTime)
    {
        foreach (ClientFuse burning in Fuses)
        {
            if (burning.GetName().Id == fuse.Id)
            {
                burning.UnBurn(subObject, fuseTime);
                return;
            }
        }
    }

    public virtual bool IsFuseBurning()
    {
        foreach (ClientFuse fuse in Fuses)
        {
            if (fuse.IsDeathFuse() && !fuse.IsSpent())
            {
                return true;
            }
        }
        return false;
    }

    public virtual bool KeyCommand(ShipKeyCommand command)
    {
        bool fired = false;
        switch (command.Event)
        {
            case UserCommand.UseItem:
                FireWeapons(default, 0, command.Position, Player.ClientId);
                fired = true;
                break;

            case UserCommand.ActivateItem:
            {
                EquipManager manager = CommonEquippedObject().EquipManager;
                Equip? equipment = manager.FindById(command.Equipment);
                if (equipment == null || equipment.IsDestroyed())
                {
                    break;
                }

                switch (command.Mode)
                {
                    case ActivateMode.Off:
                        ToggleItem(equipment.GetId(), false, Player.ClientId);
                        break;

                    case ActivateMode.On:
                        ToggleItem(equipment.GetId(), true, Player.ClientId);
                        break;

                    case ActivateMode.Toggle:
                        ToggleItem(equipment.GetId(), !equipment.IsActive(), Player.ClientId);
                        break;

                    case ActivateMode.Alone:
                    {
                        EquipTraverser traverser = new(equipment.GetType());
                        while (manager.Traverse(traverser) is Equip other)
                        {
                            if (other != equipment)
                            {
                                if (other.IsActive())
                                {
                                    ToggleItem(other.GetId(), false, Player.ClientId);
                                }
                            }
                            else if (!other.IsActive())
                            {
                                ToggleItem(other.GetId(), true, Player.ClientId);
                            }
                        }
                        break;
                    }

                    case ActivateMode.AllAlike:
                    {
                        bool active = equipment.IsActive();
                        EquipTraverser traverser = new(equipment.GetType());
                        while (manager.Traverse(traverser) is Equip other)
                        {
                            if (other.IsActive() != active)
                            {
                                ToggleItem(other.GetId(), active, Player.ClientId);
                            }
                        }
                        break;
                    }

                    default:
                        break;
                }
                break;
            }

            default:
                break;
        }
        return fired;
    }

    public virtual void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDebrisNotification { Equip: var attached }:
            {
                GameObject? part = attached.RetrieveDebrisObject();
                Archetype.AttachedEquipment? archetype = attached.AttachedEquipmentArchetype();
                MakeDebris(part, archetype.DebrisType, IsFused() ? null : archetype.SeparationExplosion);
                break;
            }

            case EquipDetachedNotification detached:
                Effects.Transfer(detached.Equip.GetRootIndex(), null);
                break;

            case CollisionGroupDetachedNotification { Group: var group }:
            {
                GameObject? part = group.TakeDebrisObject();
                MakeDebris(part, group.DebrisTypeName(), IsFused() ? null : group.ExplosionTypeName());
                break;
            }

            case CollisionGroupVanishedNotification vanished:
                Effects.Transfer(vanished.Group.GetRootIndex(), null);
                break;

            default:
                break;
        }
    }

    public override bool IsDying()
    {
        return IsFuseBurning();
    }

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, ClientId client)
    {
        ClientLauncher?[] fired = new ClientLauncher?[MaxVolley];
        uint firedCount = 0;

        if (IsLocal(client))
        {
            FireWeaponRequest packet = new();
            packet.Object = GetId();
            if (target is Vector aim)
            {
                packet.Target = aim;
            }

            global::System.Action<ClientLauncher, LauncherEquip, ushort> fire = (ClientLauncher launcher, LauncherEquip launcherEquipment, ushort id) =>
            {
                bool success;
                if (target is Vector aimPoint && !launcherEquipment.RequiredProjectile.ForceGunOrientation)
                {
                    success = launcher.Fire(aimPoint);
                    if (success)
                    {
                        packet.HardpointIds.Add(id);
                    }
                }
                else
                {
                    success = launcher.FireAhead();
                }

                if (success && firedCount < MaxVolley)
                {
                    fired[firedCount++] = launcher;
                }
            };

            if (count > 0)
            {
                for (uint gunIndex = 0; gunIndex < count; gunIndex++)
                {
                    ClientLauncher? launcher = (ClientLauncher?)GetClientEquip(guns[(int)gunIndex]);
                    if (launcher != null && launcher.Equipment != null)
                    {
                        fire(launcher, launcher.RequiredLauncher, guns[(int)gunIndex]);
                    }
                }
            }
            else
            {
                foreach (ClientEquip? clientEquip in ClientEquipment)
                {
                    LauncherEquip? launcherEquipment = LauncherEquip.Cast(clientEquip.Equipment);
                    if (launcherEquipment != null && launcherEquipment.IsActive())
                    {
                        fire((ClientLauncher)clientEquip, launcherEquipment, launcherEquipment.GetId());
                    }
                }
            }

            if (packet.HardpointIds.Count != 0)
            {
                ClientMain.Server.FireWeapon(Player.ClientId, packet);
            }
        }
        else
        {
            bool transformed = false;
            Vector point = target ?? throw new InvalidOperationException("The server reported a shot without a target.");
            Vector position = point;
            for (uint gunIndex = 0; gunIndex < count; gunIndex++)
            {
                ClientLauncher? launcher = (ClientLauncher?)GetClientEquip(guns[(int)gunIndex]);
                if (launcher == null || launcher.Equipment == null)
                {
                    continue;
                }
                Equip gunEquipment = launcher.Equipment;

                if (!GameMode.IsSinglePlayer())
                {
                    ((ClientEquippedObject)launcher.Owner).ApplyRemoteGunTarget(gunEquipment.GetId());
                    if (!transformed)
                    {
                        GunEquip? gun = GunEquip.Cast(gunEquipment);
                        if (gun != null && gun.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None)
                        {
                            SimpleObject? gunTarget = null;
                            ushort gunSubTarget = 0;
                            gun.GetTarget(ref gunTarget, ref gunSubTarget);
                            if (gunTarget != null)
                            {
                                Transform transform = gunTarget.GetTransform();
                                position = transform.RotateTranslate(point);
                            }
                            transformed = true;
                        }
                    }
                }
                launcher.Fired(transformed ? position : point);

                if (firedCount < MaxVolley)
                {
                    fired[firedCount++] = launcher;
                }
            }
        }

        for (uint firedIndex = 0; firedIndex < firedCount; firedIndex++)
        {
            ClientLauncher? launcher = fired[firedIndex];
            if (launcher == null)
            {
                continue;
            }

            LauncherEquip launcherEquipment = launcher.RequiredLauncher;
            int projectiles = (int)launcherEquipment.GetProjectilesPerFire();
            int launchers = 1;
            Vector position = launcherEquipment.GetBarrelWorldPosition(0);
            IdString sound = launcher.OneShotSound();
            for (uint otherIndex = firedIndex + 1; otherIndex < firedCount; otherIndex++)
            {
                ClientLauncher? other = fired[otherIndex];
                if (other != null && sound.Id == other.OneShotSound().Id)
                {
                    LauncherEquip otherLauncher = other.RequiredLauncher;
                    projectiles += (int)otherLauncher.GetProjectilesPerFire();
                    position += otherLauncher.GetBarrelWorldPosition(0);
                    launchers++;
                    fired[otherIndex] = null;
                }
            }
            position *= 1.0f / (float)launchers;
            launcher.PlayOneShot(position, projectiles);
        }
    }

    public override ObjectResult TractorSingle(ushort tractor, SpaceObject? @object, ClientId client)
    {
        bool local = IsLocal(client);
        if (GameMode.IsSinglePlayer() && !local)
        {
            return ObjectResult.Failed;
        }
        if (@object == null)
        {
            return ObjectResult.Invalid;
        }

        Equip? equipment = CommonEquippedObject().EquipManager.FindById(tractor);
        if (equipment == null)
        {
            return ObjectResult.NotFound;
        }

        ObjectResult result = ObjectResult.Failed;
        TractorFailureCode failure =
            ((TractorEquip)equipment).AddTarget(Loot.Cast(@object.GetCommonObject()));
        if (failure == TractorFailureCode.Ok)
        {
            result = ObjectResult.Ok;
            if (local)
            {
                TractorRequest packet = new();
                packet.Ship = GetId();
                packet.Tractor = tractor;
                packet.Objects.Add(@object.GetId());
                ClientMain.Server.TractorObjects(Player.ClientId, packet);
            }
        }
        return result;
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, ClientId client)
    {
        bool local = IsLocal(client);
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        Equip? equipment = CommonEquippedObject().EquipManager.FindById(tractor);
        if (equipment == null)
        {
            return;
        }

        int count = 0;
        foreach (SpaceObject @object in objects)
        {
            TractorFailureCode failure =
                ((TractorEquip)equipment).AddTarget(Loot.Cast(@object.GetCommonObject()));
            if (failure == TractorFailureCode.Ok)
            {
                count++;
            }
        }
        if (count == 0)
        {
            return;
        }

        if (local)
        {
            TractorRequest packet = new();
            packet.Ship = GetId();
            packet.Tractor = tractor;
            foreach (SpaceObject? @object in objects)
            {
                packet.Objects.Add(@object.GetId());
            }
            ClientMain.Server.TractorObjects(Player.ClientId, packet);
        }
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, ClientId client)
    {
        bool local = IsLocal(client);
        bool set = false;
        if (!GameMode.IsSinglePlayer() || local)
        {
            Equip? equipment = CommonEquippedObject().EquipManager.FindById(gun);
            if (equipment != null && !equipment.IsDestroyed())
            {
                GunEquip? gunEquipment = GunEquip.Cast(equipment);
                if (gunEquipment != null)
                {
                    set = gunEquipment.SetTarget(target != null ? SimpleObject.Cast(target.GetCommonObject()) : null,
                        subObject);
                }
            }
        }

        if (set && local)
        {
            SetTargetRequest packet = new();
            packet.Ship = GetId();
            packet.Slot = gun;
            packet.Target = target != null ? target.GetId() : ObjectId.None;
            packet.SubObjectId = subObject;
            ClientMain.Server.SetTarget(Player.ClientId, packet);
        }
    }

    public override void ToggleItem(ushort id, bool activate, ClientId client)
    {
        bool local = IsLocal(client);
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        Equip? equipment = CommonEquippedObject().EquipManager.FindById(id);
        if (equipment == null || equipment.IsDestroyed())
        {
            return;
        }
        if (!activate && equipment.GetType() == EquipType.Engine)
        {
            Ship ship = (Ship)RequiredCommonObject;
            if (ship.GetStrafeDirection() != StrafeDirection.None || ship.AnyThrustersOn())
            {
                return;
            }
        }
        if (equipment.IsActive() == activate)
        {
            return;
        }

        equipment.Activate(activate);
        if (local)
        {
            ActivateEquipmentRequest packet = new();
            packet.Ship = GetId();
            packet.Id = id;
            packet.Activate = activate;
            ClientMain.Server.ActivateEquipment(Player.ClientId, packet);
        }
    }

    public override ObjectResult UseItem(ushort id, uint count, ClientId client)
    {
        if (!IsLocal(client))
        {
            return ObjectResult.Failed;
        }

        EquippedObject commonObject = CommonEquippedObject();
        CargoEquip? cargo = CargoEquip.Cast(commonObject.EquipManager.FindById(id));
        if (cargo == null)
        {
            GameLog.Warning("UseItem: the target item of the client's request was not found.");
            return ObjectResult.NotFound;
        }

        uint used = cargo.GetCount() < count ? cargo.GetCount() : count;

        bool use = false;
        switch (cargo.GetArchetype().GetClassType())
        {
            case Archetype.ClassType.RepairKit:
                use = commonObject.GetRelativeHealth() < 1.0f;
                break;

            case Archetype.ClassType.ShieldBattery:
            {
                EquipTraverser traverser = new(EquipType.Shield);
                while (commonObject.EquipManager.Traverse(traverser) is Equip shield)
                {
                    if (shield.GetRelativeHealth() < 1.0f && shield.GetMaxHitPoints() > 0.0f)
                    {
                        use = true;
                        break;
                    }
                }
                break;
            }

            default:
                break;
        }

        if (use)
        {
            UseItemRequest packet = default;
            packet.Ship = GetId();
            packet.Id = id;
            packet.Count = (ushort)used;
            ClientMain.Server.RequestUseItem(packet, Player.ClientId);
        }
        return ObjectResult.Ok;
    }

    public override ObjectResult ScanCargo(SpaceObject scanner, EquipmentItemVector cargo)
    {
        ObjectResult result = base.ScanCargo(scanner, cargo);
        if (Space.IsPlayerShip(GetId()))
        {
            ClientMain.Server.ScanCargo(GetId(), scanner.GetId());
        }
        return result;
    }

    public override void SetRemoteGunTarget(ushort gun, ObjectId target, ushort subTarget)
    {
        GunTargets[gun] = new ClientEquippedObject.GunTarget { Target = target, SubObject = subTarget };
    }

    public void ApplyRemoteGunTarget(ushort gun)
    {
        if (!GunTargets.TryGetValue(gun, out ClientEquippedObject.GunTarget entry) || entry.Target == ObjectId.None)
        {
            return;
        }
        ClientGameObject? targetObject = ObjectDatabase.FindById(entry.Target, ObjectKind.Any);
        if (targetObject == null)
        {
            return;
        }

        if (gun == SubObjectIds.None)
        {
            SpaceObject? current = null;
            ushort currentSubObject = SubObjectIds.None;
            GetTarget(ref current);
            GetSubtarget(ref currentSubObject);
            if (current != null && current.GetId() == targetObject.GetId() && currentSubObject == entry.SubObject)
            {
                return;
            }
        }
        else
        {
            Equip? equipment = CommonEquippedObject().EquipManager.FindById(gun);
            if (equipment == null)
            {
                return;
            }
            GunEquip? gunEquipment = GunEquip.Cast(equipment);
            if (gunEquipment == null)
            {
                return;
            }
            SimpleObject? current = null;
            ushort currentSubObject = SubObjectIds.None;
            gunEquipment.GetTarget(ref current, ref currentSubObject);
            if (current != null && current.GetId() == targetObject.GetId() && currentSubObject == entry.SubObject)
            {
                return;
            }
        }
        SetGunTarget(gun, targetObject, entry.SubObject, ClientId.None);
    }

    internal const uint MaxVolley = 10;

    public EquippedObject CommonEquippedObject()
    {
        return EquippedObject.Cast(this) ?? throw new InvalidOperationException("The client object is linked to no equipped object.");
    }

    internal static EquippedObject? GetCommonObject(ClientEquippedObject? equippedObject)
    {
        return EquippedObject.Cast(equippedObject);
    }

    internal static void LoadFuses(Archetype.FuseIgnitionList ignitions, bool load)
    {
        foreach (Archetype.FuseIgnition ignition in ignitions)
        {
            ClientFuse? fuse = ClientFuseDatabase.Find(ignition.Fuse);
            if (fuse != null)
            {
                if (load)
                {
                    fuse.Load();
                }
                else
                {
                    fuse.UnLoad();
                }
            }
        }
    }

    internal static bool IsLocal(ClientId client)
    {
        return client == ClientId.Local || client == Space.GetClientId();
    }
}
