using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public class Observer
{
    public global::System.Collections.Generic.List<RemoteObject> Remotes = new();

    public global::System.Collections.Generic.SortedSet<ObjectId> Damaged = new();

    public bool Leaving;

    public double Time;

    public ClientId Client;

    public Vector Position;

    public Observer(ClientId client)
    {
        Leaving = false;
        Time = 0.0;
        this.Client = client;
        Position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void Update(double delta)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        Time += delta;

        ServerObject? ship = ServerSpace.FindGameObject(ServerModule.Current.Players[Client].Ship);
        if (ship != null)
        {
            Position = ship.GetPosition();
        }

        List<RemoteObject> known = new();
        List<RemoteObject> uncreated = new();
        foreach (var remote in Remotes)
        {
            if (remote.Created)
            {
                known.Add(remote);
                remote.Simulation.Advance(delta);
            }
            else
            {
                uncreated.Add(remote);
            }
        }

        global::System.Func<bool> saturated = () => ServerModule.Current.Client.GetLinkSaturation(Client) >= LinkSaturated;
        if (saturated())
        {
            return;
        }

        foreach (var remote in uncreated)
        {
            ServerObject @object = remote.Object;
            if (!InRange(@object))
            {
                continue;
            }
            if (saturated())
            {
                return;
            }

            if (@object.GetCommonObject() is Loot loot)
            {
                CreateLootItem item = new CreateLootItem();
                StarSystem.FillLootInfo(item, loot);
                item.Flagged = @object.HasFlag(Client);

                CreateLootPacket packet = new CreateLootPacket();
                packet.OwnerId = loot.Owner;
                packet.Kind = LootKind.Existing;
                packet.Items = [item];
                packet.Count = 1;
                ServerModule.Current.Client.SendCreateLoot(Client, packet);
            }
            else if (@object.GetCommonObject() is Ship commonShip)
            {
                ShipCreateInfo creation = new ShipCreateInfo();
                StarSystem.FillShipInfo(creation, commonShip);
                creation.PlayerVibe = ServerModule.Current.Players[Client].GetReputation();
                creation.Flagged = @object.HasFlag(Client);
                ServerModule.Current.Client.SendCreateShip(Client, creation);

                SpaceObject? target = commonShip.GetTarget();
                if (target != null)
                {
                    SendTarget(Client, commonShip.GetId(), target, commonShip.GetSubTarget());
                }

                EquipTraverser traverser = new EquipTraverser(EquipType.Gun);
                for (GunEquip? gun = GunEquip.Cast(commonShip.EquipManager.Traverse(traverser)); gun != null;
                    gun = GunEquip.Cast(commonShip.EquipManager.Traverse(traverser)))
                {
                    SimpleObject? gunTarget = null;
                    ushort gunSubTarget = SubObjectIds.None;
                    gun.GetTarget(ref gunTarget, ref gunSubTarget);
                    if (gunTarget != null)
                    {
                        SendTarget(Client, creation.Id, gun.GetId(), gunTarget, gunSubTarget);
                    }
                }
            }
            else if (@object.GetCommonObject() is CounterMeasure counterMeasure)
            {
                CreateMinePacket packet = new CreateMinePacket();
                StarSystem.FillProjectileInfo(packet, counterMeasure);
                ServerModule.Current.Client.SendCreateCounterMeasure(Client, packet);
            }
            else if (@object.GetCommonObject() is Mine mine)
            {
                CreateMinePacket packet = new CreateMinePacket();
                StarSystem.FillProjectileInfo(packet, mine);
                ServerModule.Current.Client.SendCreateMine(Client, packet);
            }
            else if (@object.GetCommonObject() is Guided guided)
            {
                CreateGuidedPacket packet = new CreateGuidedPacket();
                StarSystem.FillGuidedInfo(packet, guided);
                ServerModule.Current.Client.SendCreateGuided(Client, packet);

                SpaceObject? target = guided.GetTarget();
                if (target != null)
                {
                    SendTarget(Client, guided.GetId(), target, guided.GetSubTarget());
                }
            }

            remote.Created = true;
            known.Add(remote);
            remote.Simulation.Reset();
        }

        List<RemoteObject> sync = new();
        foreach (var remote in known)
        {
            if (saturated())
            {
                return;
            }

            ServerObject @object = remote.Object;
            if (!InRange(@object))
            {
                DestroyObjectPacket packet = new DestroyObjectPacket();
                packet.Id = @object.GetId();
                packet.Type = DestroyType.Vanish;
                ServerModule.Current.Client.SendDestroyObject(Client, packet);
                remote.Created = false;
                continue;
            }

            if (@object.CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
            {
                continue;
            }

            Quaternion orientation = new Quaternion(@object.GetOrientation());
            if (remote.Simulation.CheckForSync(Position, @object.GetPosition(), orientation))
            {
                double simulationTime = remote.Simulation.GetSimulationTime();
                int position = 0;
                while (position < sync.Count && simulationTime < sync[position].Simulation.GetSimulationTime())
                {
                    position++;
                }
                sync.Insert(position, remote);
            }
        }

        foreach (var remote in sync)
        {
            if (saturated())
            {
                return;
            }

            ServerObject @object = remote.Object;
            ref readonly Vector objectPosition = ref @object.GetPosition();
            Quaternion orientation = new Quaternion(@object.GetOrientation());

            SimpleObjectUpdateInfo update = new SimpleObjectUpdateInfo();
            update.ObjectId = @object.GetId();
            update.Direction = orientation;
            update.Position = objectPosition;
            update.Timestamp = (float)Time;
            update.State = BehaviorType.None;

            Ship? commonShip = @object.GetCommonObject() as Ship;
            if (commonShip != null)
            {
                update.Throttle = commonShip.Throttle;
                update.State = @object.GetBehaviorId();
            }
            else
            {
                update.Throttle = 0.0f;
            }

            ServerModule.Current.Client.SendUpdateObject(Client, update);
            remote.Simulation.RemoteUpdate(objectPosition, orientation, Time);
        }

        if (saturated())
        {
            return;
        }

        List<ServerObject> objects = new();
        foreach (var id in Damaged)
        {
            ServerObject? @object = ServerSpace.FindGameObject(id);
            if (@object != null && InRange(@object))
            {
                objects.Add(@object);
            }
        }

        foreach (var @object in objects)
        {
            if (saturated())
            {
                return;
            }

            DamageList damage = new DamageList();
            damage.SetCause(DamageCause.State);
            @object.LimitDamage(damage, 2.0f);
            if (damage.DamageEntries.Count != 0)
            {
                ServerModule.Current.Client.SendDamageObject(Client, @object.GetId(), damage);
            }
            Damaged.Remove(@object.GetId());
        }
    }

    public void UpdateObject(SimpleObjectUpdateInfo update)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        foreach (var remote in Remotes)
        {
            if (remote.Object.GetId() == update.ObjectId)
            {
                if (remote.Created)
                {
                    ServerModule.Current.Client.SendUpdateObject(Client, update);
                }
                remote.Simulation.RemoteUpdate(update.Position, update.Direction, update.Timestamp);
                return;
            }
        }
    }

    public void CreateShip(ShipCreateInfo creation, ServerObject @object)
    {
        if (@object.CommonSimpleObject().GetOwnerPlayer() == Client || Leaving)
        {
            return;
        }

        if (@object.IsDead())
        {
            GameLog.Warning($"Ship({@object.GetId()}) 'dead' before creation packet sent.");
            return;
        }

        AddObject(@object);
        if (GameMode.IsSinglePlayer())
        {
            creation.PlayerVibe = ServerModule.Current.Players[Client].GetReputation();
            ServerModule.Current.Client.SendCreateShip(Client, creation);
        }
    }

    public void CreateSolar(SolarCreateInfo creation, ServerObject? @object)
    {
        if (!Leaving && (InRange(@object) || creation.Dynamic))
        {
            ServerModule.Current.Client.SendCreateSolar(Client, creation);
        }
    }

    public void SendEquipment(ServerObject @object)
    {
        foreach (var remote in Remotes)
        {
            if (remote.Object != @object)
            {
                continue;
            }

            if (remote.Created)
            {
                EquipmentItemVector equipment = new EquipmentItemVector();
                Ship ship = (Ship)@object.CommonSimpleObject();
                ship.GetEquipmentItems(equipment);
                ServerModule.Current.Client.SendRemoteObjectCargoUpdate(Client, ship.GetId(), equipment);
            }
            return;
        }
    }

    public void DestroyObject(ServerObject @object, DestroyType type)
    {
        DestroyObjectPacket packet = new DestroyObjectPacket();
        packet.Id = @object.GetId();
        packet.Type = type;

        for (int index = 0; index < Remotes.Count; index++)
        {
            if (Remotes[index].Object.GetId() == packet.Id)
            {
                if (Remotes[index].Created)
                {
                    ServerModule.Current.Client.SendDestroyObject(Client, packet);
                }
                Remotes.RemoveAt(index);
                return;
            }
        }

        if (@object.CommonSimpleObject().GetOwnerPlayer() == Client || @object.GetObjectType().IsSolar)
        {
            ServerModule.Current.Client.SendDestroyObject(Client, packet);
        }
    }

    public void DamageObject(ObjectId id, DamageList damage, DamageList state)
    {
        ServerObject? @object = ServerSpace.FindGameObject(id);
        if (@object == null)
        {
            return;
        }

        Solar? solar = @object.GetCommonObject() as Solar;
        if (Knows(@object) || (solar != null && solar.IsLaneRing()))
        {
            ServerModule.Current.Client.SendDamageObject(Client, id, damage);
        }
        else if (!GameMode.IsSinglePlayer() && solar != null)
        {
            if (state.DamageEntries.Count != 0)
            {
                ServerModule.Current.Client.SendDamageObject(Client, id, state);
            }
            else
            {
                Damaged.Add(id);
            }
        }
    }

    public void SendComm(ObjectId sender, ObjectId receiver, uint voice, Costume costume, StringId name, global::System.ReadOnlySpan<uint> lines, int lineCount, StringId type, float radioSilence)
    {
        if (Knows(sender) && Knows(receiver))
        {
            ServerModule.Current.Client.SendComm(Client, sender, receiver, voice, costume, name, lines, lineCount, type,
                radioSilence, receiver == ServerModule.Current.Players[Client].Ship);
        }
    }

    public void CreateCountermeasure(CreateMinePacket packet, ServerObject @object)
    {
        if (Leaving)
        {
            return;
        }

        if (@object.IsDead())
        {
            GameLog.Warning($"CounterMeasure({@object.GetId()}) 'dead' before creation packet sent.");
            return;
        }

        RemoteObject remote = AddObject(@object);
        if (GameMode.IsSinglePlayer() || InRange(@object))
        {
            remote.Created = true;
            ServerModule.Current.Client.SendCreateCounterMeasure(Client, packet);
        }
    }

    public void CreateLoot(CreateLootPacket packet, List<ServerObject> objects)
    {
        if (Leaving)
        {
            return;
        }

        foreach (var @object in objects)
        {
            if (@object.IsDead())
            {
                GameLog.Error($"Loot({@object.GetId()}) 'dead' before creation packet sent.");
                return;
            }

            AddObject(@object);
        }

        if (GameMode.IsSinglePlayer())
        {
            ServerModule.Current.Client.SendCreateLoot(Client, packet);
        }
    }

    public void CreateGuided(CreateGuidedPacket packet, List<ServerObject> objects)
    {
        if (Leaving || objects.Count == 0)
        {
            return;
        }

        RemoteObject remote = AddObject(objects[0]);
        if (GameMode.IsSinglePlayer() || InRange(objects[0]))
        {
            remote.Created = true;
            ServerModule.Current.Client.SendCreateGuided(Client, packet);
        }
    }

    public void CreateMine(CreateMinePacket packet, ServerObject @object)
    {
        if (Leaving)
        {
            return;
        }

        if (@object.IsDead())
        {
            GameLog.Warning($"Mine({@object.GetId()}) 'dead' before creation packet sent.");
            return;
        }

        RemoteObject remote = AddObject(@object);
        if (GameMode.IsSinglePlayer() || InRange(@object))
        {
            remote.Created = true;
            ServerModule.Current.Client.SendCreateMine(Client, packet);
        }
    }

    public void ExplodeAsteroidMine(ExplodeAsteroidMinePacket explosion)
    {
        if (Knows(explosion.AsteroidId))
        {
            ServerModule.Current.Client.SendExplodeAsteroidMine(Client, explosion);
        }
    }

    public void SwitchOut(ObjectId @object, ObjectId gate)
    {
        bool created = false;
        for (int index = 0; index < Remotes.Count; index++)
        {
            if (Remotes[index].Object.GetId() == @object)
            {
                created = Remotes[index].Created;
                Remotes.RemoveAt(index);
                break;
            }
        }

        Damaged.Clear();

        if (@object == ServerModule.Current.Players[Client].Ship)
        {
            Leaving = true;
        }

        if (created || Leaving)
        {
            SystemSwitchOutPacket packet = new SystemSwitchOutPacket();
            packet.Ship = @object;
            packet.Gate = gate;
            ServerModule.Current.Client.SendSystemSwitchOut(Client, packet);
        }
    }

    public void Land(ObjectId ship, ObjectId host, BaseId target)
    {
        bool created = false;
        for (int index = 0; index < Remotes.Count; index++)
        {
            if (Remotes[index].Object.GetId() == ship)
            {
                created = Remotes[index].Created;
                Remotes.RemoveAt(index);
                break;
            }
        }

        LandPacket packet = new LandPacket();
        packet.Ship = ship;
        packet.DockObject = host;
        packet.Base = target;

        bool own = ship == ServerModule.Current.Players[Client].Ship;
        if (created || own)
        {
            if (!GameMode.IsSinglePlayer() && own)
            {
                ServerModule.Current.Players[Client].Save();
            }
            ServerModule.Current.Client.SendLand(Client, packet);
        }
    }

    public void ShipGroupChanged(ObjectId ship)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null && Knows(@object))
        {
            Ship? commonShip = @object.GetCommonObject() as Ship;
            if (commonShip != null)
            {
                ServerModule.Current.Client.SendShipGroup(Client, ship, commonShip.PlayerGroupId);
            }
        }
    }

    public RemoteObject AddObject(ServerObject @object)
    {
        RemoteObject remote = new RemoteObject { Object = @object };
        Remotes.Add(remote);
        remote.Created = GameMode.IsSinglePlayer();

        if (!GameMode.IsSinglePlayer())
        {
            Quaternion orientation = new Quaternion(@object.GetOrientation());
            remote.Simulation.RemoteUpdate(@object.GetPosition(), orientation, Time);
        }
        return remote;
    }

    public bool InRange(ServerObject? @object)
    {
        if (@object == null || GameMode.IsSinglePlayer())
        {
            return true;
        }

        ClientId owner = @object.CommonSimpleObject().GetOwnerPlayer();
        if (owner == Client)
        {
            return true;
        }

        float distanceSquared = (@object.GetPosition() - Position).MagnitudeSquared();
        if (owner != ClientId.None)
        {
            PlayerGroup? group = ServerModule.Current.Players[Client].Group;
            if (group != null && group == ServerModule.Current.Players[owner].Group && distanceSquared <= GroupRangeSquared)
            {
                return true;
            }
            return distanceSquared <= PlayerRangeSquared;
        }
        return distanceSquared <= RangeSquared;
    }

    public bool Knows(ObjectId id)
    {
        if (GameMode.IsSinglePlayer())
        {
            return true;
        }
        return Knows(ServerSpace.FindGameObject(id));
    }

    public bool Knows(ServerObject? @object)
    {
        if (@object == null || GameMode.IsSinglePlayer())
        {
            return true;
        }

        if (@object.CommonSimpleObject().GetOwnerPlayer() == Client)
        {
            return true;
        }

        foreach (var remote in Remotes)
        {
            if (remote.Object == @object)
            {
                return remote.Created;
            }
        }
        return InRange(@object);
    }

    public void GetKnownPlayers(SortedSet<ClientId> players)
    {
        foreach (var remote in Remotes)
        {
            if (remote.Object == null)
            {
                continue;
            }

            ClientId owner = remote.Object.CommonSimpleObject().GetOwnerPlayer();
            if (owner != ClientId.None && remote.Created)
            {
                players.Add(owner);
            }
        }
    }

    internal const double LinkSaturated = 0.9;

    internal const float RangeSquared = 6250000.0f;

    internal const float PlayerRangeSquared = 25000000.0f;

    internal const float GroupRangeSquared = 100000000.0f;

    internal static void SendTarget(ClientId client, ObjectId @object, ushort slot, SimpleObject target, ushort subObject)
    {
        SetTargetRequest set = new SetTargetRequest();
        set.Ship = @object;
        set.Slot = slot;
        set.Target = target.GetId();
        set.SubObjectId = subObject;
        ServerModule.Current.Client.SendSetTarget(client, set);
    }

    internal static void SendTarget(ClientId client, ObjectId @object, SpaceObject target, ushort subObject)
    {
        SetTargetRequest set = new SetTargetRequest();
        set.Ship = @object;
        set.Slot = SubObjectIds.None;
        set.Target = target.GetId();
        set.SubObjectId = subObject;
        ServerModule.Current.Client.SendSetTarget(client, set);
    }
}
