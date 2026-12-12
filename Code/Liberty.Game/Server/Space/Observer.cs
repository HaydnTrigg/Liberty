using System.Collections.Generic;

namespace Liberty.Game.Server.Space;

public class Observer
{
    public global::System.Collections.Generic.List<RemoteObject> Remotes = new();

    public global::System.Collections.Generic.SortedSet<uint> Damaged = new();

    public bool Leaving;

    public double Time;

    public uint Client;

    public Vector Position;

    public Observer(uint client)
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

        global::System.Func<bool> saturated = () => ServerModule.Current._client.GetLinkSaturation(Client) >= LinkSaturated;
        if (saturated())
        {
            return;
        }

        foreach (var remote in uncreated)
        {
            ServerObject? @object = remote.Object;
            if (!InRange(@object))
            {
                continue;
            }
            if (saturated())
            {
                return;
            }

            if (ObjectCast.To<Loot>(@object) is Loot loot)
            {
                CreateLootItem item = new CreateLootItem();
                StarSystem.FillLootInfo(item, loot);
                item.Flagged = @object.HasFlag(Client);

                CreateLootPacket packet = new CreateLootPacket();
                packet.OwnerId = loot.Owner;
                packet.Kind = 5;
                packet.Items = [item];
                packet.Count = 1;
                ServerModule.Current._client.SendCreateLoot(Client, packet);
            }
            else if (ObjectCast.To<Ship>(@object) is Ship commonShip)
            {
                ShipCreateInfo creation = new ShipCreateInfo();
                StarSystem.FillShipInfo(creation, commonShip);
                creation.PlayerVibe = ServerModule.Current.Players[Client].GetReputation();
                creation.Flagged = @object.HasFlag(Client);
                ServerModule.Current._client.SendCreateShip(Client, creation);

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
            else if (ObjectCast.To<CounterMeasure>(@object) is CounterMeasure counterMeasure)
            {
                CreateMinePacket packet = new CreateMinePacket();
                StarSystem.FillProjectileInfo(packet, counterMeasure);
                ServerModule.Current._client.SendCreateCounterMeasure(Client, packet);
            }
            else if (ObjectCast.To<Mine>(@object) is Mine mine)
            {
                CreateMinePacket packet = new CreateMinePacket();
                StarSystem.FillProjectileInfo(packet, mine);
                ServerModule.Current._client.SendCreateMine(Client, packet);
            }
            else if (ObjectCast.To<Guided>(@object) is Guided guided)
            {
                CreateGuidedPacket packet = new CreateGuidedPacket();
                StarSystem.FillGuidedInfo(packet, guided);
                ServerModule.Current._client.SendCreateGuided(Client, packet);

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

            ServerObject? @object = remote.Object;
            if (!InRange(@object))
            {
                DestroyObjectPacket packet = new DestroyObjectPacket();
                packet.Id = @object.GetId();
                packet.Type = (uint)DestroyType.Vanish;
                ServerModule.Current._client.SendDestroyObject(Client, packet);
                remote.Created = false;
                continue;
            }

            if (@object.CommonSimpleObject().GetOwnerPlayer() != 0)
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

            ServerObject? @object = remote.Object;
            ref readonly Vector objectPosition = ref @object.GetPosition();
            Quaternion orientation = new Quaternion(@object.GetOrientation());

            SimpleObjectUpdateInfo update = new SimpleObjectUpdateInfo();
            update.ObjectId = @object.GetId();
            update.Direction = orientation;
            update.Position = objectPosition;
            update.Timestamp = (float)Time;
            update.State = -1;

            Ship? commonShip = ObjectCast.To<Ship>(@object);
            if (commonShip != null)
            {
                update.Throttle = commonShip.Throttle;
                update.State = (sbyte)@object.GetBehaviorId();
            }
            else
            {
                update.Throttle = 0.0f;
            }

            ServerModule.Current._client.SendUpdateObject(Client, update);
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
                ServerModule.Current._client.SendDamageObject(Client, @object.GetId(), damage);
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
                    ServerModule.Current._client.SendUpdateObject(Client, update);
                }
                remote.Simulation.RemoteUpdate(update.Position, update.Direction, update.Timestamp);
                return;
            }
        }
    }

    public void CreateShip(ShipCreateInfo creation, ServerObject? @object)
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
            ServerModule.Current._client.SendCreateShip(Client, creation);
        }
    }

    public void CreateSolar(SolarCreateInfo creation, ServerObject? @object)
    {
        if (!Leaving && (InRange(@object) || creation.Dynamic))
        {
            ServerModule.Current._client.SendCreateSolar(Client, creation);
        }
    }

    public void SendEquipment(ServerObject? @object)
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
                Ship? ship = ObjectCast.To<Ship>(@object.GetCommonObject());
                ship.GetEquipmentItems(equipment);
                ServerModule.Current._client.SendRemoteObjectCargoUpdate(Client, ship.GetId(), equipment);
            }
            return;
        }
    }

    public void DestroyObject(ServerObject? @object, uint type)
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
                    ServerModule.Current._client.SendDestroyObject(Client, packet);
                }
                Remotes.RemoveAt(index);
                return;
            }
        }

        if (@object.CommonSimpleObject().GetOwnerPlayer() == Client || (@object.GetObjectType() & ObjectType.Solars) != 0)
        {
            ServerModule.Current._client.SendDestroyObject(Client, packet);
        }
    }

    public void DamageObject(uint id, DamageList damage, DamageList state)
    {
        ServerObject? @object = ServerSpace.FindGameObject(id);
        if (@object == null)
        {
            return;
        }

        Solar? solar = ObjectCast.To<Solar>(@object.GetCommonObject());
        if (Knows(@object) || (solar != null && solar.IsLaneRing()))
        {
            ServerModule.Current._client.SendDamageObject(Client, id, damage);
        }
        else if (!GameMode.IsSinglePlayer() && solar != null)
        {
            if (state.DamageEntries.Count != 0)
            {
                ServerModule.Current._client.SendDamageObject(Client, id, state);
            }
            else
            {
                Damaged.Add(id);
            }
        }
    }

    public void SendComm(uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int lineCount, uint type, float radioSilence)
    {
        if (Knows(sender) && Knows(receiver))
        {
            ServerModule.Current._client.SendComm(Client, sender, receiver, voice, costume, name, lines, lineCount, type,
                radioSilence, receiver == ServerModule.Current.Players[Client].Ship);
        }
    }

    public void CreateCountermeasure(CreateMinePacket packet, ServerObject? @object)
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

        RemoteObject? remote = AddObject(@object);
        if (GameMode.IsSinglePlayer() || InRange(@object))
        {
            remote.Created = true;
            ServerModule.Current._client.SendCreateCounterMeasure(Client, packet);
        }
    }

    public void CreateLoot(CreateLootPacket packet, List<ServerObject?> objects)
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
            ServerModule.Current._client.SendCreateLoot(Client, packet);
        }
    }

    public void CreateGuided(CreateGuidedPacket packet, List<ServerObject?> objects)
    {
        if (Leaving || objects.Count == 0)
        {
            return;
        }

        RemoteObject? remote = AddObject(objects[0]);
        if (GameMode.IsSinglePlayer() || InRange(objects[0]))
        {
            remote.Created = true;
            ServerModule.Current._client.SendCreateGuided(Client, packet);
        }
    }

    public void CreateMine(CreateMinePacket packet, ServerObject? @object)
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

        RemoteObject? remote = AddObject(@object);
        if (GameMode.IsSinglePlayer() || InRange(@object))
        {
            remote.Created = true;
            ServerModule.Current._client.SendCreateMine(Client, packet);
        }
    }

    public void ExplodeAsteroidMine(ExplodeAsteroidMinePacket explosion)
    {
        if (Knows(explosion.AsteroidId))
        {
            ServerModule.Current._client.SendExplodeAsteroidMine(Client, explosion);
        }
    }

    public void SwitchOut(uint @object, uint gate)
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
            ServerModule.Current._client.SendSystemSwitchOut(Client, packet);
        }
    }

    public void Land(uint ship, uint host, uint target)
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
            ServerModule.Current._client.SendLand(Client, packet);
        }
    }

    public void ShipGroupChanged(uint ship)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null && Knows(@object))
        {
            Ship? commonShip = ObjectCast.To<Ship>(@object.GetCommonObject());
            if (commonShip != null)
            {
                ServerModule.Current._client.SendShipGroup(Client, ship, commonShip.PlayerGroupId);
            }
        }
    }

    public RemoteObject? AddObject(ServerObject? @object)
    {
        RemoteObject remote = new RemoteObject();
        Remotes.Add(remote);
        remote.Object = @object;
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

        uint owner = @object.CommonSimpleObject().GetOwnerPlayer();
        if (owner == Client)
        {
            return true;
        }

        float distanceSquared = (@object.GetPosition() - Position).MagnitudeSquared();
        if (owner != 0)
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

    public bool Knows(uint id)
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

    public void GetKnownPlayers(SortedSet<uint> players)
    {
        foreach (var remote in Remotes)
        {
            if (remote.Object == null)
            {
                continue;
            }

            uint owner = remote.Object.CommonSimpleObject().GetOwnerPlayer();
            if (owner != 0 && remote.Created)
            {
                players.Add(owner);
            }
        }
    }

    internal const double LinkSaturated = 0.9;

    internal const float RangeSquared = 6250000.0f;

    internal const float PlayerRangeSquared = 25000000.0f;

    internal const float GroupRangeSquared = 100000000.0f;

    internal static void SendTarget(uint client, uint @object, ushort slot, SimpleObject? target, ushort subObject)
    {
        SetTargetRequest set = new SetTargetRequest();
        set.Ship = @object;
        set.Slot = slot;
        set.Target = target.GetId();
        set.SubObjectId = subObject;
        ServerModule.Current._client.SendSetTarget(client, set);
    }

    internal static void SendTarget(uint client, uint @object, SpaceObject? target, ushort subObject)
    {
        SetTargetRequest set = new SetTargetRequest();
        set.Ship = @object;
        set.Slot = SubObjectIds.None;
        set.Target = target.GetId();
        set.SubObjectId = subObject;
        ServerModule.Current._client.SendSetTarget(client, set);
    }
}
