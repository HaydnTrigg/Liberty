using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client;

public class GameClient : IClient, IChatClient
{
    public GameClient()
    {
    }

    public void SendCreateSolar(uint client, SolarCreateInfo packet)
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
            Archetype.Solar? archetype = Archetype.GetSolar(packet.ArchetypeId);
            archetype!.Load();
            solar.MakeCommonObject(archetype);
            archetype.Release();

            Solar.CreateParameters parameters = new();
            parameters.Id = packet.Id;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.HitPoints = (float)packet.HitPoints;
            parameters.Base = packet.Base;
            parameters.DockBase = packet.Base;
            parameters.OwnerPlayer = 0;
            parameters.Position = packet.Position;
            parameters.Orientation = new Matrix3(packet.Orientation);
            parameters.Vibe = packet.Vibe;
            parameters.VoiceId = packet.VoiceId;
            parameters.Costume = packet.Costume;
            parameters.Equipment.CopyFrom(equipment);
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(packet.CollisionGroups);
            parameters.Dynamic = true;
            parameters.Nickname.Id = parameters.Id;
            Solar.Cast(solar)!.Initialize(parameters);
        }

        Solar? commonSolar = Solar.Cast(solar);
        commonSolar!.GetArchetype()!.ClientObject!.Load();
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

    public void SendCreateShip(uint client, ShipCreateInfo packet)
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
            Archetype.Ship? archetype = Archetype.GetShip(packet.ArchetypeId);
            archetype!.Load();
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

            Ship? createdShip = Ship.Cast(ship);
            createdShip!.Initialize(parameters);
            createdShip.PlayerGroupId = packet.GroupId;
            PhysicsSystem.BeginRemoteControl(createdShip, packet.Position, packet.Velocity, packet.Orientation);
        }

        Ship? commonShip = Ship.Cast(ship);
        commonShip!.GetArchetype()!.ClientObject!.Load();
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
            if (secondName.StringId != 0)
            {
                string buffer = "";
                secondName.Format(ref buffer, 24);
                Reputation.Vibe.SetName(packet.Vibe, firstName, secondName, buffer);
            }
        }
    }

    public void SendCreateLoot(uint client, CreateLootPacket packet)
    {
        if (!PhysicsSystem.AnyActive())
        {
            return;
        }

        for (byte itemIndex = 0; itemIndex < packet.Count; itemIndex++)
        {
            CreateLootItem item = packet.Items![itemIndex];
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
                Archetype.Equipment? archetype = Archetype.GetEquipment(item.ArchetypeId);
                archetype!.Load();
                loot.MakeCommonObject(archetype);
                archetype.Release();

                Loot.CreateParameters parameters = new();
                parameters.Id = item.Id;
                parameters.ObjectDatabase = ObjectDatabase.Instance;
                parameters.OwnerPlayer = 0;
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

                Loot? commonLoot = Loot.Cast(loot);
                commonLoot!.Initialize(parameters);
                PhysicsSystem.BeginRemoteControl(commonLoot, item.Position, item.Velocity, item.Orientation);
            }

            Loot.Cast(loot)!.GetArchetype()!.ClientObject!.Load();
            MaterialHookups.HookUpInstance(loot.GetIndex());
            loot.OnCreated();
            loot.SetListed(item.Flagged);
            ObjectDatabase.Add(loot, false);
        }

        if (packet.Kind == LootJettisoned)
        {
            ClientGameObject? @object = ObjectDatabase.FindById(packet.OwnerId, (int)ObjectKind.Ship);
            if (@object != null)
            {
                ((ClientShip)@object).PlayJettisonSound();
            }
        }
    }

    public void SendCreateMine(uint client, CreateMinePacket packet)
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
            Archetype.Equipment? archetype = Archetype.GetEquipment(packet.ArchetypeId);
            archetype!.Load();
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

            Mine? createdMine = Mine.Cast(mine);
            createdMine!.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(createdMine, packet.Position, packet.Velocity, packet.Orientation);
        }

        if (found)
        {
            Mine? commonMine = Mine.Cast(mine);
            commonMine!.GetArchetype()!.ClientObject!.Load();
            MaterialHookups.HookUpInstance(commonMine.GetIndex());
            mine.OnCreated();
            ObjectDatabase.Add(mine, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, packet.Velocity);
    }

    public void SendCreateCounterMeasure(uint client, CreateMinePacket packet)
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
            Archetype.Equipment? archetype = Archetype.GetEquipment(packet.ArchetypeId);
            archetype!.Load();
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

            CounterMeasure? createdCounterMeasure = CounterMeasure.Cast(counterMeasure);
            createdCounterMeasure!.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(createdCounterMeasure, packet.Position, packet.Velocity, packet.Orientation);
        }

        if (found)
        {
            CounterMeasure? commonCounterMeasure = CounterMeasure.Cast(counterMeasure);
            commonCounterMeasure!.GetArchetype()!.ClientObject!.Load();
            MaterialHookups.HookUpInstance(commonCounterMeasure.GetIndex());
            counterMeasure.OnCreated();
            ObjectDatabase.Add(counterMeasure, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, packet.Velocity);
    }

    public void SendCreateGuided(uint client, CreateGuidedPacket packet)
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
            Archetype.Equipment? archetype = Archetype.GetEquipment(packet.ArchetypeId);
            archetype!.Load();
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
            parameters.Target = ObjectDatabase.FindById(packet.TargetId, (int)ObjectKind.Any);
            parameters.SubTarget = packet.TargetSubObject;

            Guided? commonGuided = Guided.Cast(guided);
            commonGuided!.Initialize(parameters);
            PhysicsSystem.BeginRemoteControl(commonGuided, packet.Position, parameters.Velocity, packet.Orientation);
        }

        if (found)
        {
            Guided.Cast(guided)!.GetArchetype()!.ClientObject!.Load();
            MaterialHookups.HookUpInstance(guided.GetIndex());
            guided.OnCreated();
            ObjectDatabase.Add(guided, false);
        }

        ShowLaunch(packet.OwnerId, packet.LauncherId, packet.Position, -new Matrix3(packet.Orientation).GetK());
    }

    public void SendDestroyObject(uint client, DestroyObjectPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Id, (int)ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (Space.IsPlayerShip(packet.Id))
        {
            if (packet.Type == (uint)DestroyType.Fuse)
            {
                Player.RequestHullStatus(0.0f);
            }
            Space.StartDeathView();
        }
        else
        {
            @object.SetOwnerPlayer(Space.GetClientId());
            SimpleObject.Cast(@object)!.Connect(ObjectDatabase.Instance);
        }

        @object.Destroy((DestroyType)packet.Type);
        if (!GameMode.IsSinglePlayer() && packet.Type == (uint)DestroyType.Vanish)
        {
            ObjectDatabase.Remove(@object);
            @object.Delete();
        }
    }

    public void SendUpdateObject(uint client, SimpleObjectUpdateInfo packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.ObjectId, (int)ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        PhysicsSystem.UpdateRemoteControl(SimpleObject.Cast(@object), packet.Position, packet.Direction, packet.Timestamp);
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            ship.SetThrottle(packet.Throttle);
            ship.OwnBehavior = new EquippedObject.BehaviorId((byte)packet.State);
        }
    }

    public void SendDamageObject(uint client, uint @object, DamageList damage)
    {
        ClientGameObject? target = ObjectDatabase.FindById(@object, (int)ObjectKind.Any);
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
                Equip? equipment = entry.Fate == DamageEntry.SubObjectFate.Alive ? equippedObject!.EquipManager.FindById(entry.SubObjectId) : null;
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
                CollisionGroupInstance? group = equippedObject!.CollisionGroupManager.FindById(entry.SubObjectId);
                if (group != null)
                {
                    Player.SetCollisionGroupHealth(entry.SubObjectId, group.GetRelativeHealth());
                }
            }
            else if (entry.SubObjectId == SubObjectIds.Root)
            {
                Player.SetHullStatus(equippedObject!.GetRelativeHealth());
            }
        }
    }

    public void SendActivateObject(uint client, ActivateObjectPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Id, (int)ObjectKind.Any);
        if (@object == null)
        {
            GameLog.Warning("SendActivateObject: object not found, probably a jump gate closing in the system just left.");
            return;
        }

        if (@object.Kind == (int)ObjectKind.Solar)
        {
            ((ClientSolar)@object).ActivateObject(packet.Active, packet.Index);
        }
        else if (@object.Kind == (int)ObjectKind.Ship)
        {
            GameLog.Error("Combat mode no longer supported! (Ignorable)");
        }
    }

    public void SendExplodeAsteroidMine(uint client, ExplodeAsteroidMinePacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.AsteroidId, (int)ObjectKind.Asteroid);
        if (@object != null)
        {
            Vector position = @object.Link.CommonObject!.GetPosition() + packet.Position;
            @object.Explode(position);
        }
    }

    public void SendBurnFuse(uint client, BurnFusePacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, (int)ObjectKind.Any);
        if (EquippedObject.Cast(@object) == null)
        {
            return;
        }

        IdString fuse = new();
        fuse.Id = packet.FuseId;
        ClientEquippedObject equippedObject = (ClientEquippedObject)@object!;
        if (packet.Ignite)
        {
            equippedObject.LightFuse(packet.Inflictor, fuse, packet.SubObject, packet.Time, packet.Lifetime);
        }
        else
        {
            equippedObject.UnlightFuse(fuse, packet.SubObject, packet.Time);
        }
    }

    public void SendRemoteObjectCargoUpdate(uint client, uint shipId, EquipmentItemVector cargo)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, (int)ObjectKind.Any);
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

    public void SendObjectCargoUpdate(uint client, uint @object, EquipmentItem item)
    {
        if (!GameMode.IsSinglePlayer())
        {
            EquippedObject? equippedObject = EquippedObject.Cast(ObjectDatabase.FindById(@object, (int)ObjectKind.Any));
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
                    cargo.SetHitPoints(item.GetStatus() * cargo.GetArchetype()!.HitPoints);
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

    public void SendShipGroup(uint client, uint shipId, uint groupId)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, (int)ObjectKind.Any);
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

    public void SendShipAffiliation(uint client, uint shipId, uint affiliation)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(shipId, (int)ObjectKind.Any);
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

    public void SendFireWeapon(uint client, FireWeaponRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, (int)ObjectKind.Any);
        if (@object != null)
        {
            @object.FireWeapons(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(packet.HardpointIds), (uint)packet.HardpointIds.Count, packet.Target, 0);
        }
    }

    public void SendActivateEquipment(uint client, ActivateEquipmentRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Any);
        if (@object != null)
        {
            @object.ToggleItem(packet.Id, packet.Activate, 0);
        }
    }

    public void SendActivateCruise(uint client, ActivateCruiseRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (@object != null)
        {
            @object.ToggleCruise(packet.Activate, packet.Disrupted, 0);
        }
    }

    public void SendActivateThrusters(uint client, ActivateThrustersRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (@object != null)
        {
            @object.ToggleThrusters(packet.Activate, 0);
        }
    }

    public void SendSetTarget(uint client, SetTargetRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (!GameMode.IsSinglePlayer())
        {
            @object.SetRemoteGunTarget(packet.Slot, packet.Target, packet.SubObjectId);
        }

        ClientGameObject? target = ObjectDatabase.FindById(packet.Target, (int)ObjectKind.Any);
        if (packet.Slot == SubObjectIds.None)
        {
            @object.SetTarget(target, packet.SubObjectId, 0);
        }
        else
        {
            @object.SetGunTarget(packet.Slot, target, packet.SubObjectId, 0);
        }
    }

    public void SendTractorObjects(uint client, TractorRequest packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Any);
        if (ship == null)
        {
            return;
        }

        List<SpaceObject> objects = [];
        foreach (uint id in packet.Objects)
        {
            ClientGameObject? @object = ObjectDatabase.FindById(id, (int)ObjectKind.Any);
            if (@object != null)
            {
                objects.Add(@object);
            }
        }

        if (objects.Count != 0)
        {
            ship.TractorObjects(packet.Tractor, objects, 0);
        }
    }

    public void SendItemTractored(uint client, ItemTractoredPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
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
            Loot? loot = Loot.Cast(ObjectDatabase.FindById(packet.Loot, (int)ObjectKind.Loot));
            if (loot != null)
            {
                loot.Units -= packet.Count;
            }
        }
    }

    public void SendUseItem(uint client, UseItemPacket packet)
    {
        if (!GameMode.IsSinglePlayer())
        {
            EquippedObject? equippedObject = EquippedObject.Cast(ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Any));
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

    public void SendJettisonCargo(uint client, JettisonCargoRequest packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Any);
        if (@object != null)
        {
            @object.JettisonCargo(packet.Slot, packet.Count, 0);
        }

        if (Space.IsPlayerShip(packet.Ship))
        {
            Player.RemoveItem(packet.Slot, (int)packet.Count);
        }
    }

    public void SendSetWeaponGroup(uint client, string groups)
    {
        WeaponGroups.Instance.SetFromServerText(groups);
    }

    public void SendGoTradelane(uint client, GoTradelaneRequest packet)
    {
        PlayerTradelaneEvent laneEvent = new();
        laneEvent.EntryRing = packet.FirstRing;
        laneEvent.NextRing = (int)packet.SecondRing;
        laneEvent.Ship = packet.Ship;
        laneEvent.Instant = packet.Instant;
        laneEvent.Enter = true;
        TellPlayerBehavior(PlayerTradelaneEvent.EventType, laneEvent);

        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        Ship? ship = Ship.Cast(@object);
        if (ship != null)
        {
            ship.UseTradelane(true);
        }

        ClientGameObject? entranceRing = ObjectDatabase.FindById(packet.FirstRing, (int)ObjectKind.Solar);
        ClientGameObject? exitRing = ObjectDatabase.FindById(packet.SecondRing, (int)ObjectKind.Solar);
        if (@object != null && entranceRing != null && exitRing != null)
        {
            TradeLane.StartTravel(entranceRing, exitRing, @object, packet.Instant);
        }
    }

    public void SendStopTradelane(uint client, uint ship, uint entranceRing)
    {
        PlayerTradelaneEvent laneEvent = new();
        laneEvent.Ship = ship;
        laneEvent.EntryRing = entranceRing;
        TellPlayerBehavior(PlayerTradelaneEvent.EventType, laneEvent);

        ClientGameObject? @object = ObjectDatabase.FindById(ship, (int)ObjectKind.Ship);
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

    public void SendRequestReturned(uint client, uint ship, uint type, int response, int parameter)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(ship, (int)ObjectKind.Ship);
        if (@object != null)
        {
            ((ClientShip)@object).RequestReturned(type, response, parameter);
        }
    }

    public void SendSystemSwitchOut(uint client, SystemSwitchOutPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (ship == null)
        {
            return;
        }

        ClientGameObject? gate = ObjectDatabase.FindById(packet.Gate, (int)ObjectKind.Solar);
        if (gate == null)
        {
            GameLog.Error("SendSystemSwitchOut: the gate was not found");
            return;
        }
        if (gate.Kind != (int)ObjectKind.Solar)
        {
            GameLog.Warning("SendSystemSwitchOut: the gate is not a solar");
        }

        ObjectType type = ObjectType.None;
        gate.QueryObjectType(ref type);

        SwitchOutEvent switchOut = new();
        switchOut.Ship = packet.Ship;
        switchOut.Gate = packet.Gate;
        switchOut.GateType = type;
        TellPlayerBehavior(SwitchOutEventType, switchOut);

        if (ship != Space.GetPlayer())
        {
            ship.SetOwnerPlayer(Space.GetClientId());
            EquippedObject.Cast(ship)!.SetControlExclusion(ControlExclusion.Behavior);
        }

        if ((type & (ObjectType.JumpGate | ObjectType.JumpHole)) != 0)
        {
            ((ClientShip)ship).JumpOut(gate);
        }
        else
        {
            ((ClientShip)ship).LeaveThrough(gate);
        }
    }

    public void SendSystemSwitchIn(uint client, SystemSwitchInPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (@object == null)
        {
            return;
        }

        ClientShip ship = (ClientShip)@object;
        if ((packet.GateType & (ObjectType.JumpGate | ObjectType.JumpHole)) != 0)
        {
            ship.ArriveThroughGate(packet.Position, new Matrix3(packet.Orientation));
        }
        else
        {
            ship.ArriveFromAirlock(packet.Position, new Matrix3(packet.Orientation));
        }
    }

    public void SendLand(uint client, LandPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (@object == null)
        {
            return;
        }

        ClientGameObject? target = ObjectDatabase.FindById(packet.DockObject, (int)ObjectKind.Any);
        if (target != null)
        {
            if (@object == Space.GetPlayer())
            {
                Space.Landed(Solar.Cast(target)!.GetDockTarget());
            }
            else
            {
                @object.SetOwnerPlayer(Space.GetClientId());
            }
        }

        if (!GameMode.IsSinglePlayer())
        {
            PhysicsSystem.EndRemoteControl(SimpleObject.Cast(@object.Link.CommonObject));
        }
        ((ClientShip)@object).Land(target, packet.Base);
    }

    public void SendLaunch(uint client, LaunchPacket packet)
    {
        ClientGameObject? ship = ObjectDatabase.FindById(packet.Ship, (int)ObjectKind.Ship);
        if (ship == null)
        {
            GameLog.Warning($"SendLaunch: launching object {packet.Ship} not found.");
            return;
        }

        if (packet.DockObject == 0 || !GameMode.IsSinglePlayer())
        {
            ship.Link.CommonObject!.BeamObject(packet.Position, new Matrix3(packet.Orientation), false);
        }
        if (packet.DockObject != 0)
        {
            ((ClientShip)ship).Launch(ObjectDatabase.FindById(packet.DockObject, (int)ObjectKind.Any), packet.DockIndex);
        }
        Space.ShipLaunched = true;
    }

    public void SendRequestCreateShipResponse(uint client, bool response, uint ship)
    {
        Space.CreateShipAnswered = true;
        Player.ShipId = ship;
    }

    public void SendFormationUpdate(uint client, uint ship, ref Vector offset)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            player.SetFormationLeader(ObjectDatabase.FindById(ship, (int)ObjectKind.Any));
            player.SetFormationOffset(offset);
        }
    }

    public void SendSetDirective(uint client, in SetDirectivePacket packet)
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        BehaviorManager? behaviorManager = ship != null ? ship.GetBehaviorInterface() : null;
        if (behaviorManager == null)
        {
            return;
        }

        DirectiveInfo directive = new();
        directive.Kind = BehaviorDirective;
        directive.FireWeapons = 0;
        switch (packet.Kind)
        {
            case (uint)DirectiveKind.Idle:
                directive.Behavior = BehaviorTypes.Idle;
                behaviorManager.SetCurrentDirective(directive, null);
                behaviorManager.UpdateCurrentBehaviorThrottle(0.0f);
                behaviorManager.UpdateCurrentBehaviorCruise(false);
                break;

            case (uint)DirectiveKind.Delay:
                {
                    directive.Behavior = BehaviorTypes.Delay;
                    ShipAi.DelayDirective operation = new();
                    operation.Time = packet.DelayTime;
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case (uint)DirectiveKind.Dock:
                {
                    directive.Behavior = BehaviorTypes.Dock;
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

            case (uint)DirectiveKind.Goto:
                {
                    directive.Behavior = BehaviorTypes.Goto;
                    ShipAi.GotoDirective operation = new();
                    operation.GotoType = (int)packet.GotoType;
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

            case (uint)DirectiveKind.Cancel:
                {
                    directive.Kind = NoDirective;
                    directive.Behavior = BehaviorTypes.None;
                    ShipAi.CancelDirective operation = new();
                    behaviorManager.SetCurrentDirective(directive, operation);
                }
                break;

            case (uint)DirectiveKind.Follow:
                {
                    directive.Behavior = BehaviorTypes.Follow;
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

    public void SendRequestSpaceScript(uint client, RequestSpaceScriptPacket packet)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(packet.Object, (int)ObjectKind.Any);
        if (@object == null)
        {
            return;
        }

        if (packet.Kind == 1)
        {
            Space.SetScriptCamera(@object, null, packet.Script);
        }
        else if (packet.Kind == 2)
        {
            Transform transform = new Transform(packet.Position);
            Space.SetScriptCamera(@object, transform, packet.Script);
        }
    }

    public void SendSetCamera(uint client, SetCameraPacket packet)
    {
        Space.SetStaticCamera(new Transform(new Matrix3(packet.Orientation), packet.Position));
    }

    public void SendRevertCamera(uint client)
    {
        Space.SetView("player");
    }

    public void SendComm(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int lineCount, uint type, float radioSilence, bool toPlayerShip)
    {
        RadioMessage message = new();
        if (lineCount > 16)
        {
            lineCount = 16;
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

    public void SendNeuralNetMessage(uint client, uint message)
    {
        Messaging.Say(message);
    }

    public void SendLoadHint(uint client, CostumeHint hint)
    {
        if (hint.Type == CostumeHint.HintType)
        {
            HudReceiver.PreloadHead(hint.Costume);
        }
    }

    public void SendPlaySoundEffect(uint client, uint sound)
    {
        IdString id = new();
        id.Id = sound;
        Sound.Play(ArchetypeClient.IniSound.Find(id), null, false);
    }

    public void SendSetMusic(uint client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration)
    {
        CurrentSystem.SetMusicOverride(spaceMusic, dangerMusic, battleMusic, overrideMusic, crossFadeDuration, playOnce);
    }

    public void SendCancelMusic(uint client)
    {
        CurrentSystem.ClearMusicOverride();
    }

    public void SendSetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        foreach (VisitEntry visit in visits)
        {
            Player.SetVisitedState(visit.Id, visit.Flags, false);
        }
    }

    public void SendRequestBestPath(uint client, BestPath path)
    {
        NeuroNetNavMap.BestPathFailed = path.Failed;
        Player.ClearWaypoints();
        int waypointCount = path.Waypoints.Count;
        for (int waypointIndex = 0; waypointIndex < waypointCount; waypointIndex++)
        {
            BestPathWaypoint waypoint = path.Waypoints[waypointIndex];
            uint @object = waypointIndex == waypointCount - 1 ? Player.GetBestPathObject() : waypoint.Object;
            Player.AddWaypoint(waypoint.Position, waypoint.System, @object);
        }
    }

    public void SendRequestPlayerStats(uint client, PlayerStats stats)
    {
        NeuroNetPlayerInfo.ReceiveStatistics(stats);
    }

    public void SendPopUpDialog(uint client, FormattedText title, FormattedText text, uint buttons)
    {
        NeuroNetMissionMessage.ShowPopUp(title, text, buttons);
    }

    public void SendRequestGroupPositions(uint client, global::System.Collections.Generic.List<GroupPosition> positions)
    {
        NeuroNetNavMap.SetGroupPositions(positions);
    }

    public void SendSetMissionLog(uint client, MissionLogData log)
    {
        NeuroNetStoryStar.SetMissionLog(log);
    }

    public void SendSetInterfaceState(uint client, int state)
    {
        Hud.SetInterfaceState((InterfaceState)state);
    }

    public void SendRequestRankLevel(uint client, int level)
    {
        Player.SetRankLevel((uint)level);
    }

    public void SendScanNotify(uint client, uint scanner, uint good)
    {
        if (Space.GetPlayer() != null)
        {
            NeuroNetMissionMessage.ScanNotify(scanner, good);
        }
    }

    public void SendPlayerGroup(uint client, uint player, uint groupId)
    {
        Chat.SetMemberGroupId(player, groupId);
    }

    public void SendPlayerRank(uint client, uint player, uint rank)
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

    public void SendPlayerSystem(uint client, uint player, uint system)
    {
        Chat.SetMemberSystem(player, system);
    }

    public void SendGroupMission(uint client, uint mission, uint setBy)
    {
        Player.GroupMissionOffer = mission;
        Player.GroupMissionLeader = setBy;
        if (Player.GroupMissionSequence != null)
        {
            Player.GroupMissionSequence.CloseOffer();
        }
    }

    public void SendMessageOfTheDay(uint client, string text)
    {
        Chat.SetMessageOfTheDay(text);
    }

    public void SendFormationMembers(uint client, global::System.Collections.Generic.List<uint> list)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        Player.ClearFormation();
        foreach (uint ship in list)
        {
            Player.AddFormationShip(ship);
        }
    }

    public void SendPacket(uint client, Packet? packet)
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

    public double GetLinkSaturation(uint client)
    {
        return 0.0;
    }

    internal const int SwitchOutEventType = 3;

    public class SwitchOutEvent : ObjectGoneEvent
    {
    }

    internal const uint LootJettisoned = 1;

    public enum DirectiveKind
    {
        Cancel = 0,
        Delay = 1,
        Dock = 2,
        Follow = 3,
        Goto = 4,
        Idle = 5,
    }

    internal const int NoDirective = 0;
    internal const int BehaviorDirective = 1;
    internal const float LaunchAimDistance = 1e10f;

    internal static EquipmentItemVector EquipmentOf(EquippedObjectCreateInfo packet)
    {
        EquipmentItemVector equipment = new();
        if (packet.Loadout != 0)
        {
            equipment.CopyFrom(Loadout.Get(packet.Loadout)!.Equipment);
        }
        foreach (var item in packet.Equipment.Equip)
        {
            equipment.Equip.Add(item.Clone());
        }
        return equipment;
    }

    internal static void ShowLaunch(uint owner, ushort launcherId, in Vector position, in Vector direction)
    {
        if (owner == 0 || Space.IsPlayerShip(owner))
        {
            return;
        }

        ClientGameObject? @object = ObjectDatabase.FindById(owner, (int)ObjectKind.Any);
        if (EquippedObject.Cast(@object) == null)
        {
            return;
        }

        ClientLauncher? launcher = ((ClientEquippedObject)@object!).GetClientEquip(launcherId) as ClientLauncher;
        if (launcher != null && launcher.Equipment != null)
        {
            launcher.Fired(direction * LaunchAimDistance + position);
        }
    }

    internal static void TellPlayerBehavior(int type, object? behaviorData)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }

        BehaviorManager? behaviorManager = EquippedObject.Cast(player)!.GetBehaviorInterface();
        if (behaviorManager != null)
        {
            BehaviorEvent behaviorEvent = new();
            behaviorEvent.Type = type;
            behaviorEvent.Data = behaviorData;
            behaviorManager.Receive(behaviorEvent);
        }
    }

    public static GameClient Instance = new();

    public void DropClient(uint client)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        bool wasConnected = ClientMain.ServerConnected;
        Player.ClientId = 0;
        if (wasConnected)
        {
            ClientMain.ServerConnectionLost = true;
        }
    }

    public void SendSetReputation(uint client, SetReputationPacket info)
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
        if (info.SecondName.StringId != 0)
        {
            info.SecondName.Format(ref buffer, 24);
            name = buffer;
        }

        uint rank = 0;
        Reputation.Vibe.GetRank(info.Vibe, ref rank);
        Reputation.Relation[] relations = new Reputation.Relation[info.Relations != null ? info.Relations.Length : 0];
        for (int relationIndex = 0; relationIndex < relations.Length; relationIndex++)
        {
            relations[relationIndex].Group = info.Relations![relationIndex].Group;
            relations[relationIndex].Feelings = info.Relations[relationIndex].Feeling;
        }
        Reputation.Vibe.Set(info.Vibe, info.Affiliation, rank, info.RelationCount,
            relations, info.FirstName, info.SecondName, name);
    }

    public void SendSetMissionMessage(uint client, SetMissionMessagePacket info)
    {
        NeuroNetStoryStar.SetMissionMessage(info.Text, info.Type);
    }

    public void SendSetMissionObjectives(uint client, SetMissionObjectivesPacket info)
    {
        Player.ClearObjectives();
        if ((info.Title.StringId == 0 || info.Title.StringId == 1) && Player.GetWaypointCount() > 0 &&
            (info.MissionType == MissionWaypoints7 || info.MissionType == MissionWaypoints8))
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
                objective.Text.CopyFrom(info.Objectives![objectiveIndex].Text);
                objective.State = info.Objectives[objectiveIndex].State;
                entry.Objectives.Add(objective);
            }
            entry.Title.CopyFrom(info.Title);
            entry.MissionType = info.MissionType;
            entry.Text.CopyFrom(info.Text);
        }
        NeuroNetStoryStar.ShowChangedObjectives();
    }

    public void SendSetMissionObjectiveState(uint client, SetMissionObjectiveStatePacket info)
    {
        if (Player.MissionObjectivesById.TryGetValue(info.MissionId, out MissionObjectives? objectives) && info.Objective < objectives.Objectives.Count)
        {
            objectives.Objectives[(int)info.Objective].State = info.State;
        }
    }

    public void SendMarkObject(uint client, uint @object, uint mark)
    {
        ClientGameObject? target = ObjectDatabase.FindById(@object, (int)ObjectKind.Ship);
        if (target == null)
        {
            target = ObjectDatabase.FindById(@object, (int)ObjectKind.Solar);
        }
        if (target == null)
        {
            target = ObjectDatabase.FindById(@object, (int)ObjectKind.Loot);
        }
        if (target != null)
        {
            ((ClientSimple)target).SetListed(mark == 1);
        }
    }

    public void SendSetCash(uint client, uint cash)
    {
        Player.SetCash((int)cash, false);
    }

    public void PlayerInitiateTrade(uint client, uint target)
    {
        NeuroNet.CloseWindow();
        WindowManager.CreateWindow("NN_Trade", "NN_Trade", null, null);
        NeuroNetTrade.OpenWindow!.MoveTo(new Vector(0.0f, 0.35f, -1.4f));
        NeuroNetTrade.OpenWindow.Show();
        NeuroNetTrade.OpenWindow.SetOtherShip(target);
        Chat.RemoveTradeRequest(target);
    }

    public void PlayerAcceptTrade(uint client, uint ship, bool accept)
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

    public void PlayerTerminateTrade(uint client, TradeResult result)
    {
        if (NeuroNetTrade.OpenWindow != null)
        {
            if (result == TradeResult.Done)
            {
                ClientGameObject? @object = ObjectDatabase.FindById(Player.ShipId, (int)ObjectKind.Ship);
                if (@object != null)
                {
                    Ship? ship = Ship.Cast(ClientShip.Cast(@object)!.Link.CommonObject);
                    ship!.SyncCargo(Player.GetEquipment()!);
                }
            }
            NeuroNetTrade.OpenWindow.CloseTrade();
        }
        HudTarget.TradeRequestSent = false;
    }

    public void PlayerSetTradeMoney(uint client, uint ship, uint money)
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

    public void PlayerAddTradeEquipment(uint client, uint ship, EquipmentItem item)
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

    public void PlayerRemoveTradeEquipment(uint client, uint ship, EquipmentItem item)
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

    public void PlayerRequestTrade(uint client, uint ship)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(ship, (int)ObjectKind.Ship);
        if (@object != null && @object.Kind == (int)ObjectKind.Ship)
        {
            ((ClientShip)@object).TradeRequested = true;
            Chat.AddTradeRequest(ship);
        }
    }

    public void PlayerStopTradeRequest(uint client, uint ship)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(ship, (int)ObjectKind.Ship);
        if (@object != null && @object.Kind == (int)ObjectKind.Ship)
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

    public void SendPlayerList(uint client, string? name, uint player, bool quiet)
    {
        Chat.AddMember(name, player, !quiet);
    }

    public void PlayerIsLeavingServer(uint client, uint player)
    {
        Chat.RemoveMember(player, true);
    }

    internal const byte MissionWaypoints7 = 7;
    internal const byte MissionWaypoints8 = 8;

    public void ConnectResponse(uint client)
    {
        ClientMain.ServerConnected = true;
        LoginManager.Instance.OnConnected(client);
    }

    public void SendLoginResponse(uint client, LoginResponsePacket info)
    {
        LoginManager.Instance.OnLoginResponse(info);
    }

    public void SendCharacterInfo(uint client, CharacterListPacket info)
    {
        LoginManager.Instance.OnCharacterInfo(info);
    }

    public void SendCharacterSelectVerified(uint client, CharacterSelectVerifiedPacket info)
    {
        LoginManager.Instance.OnCharacterSelectVerified(info);
    }

    public void SendSetShipArchetype(uint client, uint archetypeId)
    {
        Player.SetShipArchetype(archetypeId);
    }

    public void SendSetHullStatus(uint client, float status)
    {
        Player.SetHullStatus(status);
    }

    public void SendSetCollisionGroups(uint client, List<CollisionGroupState> groups)
    {
        Player.SetCollisionGroups(groups);
    }

    public void SendSetEquipment(uint client, EquipmentItemVector equipment)
    {
        EquipmentItemList list = new(equipment);
        Player.SetEquipment(list);
    }

    public void SendAddItem(uint client, uint combined, EquipmentItem item)
    {
        Player.AddItem(item);
    }

    public void SendRemoveItem(uint client, uint result, ushort id, uint count)
    {
        Player.RemoveItem(id, (int)count);
    }

    public void SendSetStartRoom(uint client, uint @base, uint room)
    {
        LocationController.Instance.SetStartRoom(@base, room);
    }

    public void SendUpdateCharacter(uint client, CharacterProperties character)
    {
        LocationController.Instance.UpdateCharacter(character);
    }

    public void SendDestroyCharacter(uint client, uint room, uint id)
    {
    }

    public void SendCompleteCharacterList(uint client, uint room)
    {
        LocationController.Instance.CompleteCharacterList(room);
    }

    public void SendScriptBehavior(uint client, ScriptBehavior behavior)
    {
        ScriptBehavior patched = behavior.Clone();
        patched.Skippable = true;
        LocationController.Instance.UpdateScriptBehavior(patched);
    }

    public void SendDestroyScriptBehavior(uint client, uint room, uint id)
    {
        LocationController.Instance.DestroyScriptBehavior(room, id);
    }

    public void SendCompleteScriptBehaviorList(uint client, uint room)
    {
        LocationController.Instance.CompleteScriptBehaviorList(room);
    }

    public void SendUpdateAmbientScript(uint client, AmbientScriptProperties script)
    {
        LocationController.Instance.UpdateAmbientScript(script);
    }

    public void SendDestroyAmbientScript(uint client, uint room, uint id)
    {
        LocationController.Instance.DestroyAmbientScript(room, id);
    }

    public void SendCompleteAmbientScriptList(uint client, uint room)
    {
        LocationController.Instance.CompleteAmbientScriptList(room);
    }

    public void SendDestroyMissionComputer(uint client, uint @base, uint id)
    {
        LocationController.Instance.DestroyMissionComputer(@base, id);
    }

    public void SendUpdateMissionComputer(uint client, MissionVendorProperties mission)
    {
        LocationController.Instance.UpdateMissionComputer(mission);
    }

    public void SendCompleteMissionComputerList(uint client, uint @base)
    {
        LocationController.Instance.CompleteMissionComputerList(@base);
    }

    public void SendMissionVendorAcceptance(uint client, MissionVendorAcceptance acceptance)
    {
        NeuroNetMissionVendor.Acceptance(acceptance);
    }

    public void SendMissionVendorWhyEmpty(uint client, uint reason)
    {
        NeuroNetMissionVendor.EmptyReason = reason;
    }

    public void SendDestroyNewsBroadcast(uint client, uint @base, uint id)
    {
        LocationController.Instance.DestroyNewsBroadcast(@base, id);
    }

    public void SendUpdateNewsBroadcast(uint client, NewsBroadcastProperties news)
    {
        LocationController.Instance.UpdateNewsBroadcast(news);
    }

    public void SendCompleteNewsBroadcastList(uint client, uint @base)
    {
        LocationController.Instance.CompleteNewsBroadcastList(@base);
    }

    public void SendMissionSaveA(uint client, uint stringId)
    {
        ClientMain.Server!.MissionSaveB(client, stringId);
    }
}
