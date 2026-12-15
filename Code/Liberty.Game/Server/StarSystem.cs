using System.Collections.Generic;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server;

public class StarSystem : SpaceObjectDatabase
{
    public class PendingDock
    {
        public Watcher<ServerObject> Object = new();
        public Watcher<ServerObject> Host = new();
        public BaseId Target;
        public bool Lands;

        protected virtual void Destruct()
        {
            Host.Delete();
            Object.Delete();
        }

        public void Delete() => Destruct();
    }

    public override Universe.StarSystem? GetSystem()
    {
        return _system;
    }

    public override SpatialPartition<SpaceObject>? GetSpatial(ObjectTypeSet types)
    {
        return SolarPartition;
    }

    private Universe.StarSystem? _system;

    public Universe.StarSystem System => _system ?? throw new global::System.InvalidOperationException("The star system is linked to no universe system.");
    public global::System.Collections.Generic.List<Observer> Observers = new();
    public global::System.Collections.Generic.List<StarSystem.PendingDock> PendingDocks = new();
    public SpatialPartition<SpaceObject>? SolarPartition;
    public ObjectList Ships = new();
    public ObjectList Loot = new();
    public ObjectList Solars = new();
    public ObjectList Guided = new();
    public ObjectList Bullets = new();
    public ObjectList Mines = new();
    public ObjectList CounterMeasures = new();
    public ObjectList Asteroids = new();
    public ObjectList Active = new();
    public ObjectList Dead = new();
    public bool Started;

    protected virtual void Destruct()
    {
        Dead.Delete();
        Active.Delete();
        Asteroids.Delete();
        CounterMeasures.Delete();
        Mines.Delete();
        Bullets.Delete();
        Guided.Delete();
        Solars.Delete();
        Loot.Delete();
        Ships.Delete();
        foreach (var entry in PendingDocks)
        {
            entry.Delete();
        }
        foreach (var observer in Observers)
        {
            DestructObserver(observer);
        }
    }

    public void Delete() => Destruct();

    public StarSystem()
    {
        SolarPartition = null;
        Started = false;
    }

    public SystemId GetId()
    {
        return System.GetId();
    }

    public void SetSystem(SystemId id)
    {
        _system = Universe.GetSystem(id);
        if (!GameMode.IsSinglePlayer())
        {
            PhysicsSystem.CollisionFilter = CollisionFilter;
        }
    }

    public void Startup()
    {
        if (Started)
        {
            return;
        }

        SystemId id = GetId();
        PhysicsSystem.Startup(id);

        if (GameMode.IsSinglePlayer())
        {
            CreateSolars();
            AsteroidFields.Attach(id);
        }
        else
        {
            string file = "";
            Universe.GetFilename(ref file, System.GetFile());
            CommonAsteroids.Load(id);
            AsteroidFields.Load(id, file);

            IniFileReader ini = new();
            if (ini.Open(file))
            {
                while (ini.ReadHeader())
                {
                    if (ini.IsHeader("Object"))
                    {
                        ReadSolar(ini);
                    }
                }
            }
        }

        SolarPartition = SpatialPartition<SpaceObject>.Create("BSP");
        if (SolarPartition != null)
        {
            List<SpatialPartition<SpaceObject>.Entry> entries = new();
            MetaNode<ServerObject>? node = null;
            while (Solars.Traverse(ref node))
            {
                ServerObject @object = node.RequiredData;
                entries.Add(new SpatialPartition<SpaceObject>.Entry(@object, @object.GetPosition(), @object.CommonSimpleObject().GetRadius()));
            }
            SolarPartition.Build(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(entries), (uint)entries.Count);
        }

        Started = true;

        Controllers.SendToAll(new SystemLoadedMessage { System = GetId() });
    }

    public void Shutdown()
    {
        if (!Started)
        {
            return;
        }
        Started = false;

        Controllers.SendToAll(new SystemUnloadedMessage { System = System.GetId() });

        FreeAll();
    }

    public void CreateSolars()
    {
        int count = 0;
        for (GameObject? @object = GameObject.FindFirst(GameObject.Class.Solar); @object != null; @object = GameObject.FindNext())
        {
            @object.AddReference();

            ServerSolar solar = new ServerSolar();
            solar.AttachCommonObject((Solar)@object);
            solar.Connect(this, null);
            solar.InitializeEquipment();
            @object.Release();
            Solars.Add(solar);
            count++;
        }

        if (count == 0)
        {
            GameLog.Warning("failed to find any solar objects");
        }
    }

    public void FreeAll()
    {
        foreach (var observer in Observers)
        {
            DestructObserver(observer);
        }
        Observers.Clear();

        DeleteObjects(Ships);
        DeleteObjects(Loot);
        DeleteObjects(Guided);
        DeleteObjects(Bullets);
        DeleteObjects(Mines);
        DeleteObjects(CounterMeasures);
        DeleteObjects(Dead);

        FreeSolars();
        FreeAsteroids();

        PhysicsSystem.Shutdown(System.GetId());
    }

    public void FreeSolars()
    {
        DeleteObjects(Solars);

        if (SolarPartition != null)
        {
            SpatialPartition<SpaceObject>.Free(SolarPartition);
            SolarPartition = null;
        }
    }

    public void FreeAsteroids()
    {
        AsteroidFields.Unload(System.GetId());
        CommonAsteroids.Unload(System.GetId());
        DeleteObjects(Asteroids);
    }

    public void Enter(ClientId client)
    {
        if (!Started)
        {
            Startup();
        }

        if (client == ClientId.None)
        {
            return;
        }

        Observer observer = new Observer(client);
        Observers.Add(observer);

        if (!GameMode.IsSinglePlayer())
        {
            ServerModule.Current.Players.SendSystemId(client, GetId());
            int vibe = ServerModule.Current.Players[client].GetReputation();

            MetaNode<ServerObject>? solarNode = null;
            while (Solars.Traverse(ref solarNode))
            {
                ServerObject @object = solarNode.RequiredData;
                Solar? solar = @object.GetCommonObject() as Solar;
                if (solar != null && solar.Dynamic)
                {
                    SolarCreateInfo creation = new();
                    FillSolarInfo(creation, solar);
                    creation.Flagged = @object.HasFlag(client);
                    ServerModule.Current.Client.SendCreateSolar(client, creation);
                }
                else
                {
                    DamageList damage = new();
                    damage.SetCause(DamageCause.State);
                    @object.LimitDamage(damage, 1.0f);
                    if (damage.DamageEntries.Count != 0)
                    {
                        ServerModule.Current.Client.SendDamageObject(client, @object.GetId(), damage);
                    }
                }

                if (solar == null)
                {
                    continue;
                }

                SetReputationPacket reputation = new();
                reputation.Vibe = solar.Vibe;
                Reputation.Vibe.AttitudeTowards(reputation.Vibe, vibe, ref reputation.Attitude);
                Reputation.Vibe.GetAffiliation(reputation.Vibe, ref reputation.Affiliation, false);
                ServerModule.Current.Client.SendSetReputation(client, reputation);

                EquipTraverser traverser = new(EquipType.Gun);
                for (Equip? equipment = solar.EquipManager.Traverse(traverser); equipment != null; equipment = solar.EquipManager.Traverse(traverser))
                {
                    if (!equipment.IsFunctioning())
                    {
                        continue;
                    }

                    SimpleObject? target = null;
                    ushort subObject = SubObjectIds.None;
                    ((GunEquip)equipment).GetTarget(ref target, ref subObject);
                    if (target != null)
                    {
                        SetTargetRequest request = new();
                        request.Ship = solar.GetId();
                        request.Slot = equipment.GetId();
                        request.Target = target.GetId();
                        request.SubObjectId = subObject;
                        ServerModule.Current.Client.SendSetTarget(client, request);
                    }
                }

                List<bool> active = [];
                if (solar.GetActivateState(active))
                {
                    for (uint index = 0; index < (uint)active.Count; index++)
                    {
                        if (active[(int)index])
                        {
                            ActivateObjectPacket packet = new();
                            packet.Id = solar.GetId();
                            packet.Active = true;
                            packet.DockPointOrShip = index;
                            ServerModule.Current.Client.SendActivateObject(client, packet);
                        }
                    }
                }
            }
        }

        MetaNode<ServerObject>? node = null;
        if (GameMode.IsSinglePlayer())
        {
            ShipCreateInfo creation = new();
            while (Ships.Traverse(ref node))
            {
                creation.Clear();
                FillShipInfo(creation, (Ship)node.RequiredData.CommonSimpleObject());
                creation.Flagged = node.RequiredData.HasFlag(client);
                observer.CreateShip(creation, node.RequiredData);
            }
        }
        else
        {
            while (Ships.Traverse(ref node))
            {
                if (!node.RequiredData.IsDead())
                {
                    observer.AddObject(node.RequiredData);
                }
            }
        }

        uint count = Loot.CountOfType(ObjectTypeSet.All);
        if (count == 0)
        {
            return;
        }

        if (GameMode.IsSinglePlayer())
        {
            CreateLootItem[] items = Arrays.New<CreateLootItem>((int)count);
            List<ServerObject> objects = new();
            uint lootIndex = 0;
            node = null;
            while (Loot.Traverse(ref node))
            {
                FillLootInfo(items[lootIndex], (Loot)node.RequiredData.CommonSimpleObject());
                items[lootIndex].Flagged = node.RequiredData.HasFlag(client);
                objects.Add(node.RequiredData);
                lootIndex++;
            }

            CreateLootPacket packet = new();
            packet.OwnerId = ObjectId.None;
            packet.Kind = LootKind.Existing;
            packet.Items = items;
            packet.Count = (byte)count;
            observer.CreateLoot(packet, objects);
        }
        else
        {
            node = null;
            while (Loot.Traverse(ref node))
            {
                if (!node.RequiredData.IsDead())
                {
                    observer.AddObject(node.RequiredData);
                }
            }
        }
    }

    public void RemoveObserver(ClientId client)
    {
        for (int index = 0; index < Observers.Count; index++)
        {
            if (Observers[index].Client == client)
            {
                DestructObserver(Observers[index]);
                Observers.RemoveAt(index);
                break;
            }
        }

        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject ship = node.RequiredData;
            if (ship.CommonSimpleObject().GetOwnerPlayer() == client && !ship.IsDead())
            {
                ship.ObjectDestroyed(DestroyType.Vanish, ship.GetId());
            }
        }
    }

    public void Leave(ClientId client, SystemId toSystem)
    {
        RemoveObserver(client);
        ServerModule.Current.Players[client].FlushVisits();

        if (toSystem != SystemId.None)
        {
            SystemExitMessage message = new();
            message.Client = client;
            message.System = GetId();
            message.ToSystem = toSystem;
            Controllers.SendToAll(message);
        }

        if (GameMode.IsSinglePlayer())
        {
            Shutdown();
        }
    }

    public void RemoveClient(ClientId client)
    {
        RemoveObserver(client);
        ServerModule.Current.Players[client].FlushVisits();

        if (ServerModule.Current.Players[client].System != SystemId.None)
        {
            ServerModule.Current.Players[client].System = SystemId.None;

            SystemExitMessage message = new();
            message.System = GetId();
            message.Client = client;
            message.ToSystem = SystemId.None;
            Controllers.SendToAll(message);
        }

        if (GameMode.IsSinglePlayer())
        {
            Shutdown();
        }
    }

    public void GetKnownPlayers(ClientId client, SortedSet<ClientId> players)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client == client)
            {
                observer.GetKnownPlayers(players);
                return;
            }
        }
    }

    public void ShipGroupChanged(ObjectId ship)
    {
        foreach (var observer in Observers)
        {
            observer.ShipGroupChanged(ship);
        }
    }

    public void RemoveSolar(ServerObject solar)
    {
        ServerSpace.ForgetObject(solar.GetId());

        MetaNode<ServerObject>? node = null;
        while (Solars.Traverse(ref node))
        {
            if (node.Data == solar)
            {
                Solars.Remove(ref node);

                SpatialPartition<SpaceObject>? index = GetSpatial(ObjectTypeSet.Solars);
                if (index != null)
                {
                    index.Remove(solar);
                }

                Dead.Append(solar);
                return;
            }
        }
    }

    public void CreateLoot(ObjectId owner, LootKind kind, global::System.ReadOnlySpan<LootLaunch> launches, uint count)
    {
        CreateLootItem[] items = Arrays.New<CreateLootItem>((int)count);
        List<ServerObject> objects = new((int)count);

        for (uint launchIndex = 0; launchIndex < count; launchIndex++)
        {
            LootLaunch launch = launches[(int)launchIndex];

            ServerLoot @object = new ServerLoot();
            @object.CreateCommonObject(launch.Crate);

            Loot cloot = (Loot)@object.CommonSimpleObject();
            Loot.CreateParameters parameters = new();
            parameters.Id = launch.Id;
            parameters.ObjectDatabase = this;
            parameters.HitPoints = launch.HitPoints;
            parameters.Position = launch.Position;
            parameters.OwnerPlayer = ClientId.None;
            parameters.Orientation = launch.Orientation;
            parameters.Velocity = launch.Velocity;
            parameters.AngularVelocity = launch.AngularVelocity;
            parameters.Owner = owner;
            parameters.IdsName = launch.Infocard;
            parameters.Contents = launch.Contents;
            parameters.Units = launch.Units;
            parameters.ContentsHitPoints = launch.ContentsHitPoints;
            parameters.CanAiTractor = launch.CanAiTractor;
            parameters.Temporary = launch.Temporary;
            cloot.Initialize(parameters);

            if (launch.FlaggedClient != ClientId.None)
            {
                @object.SetFlag(launch.FlaggedClient, true);
            }

            @object.Connect(this, null);
            Loot.Add(@object);
            objects.Add(@object);

            LootCreatedMessage message = new();
            message.Id = parameters.Id;
            message.Owner = owner;
            message.Good = GoodList.GetGoodId(launch.Contents.GetId());
            Controllers.SendToAll(message);

            FillLootInfo(items[launchIndex], cloot);
        }

        CreateLootPacket packet = new();
        packet.OwnerId = owner;
        packet.Kind = kind;
        packet.Items = items;
        packet.Count = (byte)count;
        foreach (var observer in Observers)
        {
            observer.CreateLoot(packet, objects);
        }
    }

    public void LaunchMine(MineLaunch launch)
    {
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker == null)
        {
            GameLog.Error("There is no IdMaker instance.");
            return;
        }

        ServerMine mine = new ServerMine();
        Archetype.Root archetype = launch.Mine;
        archetype.Load();
        mine.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Id = idMaker.AllocateObjectId();
        if (!parameters.Id.IsValid)
        {
            GameLog.Error("Failed to allocate valid ID for new mine.");
            mine.Delete();
            return;
        }

        parameters.ObjectDatabase = this;
        parameters.OwnerPlayer = ClientId.None;
        parameters.Position = launch.Position;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.AngularVelocity = RandomPoints.InsideSphere(launch.Velocity.Magnitude());
        parameters.Owner = launch.OwnerId;
        ((Mine)mine.CommonSimpleObject()).Initialize(parameters);

        mine.Connect(this, null);
        mine.Start();
        Mines.Add(mine);

        CreateMinePacket packet = new();
        packet.Id = parameters.Id;
        packet.ArchetypeId = launch.Mine.GetId();
        packet.Position = parameters.Position;
        packet.Orientation = new Quaternion(parameters.Orientation);
        packet.Velocity = parameters.Velocity;
        packet.AngularVelocity = parameters.AngularVelocity;
        packet.OwnerId = launch.OwnerId;
        packet.LauncherId = launch.LauncherId;
        foreach (var observer in Observers)
        {
            observer.CreateMine(packet, mine);
        }
    }

    public void ExplodeAsteroidMine(ExplodeAsteroidMinePacket explosion)
    {
        ExplodeAsteroidMinePacket packet = new();
        packet.AsteroidId = explosion.AsteroidId;
        packet.Position = explosion.Position;
        foreach (var observer in Observers)
        {
            observer.ExplodeAsteroidMine(packet);
        }
    }

    public void LaunchCountermeasure(CounterMeasureLaunch launch)
    {
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker == null)
        {
            GameLog.Error("There is no IdMaker instance.");
            return;
        }

        ServerCounterMeasure counterMeasure = new ServerCounterMeasure();
        Archetype.Root archetype = launch.CounterMeasure;
        archetype.Load();
        counterMeasure.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Id = idMaker.AllocateObjectId();
        if (!parameters.Id.IsValid)
        {
            GameLog.Error("Failed to allocate valid ID for new mine.");
            counterMeasure.Delete();
            return;
        }

        parameters.ObjectDatabase = this;
        parameters.OwnerPlayer = ClientId.None;
        parameters.Position = launch.Position;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.AngularVelocity = RandomPoints.InsideSphere(launch.Velocity.Magnitude());
        parameters.Owner = launch.OwnerId;
        ((CounterMeasure)counterMeasure.CommonSimpleObject()).Initialize(parameters);

        counterMeasure.Connect(this, null);
        counterMeasure.Start();
        CounterMeasures.Add(counterMeasure);

        CreateMinePacket packet = new();
        packet.Id = parameters.Id;
        packet.ArchetypeId = launch.CounterMeasure.GetId();
        packet.Position = parameters.Position;
        packet.Orientation = new Quaternion(parameters.Orientation);
        packet.Velocity = parameters.Velocity;
        packet.AngularVelocity = parameters.AngularVelocity;
        packet.OwnerId = launch.OwnerId;
        packet.LauncherId = launch.LauncherId;
        foreach (var observer in Observers)
        {
            observer.CreateCountermeasure(packet, counterMeasure);
        }
    }

    public void LaunchMunition(MunitionLaunch launch)
    {
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker == null)
        {
            GameLog.Error("There is no IdMaker instance.");
            return;
        }

        ObjectId id = idMaker.AllocateObjectId();
        if (id == ObjectId.None)
        {
            GameLog.Error("Failed to allocate valid, dynamic ID for guided object.");
            return;
        }

        ServerObject? target = Find(launch.TargetId);

        ServerGuided guided = new ServerGuided();
        Archetype.Root archetype = launch.Munition;
        archetype.Load();
        guided.CreateCommonObject(archetype);
        archetype.Release();

        Guided.CreateParameters parameters = new();
        parameters.Id = id;
        parameters.ObjectDatabase = this;
        parameters.Position = launch.Position;
        parameters.OwnerPlayer = ClientId.None;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.Owner = launch.OwnerId;
        parameters.SubTarget = launch.TargetSubObject;
        parameters.Target = target;
        ((Guided)guided.CommonSimpleObject()).Initialize(parameters);

        this.Guided.Add(guided);
        guided.Connect(this, null);
        guided.Start();

        List<ServerObject> objects = [guided];

        CreateGuidedPacket packet = new();
        packet.ArchetypeId = launch.Munition.GetId();
        packet.Id = parameters.Id;
        packet.Position = parameters.Position;
        packet.Orientation = new Quaternion(parameters.Orientation);
        packet.OwnerId = launch.OwnerId;
        packet.TargetSubObject = launch.TargetSubObject;
        packet.TargetId = launch.TargetId;
        packet.LauncherId = launch.LauncherId;
        foreach (var observer in Observers)
        {
            observer.CreateGuided(packet, objects);
        }

        if (target != null && !target.IsDead())
        {
            EquippedObject? eqobj = AsEquippedObject(target);
            BehaviorManager? behavior = eqobj != null ? eqobj.GetBehaviorInterface() : null;
            if (behavior != null)
            {
                MissileEvent missile = new();
                missile.Missile = id;

                behavior.Receive(missile);
            }
        }
    }

    public void LaunchProjectiles(ProjectileLaunch launch)
    {
        ServerBullet bullet = new ServerBullet();
        Archetype.Root archetype = launch.Munition;
        archetype.Load();
        bullet.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Owner = launch.OwnerId;
        parameters.Position = launch.Position;
        parameters.ObjectDatabase = this;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        ((Beam)bullet.CommonSimpleObject()).Initialize(parameters);

        bullet.Connect(this, null);
        Bullets.Add(bullet);
    }

    public ServerObject CreateAsteroid(ObjectId id)
    {
        AsteroidFields.Asteroid asteroid = new AsteroidFields.Asteroid();
        asteroid.LinkCommonObject(id);
        asteroid.Connect(this, null);
        Asteroids.Add(asteroid);

        return asteroid;
    }

    public ServerObject CreateAsteroidMine(ObjectId id)
    {
        AsteroidFields.AsteroidMine mine = new AsteroidFields.AsteroidMine();
        mine.LinkCommonObject(id);
        mine.Connect(this, null);
        Asteroids.Add(mine);

        return mine;
    }

    public void ReadSolar(IniFileReader ini)
    {
        Solar.CreateParameters parameters = new();
        Archetype.Solar? archetype = null;
        Solar.ReadObject(ini, ref archetype, parameters);
        parameters.ObjectDatabase = this;
        if (archetype == null)
        {
            return;
        }

        archetype.Load();
        ServerSolar solar = new ServerSolar();
        solar.CreateCommonObject(archetype);
        ((Solar)solar.CommonSimpleObject()).Initialize(parameters);
        Solars.Add(solar);
        archetype.Release();
        solar.Connect(this, null);
        solar.InitializeEquipment();
    }

    public ServerSolar CreateSolar(NewSolarInfo solarInfo)
    {
        ServerSolar solar = new ServerSolar();
        Archetype.Root archetype = Archetype.RequireSolar(solarInfo.Info.ArchetypeId);
        archetype.Load();
        solar.CreateCommonObject(archetype);
        archetype.Release();

        Solar csolar = (Solar)solar.CommonSimpleObject();
        Solar.CreateParameters parameters = new();
        parameters.Id = solarInfo.Info.Id;
        parameters.ObjectDatabase = this;
        parameters.HitPoints = (float)solarInfo.Info.HitPoints;
        parameters.Position = solarInfo.Info.Position;
        parameters.OwnerPlayer = ClientId.None;
        parameters.Orientation = new Matrix3(solarInfo.Info.Orientation);
        parameters.Visit = solarInfo.Visit;
        parameters.Base = solarInfo.Info.Base;
        parameters.DockBase = solarInfo.Info.Base;
        parameters.Vibe = solarInfo.Info.Vibe;
        parameters.VoiceId = solarInfo.Info.VoiceId;
        parameters.Costume = solarInfo.Info.Costume;
        if (solarInfo.Info.Loadout != 0)
        {
            parameters.Equipment.CopyFrom(RequireLoadout(solarInfo.Info.Loadout).Equipment);
        }
        parameters.Equipment.Append(solarInfo.Info.Equipment);
        parameters.CollisionGroups.Clear();
        parameters.CollisionGroups.AddRange(solarInfo.Info.CollisionGroups);
        parameters.Nickname = solarInfo.Nickname;
        parameters.Destructible = true;
        parameters.Dynamic = solarInfo.Info.Dynamic;
        csolar.Initialize(parameters);

        if (solarInfo.FlaggedClient != ClientId.None)
        {
            solar.SetFlag(solarInfo.FlaggedClient, true);
        }

        solar.Connect(this, null);
        solar.InitializeEquipment();
        Solars.Add(solar);

        SpatialPartition<SpaceObject>? index = GetSpatial(ObjectTypeSet.Solars);
        if (index != null)
        {
            index.Add(new SpatialPartition<SpaceObject>.Entry(solar, solar.GetPosition(), csolar.Radius));
        }

        csolar.EnableCollisions(true);

        foreach (var observer in Observers)
        {
            solarInfo.Info.Flagged = solar.HasFlag(observer.Client);
            solarInfo.Info.ObserverReputation = ServerModule.Current.Players[observer.Client].ReputationId;
            observer.CreateSolar(solarInfo.Info, solar);
        }
        return solar;
    }

    public ServerShip CreateShip(NewShipInfo newShip)
    {
        ServerShip ship = new ServerShip();
        ShipCreateInfo creation = newShip.Info.Clone();
        Ship cship;

        if (creation.OwnerPlayer != ClientId.None && GameMode.IsSinglePlayer())
        {
            ship.LinkCommonObject(newShip.Info.Id);
            cship = ship.CommonShip();
        }
        else
        {
            Archetype.Root archetype = Archetype.RequireShip(creation.ArchetypeId);
            archetype.Load();
            ship.CreateCommonObject(archetype);
            archetype.Release();
            cship = ship.CommonShip();

            Ship.CreateParameters parameters = new();
            parameters.Id = creation.Id;
            parameters.ObjectDatabase = this;
            parameters.OwnerPlayer = creation.OwnerPlayer;
            parameters.HitPoints = (float)creation.HitPoints;
            parameters.Position = creation.Position;
            parameters.Orientation = new Matrix3(creation.Orientation);
            parameters.Velocity = creation.Velocity;
            parameters.AngularVelocity = creation.AngularVelocity;
            parameters.UsingTradelane = creation.UsingTradelane;
            parameters.Vibe = creation.Vibe;
            parameters.Rank = creation.Rank;
            parameters.VoiceId = creation.VoiceId;
            parameters.Costume = creation.Costume;
            if (creation.Loadout != 0)
            {
                parameters.Equipment.CopyFrom(RequireLoadout(creation.Loadout).Equipment);
            }
            parameters.Equipment.Append(creation.Equipment);
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(creation.CollisionGroups);
            parameters.Base = creation.Base;
            cship.Initialize(parameters);

            if (creation.OwnerPlayer != ClientId.None && ServerModule.Current.Players[creation.OwnerPlayer].Group is { } group)
            {
                cship.PlayerGroupId = group.GetId();
            }
        }

        if (newShip.FlaggedClient != ClientId.None)
        {
            ship.SetFlag(newShip.FlaggedClient, true);
        }

        ship.Connect(this, null);
        ship.InitializeEquipmentIds(newShip.EquipmentIdMaker);
        Ships.Add(ship);

        if (!GameMode.IsSinglePlayer() || creation.OwnerPlayer != ClientId.None)
        {
            cship.EnableCollisions(true);
        }

        foreach (var observer in Observers)
        {
            if (observer.Client != creation.OwnerPlayer)
            {
                creation.Flagged = ship.HasFlag(observer.Client);
                observer.CreateShip(creation, ship);
            }
        }
        return ship;
    }

    public void ObjectDestroyed(ServerObject @object, DestroyType type)
    {
        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
        if (client != ClientId.None)
        {
            ObjectId id = @object.GetId();
            if (ServerModule.Current.Players.IsLoggedInShipOwner(client, id))
            {
                PlayerData player = ServerModule.Current.Players[client];
                player.TerminateTrade();
                player.StopTradeRequest(true);
                if (type == DestroyType.Fuse)
                {
                    player.SetHullStatus(0.0f, false);
                }
                player.Ship = ObjectId.None;

                ShipDestroyedMessage message = new();
                message.Client = client;
                message.System = player.System;
                Controllers.SendToAll(message);
            }
        }

        foreach (var observer in Observers)
        {
            observer.DestroyObject(@object, type);
        }
    }

    public void Explosion(ExplosionDamageEvent @event)
    {
        ServerObject? attacker = Find(@event.AttackerId);
        GameObject[] collisions = new GameObject[60];
        int count = PhysicsSystem.FindSphereCollisions(GetId(), @event.Position, @event.Explosion.Radius, collisions);

        List<GameObject?> objects = new(count);
        for (int collisionIndex = 0; collisionIndex < count; collisionIndex++)
        {
            string? group = PhysicsSystem.GetCollisionGroup(collisions[collisionIndex]);
            if (@event.CollisionGroup == null || group == null || !string.Equals(@event.CollisionGroup, group, global::System.StringComparison.OrdinalIgnoreCase))
            {
                objects.Add(Hierarchy.GetRoot(collisions[collisionIndex]));
            }
        }

        if (@event.Explosion.HullDamage > 0.0f || @event.Explosion.EnergyDamage > 0.0f)
        {
            HashSet<ObjectId> damaged = new();
            foreach (GameObject? collision in objects)
            {
                SimpleObject? simple = collision as SimpleObject;
                if (simple == null)
                {
                    continue;
                }

                ObjectId id = simple.GetId();
                if (id == @event.SourceId || !damaged.Add(id))
                {
                    continue;
                }

                ServerObject? @object = Find(id);
                if (@object == null || @object.IsDead())
                {
                    continue;
                }
                if (!ServerModule.Current._allowPvp && attacker != null && attacker.IsPlayer() && @object.IsPlayer())
                {
                    continue;
                }

                DamageList damage = new();
                damage.SetCause(@event.Cause);
                damage.SetInflictorId(@event.AttackerId);
                if (attacker != null)
                {
                    damage.SetInflictorOwnerPlayer(attacker.CommonSimpleObject().GetOwnerPlayer());
                }
                @object.ProcessExplosionDamage(@event, damage);
                @object.ApplyDamageList(damage);
            }
        }

        if (@event.Explosion.Impulse != 0.0f)
        {
            foreach (GameObject? collision in objects)
            {
                SimpleObject? simple = collision as SimpleObject;
                if (simple == null || simple.GetOwnerPlayer() != ClientId.None)
                {
                    continue;
                }

                Vector direction = simple.GetCenterOfMass() - @event.Position;
                float lengthSquared = direction.MagnitudeSquared();
                if (lengthSquared != 0.0f)
                {
                    direction *= 1.0f / global::System.MathF.Sqrt(lengthSquared);
                }
                else
                {
                    direction = RandomPoints.OnUnitSphere();
                }
                direction *= @event.Explosion.Impulse;

                if (simple.Physical != null)
                {
                    PhysicsSystem.AddImpulseAtPoint(simple, direction, @event.Position);
                }
            }
        }
    }

    public void DamageApplied(ServerObject @object, DamageList damage)
    {
        if (damage.DamageEntries.Count == 0)
        {
            return;
        }

        ObjectId id = @object.GetId();
        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
        EquippedObject? eqobj = AsEquippedObject(@object);
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, id) && eqobj != null)
        {
            PlayerData player = ServerModule.Current.Players[client];
            foreach (DamageEntry entry in damage.DamageEntries)
            {
                if (SubObjectIds.IsEquipmentId(entry.SubObjectId))
                {
                    if (entry.Fate == DamageEntry.SubObjectFate.Alive)
                    {
                        EquipmentItem item = new();
                        Equip? equipment = eqobj.EquipManager.FindById(entry.SubObjectId);
                        if (equipment != null && equipment.GetEquipmentItem(item))
                        {
                            player.ModifyItem(item.Id, item.Hardpoint, item.Count, item.Status, item.Equipped);
                        }
                    }
                    else
                    {
                        player.RemoveItem(entry.SubObjectId, -1, false);
                    }
                }
                else if (SubObjectIds.IsCollisionGroupId(entry.SubObjectId))
                {
                    CollisionGroupInstance? group = eqobj.CollisionGroupManager.FindById(entry.SubObjectId);
                    if (group != null)
                    {
                        player.SetGroupHealth(entry.SubObjectId, group.GetRelativeHealth());
                    }
                }
                else if (entry.SubObjectId == SubObjectIds.Root)
                {
                    player.SetHullStatus(eqobj.GetRelativeHealth(), false);
                }
            }
        }

        DamageList destroyed = new();
        if (@object.GetCommonObject() is Solar)
        {
            foreach (DamageEntry entry in damage.DamageEntries)
            {
                if (entry.Fate != DamageEntry.SubObjectFate.Alive)
                {
                    destroyed.DamageEntries.Add(entry);
                }
            }
        }

        foreach (var observer in Observers)
        {
            observer.DamageObject(@object.GetId(), damage, destroyed);
        }
    }

    public void UpdateObject(ObjectUpdateInfo updateInfo, ClientId client)
    {
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            SimpleObject simple = node.RequiredData.CommonSimpleObject();
            if (simple.GetId() != updateInfo.ObjectId)
            {
                continue;
            }

            PhysicsSystem.UpdateRemoteControl(simple, updateInfo.Position, updateInfo.Direction, updateInfo.Timestamp);

            SimpleObjectUpdateInfo update = new();
            update.Timestamp = (float)updateInfo.Timestamp;
            update.State = updateInfo.State;
            update.ObjectId = updateInfo.ObjectId;
            update.Direction = updateInfo.Direction;
            update.Position = updateInfo.Position;
            update.Throttle = updateInfo.Throttle;
            foreach (var observer in Observers)
            {
                if (observer.Client != client)
                {
                    observer.UpdateObject(update);
                }
            }
            return;
        }
    }

    public uint FindObjects(global::System.Span<ObjectId> ids, uint maxIds, in Vector position, float radius, ObjectTypeSet types)
    {
        uint count = 0;
        if (types.Overlaps(ObjectTypeSet.Ships))
        {
            count = Ships.Find(ids, maxIds, position, radius, types);
        }

        if (!types.Overlaps(ObjectTypeSet.Solars))
        {
            return count;
        }

        if (radius <= 0.0f)
        {
            count += Solars.Find(ids[(int)count..], maxIds - count, position, radius, types);
            return count;
        }

        SpatialPartition<SpaceObject>? index = GetSpatial(ObjectTypeSet.Solars);
        if (index != null)
        {
            Geometry.Sphere sphere = new Geometry.Sphere(position, radius);
            SpatialPartition<SpaceObject>.QueryResult result = new();
            index.Query(sphere, result);
            for (uint resultIndex = 0; resultIndex < result.Count && count < maxIds; resultIndex++)
            {
                SpaceObject @object = result.Require(resultIndex);
                ObjectType type = ObjectType.None;
                if (@object.QueryObjectType(ref type) == ObjectResult.Ok && types.Contains(type))
                {
                    ids[(int)count++] = @object.GetId();
                }
            }
        }
        return count;
    }

    public void Update(float delta)
    {
        double total = delta;
        double elapsed = 0.0;
        if (!GameMode.IsSinglePlayer() && delta > MaxStep)
        {
            delta = MaxStep;
        }

        SpatialPartition<SpaceObject>.QueryResult result = new();
        while (elapsed < total)
        {
            elapsed += delta;

            Ships.Update(delta, Dead);
            Guided.Update(delta, Dead);

            SpatialPartition<SpaceObject>? index = GetSpatial(ObjectTypeSet.Solars);
            if (index != null)
            {
                result.Count = 0;
                foreach (var observer in Observers)
                {
                    ServerObject? ship = ServerSpace.FindGameObject(ServerModule.Current.Players[observer.Client].Ship);
                    if (ship != null)
                    {
                        index.Query(new Geometry.Sphere(ship.GetPosition(), ActiveRange), result);
                    }
                }

                MetaNode<ServerObject>? node = null;
                while (Active.Traverse(ref node))
                {
                    if (node.Data != null)
                    {
                        result.Add(node.Data);
                    }
                }

                if (result.Count > 1)
                {
                    result.Count = RemoveDuplicates(result.Objects, result.Count);
                }

                for (uint resultIndex = 0; resultIndex < result.Count; resultIndex++)
                {
                    ((ServerObject)result.Require(resultIndex)).Update(delta);
                }
            }

            Loot.Update(delta, Dead);
            Bullets.Update(delta, Dead);
            Mines.Update(delta, Dead);
            CounterMeasures.Update(delta, Dead);
            CommonAsteroids.Update(this, delta);
            AsteroidFields.Update(this);
            Asteroids.Update(delta, Dead);

            DeleteObjects(Dead);

            if (PendingDocks.Count != 0)
            {
                List<ClientId> leaving = new();
                for (int dock = 0; dock < PendingDocks.Count; dock++)
                {
                    PendingDock docking = PendingDocks[dock];
                    ServerObject? @object = docking.Object.Get();
                    if (@object == null)
                    {
                        continue;
                    }
                    ServerObject? host = docking.Host.Get();
                    ObjectId hostId = ObjectId.None;
                    if (host != null && ((ServerEquippedObject)host).CommonEquippedObject().Base == BaseId.None)
                    {
                        hostId = host.GetId();
                    }

                    DockedMessage message = new();
                    message.Ship = @object.GetId();
                    message.Target = docking.Target;
                    message.Host = hostId;
                    message.Landed = docking.Lands;
                    if (docking.Lands)
                    {
                        foreach (var observer in Observers)
                        {
                            observer.Land(@object.GetId(), hostId, docking.Target);
                        }
                        Controllers.SendToAll(message);

                        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
                        if (client == ClientId.None)
                        {
                            @object.ObjectDestroyed(DestroyType.Vanish, ObjectId.None);
                        }
                        else
                        {
                            leaving.Add(client);
                        }
                    }
                    else
                    {
                        Controllers.SendToAll(message);
                    }
                }

                foreach (ClientId client in leaving)
                {
                    Leave(client, SystemId.None);
                }
                foreach (var docking in PendingDocks)
                {
                    docking.Delete();
                }
                PendingDocks.Clear();
            }

            if (!GameMode.IsSinglePlayer() && Observers.Count != 0)
            {
                MetaNode<ServerObject>? node = null;
                while (Bullets.Traverse(ref node))
                {
                    ((Beam)node.RequiredData.CommonSimpleObject()).Move(delta);
                }

                PhysicsSystem.Update(System.GetId(), delta);
                ProcessCollisions();
            }

            if (total - elapsed < delta)
            {
                delta = (float)(total - elapsed);
            }
        }

        foreach (var observer in Observers)
        {
            observer.Update(total);
        }

        SortedDictionary<ClientId, ReputationGroupId>? changed = Reputation.GetChangedAffiliationClientMap();
        if (changed == null)
        {
            return;
        }

        foreach (ClientId client in changed.Keys)
        {
            ObjectId ship = ServerModule.Current.Players[client].Ship;
            ReputationGroupId affiliation = ReputationGroupId.None;
            int vibe = ServerModule.Current.Players[client].ReputationId;
            Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);

            if (ship != ObjectId.None)
            {
                ServerObject? @object = ServerSpace.FindGameObject(ship);
                foreach (var observer in Observers)
                {
                    if (observer.Knows(@object))
                    {
                        ServerModule.Current.Client.SendShipAffiliation(observer.Client, ship, affiliation);
                    }
                }
            }
            else
            {
                ServerModule.Current.Client.SendShipAffiliation(client, ObjectId.None, affiliation);
            }
        }
        changed.Clear();
    }

    public void AddActive(ServerObject @object)
    {
        if (@object.GetObjectType().IsSolar)
        {
            Active.Append(@object);
        }
    }

    public void RemoveActive(ServerObject @object)
    {
        MetaNode<ServerObject>? node = null;
        while (Active.Traverse(ref node))
        {
            if (node.Data == @object)
            {
                Active.Remove(ref node);
                return;
            }
        }
    }

    public ServerObject? FindSolar(uint nickname)
    {
        MetaNode<ServerObject>? node = null;
        while (Solars.Traverse(ref node))
        {
            if (((Solar)node.RequiredData.CommonSimpleObject()).Nickname == nickname)
            {
                return node.Data;
            }
        }
        return null;
    }

    public ServerObject? Find(ObjectId id)
    {
        if (!id.IsValid)
        {
            return null;
        }

        if (id.IsStatic)
        {
            foreach (ObjectList list in new ObjectList[] { Solars, Asteroids })
            {
                MetaNode<ServerObject>? node = list.Find(id);
                if (node != null)
                {
                    return node.Data;
                }
            }
        }
        else
        {
            foreach (ObjectList list in new ObjectList[] { Ships, Loot, Guided, Mines, CounterMeasures })
            {
                MetaNode<ServerObject>? node = list.Find(id);
                if (node != null)
                {
                    return node.Data;
                }
            }
        }
        return null;
    }

    public ServerObject? Find(ObjectId id, ObjectTypeSet types)
    {
        if (!id.IsValid)
        {
            return null;
        }

        if (types == ObjectTypeSet.All)
        {
            return Find(id);
        }

        ObjectList list;
        if (types.Overlaps(ObjectTypeSet.Ships))
        {
            list = Ships;
        }
        else if (types.Contains(ObjectType.Loot))
        {
            list = Loot;
        }
        else if (types.Overlaps(ObjectTypeSet.Solars))
        {
            list = Solars;
        }
        else if (types.Contains(ObjectType.Mine))
        {
            list = Mines;
        }
        else if (types.Contains(ObjectType.Guided))
        {
            list = Guided;
        }
        else if (types.Contains(ObjectType.Countermeasure))
        {
            list = CounterMeasures;
        }
        else if (types.Overlaps(ObjectTypeSet.Asteroids))
        {
            list = Asteroids;
        }
        else
        {
            return null;
        }

        MetaNode<ServerObject>? node = list.Find(id);
        return node != null ? node.Data : null;
    }

    public void JumpOut(ServerObject @object, ServerEquippedObject gate)
    {
        ServerShip ship = (ServerShip)@object;
        if (ship.JumpGate != ObjectId.None)
        {
            return;
        }

        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            if (node.RequiredData.CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
            {
                continue;
            }

            BehaviorManager? behavior = ((Ship)node.RequiredData.CommonSimpleObject()).GetBehaviorInterface();
            if (behavior != null)
            {
                ObjectGoneEvent gone = new();
                gone.Ship = @object.GetId();
                gone.Gate = gate.GetId();
                gate.QueryObjectType(ref gone.GateType);

                behavior.Receive(gone);
            }
        }

        JumpOutMessage jumpOut = new();
        jumpOut.Ship = @object.GetId();
        jumpOut.Gate = gate.GetId();
        jumpOut.System = System.GetId();
        Controllers.SendToAll(jumpOut);

        foreach (var observer in Observers)
        {
            observer.SwitchOut(@object.GetId(), gate.GetId());
        }

        ship.JumpGate = gate.GetId();

        bool gateOrHole = gate.GetObjectType() is ObjectType.JumpGate or ObjectType.JumpHole;
        if (@object.CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            if (GameMode.IsSinglePlayer())
            {
                ((Ship)@object.CommonSimpleObject()).LaunchClear = false;
            }
            else
            {
                ((Ship)@object.CommonSimpleObject()).EnableCollisions(false);
                ship.JumpTimer = gateOrHole ? JumpTime : NoJumpTime;
            }
        }
        else if (gateOrHole)
        {
            Invulnerability invulnerability = default;
            invulnerability.Id = InvincibilityReason.Docking;
            invulnerability.Invulnerable = true;
            invulnerability.PlayerProof = true;
            invulnerability.MaxHitPointsLoss = 0.0f;
            @object.SetInvulnerability(invulnerability);
        }
    }

    public void JumpIn(ServerObject ship, ServerObject? gate, in Vector position, in Matrix3 orientation)
    {
        ObjectType type = ObjectType.None;
        if (gate != null)
        {
            type = gate.GetObjectType();
        }

        if (ship.CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            if (type is ObjectType.JumpGate or ObjectType.JumpHole)
            {
                ((Ship)ship.CommonSimpleObject()).JumpIn(ship, position, orientation, 0.5f);
            }
            else if (type == ObjectType.AirlockGate)
            {
                ((Ship)ship.CommonSimpleObject()).AirlockIn(position, orientation);
            }
        }

        SystemSwitchInPacket packet = new();
        packet.Ship = ship.GetId();
        packet.GateType = type;
        packet.Position = position;
        packet.Orientation = new Quaternion(orientation);
        foreach (var observer in Observers)
        {
            if (observer.Knows(ship))
            {
                ServerModule.Current.Client.SendSystemSwitchIn(observer.Client, packet);
            }
        }
    }

    public void FindDocking(List<SpaceObject> objects, BaseId @base)
    {
        MetaNode<ServerObject>? node = null;
        while (Solars.Traverse(ref node))
        {
            ServerObject @object = node.RequiredData;
            Solar solar = (Solar)@object.CommonSimpleObject();
            if (solar.DockTarget != BaseId.None)
            {
                if (@base == BaseId.None || solar.DockTarget == @base)
                {
                    objects.Add(@object);
                }
            }
            else if (solar.IsSystemGate() && @base == BaseId.None)
            {
                objects.Add(@object);
            }
        }

        node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node.RequiredData;
            EquippedObject eqobj = (EquippedObject)@object.CommonSimpleObject();
            if (eqobj.DockTarget != BaseId.None && (@base == BaseId.None || eqobj.DockTarget == @base))
            {
                objects.Add(@object);
            }
        }
    }

    public void Launch(ServerObject ship, ServerEquippedObject from, int dock)
    {
        if (ship.CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
        {
            GameLog.Error("StarSystem.Launch called on a player!");
            return;
        }

        ((Ship)ship.CommonSimpleObject()).Launch(ship, from.CommonEquippedObject(), dock);
        ((ServerShip)ship).SetLaunchInvulnerable();
    }

    public void RemoveObject(ObjectId id)
    {
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            node.RequiredData.NotifyBehavior(id);
        }

        node = null;
        while (Solars.Traverse(ref node))
        {
            node.RequiredData.NotifyBehavior(id);
        }
    }

    public void RemoveShip(ServerObject ship, PhysicsSystem.CreateParameters? parameters)
    {
        ClientId client = ship.CommonSimpleObject().GetOwnerPlayer();
        foreach (var observer in Observers)
        {
            if (observer.Client != client)
            {
                observer.DestroyObject(ship, DestroyType.Vanish);
            }
        }

        ServerSpace.ForgetObject(ship.GetId());

        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            if (node.Data == ship)
            {
                Ships.Remove(ref node);
                break;
            }
        }

        ship.Disconnect(parameters);
    }

    public void AddShip(ServerObject ship, PhysicsSystem.CreateParameters parameters, in Vector position, in Matrix3 orientation)
    {
        parameters.System = GetId();

        SimpleObject commonObject = ship.CommonSimpleObject();
        commonObject.Transform.Translation = position;
        commonObject.Transform.Orientation = orientation;
        EngineHost.Engine.UpdateInstance(commonObject.Index, 0.0f);

        ship.Connect(this, parameters);
        Ships.Add(ship);

        ShipCreateInfo creation = new();
        Ship? cship = ship.GetCommonObject() as Ship;
        if (cship != null)
        {
            FillShipInfo(creation, cship);
        }

        foreach (var observer in Observers)
        {
            creation.Flagged = ship.HasFlag(observer.Client);
            observer.CreateShip(creation, ship);
        }
    }

    public void QueueDock(ServerObject? @object, ServerEquippedObject? host, BaseId target, bool lands)
    {
        PendingDock docking = new();
        docking.Object.CopyFrom(@object);
        docking.Host.CopyFrom(host);
        docking.Target = target;
        docking.Lands = lands;
        PendingDocks.Add(docking);
    }

    public bool Activate(ServerObject? @object, bool active, uint index)
    {
        ServerEquippedObject? eqobj = @object as ServerEquippedObject;
        if (eqobj == null)
        {
            return false;
        }

        ActivateResult state = eqobj.Activate(active, index);
        if (state == ActivateResult.NoDockingPoint)
        {
            return false;
        }

        if (state == ActivateResult.Changed)
        {
            bool solar = eqobj.CommonSimpleObject() is Solar;

            ActivateObjectPacket packet = new();
            packet.Id = eqobj.GetId();
            packet.Active = active;
            packet.DockPointOrShip = index;
            foreach (var observer in Observers)
            {
                if (solar || observer.Knows(eqobj))
                {
                    ServerModule.Current.Client.SendActivateObject(observer.Client, packet);
                }
            }
        }
        return true;
    }

    public void MunitionCollision(MunitionCollisionInfo collision)
    {
        ServerObject? target = Find(collision.Target);
        ServerObject? attacker = Find(collision.Attacker);
        if (!ServerModule.Current._allowPvp && attacker != null && attacker.IsPlayer() && (target == null || target.IsPlayer()))
        {
            return;
        }
        if (target == null || target.IsDead())
        {
            return;
        }

        Archetype.Equipment? munition = Archetype.GetEquipment(collision.Munition);
        if (munition == null || munition.GetClassType() != Archetype.ClassType.Munition)
        {
            return;
        }

        MunitionImpact impact = new() { Munition = (Archetype.Munition)munition };
        impact.AttackerId = collision.Attacker;
        impact.SubObject = (ushort)collision.TargetSubObject;

        DamageList damage = new();
        ObjectType type = impact.Munition.Type;
        if (type == ObjectType.Bullet)
        {
            damage.SetCause(DamageCause.Gun);
        }
        else
        {
            damage.SetCause(type == ObjectType.Guided ? DamageCause.GuidedHit : DamageCause.Collision);
        }
        damage.SetInflictorId(collision.Attacker);
        if (attacker != null)
        {
            damage.SetInflictorOwnerPlayer(attacker.CommonSimpleObject().GetOwnerPlayer());
        }

        target.ProcessMunitionImpact(impact, damage);
        target.ApplyDamageList(damage);
    }

    public void BadlandsCollision(in BadlandsCollisionInfo collision)
    {
        ServerObject? @object = Find(collision.Object);
        if (@object != null && !@object.IsDead() && !@object.IsInvulnerable())
        {
            @object.ObjectDestroyed(DestroyType.Fuse, collision.Mine);
        }
    }

    public void ObjectCollision(in ObjectCollisionInfo collision, ServerObject? @object)
    {
        ServerObject? other = Find(collision.Attacker);
        if (!ServerModule.Current._allowPvp && other != null && other.IsPlayer() && (@object == null || @object.IsPlayer()))
        {
            return;
        }
        if (@object == null || @object.IsDead())
        {
            return;
        }

        DamageHit hit = default;
        hit.SubObject = (ushort)collision.TargetSubObject;
        hit.Damage = collision.Damage;
        hit.AttackerId = collision.Attacker;

        DamageList damage = new();
        damage.SetCause(DamageCause.Collision);
        damage.SetInflictorId(hit.AttackerId);
        if (other != null)
        {
            damage.SetInflictorOwnerPlayer(other.CommonSimpleObject().GetOwnerPlayer());
        }

        @object.ProcessDamageHit(hit, damage);
        @object.ApplyDamageList(damage);
    }

    public void FindCollider(GameObject @object, uint part, ref ServerObject? found, ref ushort subObject)
    {
        found = null;
        subObject = SubObjectIds.None;

        SimpleObject? root = Hierarchy.GetRoot(@object) as SimpleObject;
        if (root == null)
        {
            return;
        }

        if (root is not Beam)
        {
            found = Find(root.GetId());
        }
        else
        {
            MetaNode<ServerObject>? node = null;
            while (Bullets.Traverse(ref node))
            {
                if (node.RequiredData.GetCommonObject() == @object)
                {
                    found = node.RequiredData;
                    break;
                }
            }
        }

        if (found == null)
        {
            return;
        }

        EquippedObject? eqobj = AsEquippedObject(found);
        if (eqobj == null)
        {
            subObject = SubObjectIds.Root;
            return;
        }

        int instance = @object.PartToInstance(part);
        if (instance == -1)
        {
            instance = @object.GetIndex();
        }
        subObject = eqobj.InstanceToSubObjectId(instance);

        if (!SubObjectIds.IsShieldId(subObject))
        {
            ShieldEquip? shield = ShieldEquip.Cast(eqobj.EquipManager.FindFirst(EquipType.Shield));
            if (shield != null && shield.IsFunctioning())
            {
                subObject = shield.GetId();
            }
        }
    }

    public void ProcessCollisions()
    {
        MetaNode<ServerObject>? node = null;
        while (Bullets.Traverse(ref node))
        {
            PhysicsSystem.GenerateCollisions((Beam)node.RequiredData.CommonSimpleObject());
        }

        PhysicsSystem.GetCollisions(GetId(), out global::System.ReadOnlySpan<PhysicsSystem.CollisionEvent> events);
        for (int eventIndex = 0; eventIndex < events.Length; eventIndex++)
        {
            PhysicsSystem.CollisionEvent @event = events[eventIndex];

            ServerObject? first = null;
            ushort subA = 0;
            FindCollider(RequireCollider(@event.ObjectA), @event.PartA, ref first, ref subA);
            if (first == null)
            {
                continue;
            }

            ServerObject? second = null;
            ushort subB = 0;
            FindCollider(RequireCollider(@event.ObjectB), @event.PartB, ref second, ref subB);
            if (second == null)
            {
                continue;
            }

            ObjectCollision collision = new() { Other = second };
            collision.OtherSubObject = subB;
            first.ProcessCollision(collision);

            ObjectCollision reverse = new() { Other = first };
            reverse.OtherSubObject = subA;
            second.ProcessCollision(reverse);
        }
    }

    public override SpaceObject? FindObject(ObjectId id)
    {
        return Find(id);
    }

    public override SpaceObject? Traverse(SpaceObjectDatabase.Iterator iterator)
    {
        SpaceObject? @object = null;
        if (iterator.Types.Overlaps(ObjectTypeSet.Ships) &&
            (@object = TraverseList(iterator.Types, Ships, ref iterator.Node, ref iterator.List, !iterator.Types.IsSupersetOf(ObjectTypeSet.Ships))) != null)
        {
            return @object;
        }
        if (iterator.Types.Overlaps(ObjectTypeSet.Solars) &&
            (@object = TraverseList(iterator.Types, Solars, ref iterator.Node, ref iterator.List, !iterator.Types.IsSupersetOf(ObjectTypeSet.Solars))) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Loot) && (@object = TraverseList(iterator.Types, Loot, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Guided) && (@object = TraverseList(iterator.Types, Guided, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Bullet) && (@object = TraverseList(iterator.Types, Bullets, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Mine) && (@object = TraverseList(iterator.Types, Mines, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Countermeasure) && (@object = TraverseList(iterator.Types, CounterMeasures, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if (iterator.Types.Contains(ObjectType.Asteroid))
        {
            @object = TraverseList(iterator.Types, Asteroids, ref iterator.Node, ref iterator.List, false);
        }
        return @object;
    }

    public void SendCargo(ServerObject @object)
    {
        foreach (var observer in Observers)
        {
            if (@object.CommonSimpleObject().GetOwnerPlayer() != observer.Client)
            {
                observer.SendEquipment(@object);
            }
        }
    }

    public void SpawnLoot(in Vector position, ArchetypeId crate, ArchetypeId contents, uint units)
    {
        LootLaunch loot = new();
        loot.Id = IdMaker.GetInstance().AllocateObjectId();
        Archetype.Equipment? item = Archetype.GetEquipment(contents);
        if (item == null)
        {
            return;
        }
        loot.Contents = item;

        loot.ContentsHitPoints = loot.Contents.HitPoints;
        loot.Units = units;
        Archetype.Equipment? container = null;
        if (crate != ArchetypeId.None)
        {
            container = Archetype.GetEquipment(crate);
        }
        if (container == null)
        {
            container = item.GetLootAppearance();
        }
        if (container == null)
        {
            return;
        }
        loot.Crate = container;

        loot.HitPoints = loot.Crate.HitPoints;
        loot.Position = position;
        loot.Orientation = Matrix3.Identity;
        loot.Velocity = RandomPoints.InsideSphere(20.0f);
        loot.AngularVelocity = RandomPoints.InsideSphere(3.0f);
        CreateLoot(ObjectId.None, LootKind.Spawned, [loot], 1);
    }

    public void SendComm(ObjectId sender, ObjectId receiver, uint voice, Costume costume, StringId name, global::System.ReadOnlySpan<uint> lines, int lineCount, StringId type, float radioSilence, bool global)
    {
        Vector position = default;
        bool noSender = !sender.IsValid;
        if (!noSender)
        {
            ServerObject? @object = Find(sender);
            if (@object == null)
            {
                return;
            }
            position = @object.GetPosition();
        }

        foreach (var observer in Observers)
        {
            ClientId client = observer.Client;
            if (!ServerModule.Current.Players.IsLoggedIn(client))
            {
                continue;
            }

            ObjectId ship = ServerModule.Current.Players[client].Ship;
            if (noSender)
            {
                if (GameApi.SinglePlayer() || receiver == ship || global)
                {
                    observer.SendComm(sender, receiver, voice, costume, name, lines, lineCount, type, radioSilence);
                }
            }
            else if (receiver == ship)
            {
                observer.SendComm(sender, receiver, voice, costume, name, lines, lineCount, type, radioSilence);
                if (!global)
                {
                    return;
                }
            }
            else if (global)
            {
                ServerObject? @object = Find(ship);
                if (@object != null && (@object.GetPosition() - position).MagnitudeSquared() <= GlobalCommRangeSquared)
                {
                    observer.SendComm(sender, receiver, voice, costume, name, lines, lineCount, type, radioSilence);
                }
            }
        }
    }

    public void GoTradelane(ObjectId ship, ObjectId firstRing, ObjectId secondRing, bool instant)
    {
        ClientId client = ClientId.None;
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node.RequiredData;
            if (@object.GetId() == ship)
            {
                client = @object.CommonSimpleObject().GetOwnerPlayer();

                TradelaneEnterMessage message = new();
                message.Ship = ship;
                message.FirstRing = firstRing;
                message.SecondRing = secondRing;
                message.System = System.GetId();
                Controllers.SendToAll(message);

                Ship? cship = @object.GetCommonObject() as Ship;
                if (cship != null)
                {
                    cship.UseTradelane(true);
                }
            }
            else if (@object.CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
            {
                BehaviorManager? behavior = ((Ship)@object.CommonSimpleObject()).GetBehaviorInterface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.Ai.TradelaneEvent @event = new();
                    @event.Enter = true;
                    @event.ExitLane = false;
                    @event.Instant = instant;
                    @event.Ship = ship;
                    @event.EntryRing = firstRing;
                    @event.NextRing = secondRing;
                    behavior.Receive(@event);
                }
            }
        }

        GoTradelaneRequest request = new();
        request.Ship = ship;
        request.FirstRing = firstRing;
        request.SecondRing = secondRing;
        request.Instant = instant;
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ServerModule.Current.Client.SendGoTradelane(observer.Client, request);
            }
        }
    }

    public void StopTradelane(ObjectId ship, ObjectId firstRing, ObjectId secondRing)
    {
        ClientId client = ClientId.None;
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node.RequiredData;
            if (@object.GetId() == ship)
            {
                client = @object.CommonSimpleObject().GetOwnerPlayer();

                TradelaneLeaveMessage message = new();
                message.Ship = ship;
                message.FirstRing = firstRing;
                message.SecondRing = secondRing;
                message.System = System.GetId();
                Controllers.SendToAll(message);

                Ship? cship = @object.GetCommonObject() as Ship;
                if (cship != null)
                {
                    cship.UseTradelane(false);
                }
            }

            if (@object.CommonSimpleObject().GetOwnerPlayer() == ClientId.None && !@object.IsDead())
            {
                BehaviorManager? behavior = ((Ship)@object.CommonSimpleObject()).GetBehaviorInterface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.Ai.TradelaneEvent @event = new();
                    @event.Enter = false;
                    @event.ExitLane = false;
                    @event.Instant = false;
                    @event.Ship = ship;
                    @event.EntryRing = firstRing;
                    @event.NextRing = ObjectId.None;
                    behavior.Receive(@event);
                }
            }
        }

        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ServerModule.Current.Client.SendStopTradelane(observer.Client, ship, firstRing);
            }
        }
    }

    public void GunsFired(ObjectId shooter, List<ushort> guns, in Vector target, ClientId client)
    {
        FireWeaponRequest request = new();
        request.Object = shooter;
        request.Target = target;
        request.HardpointIds.AddRange(guns);
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(shooter))
            {
                ServerModule.Current.Client.SendFireWeapon(observer.Client, request);
            }
        }
    }

    public void ActivateEquipment(ObjectId ship, ushort id, bool activate, ClientId client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ActivateEquipmentRequest request = new();
                request.Ship = ship;
                request.Id = id;
                request.Activate = activate;
                ServerModule.Current.Client.SendActivateEquipment(observer.Client, request);
            }
        }
    }

    public void ToggleCruise(ObjectId ship, bool activate, bool disrupted, ClientId client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ActivateCruiseRequest request = new();
                request.Ship = ship;
                request.Activate = activate;
                request.Disrupted = disrupted;
                ServerModule.Current.Client.SendActivateCruise(observer.Client, request);
            }
        }
    }

    public void ToggleThrusters(ObjectId ship, bool activate, ClientId client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ActivateThrustersRequest request = new();
                request.Ship = ship;
                request.Activate = activate;
                ServerModule.Current.Client.SendActivateThrusters(observer.Client, request);
            }
        }
    }

    public void SetGunTarget(ObjectId ship, ushort gun, SpaceObject? target, ushort subTarget, ClientId client)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object == null)
        {
            return;
        }

        foreach (var observer in Observers)
        {
            if (observer.Client == client)
            {
                continue;
            }

            ObjectType type = ObjectType.None;
            @object.QueryObjectType(ref type);
            if (type.IsSolar || observer.Knows(@object))
            {
                SetTargetRequest request = new();
                request.Ship = ship;
                request.Target = target != null ? target.GetId() : ObjectId.None;
                request.SubObjectId = subTarget;
                request.Slot = gun;
                ServerModule.Current.Client.SendSetTarget(observer.Client, request);
            }
        }
    }

    public void BurnFuse(BurnFusePacket packet)
    {
        foreach (var observer in Observers)
        {
            if (observer.Knows(packet.Object))
            {
                ServerModule.Current.Client.SendBurnFuse(observer.Client, packet);
            }
        }
    }

    public void TractorObjects(ClientId client, TractorRequest request)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client == client || !observer.Knows(request.Ship))
            {
                continue;
            }

            TractorRequest packet = new();
            packet.Ship = request.Ship;
            packet.Tractor = request.Tractor;
            foreach (ObjectId @object in request.Objects)
            {
                if (observer.Knows(@object))
                {
                    packet.Objects.Add(@object);
                }
            }
            ServerModule.Current.Client.SendTractorObjects(observer.Client, packet);
        }
    }

    public ushort AddCargo(ServerObject @object, ArchetypeId archetypeId, uint count, float status, bool mission)
    {
        ServerEquippedObject equippedObject = (ServerEquippedObject)@object;
        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
        CargoEquip? cargo = null;

        Equip? stack = null;
        if (GoodList.IsCombinable(archetypeId) && !mission)
        {
            EquippedObject eqobj = equippedObject.CommonEquippedObject();
            EquipTraverser traverser = new(EquipType.Cargo);
            for (Equip? equipment = eqobj.EquipManager.Traverse(traverser); equipment != null; equipment = eqobj.EquipManager.Traverse(traverser))
            {
                if (equipment.GetArchetype().GetId() == archetypeId)
                {
                    stack = equipment;
                    break;
                }
            }

            if (stack != null && ((CargoEquip)stack).GetCount() == 0)
            {
                eqobj.EquipManager.CleanUp();
                stack = null;
            }
        }

        if (stack != null)
        {
            cargo = (CargoEquip)stack;
            cargo.AddToStack(count, status);
            if (ServerModule.Current.Players.IsLoggedInShipOwner(client, @object.GetId()))
            {
                ServerModule.Current.Players[client].AddCargo(archetypeId, (int)count, status, false, false);
            }
        }
        else
        {
            ushort id;
            if (ServerModule.Current.Players.IsLoggedInShipOwner(client, @object.GetId()))
            {
                id = ServerModule.Current.Players[client].AddCargo(archetypeId, (int)count, status, mission, false);
            }
            else
            {
                id = ((ServerShip)@object).AllocateEquipmentId();
            }

            EquipmentItem item = new();
            item.SetId(id);
            item.SetArchetypeId(archetypeId);
            item.SetCount((int)count);
            item.SetStatus(status);
            item.SetEquipped(false);
            item.SetTemporary(mission);
            item.MakeInternal();
            if (equippedObject.CommonEquippedObject().AddItem(item))
            {
                cargo = CargoEquip.Cast(equippedObject.CommonEquippedObject().EquipManager.FindById(id));
            }
        }

        EquipmentItem cargoItem = new();
        if (cargo != null && cargo.GetEquipmentItem(cargoItem))
        {
            foreach (var observer in Observers)
            {
                if (observer.Knows(@object))
                {
                    ServerModule.Current.Client.SendObjectCargoUpdate(observer.Client, @object.GetId(), cargoItem);
                }
            }
        }
        else
        {
            GameLog.Error("StarSystem.AddCargo: failed to get the client's cargo description.");
        }

        return cargo != null ? cargo.GetId() : SubObjectIds.None;
    }

    public void RemoveCargo(ServerObject @object, ushort id, uint count)
    {
        Equip? equipment = ((ServerEquippedObject)@object).CommonEquippedObject().EquipManager.FindById(id);
        CargoEquip? cargo = equipment != null ? CargoEquip.Cast(equipment) : null;
        if (cargo == null || cargo.GetCount() == 0)
        {
            return;
        }

        EquipmentItem item = new();
        cargo.GetEquipmentItem(item);
        cargo.RemoveFromStack(count);
        item.SetCount((int)cargo.GetCount());
        item.SetStatus(cargo.GetRelativeHealth());

        ClientId client = @object.CommonSimpleObject().GetOwnerPlayer();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, @object.GetId()))
        {
            ServerModule.Current.Players[client].RemoveItem(id, (int)count, false);
        }

        foreach (var observer in Observers)
        {
            if (observer.Knows(@object))
            {
                ServerModule.Current.Client.SendObjectCargoUpdate(observer.Client, @object.GetId(), item);
            }
        }
    }

    public void TractorIn(ServerObject @object, ServerEquippedObject ship, int count, ushort tractor)
    {
        Loot cloot = (Loot)@object.CommonSimpleObject();
        Archetype.Equipment contents = cloot.RequiredContents;
        ArchetypeId archetypeId = contents.GetId();
        uint units = cloot.Units;
        uint taken = (uint)count;
        if (taken > units)
        {
            taken = units;
        }

        float status = 1.0f;
        if (!GoodList.IsCombinable(archetypeId))
        {
            status = cloot.ContentsHitPoints / contents.HitPoints;
        }
        else if (contents.GetClassType() == Archetype.ClassType.Commodity &&
            ((Archetype.Commodity)contents).GetDecayPerSecond() > 0.0f && taken == units)
        {
            float hitPts = cloot.ContentsHitPoints - ((ServerLoot)@object).DecayedHitPoints;
            status = (hitPts < 0.0f ? 0.0f : hitPts) / contents.HitPoints;
        }

        ushort id = AddCargo(ship, archetypeId, taken, status, cloot.Temporary);

        TractoredMessage message = new();
        message.Loot = @object.GetId();
        message.Ship = ship.GetId();
        message.Good = GoodList.GetGoodId(archetypeId);
        message.CargoId = id;
        message.Count = taken;
        Controllers.SendToAll(message);

        ItemTractoredPacket packet = new();
        packet.Loot = @object.GetId();
        packet.Ship = ship.GetId();
        packet.Tractor = tractor;
        packet.Count = (ushort)taken;
        foreach (var observer in Observers)
        {
            if (observer.Knows(packet.Ship))
            {
                ServerModule.Current.Client.SendItemTractored(observer.Client, packet);
            }
        }

        if (taken != units)
        {
            cloot.Units = units - taken;
            return;
        }

        if (ship.CommonSimpleObject().GetOwnerPlayer() == ClientId.None || !GameMode.IsSinglePlayer())
        {
            TractorEquip? beam = TractorEquip.Cast(((Ship)ship.CommonSimpleObject()).EquipManager.FindById(tractor));
            if (beam != null)
            {
                beam.RemoveTarget(@object.GetId());
            }
        }
        @object.ObjectDestroyed(DestroyType.Tractored, ship.GetId());
        cloot.Units = 0;
    }

    public void UseItem(ServerObject ship, ushort id, uint count)
    {
        ClientId client = ship.CommonSimpleObject().GetOwnerPlayer();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, ship.GetId()))
        {
            ServerModule.Current.Players[client].RemoveItem(id, (int)count, false);
        }

        UseItemPacket packet = new();
        packet.Ship = ship.GetId();
        packet.Id = id;
        packet.Count = (ushort)count;
        foreach (var observer in Observers)
        {
            if (observer.Knows(packet.Ship))
            {
                ServerModule.Current.Client.SendUseItem(observer.Client, packet);
            }
        }
    }

    public void JettisonCargo(ServerObject ship, ushort id, uint count)
    {
        ClientId client = ship.CommonSimpleObject().GetOwnerPlayer();
        ObjectId shipId = ship.GetId();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, shipId))
        {
            ServerModule.Current.Players[client].RemoveItem(id, (int)count, false);
        }

        JettisonCargoRequest request = new();
        request.Ship = shipId;
        request.Slot = id;
        request.Count = count;
        foreach (var observer in Observers)
        {
            if (observer.Knows(request.Ship))
            {
                ServerModule.Current.Client.SendJettisonCargo(observer.Client, request);
            }
        }
    }

    public static void FillShipInfo(ShipCreateInfo creation, Ship ship)
    {
        creation.UsingTradelane = ship.IsUsingTradelane();
        creation.ArchetypeId = ship.GetArchetype().GetId();
        creation.Position = ship.GetPosition();
        creation.Orientation = new Quaternion(ship.GetOrientation());
        creation.Velocity = ship.GetVelocity();
        creation.AngularVelocity = ship.GetAngularVelocity();
        creation.Id = ship.GetId();
        creation.Loadout = 0;
        ship.GetEquipmentItems(creation.Equipment);
        ship.GetCollisionGroupStates(creation.CollisionGroups);
        creation.Vibe = ship.Vibe;
        creation.Costume = ship.CommCostume;
        creation.VoiceId = ship.VoiceId;
        creation.OwnerPlayer = ship.GetOwnerPlayer();
        creation.Base = ship.Base;
        creation.GroupId = ship.PlayerGroupId;
        creation.HitPoints = FloatToInt(ship.GetHitPoints());

        uint rank = 0;
        Reputation.Vibe.GetRank(ship.Vibe, ref rank);
        creation.Rank = rank;
    }

    public static void FillSolarInfo(SolarCreateInfo creation, Solar solar)
    {
        creation.ArchetypeId = solar.GetArchetype().GetId();
        creation.Position = solar.GetPosition();
        creation.Orientation = new Quaternion(solar.GetOrientation());
        creation.Id = solar.GetId();
        creation.Loadout = 0;
        solar.GetEquipmentItems(creation.Equipment);
        solar.GetCollisionGroupStates(creation.CollisionGroups);
        creation.Vibe = solar.Vibe;
        creation.Costume = solar.CommCostume;
        creation.VoiceId = solar.VoiceId;
        creation.Base = solar.Base;
        creation.Dynamic = solar.Dynamic;
        creation.HitPoints = FloatToInt(solar.GetHitPoints());
    }

    public static void FillLootInfo(CreateLootItem item, Loot loot)
    {
        item.Id = loot.GetId();
        item.ContentsArchetypeId = loot.RequiredContents.GetId();
        item.ContentsHitPoints = loot.ContentsHitPoints;
        item.Units = loot.Units;
        item.ArchetypeId = loot.GetArchetype().GetId();
        item.HitPoints = loot.GetHitPoints();

        StringId name = loot.GetName();
        if (name != loot.RequiredContents.IdsName)
        {
            item.Name = name;
        }

        item.Position = loot.GetPosition();
        item.Orientation = new Quaternion(loot.GetOrientation());
        item.Velocity = loot.GetVelocity();
        item.Temporary = loot.Temporary;
    }

    public static void FillProjectileInfo(CreateMinePacket packet, Projectile projectile)
    {
        packet.Id = projectile.GetId();
        packet.ArchetypeId = projectile.GetArchetype().GetId();
        packet.LauncherId = SubObjectIds.None;
        packet.Orientation = new Quaternion(projectile.GetOrientation());
        packet.OwnerId = projectile.GetOwner();
        packet.Position = projectile.GetPosition();
        packet.Velocity = projectile.GetVelocity();
    }

    public static void FillGuidedInfo(CreateGuidedPacket packet, Guided guided)
    {
        packet.ArchetypeId = guided.GetArchetype().GetId();
        packet.Id = guided.GetId();
        packet.Position = guided.GetPosition();
        packet.Orientation = new Quaternion(guided.GetOrientation());
        packet.OwnerId = guided.GetOwner();
        packet.TargetId = guided.GetTarget() is { } target ? target.GetId() : ObjectId.None;
        packet.TargetSubObject = guided.GetSubTarget();
        packet.LauncherId = SubObjectIds.None;
    }

    internal const float JumpTime = 12.0f;

    internal const float NoJumpTime = 0.0f;

    internal const float MaxStep = 0.2f;

    internal const float ActiveRange = 10000.0f;

    internal const float GlobalCommRangeSquared = 100000000.0f;

    internal static void DestructObserver(Observer observer)
    {
        foreach (var remote in observer.Remotes)
        {
            remote.Delete();
        }
    }

    internal static bool CollisionFilter(GameObject? objectA, GameObject? objectB)
    {
        if (GameMode.IsSinglePlayer())
        {
            return true;
        }

        if (objectA == null || objectB == null)
        {
            return true;
        }

        return objectA is Munition || objectB is Munition;
    }

    internal static SpaceObject? TraverseList(ObjectTypeSet types, ObjectList objects, ref object? node, ref object? list, bool filtered)
    {
        if (list != null && !ReferenceEquals(list, objects))
        {
            return null;
        }

        MetaNode<ServerObject>? current = (MetaNode<ServerObject>?)node;
        ServerObject? @object = null;
        while (objects.Traverse(ref current))
        {
            ObjectType type = ObjectType.None;
            if (!filtered || (current.RequiredData.QueryObjectType(ref type) == ObjectResult.Ok && types.Contains(type)))
            {
                @object = current.RequiredData;
                break;
            }
        }

        if (@object != null)
        {
            node = current;
            list = objects;
        }
        else
        {
            node = null;
            list = null;
        }
        return @object;
    }

    internal static uint RemoveDuplicates(global::System.Span<SpaceObject?> objects, uint count)
    {
        uint kept = 0;
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (objects[(int)objectIndex] == null)
            {
                continue;
            }

            for (uint otherIndex = objectIndex + 1; otherIndex < count; otherIndex++)
            {
                if (objects[(int)objectIndex] == objects[(int)otherIndex])
                {
                    objects[(int)otherIndex] = null;
                    break;
                }
            }
            objects[(int)kept++] = objects[(int)objectIndex];
        }
        return kept;
    }

    internal static void DeleteObjects(ObjectList objects)
    {
        MetaNode<ServerObject>? node = null;
        while (objects.Traverse(ref node))
        {
            ObjectId id = node.RequiredData.GetId();
            if (id != ObjectId.None)
            {
                if (id.IsStatic)
                {
                    ServerModule.Current._globalSolarMap.Remove(id);
                }
                else
                {
                    ServerModule.Current._globalNonSolarMap.Remove(id);
                }
            }

            node.RequiredData.Delete();
            node.Data = null;
        }
        objects.Free();
    }

    private static GameObject RequireCollider(GameObject? @object)
    {
        return @object ?? throw new global::System.InvalidOperationException("The collision has no object.");
    }

    private static Loadout.Map RequireLoadout(uint id)
    {
        return Loadout.Get(id) ?? throw new global::System.InvalidOperationException($"There is no loadout {id}.");
    }

    internal static EquippedObject? AsEquippedObject(ServerObject? @object)
    {
        return @object?.GetCommonObject() as EquippedObject;
    }
}
