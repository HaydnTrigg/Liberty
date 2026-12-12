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
        public uint Target;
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
        return System;
    }

    public override SpatialPartition? GetSpatial(ObjectType types)
    {
        return SolarPartition;
    }

    public Universe.StarSystem? System;
    public global::System.Collections.Generic.List<Observer> Observers = new();
    public global::System.Collections.Generic.List<StarSystem.PendingDock> PendingDocks = new();
    public SpatialPartition? SolarPartition;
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
        System = null;
        SolarPartition = null;
        Started = false;
    }

    public uint GetId()
    {
        return System!.GetId();
    }

    public void SetSystem(uint id)
    {
        System = Universe.GetSystem(id);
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

        uint id = GetId();
        PhysicsSystem.Startup(id);

        if (GameMode.IsSinglePlayer())
        {
            CreateSolars();
            AsteroidFields.Attach(id);
        }
        else
        {
            string file = "";
            Universe.GetFilename(ref file, System!.GetFile());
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

        SolarPartition = SpatialPartition.Create("BSP");
        if (SolarPartition != null)
        {
            List<SpatialPartition.Entry> entries = new();
            MetaNode<ServerObject>? node = null;
            while (Solars.Traverse(ref node))
            {
                ServerObject @object = node!.Data!;
                entries.Add(new SpatialPartition.Entry(@object, @object.GetPosition(), @object.GetCommonObject()!.GetRadius()));
            }
            SolarPartition.Build(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(entries), (uint)entries.Count);
        }

        Started = true;

        uint message = GetId();
        Controllers.SendToAll((int)ControllerMessage.SystemLoaded, message);
    }

    public void Shutdown()
    {
        if (!Started)
        {
            return;
        }
        Started = false;

        uint message = System!.GetId();
        Controllers.SendToAll((int)ControllerMessage.SystemUnloaded, message);

        FreeAll();
    }

    public void CreateSolars()
    {
        int count = 0;
        for (GameObject? @object = GameObject.FindFirst(GameObject.Class.Solar); @object != null; @object = GameObject.FindNext())
        {
            @object.AddReference();

            ServerSolar solar = new ServerSolar();
            solar.AttachCommonObject(ObjectCast.To<Solar>(@object));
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

        PhysicsSystem.Shutdown(System!.GetId());
    }

    public void FreeSolars()
    {
        DeleteObjects(Solars);

        if (SolarPartition != null)
        {
            SpatialPartition.Free(SolarPartition);
            SolarPartition = null;
        }
    }

    public void FreeAsteroids()
    {
        AsteroidFields.Unload(System!.GetId());
        CommonAsteroids.Unload(System.GetId());
        DeleteObjects(Asteroids);
    }

    public void Enter(uint client)
    {
        if (!Started)
        {
            Startup();
        }

        if ((client & ServerSpace.IdMask) == 0)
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
                ServerObject @object = solarNode!.Data!;
                Solar? solar = ObjectCast.To<Solar>(@object.GetCommonObject());
                if (solar != null && solar.Dynamic)
                {
                    SolarCreateInfo creation = new();
                    FillSolarInfo(creation, solar);
                    creation.Flagged = @object.HasFlag(client);
                    ServerModule.Current._client!.SendCreateSolar(client, creation);
                }
                else
                {
                    DamageList damage = new();
                    damage.SetCause(DamageCause.State);
                    @object.LimitDamage(damage, 1.0f);
                    if (damage.DamageEntries.Count != 0)
                    {
                        ServerModule.Current._client!.SendDamageObject(client, @object.GetId(), damage);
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
                ServerModule.Current._client!.SendSetReputation(client, reputation);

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
                        ServerModule.Current._client.SendSetTarget(client, request);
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
                            packet.Index = index;
                            ServerModule.Current._client.SendActivateObject(client, packet);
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
                FillShipInfo(creation, ObjectCast.To<Ship>(node!.Data));
                creation.Flagged = node.Data!.HasFlag(client);
                observer.CreateShip(creation, node.Data);
            }
        }
        else
        {
            while (Ships.Traverse(ref node))
            {
                if (!node!.Data!.IsDead())
                {
                    observer.AddObject(node.Data);
                }
            }
        }

        uint count = Loot.CountOfType(ObjectType.All);
        if (count == 0)
        {
            return;
        }

        if (GameMode.IsSinglePlayer())
        {
            CreateLootItem[] items = Arrays.New<CreateLootItem>((int)count);
            List<ServerObject?> objects = new();
            uint lootIndex = 0;
            node = null;
            while (Loot.Traverse(ref node))
            {
                FillLootInfo(items[lootIndex], ObjectCast.To<Loot>(node!.Data));
                items[lootIndex].Flagged = node.Data!.HasFlag(client);
                objects.Add(node.Data);
                lootIndex++;
            }

            CreateLootPacket packet = new();
            packet.OwnerId = 0;
            packet.Kind = 5;
            packet.Items = items;
            packet.Count = (byte)count;
            observer.CreateLoot(packet, objects);
        }
        else
        {
            node = null;
            while (Loot.Traverse(ref node))
            {
                if (!node!.Data!.IsDead())
                {
                    observer.AddObject(node.Data);
                }
            }
        }
    }

    public void RemoveObserver(uint client)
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
            ServerObject ship = node!.Data!;
            if (ship.CommonSimpleObject()!.GetOwnerPlayer() == client && !ship.IsDead())
            {
                ship.ObjectDestroyed(DestroyType.Vanish, ship.GetId());
            }
        }
    }

    public void Leave(uint client, uint toSystem)
    {
        RemoveObserver(client);
        ServerModule.Current.Players[client].FlushVisits();

        if (toSystem != 0)
        {
            SystemExitMessage message = new();
            message.Client = client;
            message.System = GetId();
            message.ToSystem = toSystem;
            Controllers.SendToAll((int)ControllerMessage.SystemExit, message);
        }

        if (GameMode.IsSinglePlayer())
        {
            Shutdown();
        }
    }

    public void RemoveClient(uint client)
    {
        RemoveObserver(client);
        ServerModule.Current.Players[client].FlushVisits();

        if (ServerModule.Current.Players[client].System != 0)
        {
            ServerModule.Current.Players[client].System = 0;

            SystemExitMessage message = new();
            message.System = GetId();
            message.Client = client;
            message.ToSystem = 0;
            Controllers.SendToAll((int)ControllerMessage.SystemExit, message);
        }

        if (GameMode.IsSinglePlayer())
        {
            Shutdown();
        }
    }

    public void GetKnownPlayers(uint client, SortedSet<uint> players)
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

    public void ShipGroupChanged(uint ship)
    {
        foreach (var observer in Observers)
        {
            observer.ShipGroupChanged(ship);
        }
    }

    public void RemoveSolar(ServerObject? solar)
    {
        ServerSpace.ForgetObject(solar!.GetId());

        MetaNode<ServerObject>? node = null;
        while (Solars.Traverse(ref node))
        {
            if (node!.Data == solar)
            {
                Solars.Remove(ref node);

                SpatialPartition? index = GetSpatial(ObjectType.Solars);
                if (index != null)
                {
                    index.Remove(solar);
                }

                Dead.Append(solar);
                return;
            }
        }
    }

    public void CreateLoot(uint owner, uint kind, global::System.ReadOnlySpan<LootLaunch> launches, uint count)
    {
        CreateLootItem[] items = Arrays.New<CreateLootItem>((int)count);
        List<ServerObject?> objects = new((int)count);

        for (uint launchIndex = 0; launchIndex < count; launchIndex++)
        {
            LootLaunch launch = launches[(int)launchIndex];

            ServerLoot @object = new ServerLoot();
            @object.CreateCommonObject(launch.Crate);

            Loot? cloot = ObjectCast.To<Loot>(@object);
            Loot.CreateParameters parameters = new();
            parameters.Id = launch.Id;
            parameters.ObjectDatabase = this;
            parameters.HitPoints = launch.HitPoints;
            parameters.Position = launch.Position;
            parameters.OwnerPlayer = 0;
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
            cloot!.Initialize(parameters);

            if ((launch.FlaggedClient & ServerSpace.IdMask) != 0)
            {
                @object.SetFlag(launch.FlaggedClient, 1);
            }

            @object.Connect(this, null);
            Loot.Add(@object);
            objects.Add(@object);

            LootCreatedMessage message = new();
            message.Id = parameters.Id;
            message.Owner = owner;
            message.Good = GoodList.GetGoodId(launch.Contents!.GetId());
            Controllers.SendToAll((int)ControllerMessage.LootCreated, message);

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
        Archetype.Root? archetype = launch.Mine;
        archetype!.Load();
        mine.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Id = idMaker.AllocateObjectId();
        if ((parameters.Id & ServerSpace.IdMask) == 0)
        {
            GameLog.Error("Failed to allocate valid ID for new mine.");
            mine.Delete();
            return;
        }

        parameters.ObjectDatabase = this;
        parameters.OwnerPlayer = 0;
        parameters.Position = launch.Position;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.AngularVelocity = RandomPoints.InsideSphere(launch.Velocity.Magnitude());
        parameters.Owner = launch.OwnerId;
        ObjectCast.To<Mine>(mine)!.Initialize(parameters);

        mine.Connect(this, null);
        mine.Start();
        Mines.Add(mine);

        CreateMinePacket packet = new();
        packet.Id = parameters.Id;
        packet.ArchetypeId = launch.Mine!.GetId();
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
        Archetype.Root? archetype = launch.CounterMeasure;
        archetype!.Load();
        counterMeasure.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Id = idMaker.AllocateObjectId();
        if ((parameters.Id & ServerSpace.IdMask) == 0)
        {
            GameLog.Error("Failed to allocate valid ID for new mine.");
            counterMeasure.Delete();
            return;
        }

        parameters.ObjectDatabase = this;
        parameters.OwnerPlayer = 0;
        parameters.Position = launch.Position;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.AngularVelocity = RandomPoints.InsideSphere(launch.Velocity.Magnitude());
        parameters.Owner = launch.OwnerId;
        ObjectCast.To<CounterMeasure>(counterMeasure)!.Initialize(parameters);

        counterMeasure.Connect(this, null);
        counterMeasure.Start();
        CounterMeasures.Add(counterMeasure);

        CreateMinePacket packet = new();
        packet.Id = parameters.Id;
        packet.ArchetypeId = launch.CounterMeasure!.GetId();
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

        uint id = idMaker.AllocateObjectId();
        if (id == 0)
        {
            GameLog.Error("Failed to allocate valid, dynamic ID for guided object.");
            return;
        }

        ServerObject? target = Find(launch.TargetId);

        ServerGuided guided = new ServerGuided();
        Archetype.Root? archetype = launch.Munition;
        archetype!.Load();
        guided.CreateCommonObject(archetype);
        archetype.Release();

        Guided.CreateParameters parameters = new();
        parameters.Id = id;
        parameters.ObjectDatabase = this;
        parameters.Position = launch.Position;
        parameters.OwnerPlayer = 0;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        parameters.Owner = launch.OwnerId;
        parameters.SubTarget = launch.TargetSubObject;
        parameters.Target = target;
        ObjectCast.To<Guided>(guided)!.Initialize(parameters);

        this.Guided.Add(guided);
        guided.Connect(this, null);
        guided.Start();

        List<ServerObject?> objects = [guided];

        CreateGuidedPacket packet = new();
        packet.ArchetypeId = launch.Munition!.GetId();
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
                MissileEvent data = new();
                data.Missile = id;

                BehaviorEvent message = new();
                message.Type = BehaviorMessage.IncomingMissile;
                message.Data = data;
                behavior.Receive(message);
            }
        }
    }

    public void LaunchProjectiles(ProjectileLaunch launch)
    {
        ServerBullet bullet = new ServerBullet();
        Archetype.Root? archetype = launch.Munition;
        archetype!.Load();
        bullet.CreateCommonObject(archetype);
        archetype.Release();

        Projectile.CreateParameters parameters = new();
        parameters.Owner = launch.OwnerId;
        parameters.Position = launch.Position;
        parameters.ObjectDatabase = this;
        parameters.Orientation = launch.Orientation;
        parameters.Velocity = launch.Velocity;
        ObjectCast.To<Beam>(bullet)!.Initialize(parameters);

        bullet.Connect(this, null);
        Bullets.Add(bullet);
    }

    public ServerObject? CreateAsteroid(uint id)
    {
        AsteroidFields.Asteroid asteroid = new AsteroidFields.Asteroid();
        asteroid.LinkCommonObject(id);
        asteroid.Connect(this, null);
        Asteroids.Add(asteroid);

        return asteroid;
    }

    public ServerObject? CreateAsteroidMine(uint id)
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
        ObjectCast.To<Solar>(solar)!.Initialize(parameters);
        Solars.Add(solar);
        archetype.Release();
        solar.Connect(this, null);
        solar.InitializeEquipment();
    }

    public ServerSolar? CreateSolar(NewSolarInfo solarInfo)
    {
        ServerSolar solar = new ServerSolar();
        Archetype.Root? archetype = Archetype.GetSolar(solarInfo.Info.ArchetypeId);
        archetype!.Load();
        solar.CreateCommonObject(archetype);
        archetype.Release();

        Solar? csolar = ObjectCast.To<Solar>(solar);
        Solar.CreateParameters parameters = new();
        parameters.Id = solarInfo.Info.Id;
        parameters.ObjectDatabase = this;
        parameters.HitPoints = (float)solarInfo.Info.HitPoints;
        parameters.Position = solarInfo.Info.Position;
        parameters.OwnerPlayer = 0;
        parameters.Orientation = new Matrix3(solarInfo.Info.Orientation);
        parameters.Visit = solarInfo.Visit;
        parameters.Base = solarInfo.Info.Base;
        parameters.DockBase = solarInfo.Info.Base;
        parameters.Vibe = solarInfo.Info.Vibe;
        parameters.VoiceId = solarInfo.Info.VoiceId;
        parameters.Costume = solarInfo.Info.Costume;
        if (solarInfo.Info.Loadout != 0)
        {
            parameters.Equipment.CopyFrom(Loadout.Get(solarInfo.Info.Loadout)!.Equipment);
        }
        parameters.Equipment.Append(solarInfo.Info.Equipment);
        parameters.CollisionGroups.Clear();
        parameters.CollisionGroups.AddRange(solarInfo.Info.CollisionGroups);
        parameters.Nickname = solarInfo.Nickname;
        parameters.Destructible = true;
        parameters.Dynamic = solarInfo.Info.Dynamic;
        csolar!.Initialize(parameters);

        if ((solarInfo.FlaggedClient & ServerSpace.IdMask) != 0)
        {
            solar.SetFlag(solarInfo.FlaggedClient, 1);
        }

        solar.Connect(this, null);
        solar.InitializeEquipment();
        Solars.Add(solar);

        SpatialPartition? index = GetSpatial(ObjectType.Solars);
        if (index != null)
        {
            index.Add(new SpatialPartition.Entry(solar, solar.GetPosition(), csolar.Radius));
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

    public ServerShip? CreateShip(NewShipInfo newShip)
    {
        ServerShip ship = new ServerShip();
        ShipCreateInfo creation = newShip.Info.Clone();
        Ship? cship;

        if (creation.OwnerPlayer != 0 && GameMode.IsSinglePlayer())
        {
            ship.LinkCommonObject(newShip.Info.Id);
            cship = ObjectCast.To<Ship>(ship);
        }
        else
        {
            Archetype.Root? archetype = Archetype.GetShip(creation.ArchetypeId);
            archetype!.Load();
            ship.CreateCommonObject(archetype);
            archetype.Release();
            cship = ObjectCast.To<Ship>(ship);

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
                parameters.Equipment.CopyFrom(Loadout.Get(creation.Loadout)!.Equipment);
            }
            parameters.Equipment.Append(creation.Equipment);
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(creation.CollisionGroups);
            parameters.Base = creation.Base;
            cship!.Initialize(parameters);

            if (creation.OwnerPlayer != 0 && ServerModule.Current.Players[creation.OwnerPlayer].Group != null)
            {
                cship.PlayerGroupId = ServerModule.Current.Players[creation.OwnerPlayer].Group!.GetId();
            }
        }

        if ((newShip.FlaggedClient & ServerSpace.IdMask) != 0)
        {
            ship.SetFlag(newShip.FlaggedClient, 1);
        }

        ship.Connect(this, null);
        ship.InitializeEquipmentIds(newShip.EquipmentIdMaker);
        Ships.Add(ship);

        if (!GameMode.IsSinglePlayer() || creation.OwnerPlayer != 0)
        {
            cship!.EnableCollisions(true);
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

    public void ObjectDestroyed(ServerObject? @object, DestroyType type)
    {
        uint client = @object!.CommonSimpleObject()!.GetOwnerPlayer();
        if (client != 0)
        {
            uint id = @object.GetId();
            if (ServerModule.Current.Players.IsLoggedInShipOwner(client, id))
            {
                PlayerData player = ServerModule.Current.Players[client];
                player.TerminateTrade();
                player.StopTradeRequest(true);
                if (type == DestroyType.Fuse)
                {
                    player.SetHullStatus(0.0f, false);
                }
                player.Ship = 0;

                ShipDestroyedMessage message = new();
                message.Client = client;
                message.System = player.System;
                Controllers.SendToAll((int)ControllerMessage.PlayerShipDestroyed, message);
            }
        }

        foreach (var observer in Observers)
        {
            observer.DestroyObject(@object, (uint)type);
        }
    }

    public void Explosion(ExplosionDamageEvent @event)
    {
        ServerObject? attacker = Find(@event.AttackerId);
        GameObject?[] collisions = new GameObject?[60];
        int count = PhysicsSystem.FindSphereCollisions(GetId(), @event.Position, @event.Explosion!.Radius, collisions);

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
            HashSet<uint> damaged = new();
            foreach (GameObject? collision in objects)
            {
                SimpleObject? simple = ObjectCast.To<SimpleObject>(collision);
                if (simple == null)
                {
                    continue;
                }

                uint id = simple.GetId();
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
                    damage.SetInflictorOwnerPlayer(attacker.CommonSimpleObject()!.GetOwnerPlayer());
                }
                @object.ProcessExplosionDamage(@event, damage);
                @object.ApplyDamageList(damage);
            }
        }

        if (@event.Explosion.Impulse != 0.0f)
        {
            foreach (GameObject? collision in objects)
            {
                SimpleObject? simple = ObjectCast.To<SimpleObject>(collision);
                if (simple == null || simple.GetOwnerPlayer() != 0)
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

    public void DamageApplied(ServerObject? @object, DamageList damage)
    {
        if (damage.DamageEntries.Count == 0)
        {
            return;
        }

        uint id = @object!.GetId();
        uint client = @object.CommonSimpleObject()!.GetOwnerPlayer();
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
        if (ObjectCast.To<Solar>(@object.GetCommonObject()) != null)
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

    public void UpdateObject(ObjectUpdateInfo updateInfo, uint client)
    {
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            SimpleObject? simple = ObjectCast.To<SimpleObject>(node!.Data);
            if (simple!.GetId() != updateInfo.ObjectId)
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

    public uint FindObjects(global::System.Span<uint> ids, uint maxIds, in Vector position, float radius, ObjectType types)
    {
        uint count = 0;
        if ((types & ObjectType.Ships) != 0)
        {
            count = Ships.Find(ids, maxIds, position, radius, types);
        }

        if ((types & ObjectType.Solars) == 0)
        {
            return count;
        }

        if (radius <= 0.0f)
        {
            count += Solars.Find(ids[(int)count..], maxIds - count, position, radius, types);
            return count;
        }

        SpatialPartition? index = GetSpatial(ObjectType.Solars);
        if (index != null)
        {
            Geometry.Sphere sphere = new Geometry.Sphere(position, radius);
            SpatialPartition.QueryResult result = new();
            index.Query(sphere, result);
            for (uint resultIndex = 0; resultIndex < result.Count && count < maxIds; resultIndex++)
            {
                SpaceObject? @object = (SpaceObject?)result[resultIndex];
                ObjectType type = ObjectType.None;
                if (@object!.QueryObjectType(ref type) == 0 && (types & type) != 0)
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

        SpatialPartition.QueryResult result = new();
        while (elapsed < total)
        {
            elapsed += delta;

            Ships.Update(delta, Dead);
            Guided.Update(delta, Dead);

            SpatialPartition? index = GetSpatial(ObjectType.Solars);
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
                    if (node!.Data != null)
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
                    ((ServerObject)result[resultIndex]!).Update(delta);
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
                List<uint> leaving = new();
                for (int dock = 0; dock < PendingDocks.Count; dock++)
                {
                    PendingDock docking = PendingDocks[dock];
                    ServerObject? @object = docking.Object.Get();
                    if (@object == null)
                    {
                        continue;
                    }
                    ServerObject? host = docking.Host.Get();
                    uint hostId = 0;
                    if (host != null && AsEquippedObject(host)!.Base == 0)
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
                        Controllers.SendToAll((int)ControllerMessage.Docked, message);

                        uint client = @object.CommonSimpleObject()!.GetOwnerPlayer();
                        if (client == 0)
                        {
                            @object.ObjectDestroyed(DestroyType.Vanish, 0);
                        }
                        else
                        {
                            leaving.Add(client);
                        }
                    }
                    else
                    {
                        Controllers.SendToAll((int)ControllerMessage.Docked, message);
                    }
                }

                foreach (uint client in leaving)
                {
                    Leave(client, 0);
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
                    ObjectCast.To<Beam>(node!.Data)!.Move(delta);
                }

                PhysicsSystem.Update(System!.GetId(), delta);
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

        SortedDictionary<uint, uint>? changed = Reputation.GetChangedAffiliationClientMap();
        if (changed == null)
        {
            return;
        }

        foreach (uint client in changed.Keys)
        {
            uint ship = ServerModule.Current.Players[client].Ship;
            uint affiliation = uint.MaxValue;
            int vibe = ServerModule.Current.Players[client].ReputationId;
            Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);

            if (ship != 0)
            {
                ServerObject? @object = ServerSpace.FindGameObject(ship);
                foreach (var observer in Observers)
                {
                    if (observer.Knows(@object))
                    {
                        ServerModule.Current._client!.SendShipAffiliation(observer.Client, ship, affiliation);
                    }
                }
            }
            else
            {
                ServerModule.Current._client!.SendShipAffiliation(client, 0, affiliation);
            }
        }
        changed.Clear();
    }

    public void AddActive(ServerObject? @object)
    {
        if ((@object!.GetObjectType() & ObjectType.Solars) != 0)
        {
            Active.Append(@object);
        }
    }

    public void RemoveActive(ServerObject? @object)
    {
        MetaNode<ServerObject>? node = null;
        while (Active.Traverse(ref node))
        {
            if (node!.Data == @object)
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
            if (ObjectCast.To<Solar>(node!.Data)!.Nickname == nickname)
            {
                return node.Data;
            }
        }
        return null;
    }

    public ServerObject? Find(uint id)
    {
        if ((id & ServerSpace.IdMask) == 0)
        {
            return null;
        }

        if ((id & SystemDatabase.SolarIdBit) != 0)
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

    public ServerObject? Find(uint id, ObjectType types)
    {
        if ((id & ServerSpace.IdMask) == 0)
        {
            return null;
        }

        if (types == ObjectType.All)
        {
            return Find(id);
        }

        ObjectList list;
        if ((types & ObjectType.Ships) != 0)
        {
            list = Ships;
        }
        else if ((types & ObjectType.Loot) != 0)
        {
            list = Loot;
        }
        else if ((types & ObjectType.Solars) != 0)
        {
            list = Solars;
        }
        else if ((types & ObjectType.Mine) != 0)
        {
            list = Mines;
        }
        else if ((types & ObjectType.Guided) != 0)
        {
            list = Guided;
        }
        else if ((types & ObjectType.Countermeasure) != 0)
        {
            list = CounterMeasures;
        }
        else if ((types & ObjectType.Asteroids) != 0)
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

    public void JumpOut(ServerObject? @object, ServerEquippedObject? gate)
    {
        ServerShip ship = (ServerShip)@object!;
        if (ship.JumpGate != 0)
        {
            return;
        }

        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            if (node!.Data!.CommonSimpleObject()!.GetOwnerPlayer() != 0)
            {
                continue;
            }

            BehaviorManager? behavior = ObjectCast.To<Ship>(node.Data)!.GetBehaviorInterface();
            if (behavior != null)
            {
                ObjectGoneEvent data = new();
                data.Ship = @object.GetId();
                data.Gate = gate!.GetId();
                gate.QueryObjectType(ref data.GateType);

                BehaviorEvent message = new();
                message.Type = BehaviorMessage.ObjectGone;
                message.Data = data;
                behavior.Receive(message);
            }
        }

        JumpOutMessage jumpOut = new();
        jumpOut.Ship = @object.GetId();
        jumpOut.Gate = gate!.GetId();
        jumpOut.System = System!.GetId();
        Controllers.SendToAll((int)ControllerMessage.JumpOut, jumpOut);

        foreach (var observer in Observers)
        {
            observer.SwitchOut(@object.GetId(), gate.GetId());
        }

        ship.JumpGate = gate.GetId();

        bool gateOrHole = (gate.GetObjectType() & (ObjectType.JumpGate | ObjectType.JumpHole)) != 0;
        if (@object.CommonSimpleObject()!.GetOwnerPlayer() == 0)
        {
            if (GameMode.IsSinglePlayer())
            {
                ObjectCast.To<Ship>(@object)!.LaunchClear = false;
            }
            else
            {
                ObjectCast.To<Ship>(@object)!.EnableCollisions(false);
                ship.JumpTimer = gateOrHole ? JumpTime : NoJumpTime;
            }
        }
        else if (gateOrHole)
        {
            Invulnerability invulnerability = default;
            invulnerability.Id = 2;
            invulnerability.Invulnerable = true;
            invulnerability.PlayerProof = true;
            invulnerability.MaxHitPointsLoss = 0.0f;
            @object.SetInvulnerability(invulnerability);
        }
    }

    public void JumpIn(ServerObject? ship, ServerObject? gate, in Vector position, in Matrix3 orientation)
    {
        ObjectType type = ObjectType.None;
        if (gate != null)
        {
            type = gate.GetObjectType();
        }

        if (ship!.CommonSimpleObject()!.GetOwnerPlayer() == 0)
        {
            if ((type & ObjectType.JumpGate) != 0 || (type & ObjectType.JumpHole) != 0)
            {
                ObjectCast.To<Ship>(ship)!.JumpIn(ship, position, orientation, 0.5f);
            }
            else if ((type & ObjectType.AirlockGate) != 0)
            {
                ObjectCast.To<Ship>(ship)!.AirlockIn(position, orientation);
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
                ServerModule.Current._client!.SendSystemSwitchIn(observer.Client, packet);
            }
        }
    }

    public void FindDocking(List<SpaceObject?> objects, uint @base)
    {
        MetaNode<ServerObject>? node = null;
        while (Solars.Traverse(ref node))
        {
            ServerObject @object = node!.Data!;
            Solar? solar = ObjectCast.To<Solar>(@object);
            if (solar!.DockTarget != 0)
            {
                if (@base == 0 || solar.DockTarget == @base)
                {
                    objects.Add(@object);
                }
            }
            else if (solar.Type == (solar.Type & ObjectType.Gates) && @base == 0)
            {
                objects.Add(@object);
            }
        }

        node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node!.Data!;
            EquippedObject? eqobj = AsEquippedObject(@object);
            if (eqobj!.DockTarget != 0 && (@base == 0 || eqobj.DockTarget == @base))
            {
                objects.Add(@object);
            }
        }
    }

    public void Launch(ServerObject? ship, ServerObject? from, int dock)
    {
        if (ship!.CommonSimpleObject()!.GetOwnerPlayer() != 0)
        {
            GameLog.Error("StarSystem.Launch called on a player!");
            return;
        }

        ObjectCast.To<Ship>(ship)!.Launch(ship, AsEquippedObject(from), dock);
        ((ServerShip)ship).SetLaunchInvulnerable();
    }

    public void RemoveObject(uint id)
    {
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            node!.Data!.NotifyBehavior((int)id);
        }

        node = null;
        while (Solars.Traverse(ref node))
        {
            node!.Data!.NotifyBehavior((int)id);
        }
    }

    public void RemoveShip(ServerObject? ship, PhysicsSystem.CreateParameters? parameters)
    {
        uint client = ship!.CommonSimpleObject()!.GetOwnerPlayer();
        foreach (var observer in Observers)
        {
            if (observer.Client != client)
            {
                observer.DestroyObject(ship, (uint)DestroyType.Vanish);
            }
        }

        ServerSpace.ForgetObject(ship.GetId());

        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            if (node!.Data == ship)
            {
                Ships.Remove(ref node);
                break;
            }
        }

        ship.Disconnect(parameters);
    }

    public void AddShip(ServerObject? ship, PhysicsSystem.CreateParameters? parameters, in Vector position, in Matrix3 orientation)
    {
        parameters!.System = GetId();

        GameObject? commonObject = ship!.Link.CommonObject;
        commonObject!.Transform.Translation = position;
        commonObject.Transform.Orientation = orientation;
        EngineHost.Engine.UpdateInstance(commonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

        ship.Connect(this, parameters);
        Ships.Add(ship);

        ShipCreateInfo creation = new();
        Ship? cship = ObjectCast.To<Ship>(ship);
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

    public void QueueDock(ServerObject? @object, ServerEquippedObject? host, uint target, bool lands)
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

        int state = eqobj.Activate(active, index);
        if (state == 0)
        {
            return false;
        }

        if (state == 1)
        {
            bool solar = ObjectCast.To<Solar>(@object!.GetCommonObject()) != null;

            ActivateObjectPacket packet = new();
            packet.Id = @object.GetId();
            packet.Active = active;
            packet.Index = index;
            foreach (var observer in Observers)
            {
                if (solar || observer.Knows(@object))
                {
                    ServerModule.Current._client!.SendActivateObject(observer.Client, packet);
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

        MunitionImpact impact = new();
        impact.Munition = (Archetype.Munition)munition;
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
            damage.SetCause(type == ObjectType.Guided ? GuidedHitCause : DamageCause.Collision);
        }
        damage.SetInflictorId(collision.Attacker);
        if (attacker != null)
        {
            damage.SetInflictorOwnerPlayer(attacker.CommonSimpleObject()!.GetOwnerPlayer());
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
            damage.SetInflictorOwnerPlayer(other.CommonSimpleObject()!.GetOwnerPlayer());
        }

        @object.ProcessDamageHit(hit, damage);
        @object.ApplyDamageList(damage);
    }

    public void FindCollider(GameObject? @object, uint part, ref ServerObject? found, ref ushort subObject)
    {
        found = null;
        subObject = SubObjectIds.None;

        SimpleObject? root = ObjectCast.To<SimpleObject>(Hierarchy.GetRoot(@object));
        if (root == null)
        {
            return;
        }

        if (ObjectCast.To<Beam>(root) == null)
        {
            found = Find(root.GetId());
        }
        else
        {
            MetaNode<ServerObject>? node = null;
            while (Bullets.Traverse(ref node))
            {
                if (node!.Data!.GetCommonObject() == @object)
                {
                    found = node.Data;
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

        int instance = @object!.PartToInstance(part);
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
            PhysicsSystem.GenerateCollisions(ObjectCast.To<Beam>(node!.Data));
        }

        PhysicsSystem.GetCollisions(GetId(), out global::System.ReadOnlySpan<PhysicsSystem.CollisionEvent> events);
        for (int eventIndex = 0; eventIndex < events.Length; eventIndex++)
        {
            PhysicsSystem.CollisionEvent @event = events[eventIndex];

            ServerObject? first = null;
            ushort subA = 0;
            FindCollider(@event.ObjectA, @event.PartA, ref first, ref subA);
            if (first == null)
            {
                continue;
            }

            ServerObject? second = null;
            ushort subB = 0;
            FindCollider(@event.ObjectB, @event.PartB, ref second, ref subB);
            if (second == null)
            {
                continue;
            }

            ObjectCollision collision = new();
            collision.Other = second;
            collision.OtherSubObject = subB;
            first.ProcessCollision(collision);

            ObjectCollision reverse = new();
            reverse.Other = first;
            reverse.OtherSubObject = subA;
            second.ProcessCollision(reverse);
        }
    }

    public override SpaceObject? FindObject(uint id)
    {
        return Find(id);
    }

    public override SpaceObject? Traverse(SpaceObjectDatabase.Iterator iterator)
    {
        SpaceObject? @object = null;
        if ((iterator.Types & ObjectType.Ships) != 0 &&
            (@object = TraverseList(iterator.Types, Ships, ref iterator.Node, ref iterator.List, (iterator.Types & ObjectType.Ships) != ObjectType.Ships)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Solars) != 0 &&
            (@object = TraverseList(iterator.Types, Solars, ref iterator.Node, ref iterator.List, (iterator.Types & ObjectType.Solars) != ObjectType.Solars)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Loot) != 0 && (@object = TraverseList(iterator.Types, Loot, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Guided) != 0 && (@object = TraverseList(iterator.Types, Guided, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Bullet) != 0 && (@object = TraverseList(iterator.Types, Bullets, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Mine) != 0 && (@object = TraverseList(iterator.Types, Mines, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Countermeasure) != 0 && (@object = TraverseList(iterator.Types, CounterMeasures, ref iterator.Node, ref iterator.List, false)) != null)
        {
            return @object;
        }
        if ((iterator.Types & ObjectType.Asteroid) != 0)
        {
            @object = TraverseList(iterator.Types, Asteroids, ref iterator.Node, ref iterator.List, false);
        }
        return @object;
    }

    public void SendCargo(ServerObject? @object)
    {
        foreach (var observer in Observers)
        {
            if (@object!.CommonSimpleObject()!.GetOwnerPlayer() != observer.Client)
            {
                observer.SendEquipment(@object);
            }
        }
    }

    public void SpawnLoot(in Vector position, uint crate, uint contents, uint units)
    {
        LootLaunch loot = new();
        loot.Id = IdMaker.GetInstance()!.AllocateObjectId();
        loot.Contents = Archetype.GetEquipment(contents);
        if (loot.Contents == null)
        {
            return;
        }

        loot.ContentsHitPoints = loot.Contents.HitPoints;
        loot.Units = units;
        if (crate != 0)
        {
            loot.Crate = Archetype.GetEquipment(crate);
        }
        if (loot.Crate == null)
        {
            loot.Crate = loot.Contents.GetLootAppearance();
        }
        if (loot.Crate == null)
        {
            return;
        }

        loot.HitPoints = loot.Crate.HitPoints;
        loot.Position = position;
        loot.Orientation = Matrix3.Identity;
        loot.Velocity = RandomPoints.InsideSphere(20.0f);
        loot.AngularVelocity = RandomPoints.InsideSphere(3.0f);
        CreateLoot(0, LootKind.Spawned, [loot], 1);
    }

    public void SendComm(uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int lineCount, uint type, float radioSilence, bool global)
    {
        Vector position = default;
        bool noSender = (sender & ServerSpace.IdMask) == 0;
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
            uint client = observer.Client;
            if (!ServerModule.Current.Players.IsLoggedIn(client))
            {
                continue;
            }

            uint ship = ServerModule.Current.Players[client].Ship;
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

    public void GoTradelane(uint ship, uint firstRing, uint secondRing, bool instant)
    {
        uint client = 0;
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node!.Data!;
            if (@object.GetId() == ship)
            {
                client = @object.CommonSimpleObject()!.GetOwnerPlayer();

                TradelaneMessage message = new();
                message.Ship = ship;
                message.FirstRing = firstRing;
                message.SecondRing = secondRing;
                message.System = System!.GetId();
                Controllers.SendToAll((int)ControllerMessage.TradelaneEnter, message);

                Ship? cship = ObjectCast.To<Ship>(@object);
                if (cship != null)
                {
                    cship.UseTradelane(true);
                }
            }
            else if (@object.CommonSimpleObject()!.GetOwnerPlayer() == 0)
            {
                BehaviorManager? behavior = ObjectCast.To<Ship>(@object)!.GetBehaviorInterface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.Ai.TradelaneEvent @event = new();
                    @event.Enter = true;
                    @event.ExitLane = false;
                    @event.Instant = instant;
                    @event.Ship = ship;
                    @event.EntryRing = firstRing;
                    @event.NextRing = (int)secondRing;
                    BehaviorEvent message = new();
                    message.Type = BehaviorMessage.Tradelane;
                    message.Data = @event;
                    behavior.Receive(message);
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
                ServerModule.Current._client!.SendGoTradelane(observer.Client, request);
            }
        }
    }

    public void StopTradelane(uint ship, uint firstRing, uint secondRing)
    {
        uint client = 0;
        MetaNode<ServerObject>? node = null;
        while (Ships.Traverse(ref node))
        {
            ServerObject @object = node!.Data!;
            if (@object.GetId() == ship)
            {
                client = @object.CommonSimpleObject()!.GetOwnerPlayer();

                TradelaneMessage message = new();
                message.Ship = ship;
                message.FirstRing = firstRing;
                message.SecondRing = secondRing;
                message.System = System!.GetId();
                Controllers.SendToAll((int)ControllerMessage.TradelaneLeave, message);

                Ship? cship = ObjectCast.To<Ship>(@object);
                if (cship != null)
                {
                    cship.UseTradelane(false);
                }
            }

            if (@object.CommonSimpleObject()!.GetOwnerPlayer() == 0 && !@object.IsDead())
            {
                BehaviorManager? behavior = ObjectCast.To<Ship>(@object)!.GetBehaviorInterface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.Ai.TradelaneEvent @event = new();
                    @event.Enter = false;
                    @event.ExitLane = false;
                    @event.Instant = false;
                    @event.Ship = ship;
                    @event.EntryRing = firstRing;
                    @event.NextRing = 0;
                    BehaviorEvent message = new();
                    message.Type = BehaviorMessage.Tradelane;
                    message.Data = @event;
                    behavior.Receive(message);
                }
            }
        }

        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(ship))
            {
                ServerModule.Current._client!.SendStopTradelane(observer.Client, ship, firstRing);
            }
        }
    }

    public void GunsFired(uint shooter, List<ushort> guns, in Vector target, uint client)
    {
        FireWeaponRequest request = new();
        request.Object = shooter;
        request.Target = target;
        request.HardpointIds.AddRange(guns);
        foreach (var observer in Observers)
        {
            if (observer.Client != client && observer.Knows(shooter))
            {
                ServerModule.Current._client!.SendFireWeapon(observer.Client, request);
            }
        }
    }

    public void ActivateEquipment(uint ship, ushort id, bool activate, int client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != (uint)client && observer.Knows(ship))
            {
                ActivateEquipmentRequest request = new();
                request.Ship = ship;
                request.Id = id;
                request.Activate = activate;
                ServerModule.Current._client!.SendActivateEquipment(observer.Client, request);
            }
        }
    }

    public void ToggleCruise(uint ship, bool activate, bool disrupted, int client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != (uint)client && observer.Knows(ship))
            {
                ActivateCruiseRequest request = new();
                request.Ship = ship;
                request.Activate = activate;
                request.Disrupted = disrupted;
                ServerModule.Current._client!.SendActivateCruise(observer.Client, request);
            }
        }
    }

    public void ToggleThrusters(uint ship, bool activate, int client)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client != (uint)client && observer.Knows(ship))
            {
                ActivateThrustersRequest request = new();
                request.Ship = ship;
                request.Activate = activate;
                ServerModule.Current._client!.SendActivateThrusters(observer.Client, request);
            }
        }
    }

    public void SetGunTarget(uint ship, ushort gun, SpaceObject? target, ushort subTarget, int client)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object == null)
        {
            return;
        }

        foreach (var observer in Observers)
        {
            if (observer.Client == (uint)client)
            {
                continue;
            }

            ObjectType type = ObjectType.None;
            @object.QueryObjectType(ref type);
            if ((type & ObjectType.Solars) != 0 || observer.Knows(@object))
            {
                SetTargetRequest request = new();
                request.Ship = ship;
                request.Target = target != null ? target.GetId() : 0;
                request.SubObjectId = subTarget;
                request.Slot = gun;
                ServerModule.Current._client!.SendSetTarget(observer.Client, request);
            }
        }
    }

    public void BurnFuse(BurnFusePacket packet)
    {
        foreach (var observer in Observers)
        {
            if (observer.Knows(packet.Object))
            {
                ServerModule.Current._client!.SendBurnFuse(observer.Client, packet);
            }
        }
    }

    public void TractorObjects(int client, TractorRequest request)
    {
        foreach (var observer in Observers)
        {
            if (observer.Client == (uint)client || !observer.Knows(request.Ship))
            {
                continue;
            }

            TractorRequest packet = new();
            packet.Ship = request.Ship;
            packet.Tractor = request.Tractor;
            foreach (uint @object in request.Objects)
            {
                if (observer.Knows(@object))
                {
                    packet.Objects.Add(@object);
                }
            }
            ServerModule.Current._client!.SendTractorObjects(observer.Client, packet);
        }
    }

    public ushort AddCargo(ServerObject? @object, uint archetypeId, uint count, float status, bool mission)
    {
        ServerEquippedObject equippedObject = (ServerEquippedObject)@object!;
        uint client = @object.CommonSimpleObject()!.GetOwnerPlayer();
        CargoEquip? cargo = null;

        Equip? stack = null;
        if (GoodList.IsCombinable(archetypeId) && !mission)
        {
            EquippedObject? eqobj = equippedObject.CommonEquippedObject();
            EquipTraverser traverser = new(EquipType.Cargo);
            for (Equip? equipment = eqobj!.EquipManager.Traverse(traverser); equipment != null; equipment = eqobj.EquipManager.Traverse(traverser))
            {
                if (equipment.GetArchetype()!.GetId() == archetypeId)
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
            if (equippedObject.CommonEquippedObject()!.AddItem(item))
            {
                cargo = CargoEquip.Cast(equippedObject.CommonEquippedObject()!.EquipManager.FindById(id));
            }
        }

        EquipmentItem cargoItem = new();
        if (cargo != null && cargo.GetEquipmentItem(cargoItem))
        {
            foreach (var observer in Observers)
            {
                if (observer.Knows(@object))
                {
                    ServerModule.Current._client!.SendObjectCargoUpdate(observer.Client, @object.GetId(), cargoItem);
                }
            }
        }
        else
        {
            GameLog.Error("StarSystem.AddCargo: failed to get the client's cargo description.");
        }

        return cargo != null ? cargo.GetId() : SubObjectIds.None;
    }

    public void RemoveCargo(ServerObject? @object, ushort id, uint count)
    {
        Equip? equipment = ((ServerEquippedObject)@object!).CommonEquippedObject()!.EquipManager.FindById(id);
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

        uint client = @object.CommonSimpleObject()!.GetOwnerPlayer();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, @object.GetId()))
        {
            ServerModule.Current.Players[client].RemoveItem(id, (int)count, false);
        }

        foreach (var observer in Observers)
        {
            if (observer.Knows(@object))
            {
                ServerModule.Current._client!.SendObjectCargoUpdate(observer.Client, @object.GetId(), item);
            }
        }
    }

    public void TractorIn(ServerObject? @object, ServerEquippedObject? ship, int count, ushort tractor)
    {
        Loot? cloot = ObjectCast.To<Loot>(@object);
        Archetype.Equipment? contents = cloot!.Contents;
        uint archetypeId = contents!.GetId();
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
            float hitPts = cloot.ContentsHitPoints - ((ServerLoot)@object!).DecayedHitPoints;
            status = (hitPts < 0.0f ? 0.0f : hitPts) / contents.HitPoints;
        }

        ushort id = AddCargo(ship, archetypeId, taken, status, cloot.Temporary);

        TractoredMessage message = new();
        message.Loot = @object!.GetId();
        message.Ship = ship!.GetId();
        message.Good = GoodList.GetGoodId(archetypeId);
        message.CargoId = id;
        message.Count = taken;
        Controllers.SendToAll((int)ControllerMessage.Tractored, message);

        ItemTractoredPacket packet = new();
        packet.Loot = @object.GetId();
        packet.Ship = ship.GetId();
        packet.Tractor = tractor;
        packet.Count = (ushort)taken;
        foreach (var observer in Observers)
        {
            if (observer.Knows(packet.Ship))
            {
                ServerModule.Current._client!.SendItemTractored(observer.Client, packet);
            }
        }

        if (taken != units)
        {
            cloot.Units = units - taken;
            return;
        }

        if (ship.CommonSimpleObject()!.GetOwnerPlayer() == 0 || !GameMode.IsSinglePlayer())
        {
            TractorEquip? beam = TractorEquip.Cast(ObjectCast.To<Ship>(ship)!.EquipManager.FindById(tractor));
            if (beam != null)
            {
                beam.RemoveTarget(@object.GetId());
            }
        }
        @object.ObjectDestroyed(DestroyType.Tractored, ship.GetId());
        cloot.Units = 0;
    }

    public void UseItem(ServerObject? ship, ushort id, uint count)
    {
        uint client = ship!.CommonSimpleObject()!.GetOwnerPlayer();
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
                ServerModule.Current._client!.SendUseItem(observer.Client, packet);
            }
        }
    }

    public void JettisonCargo(ServerObject? ship, ushort id, uint count)
    {
        uint client = ship!.CommonSimpleObject()!.GetOwnerPlayer();
        uint shipId = ship.GetId();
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
                ServerModule.Current._client!.SendJettisonCargo(observer.Client, request);
            }
        }
    }

    public static void FillShipInfo(ShipCreateInfo creation, Ship? ship)
    {
        creation.UsingTradelane = ship!.IsUsingTradelane();
        creation.ArchetypeId = ship.GetArchetype()!.GetId();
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

    public static void FillSolarInfo(SolarCreateInfo creation, Solar? solar)
    {
        creation.ArchetypeId = solar!.GetArchetype()!.GetId();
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

    public static void FillLootInfo(CreateLootItem item, Loot? loot)
    {
        item.Id = loot!.GetId();
        item.ContentsArchetypeId = loot.Contents!.GetId();
        item.ContentsHitPoints = loot.ContentsHitPoints;
        item.Units = loot.Units;
        item.ArchetypeId = loot.GetArchetype()!.GetId();
        item.HitPoints = loot.GetHitPoints();

        uint name = loot.GetName();
        if (name != loot.Contents.IdsName)
        {
            item.Name = name;
        }

        item.Position = loot.GetPosition();
        item.Orientation = new Quaternion(loot.GetOrientation());
        item.Velocity = loot.GetVelocity();
        item.Temporary = loot.Temporary;
    }

    public static void FillProjectileInfo(CreateMinePacket packet, Projectile? projectile)
    {
        packet.Id = projectile!.GetId();
        packet.ArchetypeId = projectile.GetArchetype()!.GetId();
        packet.LauncherId = SubObjectIds.None;
        packet.Orientation = new Quaternion(projectile.GetOrientation());
        packet.OwnerId = projectile.GetOwner();
        packet.Position = projectile.GetPosition();
        packet.Velocity = projectile.GetVelocity();
    }

    public static void FillGuidedInfo(CreateGuidedPacket packet, Guided? guided)
    {
        packet.ArchetypeId = guided!.GetArchetype()!.GetId();
        packet.Id = guided.GetId();
        packet.Position = guided.GetPosition();
        packet.Orientation = new Quaternion(guided.GetOrientation());
        packet.OwnerId = guided.GetOwner();
        packet.TargetId = guided.GetTarget() != null ? guided.GetTarget()!.GetId() : 0;
        packet.TargetSubObject = guided.GetSubTarget();
        packet.LauncherId = SubObjectIds.None;
    }

    internal const float JumpTime = 12.0f;

    internal const float NoJumpTime = 0.0f;

    internal const float MaxStep = 0.2f;

    internal const float ActiveRange = 10000.0f;

    internal const float GlobalCommRangeSquared = 100000000.0f;

    internal const DamageCause GuidedHitCause = (DamageCause)3;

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

        return ObjectCast.To<Munition>(objectA) != null || ObjectCast.To<Munition>(objectB) != null;
    }

    internal static SpaceObject? TraverseList(ObjectType types, ObjectList? objects, ref object? node, ref object? list, bool filtered)
    {
        if (list != null && !ReferenceEquals(list, objects))
        {
            return null;
        }

        MetaNode<ServerObject>? current = (MetaNode<ServerObject>?)node;
        ServerObject? @object = null;
        while (objects!.Traverse(ref current))
        {
            ObjectType type = ObjectType.None;
            if (!filtered || (current!.Data!.QueryObjectType(ref type) == 0 && (types & type) != 0))
            {
                @object = current!.Data;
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

    internal static uint RemoveDuplicates(global::System.Span<object?> objects, uint count)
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
            uint id = node!.Data!.GetId();
            if (id != 0)
            {
                if ((id & SystemDatabase.SolarIdBit) != 0)
                {
                    ServerModule.Current._globalSolarMap.Remove(id);
                }
                else
                {
                    ServerModule.Current._globalNonSolarMap.Remove(id);
                }
            }

            node.Data.Delete();
            node.Data = null;
        }
        objects.Free();
    }

    internal static EquippedObject? AsEquippedObject(ServerObject? @object)
    {
        return ObjectCast.To<EquippedObject>(@object);
    }
}
