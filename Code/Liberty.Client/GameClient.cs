using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server.Space;
using MissionKind = Liberty.Game.Content.MissionKind;

namespace Liberty.Client;

public class GameClient : IClient, IChatClient
{
    public GameClient()
    {
    }

    public void SendCreateSolar(ClientId client, SolarCreateInfo packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        ClientSolar solar = new ClientSolar();
        EquipmentItemVector equipment = EquipmentOf(packet);

        if (GameMode.IsSinglePlayer())
        {
            if (!solar.FindCommonObject(packet.Id))
            {
                GameLog.Warning($"SendCreateSolar: object {packet.Id} not found.");
                solar.Delete();
                return;
            }
        }
        else
        {
            Archetype.Solar archetype = Require(Archetype.GetSolar(packet.ArchetypeId));
            archetype.Load();
            solar.MakeCommonObject(archetype);
            archetype.Release();

            Solar.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.HitPoints = (float)packet.HitPoints;
            parameters.Base = packet.Base;
            parameters.DockBase = packet.Base;
            parameters.OwnerPlayer = ClientId.None;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Vibe = packet.Vibe;
            parameters.VoiceId = packet.VoiceId;
            parameters.Costume = packet.Costume;
            parameters.Equipment.CopyFrom(equipment);
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(packet.CollisionGroups);
            parameters.Dynamic = true;
            parameters.Nickname.Id = parameters.Id.Value;
            solar.CommonSolar().Initialize(parameters);
        }

        Solar commonSolar = solar.CommonSolar();
        commonSolar.GetArchetype().RequiredClientObject.Load();
        ArchetypeClient.LoadEquipment(equipment);
        MaterialHookups.HookUpInstance(commonSolar.GetIndex());
        solar.OnCreated();
        solar.SetListed(packet.Flagged);
        ObjectDatabase.Add(solar, false);
        commonSolar.EnableCollisions(true);

        ClientGameObject? player = Space.GetPlayer();
        if (GameMode.IsSinglePlayer() || player == null)
        {
            return;
        }

        Vector solarCenter = solar.GetPosition();
        float solarRadius = 0.0f;
        solar.GetPhysicalRadius(ref solarRadius, ref solarCenter);
        Vector playerCenter = player.GetPosition();
        float playerRadius = 0.0f;
        player.GetPhysicalRadius(ref playerRadius, ref playerCenter);

        float distance = playerRadius + solarRadius;
        if ((solarCenter - playerCenter).MagnitudeSquared() < distance * distance)
        {
            Vector position = solarCenter;
            if (solarCenter.Y < playerCenter.Y)
            {
                position.Y = solarCenter.Y + playerRadius + solarRadius;
            }
            else
            {
                position.Y = solarCenter.Y - distance;
            }

            Ship? ship = Ship.Cast(player.Link.CommonObject);
            if (ship != null)
            {
                ship.BeamObject(position, player.GetOrientation(), false);
            }
        }
    }

    public void SendCreateShip(ClientId client, ShipCreateInfo packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        ClientShip ship = new ClientShip();
        EquipmentItemVector equipment = EquipmentOf(packet);

        if (GameMode.IsSinglePlayer())
        {
            if (!ship.FindCommonObject(packet.Id))
            {
                GameLog.Warning($"SendCreateShip: object {packet.Id} not found.");
                ship.Delete();
                return;
            }

            if (packet.Flagged)
            {
                ship.SetListed(true);
            }
        }
        else
        {
            Archetype.Ship archetype = Require(Archetype.GetShip(packet.ArchetypeId));
            archetype.Load();
            ship.MakeCommonObject(archetype);
            archetype.Release();

            Ship.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.OwnerPlayer = packet.OwnerPlayer;
            parameters.HitPoints = (float)packet.HitPoints;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Velocity = packet.Velocity;
            parameters.AngularVelocity = packet.AngularVelocity;
            parameters.Vibe = packet.Vibe;
            parameters.Rank = packet.Rank;
            parameters.VoiceId = packet.VoiceId;
            parameters.Costume = packet.Costume;
            parameters.Equipment.CopyFrom(equipment);
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(packet.CollisionGroups);
            parameters.Base = packet.Base;
            parameters.UsingTradelane = packet.UsingTradelane;

            Ship createdShip = ship.CommonShip();
            createdShip.Initialize(parameters);
            createdShip.PlayerGroupId = packet.GroupId;
            PhysicsSystem.BeginRemoteControl(createdShip, packet.Position, packet.Velocity, packet.Orientation);
        }

        Ship commonShip = ship.CommonShip();
        commonShip.GetArchetype().RequiredClientObject.Load();
        ArchetypeClient.LoadEquipment(equipment);
        MaterialHookups.HookUpInstance(commonShip.GetIndex());
        ship.OnCreated();
        ship.SetListed(packet.Flagged);
        ObjectDatabase.Add(ship, false);

        if (!GameMode.IsSinglePlayer())
        {
            FormattedText firstName = new();
            FormattedText secondName = new();
            string? name = null;
            Reputation.Vibe.GetName(packet.Vibe, firstName, secondName, ref name);
            if (secondName.StringId != StringId.None)
            {
                string buffer = "";
                secondName.Format(ref buffer, NewCharacterRequest.MaxNameLength + 1);
                Reputation.Vibe.SetName(packet.Vibe, firstName, secondName, buffer);
            }
        }
    }

    public void SendCreateLoot(ClientId client, CreateLootPacket packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        for (byte itemIndex = 0; itemIndex < packet.Count; itemIndex++)
        {
            CreateLootItem item = packet.Items[itemIndex];
            ClientLoot loot = new ClientLoot();
            if (GameMode.IsSinglePlayer())
            {
                if (!loot.FindCommonObject(item.Id))
                {
                    GameLog.Warning("SendCreateLoot: object not found.");
                    loot.Delete();
                    continue;
                }
            }
            else
            {
                Archetype.Equipment archetype = Require(Archetype.GetEquipment(item.ArchetypeId));
                archetype.Load();
                loot.MakeCommonObject(archetype);
                archetype.Release();

                Loot.CreateParameters parameters = new();
                parameters.Id = item.Id;
                parameters.ObjectDatabase = ObjectDatabase.Instance;
                parameters.OwnerPlayer = ClientId.None;
                parameters.HitPoints = item.HitPoints;
                parameters.Position = item.Position;
                parameters.Orientation = new Matrix3(item.Orientation);
                parameters.Velocity = item.Velocity;
                parameters.Owner = packet.OwnerId;
                parameters.IdsName = item.Name;
                parameters.Contents = Archetype.GetEquipment(item.ContentsArchetypeId);
                parameters.Units = item.Units;
                parameters.ContentsHitPoints = item.ContentsHitPoints;
                parameters.CanAiTractor = true;
                parameters.Temporary = item.Temporary;

                Loot commonLoot = Require(Loot.Cast(loot));
                commonLoot.Initialize(parameters);
                PhysicsSystem.BeginRemoteControl(commonLoot, item.Position, item.Velocity, item.Orientation);
            }

            Require(Loot.Cast(loot)).GetArchetype().RequiredClientObject.Load();
            MaterialHookups.HookUpInstance(loot.GetIndex());
            loot.OnCreated();
            loot.SetListed(item.Flagged);
            ObjectDatabase.Add(loot, false);
        }

        if (packet.Kind == LootKind.Jettisoned)
        {
            ClientGameObject? @object = ObjectDatabase.FindById(packet.OwnerId, ObjectKind.Ship);
            if (@object != null)
            {
                ((ClientShip)@object).PlayJettisonSound();
            }
        }
    }

    public void SendCreateMine(ClientId client, CreateMinePacket packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        ClientMine mine = new ClientMine();
        bool found = true;
        if (GameMode.IsSinglePlayer())
        {
            if (!mine.FindCommonObject(packet.Id))
            {
                mine.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment archetype = Require(Archetype.GetEquipment(packet.ArchetypeId));
            archetype.Load();
            mine.MakeCommonObject(archetype);
            archetype.Release();

            Projectile.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Velocity = packet.Velocity;
            parameters.AngularVelocity = packet.AngularVelocity;
            parameters.Owner = packet.OwnerId;

            Mine createdMine = Require(Mine.Cast(mine));
            createdMine.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(createdMine, packet.Position, packet.Velocity, packet.Orientation);
        }

        if (found)
        {
            Mine commonMine = Require(Mine.Cast(mine));
            commonMine.GetArchetype().RequiredClientObject.Load();
            MaterialHookups.HookUpInstance(commonMine.GetIndex());
            mine.OnCreated();
            ObjectDatabase.Add(mine, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, packet.Velocity);
    }

    public void SendCreateCounterMeasure(ClientId client, CreateMinePacket packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        ClientCounterMeasure counterMeasure = new ClientCounterMeasure();
        bool found = true;
        if (GameMode.IsSinglePlayer())
        {
            if (!counterMeasure.FindCommonObject(packet.Id))
            {
                counterMeasure.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment archetype = Require(Archetype.GetEquipment(packet.ArchetypeId));
            archetype.Load();
            counterMeasure.MakeCommonObject(archetype);
            archetype.Release();

            Projectile.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Velocity = packet.Velocity;
            parameters.AngularVelocity = packet.AngularVelocity;
            parameters.Owner = packet.OwnerId;

            CounterMeasure createdCounterMeasure = Require(CounterMeasure.Cast(counterMeasure));
            createdCounterMeasure.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(createdCounterMeasure, packet.Position, packet.Velocity, packet.Orientation);
        }

        if (found)
        {
            CounterMeasure commonCounterMeasure = Require(CounterMeasure.Cast(counterMeasure));
            commonCounterMeasure.GetArchetype().RequiredClientObject.Load();
            MaterialHookups.HookUpInstance(commonCounterMeasure.GetIndex());
            counterMeasure.OnCreated();
            ObjectDatabase.Add(counterMeasure, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, packet.Velocity);
    }

    public void SendCreateGuided(ClientId client, CreateGuidedPacket packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        ClientGuided guided = new ClientGuided();
        bool found = true;
        if (GameMode.IsSinglePlayer())
        {
            if (!guided.FindCommonObject(packet.Id))
            {
                guided.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment archetype = Require(Archetype.GetEquipment(packet.ArchetypeId));
            archetype.Load();
            guided.MakeCommonObject(archetype);
            archetype.Release();

            Guided.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Velocity = new Vector(0.0f, 0.0f, 0.0f);
            parameters.AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            parameters.Owner = packet.OwnerId;
            parameters.Target = ObjectDatabase.FindById(packet.TargetId, ObjectKind.Any);
            parameters.SubTarget = packet.TargetSubObject;

            Guided commonGuided = Require(Guided.Cast(guided));
            commonGuided.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(commonGuided, packet.Position, parameters.Velocity, packet.Orientation);
        }

        if (found)
        {
            Require(Guided.Cast(guided)).GetArchetype().RequiredClientObject.Load();
            MaterialHookups.HookUpInstance(guided.GetIndex());
            guided.OnCreated();
            ObjectDatabase.Add(guided, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, -new Matrix3(packet.Orientation).GetK());
    }

    public void SendDestroyObject(ClientId client, DestroyObjectPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Id, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (Space.IsPlayerShip(packet.Id))
        {
            if (packet.Type == DestroyType.Fuse)
            {
                Player.RequestHullStatus(0.0f);
            }
            Space.StartDeathView();
        }
        else
        {
            @object.SetOwnerPlayer(Space.GetClientId());
            Require(SimpleObject.Cast(@object)).Connect(ObjectDatabase.Instance);
        }

        @object.Destroy(packet.Type);
        if (!GameMode.IsSinglePlayer() && packet.Type == DestroyType.Vanish)
        {
            ObjectDatabase.Remove(@object);
            @object.Delete();
        }
    }

    public void SendUpdateObject(ClientId client, SimpleObjectUpdateInfo packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.ObjectId, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        PhysicsSystem.UpdateRemoteControl(Require(SimpleObject.Cast(@object)), packet.Position, packet.Direction, packet.Timestamp);
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            ship.SetThrottle(packet.Throttle);
            ship.OwnBehavior = (BehaviorType)(byte)packet.State;
        }
    }

    public void SendDamageObject(ClientId client, ObjectId @object, DamageList damage)
    {
        ClientGameObject? target = ObjectDatabase.FindById(@object, ObjectKind.Any);
        if (target == null)
        {
            return;
        }

        target.ApplyDamage(damage);
        if (!Space.IsPlayerShip(@object))
        {
            return;
        }

        EquippedObject? equippedObject = EquippedObject.Cast(target);
        foreach (DamageEntry entry in damage.DamageEntries)
        {
            if (SubObjectIds.IsEquipmentId(entry.SubObjectId))
            {
                Equip? equipment = entry.Fate == DamageEntry.SubObjectFate.Alive ? Require(equippedObject).EquipManager.FindById(entry.SubObjectId) : null;
                EquipmentItem description = new();
                if (equipment == null)
                {
                    Player.RemoveItem(entry.SubObjectId, -1);
                }
                else if (equipment.GetEquipmentItem(description))
                {
                    Player.ModifyItem(description.GetId(), description.GetHardpoint(), description.GetCount(), description.GetStatus(),
                        description.IsEquipped());
                }
            }
            else if (SubObjectIds.IsCollisionGroupId(entry.SubObjectId))
            {
                CollisionGroupInstance? group = Require(equippedObject).CollisionGroupManager.FindById(entry.SubObjectId);
                if (group != null)
                {
                    Player.SetCollisionGroupHealth(entry.SubObjectId, group.GetRelativeHealth());
                }
            }
            else if (entry.SubObjectId == SubObjectIds.Root)
            {
                Player.SetHullStatus(Require(equippedObject).GetRelativeHealth());
            }
        }
    }

    public void SendActivateObject(ClientId client, ActivateObjectPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Id, ObjectKind.Any);
        if (@object == null)
        {
            GameLog.Warning("SendActivateObject: object not found, probably a jump gate closing in the system just left.");
            return;
        }

        if (@object.Kind == ObjectKind.Solar)
        {
            ((ClientSolar)@object).ActivateObject(packet.Active, packet.DockPointOrShip);
        }
        else if (@object.Kind == ObjectKind.Ship)
        {
            GameLog.Error("Combat mode no longer supported! (Ignorable)");
        }
    }

    public void SendExplodeAsteroidMine(ClientId client, ExplodeAsteroidMinePacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.AsteroidId, ObjectKind.Asteroid);
        if (@object != null)
        {
            Vector position = Require(@object.Link.CommonObject).GetPosition() + packet.Position;
            @object.Explode(position);
        }
    }

    public void SendBurnFuse(ClientId client, BurnFusePacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, ObjectKind.Any);
        if (@object == null || EquippedObject.Cast(@object) == null)
        {
            return;
        }

        IdString fuse = new();
        fuse.Id = packet.FuseId;
        ClientEquippedObject equippedObject = (ClientEquippedObject)@object;
        if (packet.Ignite)
        {
            equippedObject.LightFuse(packet.Inflictor, fuse, packet.SubObject, packet.Time, packet.Lifetime);
        }
        else
        {
            equippedObject.UnlightFuse(fuse, packet.SubObject, packet.Time);
        }
    }

    public void SendRemoteObjectCargoUpdate(ClientId client, ObjectId shipId, EquipmentItemVector cargo)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        Ship? ship = Ship.Cast(@object.Link.CommonObject);
        if (ship != null)
        {
            ship.SyncCargo(new EquipmentItemList(cargo));
        }
    }

    public void SendObjectCargoUpdate(ClientId client, ObjectId @object, EquipmentItem item)
    {
        if (!GameMode.IsSinglePlayer())
        {
            EquippedObject? equippedObject = EquippedObject.Cast(ObjectDatabase.FindById(@object, ObjectKind.Any));
            if (equippedObject != null)
            {
                Equip? equipment = equippedObject.EquipManager.FindById(item.GetId());
                if (equipment == null)
                {
                    equippedObject.AddItem(item);
                }
                else if (CargoEquip.Cast(equipment) is CargoEquip cargo)
                {
                    cargo.SetCount((uint)item.GetCount());
                    cargo.SetHitPoints(item.GetStatus() * cargo.GetArchetype().HitPoints);
                }
            }
        }

        if (!Space.IsPlayerShip(@object))
        {
            return;
        }

        if (Player.FindEquipment(item.GetId()) == null)
        {
            Player.AddItem(item);
        }
        else if (item.GetCount() > 0)
        {
            Player.ModifyItem(item.GetId(), item.GetHardpoint(), item.GetCount(), item.GetStatus(), false);
        }
        else
        {
            Player.RemoveItem(item.GetId(), -1);
        }
    }

    public void SendShipGroup(ClientId client, ObjectId shipId, uint groupId)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        Ship? ship = Ship.Cast(@object.Link.CommonObject);
        if (ship != null)
        {
            ship.PlayerGroupId = groupId;
        }
    }

    public void SendShipAffiliation(ClientId client, ObjectId shipId, ReputationGroupId affiliation)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, ObjectKind.Any);
        if (@object != null)
        {
            EquippedObject? equippedObject = EquippedObject.Cast(@object.Link.CommonObject);
            if (equippedObject != null)
            {
                Reputation.Vibe.SetAffiliation(equippedObject.Vibe, affiliation, true);
            }
        }
        else if (Player.ShipId == shipId)
        {
            Reputation.Vibe.SetAffiliation(Player.GetReputation(), affiliation, true);
        }
    }

    public void SendFireWeapon(ClientId client, FireWeaponRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, ObjectKind.Any);
        if (@object != null)
        {
            @object.FireWeapons(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(packet.HardpointIds), (uint)packet.HardpointIds.Count, packet.Target, ClientId.None);
        }
    }

    public void SendActivateEquipment(ClientId client, ActivateEquipmentRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Any);
        if (@object != null)
        {
            @object.ToggleItem(packet.Id, packet.Activate, ClientId.None);
        }
    }

    public void SendActivateCruise(ClientId client, ActivateCruiseRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (@object != null)
        {
            @object.ToggleCruise(packet.Activate, packet.Disrupted, ClientId.None);
        }
    }

    public void SendActivateThrusters(ClientId client, ActivateThrustersRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (@object != null)
        {
            @object.ToggleThrusters(packet.Activate, ClientId.None);
        }
    }

    public void SendSetTarget(ClientId client, SetTargetRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (!GameMode.IsSinglePlayer())
        {
            @object.SetRemoteGunTarget(packet.Slot, packet.Target, packet.SubObjectId);
        }

        ClientGameObject? target = ObjectDatabase.FindById(packet.Target, ObjectKind.Any);
        if (packet.Slot == SubObjectIds.None)
        {
            @object.SetTarget(target, packet.SubObjectId, ClientId.None);
        }
        else
        {
            @object.SetGunTarget(packet.Slot, target, packet.SubObjectId, ClientId.None);
        }
    }

    public void SendTractorObjects(ClientId client, TractorRequest packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, ObjectKind.Any);
        if (ship == null)
        {
            return;
        }

        List<SpaceObject> objects = [];
        foreach (ObjectId id in packet.Objects)
        {
            ClientGameObject? @object = ObjectDatabase.FindById(id, ObjectKind.Any);
            if (@object != null)
            {
                objects.Add(@object);
            }
        }

        if (objects.Count != 0)
        {
            ship.TractorObjects(packet.Tractor, objects, ClientId.None);
        }
    }

    public void SendItemTractored(ClientId client, ItemTractoredPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (ship != null)
        {
            ClientTractor? tractor = ((ClientEquippedObject)ship).GetClientEquip(packet.Tractor) as ClientTractor;
            if (tractor != null)
            {
                tractor.ItemTractored(packet.Loot, packet.Count);
            }
        }

        if (!GameMode.IsSinglePlayer())
        {
            Loot? loot = Loot.Cast(ObjectDatabase.FindById(packet.Loot, ObjectKind.Loot));
            if (loot != null)
            {
                loot.Units -= packet.Count;
            }
        }
    }

    public void SendUseItem(ClientId client, UseItemPacket packet)
    {
        if (!GameMode.IsSinglePlayer())
        {
            EquippedObject? equippedObject = EquippedObject.Cast(ObjectDatabase.FindById(packet.Ship, ObjectKind.Any));
            if (equippedObject != null)
            {
                CargoEquip? cargo = CargoEquip.Cast(equippedObject.EquipManager.FindById(packet.Id));
                if (cargo != null)
                {
                    cargo.RemoveFromStack(packet.Count);
                }
            }
        }

        if (Space.IsPlayerShip(packet.Ship))
        {
            EquipmentItem? description = Player.FindEquipment(packet.Id);
            if (description != null)
            {
                Player.RemoveItem(description.Id, packet.Count);
            }
        }
    }

    public void SendJettisonCargo(ClientId client, JettisonCargoRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Any);
        if (@object != null)
        {
            @object.JettisonCargo(packet.Slot, packet.Count, ClientId.None);
        }

        if (Space.IsPlayerShip(packet.Ship))
        {
            Player.RemoveItem(packet.Slot, (int)packet.Count);
        }
    }

    public void SendSetWeaponGroup(ClientId client, string groups)
    {
        WeaponGroups.Instance.SetFromServerText(groups);
    }

    public void SendGoTradelane(ClientId client, GoTradelaneRequest packet)
    {
        PlayerTradelaneEvent laneEvent = new();
        laneEvent.EntryRing = packet.FirstRing;
        laneEvent.NextRing = packet.SecondRing;
        laneEvent.Ship = packet.Ship;
        laneEvent.Instant = packet.Instant;
        laneEvent.Enter = true;
        TellPlayerBehavior(laneEvent);

        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            ship.UseTradelane(true);
        }

        ClientGameObject? entranceRing = ObjectDatabase.FindById(packet.FirstRing, ObjectKind.Solar);
        ClientGameObject? exitRing = ObjectDatabase.FindById(packet.SecondRing, ObjectKind.Solar);
        if (@object != null && entranceRing != null && exitRing != null)
        {
            TradeLane.StartTravel(entranceRing, exitRing, @object, packet.Instant);
        }
    }

    public void SendStopTradelane(ClientId client, ObjectId ship, ObjectId entranceRing)
    {
        PlayerTradelaneEvent laneEvent = new();
        laneEvent.Ship = ship;
        laneEvent.EntryRing = entranceRing;
        TellPlayerBehavior(laneEvent);

        ClientGameObject? @object = ObjectDatabase.FindById(ship, ObjectKind.Ship);
        if (@object == null)
        {
            return;
        }

        Ship? commonShip = Ship.Cast(@object);
        if (commonShip != null)
        {
            commonShip.UseTradelane(false);
        }
        TradeLane.StopTravel(@object);
    }

    public void SendDockResponse(ClientId client, ObjectId ship, ShipRequest type, DockHostResponse response, int port) =>
        ((ClientShip?)ObjectDatabase.FindById(ship, ObjectKind.Ship))?.DockReturned(type, response, port);

    public void SendFormationResponse(ClientId client, ObjectId ship, FormationRequestResult response) =>
        ((ClientShip?)ObjectDatabase.FindById(ship, ObjectKind.Ship))?.FormationReturned(response);

    public void SendSystemSwitchOut(ClientId client, SystemSwitchOutPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (ship == null)
        {
            return;
        }

        ClientGameObject? gate = ObjectDatabase.FindById(packet.Gate, ObjectKind.Solar);
        if (gate == null)
        {
            GameLog.Error("SendSystemSwitchOut: the gate was not found");
            return;
        }
        if (gate.Kind != ObjectKind.Solar)
        {
            GameLog.Warning("SendSystemSwitchOut: the gate is not a solar");
        }

        ObjectType type = ObjectType.None;
        gate.QueryObjectType(ref type);

        SwitchOutEvent switchOut = new();
        switchOut.Ship = packet.Ship;
        switchOut.Gate = packet.Gate;
        switchOut.GateType = type;
        TellPlayerBehavior(switchOut);

        if (ship != Space.GetPlayer())
        {
            ship.SetOwnerPlayer(Space.GetClientId());
            Require(EquippedObject.Cast(ship)).SetControlExclusion(new ControlExclusion { Behavior = true });
        }

        if (type is ObjectType.JumpGate or ObjectType.JumpHole)
        {
            ((ClientShip)ship).JumpOut(gate);
        }
        else
        {
            ((ClientShip)ship).LeaveThrough(gate);
        }
    }

    public void SendSystemSwitchIn(ClientId client, SystemSwitchInPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (@object == null)
        {
            return;
        }

        ClientShip ship = (ClientShip)@object;
        if (packet.GateType is ObjectType.JumpGate or ObjectType.JumpHole)
        {
            ship.ArriveThroughGate(packet.Position, new Matrix3(packet.Orientation));
        }
        else
        {
            ship.ArriveFromAirlock(packet.Position, new Matrix3(packet.Orientation));
        }
    }

    public void SendLand(ClientId client, LandPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (@object == null)
        {
            return;
        }

        ClientGameObject? target = ObjectDatabase.FindById(packet.DockObject, ObjectKind.Any);
        if (target != null)
        {
            if (@object == Space.GetPlayer())
            {
                Space.Landed(Require(Solar.Cast(target)).GetDockTarget());
            }
            else
            {
                @object.SetOwnerPlayer(Space.GetClientId());
            }
        }

        if (!GameMode.IsSinglePlayer())
        {
            PhysicsSystem.EndRemoteControl(Require(SimpleObject.Cast(@object.Link.CommonObject)));
        }
        ((ClientShip)@object).Land(target, packet.Base);
    }

    public void SendLaunch(ClientId client, LaunchPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, ObjectKind.Ship);
        if (ship == null)
        {
            GameLog.Warning($"SendLaunch: launching object {packet.Ship} not found.");
            return;
        }

        if (packet.DockObject == ObjectId.None || !GameMode.IsSinglePlayer())
        {
            Require(ship.Link.CommonObject).BeamObject(packet.Position, new Matrix3(packet.Orientation), false);
        }
        if (packet.DockObject != ObjectId.None)
        {
            ((ClientShip)ship).Launch(ObjectDatabase.FindById(packet.DockObject, ObjectKind.Any), packet.DockIndex);
        }
        Space.ShipLaunched = true;
    }

    public void SendRequestCreateShipResponse(ClientId client, bool response, ObjectId ship)
    {
        Space.CreateShipAnswered = true;
        Player.ShipId = ship;
    }

    public void SendFormationUpdate(ClientId client, ObjectId ship, ref Vector offset)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            player.SetFormationLeader(ObjectDatabase.FindById(ship, ObjectKind.Any));
            player.SetFormationOffset(offset);
        }
    }

    public void SendSetDirective(ClientId client, in SetDirectivePacket packet)
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        BehaviorManager? behaviorManager = ship != null ? ship.GetBehaviorInterface() : null;
        if (behaviorManager == null)
        {
            return;
        }

        DirectiveInfo directive = new();
        directive.Kind = DirectiveInfoKind.Behavior;
        directive.FireWeapons = ShipAi.DirectivePriority.HoldFire;
        switch (packet.Kind)
        {
            case DirectiveKind.Idle:
                directive.Behavior = BehaviorType.Idle;
                behaviorManager.SetCurrentDirective(directive, null);
                behaviorManager.UpdateCurrentBehaviorThrottle(0.0f);
                behaviorManager.UpdateCurrentBehaviorCruise(false);
                break;

            case DirectiveKind.Delay:
                {
                    directive.Behavior = BehaviorType.Delay;
                    ShipAi.DelayDirective operation = new();
                    operation.Time = packet.DelayTime;
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case DirectiveKind.Dock:
                {
                    directive.Behavior = BehaviorType.Dock;
                    ShipAi.DockDirective operation = new();
                    operation.Target = packet.DockTarget;
                    operation.DirectionRing = packet.DockDirectionRing;
                    operation.UseIndex = packet.DockUseIndex;
                    operation.Index = packet.DockIndex;
                    operation.PaceObject = packet.PaceObject;
                    operation.PaceNearDistance = packet.PaceNearDistance;
                    operation.PaceFarDistance = packet.PaceFarDistance;
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case DirectiveKind.Goto:
                {
                    directive.Behavior = BehaviorType.Goto;
                    ShipAi.GotoDirective operation = new();
                    operation.GotoType = packet.GotoType;
                    operation.Position = packet.GotoPosition;
                    operation.Target = packet.GotoTarget;
                    operation.Spline.Points[0] = packet.GotoSpline0;
                    operation.Spline.Points[1] = packet.GotoSpline1;
                    operation.Spline.Points[2] = packet.GotoSpline2;
                    operation.Spline.Points[3] = packet.GotoSpline3;
                    operation.Range = packet.GotoRange;
                    operation.Thrust = packet.GotoThrust;
                    operation.KeepMoving = packet.GotoKeepMoving;
                    operation.ForceCruise = packet.GotoForceCruise;
                    operation.NoCruise = packet.GotoNoCruise;
                    operation.PaceObject = packet.PaceObject;
                    operation.PaceNearDistance = packet.PaceNearDistance;
                    operation.PaceFarDistance = packet.PaceFarDistance;
                    operation.NoAvoidance = packet.GotoNoAvoidance;
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case DirectiveKind.Cancel:
                {
                    directive.Kind = DirectiveInfoKind.None;
                    directive.Behavior = BehaviorType.None;
                    ShipAi.CancelDirective operation = new();
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case DirectiveKind.Follow:
                {
                    directive.Behavior = BehaviorType.Follow;
                    ShipAi.FollowDirective operation = new();
                    operation.Target = packet.FollowTarget;
                    operation.Distance = packet.FollowDistance;
                    operation.Offset = packet.FollowOffset;
                    operation.MaxRange = packet.FollowMaxRange;
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;
        }
    }

    public void SendRequestSpaceScript(ClientId client, RequestSpaceScriptPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (packet.Kind == SpaceScriptKind.AtObject)
        {
            Space.SetScriptCamera(@object, null, packet.Script);
        }
        else if (packet.Kind == SpaceScriptKind.Offset)
        {
            Transform transform = new Transform(packet.Position);
            Space.SetScriptCamera(@object, transform, packet.Script);
        }
    }

    public void SendSetCamera(ClientId client, SetCameraPacket packet)
    {
        Space.SetStaticCamera(new Transform(new Matrix3(packet.Orientation), packet.Position));
    }

    public void SendRevertCamera(ClientId client)
    {
        Space.SetView("player");
    }

    public void SendComm(ClientId client, ObjectId sender, ObjectId receiver, uint voice, Costume costume, StringId name, global::System.ReadOnlySpan<uint> lines, int lineCount, StringId type, float radioSilence, bool toPlayerShip)
    {
        RadioMessage message = new();
        if (lineCount > RadioMessage.MaxLines)
        {
            lineCount = RadioMessage.MaxLines;
        }
        message.Sender = sender;
        message.Receiver = receiver;
        message.Voice = voice;
        message.Costume = costume;
        message.Name = name;
        for (int lineIndex = 0; lineIndex < lineCount; lineIndex++)
        {
            message.Lines[lineIndex] = lines[lineIndex];
        }
        message.LineCount = lineCount;
        message.Type = type;
        message.RadioSilence = radioSilence;

        ClientGameObject? player = Space.GetPlayer();
        if (player != null && (player.GetId() == message.Sender || player.GetId() == message.Receiver))
        {
            RadioInbox.Player.Push(message);
        }
        else
        {
            RadioInbox.Others.Push(message);
        }
    }

    public void SendNeuralNetMessage(ClientId client, uint message)
    {
        Messaging.Say(message);
    }

    public void SendLoadHint(ClientId client, Costume costume)
    {
        HudReceiver.PreloadHead(costume);
    }

    public void SendPlaySoundEffect(ClientId client, uint sound)
    {
        IdString id = new();
        id.Id = sound;
        Sound.Play(ArchetypeClient.IniSound.Find(id), null, false);
    }

    public void SendSetMusic(ClientId client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration)
    {
        CurrentSystem.SetMusicOverride(spaceMusic, dangerMusic, battleMusic, overrideMusic, crossFadeDuration, playOnce);
    }

    public void SendCancelMusic(ClientId client)
    {
        CurrentSystem.ClearMusicOverride();
    }

    public void SendSetVisitedState(ClientId client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        foreach (VisitEntry visit in visits)
        {
            Player.SetVisitedState(visit.Id, visit.Visit, false);
        }
    }

    public void SendRequestBestPath(ClientId client, BestPath path)
    {
        NeuroNetNavMap.BestPathFailed = path.Failed;
        Player.ClearWaypoints();
        int waypointCount = path.Waypoints.Count;
        for (int waypointIndex = 0; waypointIndex < waypointCount; waypointIndex++)
        {
            BestPathWaypoint waypoint = path.Waypoints[waypointIndex];
            ObjectId @object = waypointIndex == waypointCount - 1 ? Player.GetBestPathObject() : waypoint.Object;
            Player.AddWaypoint(waypoint.Position, waypoint.System, @object);
        }
    }

    public void SendRequestPlayerStats(ClientId client, PlayerStats stats)
    {
        NeuroNetPlayerInfo.ReceiveStatistics(stats);
    }

    public void SendPopUpDialog(ClientId client, FormattedText title, FormattedText text, DialogButtons buttons)
    {
        NeuroNetMissionMessage.ShowPopUp(title, text, buttons);
    }

    public void SendRequestGroupPositions(ClientId client, global::System.Collections.Generic.List<GroupPosition> positions)
    {
        NeuroNetNavMap.SetGroupPositions(positions);
    }

    public void SendSetMissionLog(ClientId client, MissionLogData log)
    {
        NeuroNetStoryStar.SetMissionLog(log);
    }

    public void SendSetInterfaceState(ClientId client, InterfaceState state)
    {
        Hud.SetInterfaceState(state);
    }

    public void SendRequestRankLevel(ClientId client, int level)
    {
        Player.SetRankLevel((uint)level);
    }

    public void SendScanNotify(ClientId client, ObjectId scanner, GoodId good)
    {
        if (Space.GetPlayer() != null)
        {
            NeuroNetMissionMessage.ScanNotify(scanner, good);
        }
    }

    public void SendPlayerGroup(ClientId client, ClientId player, uint groupId)
    {
        Chat.SetMemberGroupId(player, groupId);
    }

    public void SendPlayerRank(ClientId client, ClientId player, uint rank)
    {
        Chat.SetMemberRank(player, rank);
        if (client == player)
        {
            Reputation.Vibe.SetRank(Player.GetReputation(), rank);
        }
        if (GameMode.IsSinglePlayer())
        {
            NeuroNetStoryStar.SetNewRank(rank);
        }
    }

    public void SendPlayerSystem(ClientId client, ClientId player, SystemId system)
    {
        Chat.SetMemberSystem(player, system);
    }

    public void SendGroupMission(ClientId client, uint mission, ClientId setBy)
    {
        Player.GroupMissionOffer = mission;
        Player.GroupMissionLeader = setBy;
        if (Player.GroupMissionSequence != null)
        {
            Player.GroupMissionSequence.CloseOffer();
        }
    }

    public void SendMessageOfTheDay(ClientId client, string text)
    {
        Chat.SetMessageOfTheDay(text);
    }

    public void SendFormationMembers(ClientId client, global::System.Collections.Generic.List<ObjectId> list)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        Player.ClearFormation();
        foreach (ObjectId ship in list)
        {
            Player.AddFormationShip(ship);
        }
    }

    public void SendPacket(ClientId client, Packet? packet)
    {
    }

    public bool Startup(uint maxPlayers, uint port)
    {
        return true;
    }

    public void Shutdown()
    {
    }

    public void DispatchMessages()
    {
    }

    public double GetLinkSaturation(ClientId client)
    {
        return 0.0;
    }

    public class SwitchOutEvent : ObjectGoneEvent
    {
    }

    internal const float LaunchAimDistance = 1e10f;

    internal static EquipmentItemVector EquipmentOf(EquippedObjectCreateInfo packet)
    {
        EquipmentItemVector equipment = new();
        if (packet.Loadout != 0)
        {
            equipment.CopyFrom(Require(Loadout.Get(packet.Loadout)).Equipment);
        }
        foreach (var item in packet.Equipment.Equip)
        {
            equipment.Equip.Add(item.Clone());
        }
        return equipment;
    }

    internal static void ShowLaunch(ObjectId owner, ushort launcherId, in Vector position, in Vector direction)
    {
        if (owner == ObjectId.None || Space.IsPlayerShip(owner))
        {
            return;
        }

        ClientGameObject? @object = ObjectDatabase.FindById(owner, ObjectKind.Any);
        if (@object == null || EquippedObject.Cast(@object) == null)
        {
            return;
        }

        ClientLauncher? launcher = ((ClientEquippedObject)@object).GetClientEquip(launcherId) as ClientLauncher;
        if (launcher != null && launcher.Equipment != null)
        {
            launcher.Fired(direction * LaunchAimDistance + position);
        }
    }

    internal static void TellPlayerBehavior(BehaviorEvent behaviorEvent)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }

        Require(EquippedObject.Cast(player)).GetBehaviorInterface()?.Receive(behaviorEvent);
    }

    public static GameClient Instance = new();

    public void DropClient(ClientId client)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        bool wasConnected = ClientMain.ServerConnected;
        Player.ClientId = ClientId.None;
        if (wasConnected)
        {
            ClientMain.ServerConnectionLost = true;
        }
    }

    public void SendSetReputation(ClientId client, SetReputationPacket info)
    {
        if (!GameMode.IsSinglePlayer())
        {
            Reputation.Vibe.EnsureExists(info.Vibe);
            Reputation.Vibe.SetAttitudeTowardsPlayer(info.Vibe, info.Attitude);
            Reputation.Vibe.SetAffiliation(info.Vibe, info.Affiliation, false);
            return;
        }

        string buffer = "";
        string? name = info.Name;
        if (info.SecondName.StringId != StringId.None)
        {
            info.SecondName.Format(ref buffer, NewCharacterRequest.MaxNameLength + 1);
            name = buffer;
        }

        uint rank = 0;
        Reputation.Vibe.GetRank(info.Vibe, ref rank);
        Reputation.Relation[] relations = new Reputation.Relation[info.Relations.Length];
        for (int relationIndex = 0; relationIndex < relations.Length; relationIndex++)
        {
            relations[relationIndex].Group = info.Relations[relationIndex].Group;
            relations[relationIndex].Feelings = info.Relations[relationIndex].Feeling;
        }
        Reputation.Vibe.Set(info.Vibe, info.Affiliation, rank, info.RelationCount,
            relations, info.FirstName, info.SecondName, name);
    }

    public void SendSetMissionMessage(ClientId client, SetMissionMessagePacket info)
    {
        NeuroNetStoryStar.SetMissionMessage(info.Text, (MissionMessageType)info.Type);
    }

    public void SendSetMissionObjectives(ClientId client, SetMissionObjectivesPacket info)
    {
        Player.ClearObjectives();
        if ((info.Title.StringId == StringId.None || info.Title.StringId == FormattedStringIds.IdsSpace) && Player.GetWaypointCount() > 0 &&
            info.MissionType == MissionKind.Story)
        {
            return;
        }

        if (info.ObjectiveCount != 0)
        {
            MissionObjectives entry = new();
            Player.MissionObjectivesById[info.MissionId] = entry;
            for (uint objectiveIndex = 0; objectiveIndex < info.ObjectiveCount; objectiveIndex++)
            {
                MissionObjective objective = new MissionObjective();
                objective.Text.CopyFrom(info.Objectives[objectiveIndex].Text);
                objective.State = info.Objectives[objectiveIndex].State;
                entry.Objectives.Add(objective);
            }
            entry.Title.CopyFrom(info.Title);
            entry.MissionType = info.MissionType;
            entry.Text.CopyFrom(info.Text);
        }
        NeuroNetStoryStar.ShowChangedObjectives();
    }

    public void SendSetMissionObjectiveState(ClientId client, SetMissionObjectiveStatePacket info)
    {
        if (Player.MissionObjectivesById.TryGetValue(info.MissionId, out MissionObjectives? objectives) && info.Objective < objectives.Objectives.Count)
        {
            objectives.Objectives[(int)info.Objective].State = info.State;
        }
    }

    public void SendMarkObject(ClientId client, ObjectId @object, bool marked)
    {
        ClientGameObject? target = ObjectDatabase.FindById(@object, ObjectKind.Ship);
        if (target == null)
        {
            target = ObjectDatabase.FindById(@object, ObjectKind.Solar);
        }
        if (target == null)
        {
            target = ObjectDatabase.FindById(@object, ObjectKind.Loot);
        }
        if (target != null)
        {
            ((ClientSimple)target).SetListed(marked);
        }
    }

    public void SendSetCash(ClientId client, uint cash)
    {
        Player.SetCash((int)cash, false);
    }

    public void PlayerInitiateTrade(ClientId client, ObjectId target)
    {
        NeuroNet.CloseWindow();
        WindowManager.CreateWindow("NN_Trade", "NN_Trade", null, null);
        NeuroNetTrade trade = Require(NeuroNetTrade.OpenWindow);
        trade.MoveTo(new Vector(0.0f, 0.35f, -1.4f));
        trade.Show();
        trade.SetOtherShip(target);
        Chat.RemoveTradeRequest(target);
    }

    public void PlayerAcceptTrade(ClientId client, ObjectId ship, bool accept)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (ship != Player.ShipId)
            {
                NeuroNetTrade.OpenWindow.ShowOtherAcceptance(accept);
            }
            else
            {
                NeuroNetTrade.OpenWindow.ShowOwnAcceptance(accept);
            }
        }
    }

    public void PlayerTerminateTrade(ClientId client, TradeResult result)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (result == TradeResult.Done)
            {
                ClientGameObject? @object = ObjectDatabase.FindById(Player.ShipId, ObjectKind.Ship);
                if (@object != null)
                {
                    Ship ship = Require(Ship.Cast(Require(ClientShip.Cast(@object)).Link.CommonObject));
                    ship.SyncCargo(Player.GetEquipment());
                }
            }
            NeuroNetTrade.OpenWindow.CloseTrade();
        }
        HudTarget.TradeRequestSent = false;
    }

    public void PlayerSetTradeMoney(ClientId client, ObjectId ship, uint money)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (ship != Player.ShipId)
            {
                NeuroNetTrade.OpenWindow.SetOtherMoney(money);
            }
            NeuroNetTrade.OpenWindow.ShowOtherAcceptance(false);
            NeuroNetTrade.OpenWindow.ShowOwnAcceptance(false);
        }
    }

    public void PlayerAddTradeEquipment(ClientId client, ObjectId ship, EquipmentItem item)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (ship != Player.ShipId)
            {
                NeuroNetTrade.OpenWindow.AddOtherItem(item);
            }
            NeuroNetTrade.OpenWindow.ShowOtherAcceptance(false);
            NeuroNetTrade.OpenWindow.ShowOwnAcceptance(false);
        }
    }

    public void PlayerRemoveTradeEquipment(ClientId client, ObjectId ship, EquipmentItem item)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (ship != Player.ShipId)
            {
                NeuroNetTrade.OpenWindow.RemoveOtherItem(item);
            }
            NeuroNetTrade.OpenWindow.ShowOtherAcceptance(false);
            NeuroNetTrade.OpenWindow.ShowOwnAcceptance(false);
        }
    }

    public void PlayerRequestTrade(ClientId client, ObjectId ship)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(ship, ObjectKind.Ship);
        if (@object != null && @object.Kind == ObjectKind.Ship)
        {
            ((ClientShip)@object).TradeRequested = true;
            Chat.AddTradeRequest(ship);
        }
    }

    public void PlayerStopTradeRequest(ClientId client, ObjectId ship)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(ship, ObjectKind.Ship);
        if (@object != null && @object.Kind == ObjectKind.Ship)
        {
            ((ClientShip)@object).TradeRequested = false;
            Chat.RemoveTradeRequest(ship);
        }
        HudTarget.TradeRequestSent = false;
    }

    public virtual void DispatchChat(ChatId recipient, ChatId from, uint size, byte[]? rdl)
    {
        Chat.Receive(from, rdl, size);
    }

    public void SendPlayerList(ClientId client, string? name, ClientId player, bool quiet)
    {
        Chat.AddMember(name, player, !quiet);
    }

    public void PlayerIsLeavingServer(ClientId client, ClientId player)
    {
        Chat.RemoveMember(player, true);
    }

    public void ConnectResponse(ClientId client)
    {
        ClientMain.ServerConnected = true;
        LoginManager.Instance.OnConnected(client);
    }

    public void SendLoginResponse(ClientId client, LoginResponsePacket info)
    {
        LoginManager.Instance.OnLoginResponse(info);
    }

    public void SendCharacterInfo(ClientId client, CharacterListPacket info)
    {
        LoginManager.Instance.OnCharacterInfo(info);
    }

    public void SendCharacterSelectVerified(ClientId client, CharacterSelectVerifiedPacket info)
    {
        LoginManager.Instance.OnCharacterSelectVerified(info);
    }

    public void SendSetShipArchetype(ClientId client, ArchetypeId archetypeId)
    {
        Player.SetShipArchetype(archetypeId);
    }

    public void SendSetHullStatus(ClientId client, float status)
    {
        Player.SetHullStatus(status);
    }

    public void SendSetCollisionGroups(ClientId client, List<CollisionGroupState> groups)
    {
        Player.SetCollisionGroups(groups);
    }

    public void SendSetEquipment(ClientId client, EquipmentItemVector equipment)
    {
        EquipmentItemList list = new(equipment);
        Player.SetEquipment(list);
    }

    public void SendAddItem(ClientId client, bool combined, EquipmentItem item)
    {
        Player.AddItem(item);
    }

    public void SendRemoveItem(ClientId client, ItemRemoval result, ushort id, uint count)
    {
        Player.RemoveItem(id, (int)count);
    }

    public void SendSetStartRoom(ClientId client, BaseId @base, RoomId room)
    {
        LocationController.Instance.SetStartRoom(@base, room);
    }

    public void SendUpdateCharacter(ClientId client, CharacterProperties character)
    {
        LocationController.Instance.UpdateCharacter(character);
    }

    public void SendDestroyCharacter(ClientId client, RoomId room, uint id)
    {
    }

    public void SendCompleteCharacterList(ClientId client, RoomId room)
    {
        LocationController.Instance.CompleteCharacterList(room);
    }

    public void SendScriptBehavior(ClientId client, ScriptBehavior behavior)
    {
        ScriptBehavior patched = behavior.Clone();
        patched.Skippable = true;
        LocationController.Instance.UpdateScriptBehavior(patched);
    }

    public void SendDestroyScriptBehavior(ClientId client, RoomId room, uint id)
    {
        LocationController.Instance.DestroyScriptBehavior(room, id);
    }

    public void SendCompleteScriptBehaviorList(ClientId client, RoomId room)
    {
        LocationController.Instance.CompleteScriptBehaviorList(room);
    }

    public void SendUpdateAmbientScript(ClientId client, AmbientScriptProperties script)
    {
        LocationController.Instance.UpdateAmbientScript(script);
    }

    public void SendDestroyAmbientScript(ClientId client, RoomId room, uint id)
    {
        LocationController.Instance.DestroyAmbientScript(room, id);
    }

    public void SendCompleteAmbientScriptList(ClientId client, RoomId room)
    {
        LocationController.Instance.CompleteAmbientScriptList(room);
    }

    public void SendDestroyMissionComputer(ClientId client, BaseId @base, uint id)
    {
        LocationController.Instance.DestroyMissionComputer(@base, id);
    }

    public void SendUpdateMissionComputer(ClientId client, MissionVendorProperties mission)
    {
        LocationController.Instance.UpdateMissionComputer(mission);
    }

    public void SendCompleteMissionComputerList(ClientId client, BaseId @base)
    {
        LocationController.Instance.CompleteMissionComputerList(@base);
    }

    public void SendMissionVendorAcceptance(ClientId client, MissionVendorAcceptance acceptance)
    {
        NeuroNetMissionVendor.Acceptance(acceptance);
    }

    public void SendMissionVendorWhyEmpty(ClientId client, MissionVendorEmptyReason reason)
    {
        NeuroNetMissionVendor.EmptyReason = reason;
    }

    public void SendDestroyNewsBroadcast(ClientId client, BaseId @base, uint id)
    {
        LocationController.Instance.DestroyNewsBroadcast(@base, id);
    }

    public void SendUpdateNewsBroadcast(ClientId client, NewsBroadcastProperties news)
    {
        LocationController.Instance.UpdateNewsBroadcast(news);
    }

    public void SendCompleteNewsBroadcastList(ClientId client, BaseId @base)
    {
        LocationController.Instance.CompleteNewsBroadcastList(@base);
    }

    public void SendMissionSaveA(ClientId client, StringId stringId)
    {
        ClientMain.Server.MissionSaveB(client, stringId);
    }
}
