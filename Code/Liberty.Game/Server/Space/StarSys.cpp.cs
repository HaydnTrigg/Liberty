
namespace Liberty.Game.Server;
using static Liberty.Game.Server.StarSys_cpp;

public partial class StarSystem
{

    public StarSystem()
    {
        system = null;
        spatial = null;
        started = false;
    }

    public uint get_id()
    {
        return system!.get_id();
    }

    public void set_system(uint id)
    {
        system = Universe.get_system(id);
        if (!SinglePlayer())
        {
            PhySys.m_pCollisionFilter = CollisionFilter;
        }
    }

    public void startup()
    {
        if (started)
        {
            return;
        }

        uint id = get_id();
        PhySys.Startup(id);

        if (SinglePlayer())
        {
            create_solars();
            SrvAsteroid.Attach(id);
        }
        else
        {
            string file = "";
            Universe.get_filename(ref file, system!.get_file());
            CmnAsteroid.Load(id);
            SrvAsteroid.Load(id, file);

            using INI_Reader ini = new();
            if (ini.open(file, false))
            {
                while (ini.read_header())
                {
                    if (ini.is_header("Object"))
                    {
                        read_solar(ini);
                    }
                }
            }
        }

        spatial = NewSpatial("BSP");
        if (spatial != null)
        {
            StdVector<ISpatialPartition.Entry> entries = new(() => new ISpatialPartition.Entry());
            MetaNode<GameObject>? node = null;
            while (solars.traverse(ref node))
            {
                GameObject @object = node!.data!;
                entries.push_back(new ISpatialPartition.Entry(@object, @object.get_position(), @object.cobject()!.get_radius()));
            }
            spatial.build(entries.data(), (uint)entries.size());
        }

        started = true;

        uint message = get_id();
        SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_LOADED, message);
    }

    public void shutdown()
    {
        if (!started)
        {
            return;
        }
        started = false;

        uint message = system!.get_id();
        SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_UNLOADED, message);

        free_all();
    }

    public void create_solars()
    {
        int count = 0;
        for (CObject? @object = CObject.FindFirst(CObject.Class.CSOLAR_OBJECT); @object != null; @object = CObject.FindNext())
        {
            @object.AddRef();

            Solar solar = new Solar();
            solar.attach_cobject(CObjectCast<CSolar>(@object));
            solar.connect(this, null);
            solar.init_equipment();
            @object.Release();
            solars.add(solar);
            count++;
        }

        if (count == 0)
        {
            SERVER_WARNING("Server/Space/StarSys.cpp", 315, "%s", "failed to find any solar objects\n");
        }
    }

    public void free_all()
    {
        foreach (var observer in observers)
        {
            DestructObserver(observer);
        }
        observers.clear();

        DeleteObjects(ships);
        DeleteObjects(loot);
        DeleteObjects(guided);
        DeleteObjects(bullets);
        DeleteObjects(mines);
        DeleteObjects(counterMeasures);
        DeleteObjects(dead);

        free_solars();
        free_asteroids();

        unknown24.clear();

        PhySys.Shutdown(system!.get_id());
    }

    public void free_solars()
    {
        DeleteObjects(solars);

        if (spatial != null)
        {
            FreeSpatial(spatial);
            spatial = null;
        }
    }

    public void free_asteroids()
    {
        SrvAsteroid.Unload(system!.get_id());
        CmnAsteroid.Unload(system.get_id());
        DeleteObjects(asteroids);
    }

    public void enter(uint client)
    {
        if (!started)
        {
            startup();
        }

        if ((client & ID_MASK) == 0)
        {
            return;
        }

        observers.push_back(new Observer(client));
        Observer observer = observers.back();

        if (!SinglePlayer())
        {
            Players.SendSystemID(client, get_id());
            int vibe = Players[client].get_reputation();

            MetaNode<GameObject>? node1 = null;
            while (solars.traverse(ref node1))
            {
                GameObject @object = node1!.data!;
                CSolar? solar = CObjectCast<CSolar>(@object.cobject());
                if (solar != null && solar.dynamic)
                {
                    CSolarCreateInfo info = new();
                    FillSolarInfo(info, solar);
                    info.flagged = @object.has_flag(client);
                    pClient!.Send_FLPACKET_SERVER_CREATESOLAR(client, info);
                }
                else
                {
                    DamageList damage = new();
                    damage.set_cause(DC_STATE);
                    @object.limit_damage(damage, 1.0f);
                    if (!damage.damageEntries.empty())
                    {
                        pClient!.Send_FLPACKET_SERVER_DAMAGEOBJECT(client, @object.get_id(), damage);
                    }
                }

                if (solar == null)
                {
                    continue;
                }

                FLPACKET_SETREPUTATION reputation = new();
                reputation.vibe = solar.vibe;
                Reputation.Vibe.AttitudeTowards(reputation.vibe, vibe, ref reputation.attitude);
                Reputation.Vibe.GetAffiliation(reputation.vibe, ref reputation.affiliation, false);
                pClient!.Send_FLPACKET_SERVER_SETREPUTATION(client, reputation);

                CEquipTraverser traverser = new((int)EQUIP_GUN);
                for (CEquip? equip = solar.equipManager.Traverse(traverser); equip != null; equip = solar.equipManager.Traverse(traverser))
                {
                    if (!equip.IsFunctioning())
                    {
                        continue;
                    }

                    CSimple? target = null;
                    ushort subObj = SUBOBJ_ID_NONE;
                    ((CEGun)equip).GetTarget(ref target, ref subObj);
                    if (target != null)
                    {
                        XSetTarget info = new();
                        info.ship = solar.get_id();
                        info.slot = equip.GetID();
                        info.target = target.get_id();
                        info.subObjID = subObj;
                        pClient.Send_FLPACKET_COMMON_SETTARGET(client, info);
                    }
                }

                StdVector<bool> active = new();
                if (solar.get_activate_state(active))
                {
                    for (uint index = 0; index < (uint)active.size(); index++)
                    {
                        if (active[(int)index])
                        {
                            FLPACKET_ACTIVATEOBJECT info = new();
                            info.id = solar.get_id();
                            info.active = true;
                            info.index = index;
                            pClient.Send_FLPACKET_SERVER_ACTIVATEOBJECT(client, info);
                        }
                    }
                }
            }
        }

        MetaNode<GameObject>? node = null;
        if (SinglePlayer())
        {
            CShipCreateInfo info = new();
            while (ships.traverse(ref node))
            {
                info.Clear();
                FillShipInfo(info, CObjectCast<CShip>(node!.data));
                info.flagged = node.data!.has_flag(client);
                observer.create_ship(info, node.data);
            }
        }
        else
        {
            while (ships.traverse(ref node))
            {
                if (!node!.data!.is_dead())
                {
                    observer.add_object(node.data);
                }
            }
        }

        uint count = loot.count(OBJ_ALL);
        if (count == 0)
        {
            return;
        }

        if (SinglePlayer())
        {
            FLPACKET_CREATELOOT_ITEM[] items = Arrays.New<FLPACKET_CREATELOOT_ITEM>((int)count);
            StdVector<GameObject?> objects = new();
            uint i = 0;
            node = null;
            while (loot.traverse(ref node))
            {
                FillLootInfo(items[i], CObjectCast<CLoot>(node!.data));
                items[i].flagged = node.data!.has_flag(client);
                objects.push_back(node.data);
                i++;
            }

            FLPACKET_CREATELOOT info = new();
            info.ownerID = 0;
            info.unknown04 = 5;
            info.items = items;
            info.count = (byte)count;
            observer.create_loot(info, objects);
        }
        else
        {
            node = null;
            while (loot.traverse(ref node))
            {
                if (!node!.data!.is_dead())
                {
                    observer.add_object(node.data);
                }
            }
        }
    }

    public void remove_observer(uint client)
    {
        for (StdList<Observer>.Iterator it = observers.begin(); it != observers.end(); ++it)
        {
            if (it.Value.client == client)
            {
                DestructObserver(it.Value);
                observers.erase(it);
                break;
            }
        }

        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            GameObject ship = node!.data!;
            if (ship.csimple()!.GetOwnerPlayer() == client && !ship.is_dead())
            {
                ship.object_destroyed(VANISH, ship.get_id());
            }
        }
    }

    public void leave(uint client, uint to_system)
    {
        remove_observer(client);
        Players[client].flush_visits();

        if (to_system != 0)
        {
            SystemExitMessage message = new();
            message.client = client;
            message.system = get_id();
            message.toSystem = to_system;
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, message);
        }

        if (SinglePlayer())
        {
            shutdown();
        }
    }

    public void remove_client(uint client)
    {
        remove_observer(client);
        Players[client].flush_visits();

        if (Players[client].system != 0)
        {
            Players[client].system = 0;

            SystemExitMessage message = new();
            message.system = get_id();
            message.client = client;
            message.toSystem = 0;
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, message);
        }

        if (SinglePlayer())
        {
            shutdown();
        }
    }

    public void get_known_players(uint client, StdSet<uint> players)
    {
        foreach (var observer in observers)
        {
            if (observer.client == client)
            {
                observer.get_known_players(players);
                return;
            }
        }
    }

    public uint count_players(uint client)
    {
        uint count = 0;
        foreach (var observer in observers)
        {
            if (observer.client != client)
            {
                count++;
            }
        }
        return count;
    }

    public void ship_group_changed(uint ship)
    {
        foreach (var observer in observers)
        {
            observer.ship_group_changed(ship);
        }
    }

    public bool remove_solar(GameObject? solar)
    {
        ForgetObject(solar!.get_id());

        MetaNode<GameObject>? node = null;
        while (solars.traverse(ref node))
        {
            if (node!.data == solar)
            {
                solars.remove(ref node);

                ISpatialPartition? index = get_spatial(OBJ_SOLARS);
                if (index != null)
                {
                    index.remove(solar);
                }

                dead.append(solar);
                return true;
            }
        }
        return false;
    }

    public void create_loot(uint owner, uint kind, global::System.ReadOnlySpan<LootLaunch> launches, uint count)
    {
        FLPACKET_CREATELOOT_ITEM[] items = Arrays.New<FLPACKET_CREATELOOT_ITEM>((int)count);
        StdVector<GameObject?> objects = new();
        objects.reserve((int)count);

        for (uint i = 0; i < count; i++)
        {
            LootLaunch launch = launches[(int)i];

            Loot @object = new Loot();
            @object.instantiate_cobject(launch.crate);

            CLoot? cloot = CObjectCast<CLoot>(@object);
            CLoot.CreateParms parms = new();
            parms.id = launch.id;
            parms.objectDB = this;
            parms.hitPts = launch.hitPts;
            parms.position = launch.position;
            parms.ownerPlayer = 0;
            parms.orientation = launch.orientation;
            parms.velocity = launch.velocity;
            parms.angularVelocity = launch.angularVelocity;
            parms.owner = owner;
            parms.idsName = launch.infocard;
            parms.contents = launch.contents;
            parms.units = launch.units;
            parms.contentsHitPts = launch.contentsHitPts;
            parms.canAITractor = launch.canAITractor;
            parms.temporary = launch.temporary;
            cloot!.init(parms);

            if ((launch.flag & ID_MASK) != 0)
            {
                @object.set_flag(launch.flag, 1);
            }

            @object.connect(this, null);
            loot.add(@object);
            objects.push_back(@object);

            LootCreatedMessage message = new();
            message.id = parms.id;
            message.owner = owner;
            message.good = Arch2Good(launch.contents!.get_id());
            message.units = launch.units;
            SendControllerMessage((int)CONTROLLER_MSG_LOOT_CREATED, message);

            FillLootInfo(items[i], cloot);
        }

        FLPACKET_CREATELOOT info = new();
        info.ownerID = owner;
        info.unknown04 = kind;
        info.items = items;
        info.count = (byte)count;
        foreach (var observer in observers)
        {
            observer.create_loot(info, objects);
        }
    }

    public void launch_mine(MineLaunch launch)
    {
        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        if (ids == null)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 821, "%s", "Failed to get instance of global ID maker.\n");
            return;
        }

        Mine mine = new Mine();
        Archetype.Root? archetype = launch.mine;
        archetype!.load();
        mine.instantiate_cobject(archetype);
        archetype.Release();

        CProjectile.CreateParms parms = new();
        parms.id = ids.AllocateObjectID();
        if ((parms.id & ID_MASK) == 0)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 835, "%s", "Failed to allocate valid ID for new mine.\n");
            mine.Delete();
            return;
        }

        parms.objectDB = this;
        parms.ownerPlayer = 0;
        parms.position = launch.position;
        parms.orientation = launch.orientation;
        parms.velocity = launch.velocity;
        parms.angularVelocity = random_inside_sphere(launch.velocity.Magnitude());
        parms.owner = launch.ownerID;
        CObjectCast<CMine>(mine)!.init(parms);

        mine.connect(this, null);
        mine.start();
        mines.add(mine);

        FLPACKET_CREATEMINE info = new();
        info.id = parms.id;
        info.archID = launch.mine!.get_id();
        info.position = parms.position;
        info.orientation = new Quaternion(parms.orientation);
        info.velocity = parms.velocity;
        info.angularVelocity = parms.angularVelocity;
        info.ownerID = launch.ownerID;
        info.launcherID = launch.launcherID;
        foreach (var observer in observers)
        {
            observer.create_mine(info, mine);
        }
    }

    public void explode_asteroid_mine(FLPACKET_EXPLODEASTEROIDMINE explosion)
    {
        FLPACKET_EXPLODEASTEROIDMINE info = new();
        info.id = explosion.id;
        info.position = explosion.position;
        foreach (var observer in observers)
        {
            observer.explode_asteroid_mine(info);
        }
    }

    public void launch_countermeasure(CounterMeasureLaunch launch)
    {
        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        if (ids == null)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 884, "%s", "Failed to get instance of global ID maker.\n");
            return;
        }

        CounterMeasure counterMeasure = new CounterMeasure();
        Archetype.Root? archetype = launch.counterMeasure;
        archetype!.load();
        counterMeasure.instantiate_cobject(archetype);
        archetype.Release();

        CProjectile.CreateParms parms = new();
        parms.id = ids.AllocateObjectID();
        if ((parms.id & ID_MASK) == 0)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 899, "%s", "Failed to allocate valid ID for new mine.\n");
            counterMeasure.Delete();
            return;
        }

        parms.objectDB = this;
        parms.ownerPlayer = 0;
        parms.position = launch.position;
        parms.orientation = launch.orientation;
        parms.velocity = launch.velocity;
        parms.angularVelocity = random_inside_sphere(launch.velocity.Magnitude());
        parms.owner = launch.ownerID;
        CObjectCast<CCounterMeasure>(counterMeasure)!.init(parms);

        counterMeasure.connect(this, null);
        counterMeasure.start();
        counterMeasures.add(counterMeasure);

        FLPACKET_CREATEMINE info = new();
        info.id = parms.id;
        info.archID = launch.counterMeasure!.get_id();
        info.position = parms.position;
        info.orientation = new Quaternion(parms.orientation);
        info.velocity = parms.velocity;
        info.angularVelocity = parms.angularVelocity;
        info.ownerID = launch.ownerID;
        info.launcherID = launch.launcherID;
        foreach (var observer in observers)
        {
            observer.create_countermeasure(info, counterMeasure);
        }
    }

    public void launch_munition(MunitionLaunch launch)
    {
        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        if (ids == null)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 937, "%s", "Failed to get instance of global ID maker.\n");
            return;
        }

        uint id = ids.AllocateObjectID();
        if (id == 0)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 944, "%s", "Failed to allocate valid, dynamic ID for guided object.\n");
            return;
        }

        GameObject? target = find(launch.targetID);

        Guided guided = new Guided();
        Archetype.Root? archetype = launch.munition;
        archetype!.load();
        guided.instantiate_cobject(archetype);
        archetype.Release();

        CGuided.CreateParms parms = new();
        parms.id = id;
        parms.objectDB = this;
        parms.position = launch.position;
        parms.ownerPlayer = 0;
        parms.orientation = launch.orientation;
        parms.velocity = launch.velocity;
        parms.owner = launch.ownerID;
        parms.subTarget = launch.targetSubObj;
        parms.target = target;
        CObjectCast<CGuided>(guided)!.init(parms);

        this.guided.add(guided);
        guided.connect(this, null);
        guided.start();

        StdVector<GameObject?> objects = new(1, guided);

        FLPACKET_CREATEGUIDED info = new();
        info.archID = launch.munition!.get_id();
        info.id = parms.id;
        info.position = parms.position;
        info.unknown2C = 0;
        info.orientation = new Quaternion(parms.orientation);
        info.ownerID = launch.ownerID;
        info.targetSubObj = launch.targetSubObj;
        info.targetID = launch.targetID;
        info.launcherID = launch.launcherID;
        foreach (var observer in observers)
        {
            observer.create_guided(info, objects);
        }

        if (target != null && !target.is_dead())
        {
            CEqObj? eqobj = AsEqObj(target);
            IBehaviorManager? behavior = eqobj != null ? eqobj.get_behavior_interface() : null;
            if (behavior != null)
            {
                MissileEvent data = new();
                data.owner = launch.ownerID;
                data.missile = id;

                BehaviorEvent message = new();
                message.type = BEHAVIOR_MSG_MISSILE;
                message.data = data;
                behavior.receive(message);
            }
        }
    }

    public void launch_projectiles(ProjectileLaunch launch)
    {
        Bullet bullet = new Bullet();
        Archetype.Root? archetype = launch.munition;
        archetype!.load();
        bullet.instantiate_cobject(archetype);
        archetype.Release();

        CProjectile.CreateParms parms = new();
        parms.owner = launch.ownerID;
        parms.position = launch.position;
        parms.objectDB = this;
        parms.orientation = launch.orientation;
        parms.velocity = launch.velocity;
        CObjectCast<CBeam>(bullet)!.init(parms);

        bullet.connect(this, null);
        bullets.add(bullet);
    }

    public GameObject? create_asteroid(uint id)
    {
        SrvAsteroid.MedAsteroid asteroid = new SrvAsteroid.MedAsteroid();
        asteroid.set_cobject(id);
        asteroid.connect(this, null);
        asteroids.add(asteroid);

        return asteroid;
    }

    public GameObject? create_asteroid_mine(uint id)
    {
        SrvAsteroid.MedMine mine = new SrvAsteroid.MedMine();
        mine.set_cobject(id);
        mine.connect(this, null);
        asteroids.add(mine);

        return mine;
    }

    public Solar? read_solar(INI_Reader ini)
    {
        CSolar.CreateParms parms = new();
        Archetype.Solar? archetype = null;
        CSolar.ReadObj(ini, ref archetype, parms);
        parms.objectDB = this;
        if (archetype == null)
        {
            return null;
        }

        archetype.load();
        Solar solar = new Solar();
        solar.instantiate_cobject(archetype);
        CObjectCast<CSolar>(solar)!.init(parms);
        solars.add(solar);
        archetype.Release();
        solar.connect(this, null);
        solar.init_equipment();
        return solar;
    }

    public Solar? create_solar(NewSolarInfo info)
    {
        Solar solar = new Solar();
        Archetype.Root? archetype = Archetype.GetSolar(info.info.archID);
        archetype!.load();
        solar.instantiate_cobject(archetype);
        archetype.Release();

        CSolar? csolar = CObjectCast<CSolar>(solar);
        CSolar.CreateParms parms = new();
        parms.id = info.info.id;
        parms.objectDB = this;
        parms.hitPts = (float)info.info.hitPts;
        parms.position = info.info.pos;
        parms.ownerPlayer = 0;
        parms.orientation = new Matrix3(info.info.orientation);
        parms.visit = (byte)(info.unknownB4 ? 1 : 0);
        parms.@base = info.info.@base;
        parms.dockBase = info.info.@base;
        parms.vibe = info.info.vibe;
        parms.voiceID = info.info.voiceID;
        parms.costume = info.info.costume;
        if (info.info.unknown6C != 0)
        {
            parms.equipment.CopyFrom(Loadout.Get(info.info.unknown6C)!.equipment);
        }
        parms.equipment.append(info.info.equipment);
        parms.collisionGroups.CopyFrom(info.info.collisionGroups);
        parms.nickname = info.nickname;
        parms.destructible = true;
        parms.dynamic = info.info.dynamic;
        csolar!.init(parms);

        if ((info.flag & ID_MASK) != 0)
        {
            solar.set_flag(info.flag, 1);
        }

        solar.connect(this, null);
        solar.init_equipment();
        solars.add(solar);

        ISpatialPartition? index = get_spatial(OBJ_SOLARS);
        if (index != null)
        {
            index.add(new ISpatialPartition.Entry(solar, solar.get_position(), csolar.radius));
        }

        csolar.enable_collisions_r(true);

        foreach (var observer in observers)
        {
            info.info.flagged = solar.has_flag(observer.client);
            info.info.unknownB0 = Players[observer.client].reputation;
            observer.create_solar(info.info, solar);
        }
        return solar;
    }

    public Ship? create_ship(NewShipInfo @in)
    {
        Ship ship = new Ship();
        CShipCreateInfo info = @in.info.Clone();
        CShip? cship;

        if (info.ownerPlayer != 0 && SinglePlayer())
        {
            ship.set_cobject(@in.info.id);
            cship = CObjectCast<CShip>(ship);
        }
        else
        {
            Archetype.Root? archetype = Archetype.GetShip(info.archID);
            archetype!.load();
            ship.instantiate_cobject(archetype);
            archetype.Release();
            cship = CObjectCast<CShip>(ship);

            CShip.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = this;
            parms.ownerPlayer = info.ownerPlayer;
            parms.hitPts = (float)info.hitPts;
            parms.position = info.pos;
            parms.orientation = new Matrix3(info.orientation);
            parms.velocity = info.velocity;
            parms.angularVelocity = info.angularVelocity;
            parms.usingTradelane = info.usingTradelane;
            parms.vibe = info.vibe;
            parms.rank = info.rank;
            parms.voiceID = info.voiceID;
            parms.costume = info.costume;
            if (info.unknown6C != 0)
            {
                parms.equipment.CopyFrom(Loadout.Get(info.unknown6C)!.equipment);
            }
            parms.equipment.append(info.equipment);
            parms.collisionGroups.CopyFrom(info.collisionGroups);
            parms.groupName = info.groupName;
            parms.@base = info.@base;
            cship!.init(parms);

            if (info.ownerPlayer != 0 && Players[info.ownerPlayer].group != null)
            {
                cship.groupID = Players[info.ownerPlayer].group!.GetID();
            }
        }

        if ((@in.flag & ID_MASK) != 0)
        {
            ship.set_flag(@in.flag, 1);
        }

        ship.connect(this, null);
        ship.init_equip_ids(@in.equipIdMaker, @in.data);
        ships.add(ship);

        if (!SinglePlayer() || info.ownerPlayer != 0)
        {
            cship!.enable_collisions_r(true);
        }

        foreach (var observer in observers)
        {
            if (observer.client != info.ownerPlayer)
            {
                info.flagged = ship.has_flag(observer.client);
                observer.create_ship(info, ship);
            }
        }
        return ship;
    }

    public void object_destroyed(GameObject? @object, DestroyType type)
    {
        uint client = @object!.csimple()!.GetOwnerPlayer();
        if (client != 0)
        {
            uint id = @object.get_id();
            if (Players.is_valid_ship_owner(client, id))
            {
                PlayerData player = Players[client];
                player.terminate_trade();
                player.stop_trade_request(true);
                if (type == FUSE)
                {
                    player.set_hull_status(0.0f, false);
                }
                player.ship = 0;

                ShipDestroyedMessage message = new();
                message.client = client;
                message.system = player.system;
                SendControllerMessage((int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED, message);
            }
        }

        foreach (var observer in observers)
        {
            observer.destroy_object(@object, (uint)type);
        }
    }

    public void explosion(ExplosionDamageEvent @event)
    {
        GameObject? attacker = find(@event.attackerID);
        CObject?[] collisions = new CObject?[60];
        int count = PhySys.FindSphereCollisions(get_id(), @event.position, @event.explosion!.radius, collisions);

        StdVector<CObject?> objects = new();
        objects.reserve(count);
        for (int i = 0; i < count; i++)
        {
            string? group = PhySys.GetCollisionGroup(collisions[i]);
            if (@event.collisionGroup == null || group == null || CRuntime.StrICmp(@event.collisionGroup, group) != 0)
            {
                objects.push_back(GetRoot(collisions[i]));
            }
        }

        if (@event.explosion.hullDamage > 0.0f || @event.explosion.energyDamage > 0.0f)
        {
            StdVector<uint> damaged = new();
            foreach (CObject? collision in objects)
            {
                CSimple? simple = CObjectCast<CSimple>(collision);
                if (simple == null)
                {
                    continue;
                }

                uint id = simple.get_id();
                if (id == @event.projectileID || Std.find(damaged.begin(), damaged.end(), id) != damaged.end())
                {
                    continue;
                }
                damaged.push_back(id);

                GameObject? @object = find(id);
                if (@object == null || @object.is_dead())
                {
                    continue;
                }
                if (!allowPvP && attacker != null && attacker.is_player() && @object.is_player())
                {
                    continue;
                }

                DamageList damage = new();
                damage.set_cause(@event.cause);
                damage.set_inflictor_id(@event.attackerID);
                if (attacker != null)
                {
                    damage.set_inflictor_owner_player(attacker.csimple()!.GetOwnerPlayer());
                }
                @object.process_explosion_damage(@event, damage);
                @object.apply_damage_list(damage);
            }
        }

        if (@event.explosion.impulse != 0.0f)
        {
            foreach (CObject? collision in objects)
            {
                CSimple? simple = CObjectCast<CSimple>(collision);
                if (simple == null || simple.GetOwnerPlayer() != 0)
                {
                    continue;
                }

                Vector direction = simple.get_center_of_mass() - @event.position;
                float lengthSq = direction.MagnitudeSquared();
                if (lengthSq != 0.0f)
                {
                    direction *= 1.0f / global::System.MathF.Sqrt(lengthSq);
                }
                else
                {
                    direction = random_on_unit_sphere();
                }
                direction *= @event.explosion.impulse;

                if (simple.physical != null)
                {
                    PhySys.AddImpulseAtPoint(simple, direction, @event.position);
                }
            }
        }
    }

    public void damage_applied(GameObject? @object, DamageList damage)
    {
        if (damage.damageEntries.empty())
        {
            return;
        }

        uint id = @object!.get_id();
        uint client = @object.csimple()!.GetOwnerPlayer();
        CEqObj? eqobj = AsEqObj(@object);
        if (Players.is_valid_ship_owner(client, id) && eqobj != null)
        {
            PlayerData player = Players[client];
            foreach (ref DamageEntry entry in damage.damageEntries)
            {
                if (SubObjectID.IsEquipID(entry.subObj))
                {
                    if (entry.fate == DamageEntry.SubObjFate.SOF_ALIVE)
                    {
                        EquipDesc item = new();
                        CEquip? equip = eqobj.equipManager.FindByID(entry.subObj);
                        if (equip != null && equip.GetEquipDesc(item))
                        {
                            player.modify_item(item.id, item.hardpoint, item.count, item.status, item.equipped, false);
                        }
                    }
                    else
                    {
                        player.remove_item(entry.subObj, -1, false);
                    }
                }
                else if (SubObjectID.IsArchGroupID(entry.subObj))
                {
                    CArchGroup? group = eqobj.archGroupManager.FindByID(entry.subObj);
                    if (group != null)
                    {
                        player.set_group_health(entry.subObj, group.GetRelativeHealth());
                    }
                }
                else if (entry.subObj == SUBOBJ_ID_ROOT)
                {
                    player.set_hull_status(eqobj.get_relative_health(), false);
                }
            }
        }

        DamageList destroyed = new();
        if (CObjectCast<CSolar>(@object.cobject()) != null)
        {
            foreach (ref DamageEntry entry in damage.damageEntries)
            {
                if (entry.fate != DamageEntry.SubObjFate.SOF_ALIVE)
                {
                    destroyed.damageEntries.push_back(entry);
                }
            }
        }

        foreach (var observer in observers)
        {
            observer.damage_object(@object.get_id(), damage, destroyed);
        }
    }

    public void update_object(SSPObjUpdateInfo info, uint client)
    {
        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            CSimple? simple = CObjectCast<CSimple>(node!.data);
            if (simple!.get_id() != info.objID)
            {
                continue;
            }

            PhySys.RCSet(simple, info.pos, info.dir, info.timestamp);

            SSPObjUpdateInfoSimple update = new();
            update.timestamp = (float)info.timestamp;
            update.state = info.state;
            update.objID = info.objID;
            update.dir = info.dir;
            update.pos = info.pos;
            update.throttle = info.throttle;
            foreach (var observer in observers)
            {
                if (observer.client != client)
                {
                    observer.update_object(update);
                }
            }
            return;
        }
    }

    public uint find_objects(global::System.Span<uint> ids, uint max_ids, in Vector position, float radius, uint types)
    {
        uint count = 0;
        if ((types & OBJ_SHIPS) != 0)
        {
            count = ships.find(ids, max_ids, position, radius, types);
        }

        if ((types & OBJ_SOLARS) == 0)
        {
            return count;
        }

        if (radius <= 0.0f)
        {
            count += solars.find(ids[(int)count..], max_ids - count, position, radius, types);
            return count;
        }

        ISpatialPartition? index = get_spatial(OBJ_SOLARS);
        if (index != null)
        {
            Geometry.Sphere sphere = new Geometry.Sphere(position, radius);
            ISpatialPartition.Result_2048 result = new();
            index.query(sphere, result);
            for (uint i = 0; i < result.count && count < max_ids; i++)
            {
                IObjRW? @object = (IObjRW?)result[i];
                uint type = 0;
                if (@object!.get_type(ref type) == 0 && (types & type) != 0)
                {
                    ids[(int)count++] = @object.get_id();
                }
            }
        }
        return count;
    }

    public void update(float delta)
    {
        double total = delta;
        double elapsed = 0.0;
        if (!SinglePlayer() && delta > MAX_STEP)
        {
            delta = MAX_STEP;
        }

        ISpatialPartition.Result_2048 result = new();
        while (elapsed < total)
        {
            elapsed += delta;

            ships.update(delta, dead);
            guided.update(delta, dead);

            ISpatialPartition? index = get_spatial(OBJ_SOLARS);
            if (index != null)
            {
                result.count = 0;
                foreach (var observer in observers)
                {
                    GameObject? ship = FindGameObject(Players[observer.client].ship);
                    if (ship != null)
                    {
                        index.query(new Geometry.Sphere(ship.get_position(), activeRange), result);
                    }
                }

                MetaNode<GameObject>? node = null;
                while (active.traverse(ref node))
                {
                    if (node!.data != null)
                    {
                        result.add(node.data);
                    }
                }

                if (result.count > 1)
                {
                    result.count = RemoveDuplicates(result.objects, result.count);
                }

                for (uint i = 0; i < result.count; i++)
                {
                    ((GameObject)result[i]!).update(delta);
                }
            }

            loot.update(delta, dead);
            bullets.update(delta, dead);
            mines.update(delta, dead);
            counterMeasures.update(delta, dead);
            CmnAsteroid.Update(this, delta);
            SrvAsteroid.Update(this);
            asteroids.update(delta, dead);

            DeleteObjects(dead);

            if (!pending.empty())
            {
                StdList<uint> leaving = new();
                for (StdList<StarSystem.Pending>.Iterator it = pending.begin(); it != pending.end(); ++it)
                {
                    Pending docking = it.Value;
                    GameObject? @object = docking.@object.get();
                    if (@object == null)
                    {
                        continue;
                    }
                    GameObject? host = docking.host.get();
                    uint hostID = 0;
                    if (host != null && AsEqObj(host)!.@base == 0)
                    {
                        hostID = host.get_id();
                    }

                    DockedMessage message = new();
                    message.ship = @object.get_id();
                    message.target = docking.target;
                    message.host = hostID;
                    message.landed = docking.lands;
                    if (docking.lands)
                    {
                        foreach (var observer in observers)
                        {
                            observer.land(@object.get_id(), hostID, docking.target);
                        }
                        SendControllerMessage((int)CONTROLLER_MSG_DOCKED, message);

                        uint client = @object.csimple()!.GetOwnerPlayer();
                        if (client == 0)
                        {
                            @object.object_destroyed(VANISH, 0);
                        }
                        else
                        {
                            leaving.push_back(client);
                        }
                    }
                    else
                    {
                        SendControllerMessage((int)CONTROLLER_MSG_DOCKED, message);
                    }
                }

                foreach (uint client in leaving)
                {
                    leave(client, 0);
                }
                foreach (var docking in pending)
                {
                    docking.Delete();
                }
                pending.clear();
            }

            if (!SinglePlayer() && !observers.empty())
            {
                MetaNode<GameObject>? node = null;
                while (bullets.traverse(ref node))
                {
                    CObjectCast<CBeam>(node!.data)!.move(delta);
                }

                PhySys.Update(system!.get_id(), delta);
                process_collisions();
            }

            if (total - elapsed < delta)
            {
                delta = (float)(total - elapsed);
            }
        }

        foreach (var observer in observers)
        {
            observer.update(total);
        }

        StdMap<uint, uint>? changed = Reputation.GetChangedAffiliationClientMap();
        if (changed == null)
        {
            return;
        }

        foreach (ref var entry in changed)
        {
            uint client = entry.first;
            uint ship = Players[client].ship;
            uint affiliation = uint.MaxValue;
            int vibe = Players[client].reputation;
            Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);

            if (ship != 0)
            {
                GameObject? @object = FindGameObject(ship);
                foreach (var observer in observers)
                {
                    if (observer.knows(@object))
                    {
                        pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_2(observer.client, ship, affiliation);
                    }
                }
            }
            else
            {
                pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_2(client, 0, affiliation);
            }
        }
        changed.clear();
    }

    public void add_active(GameObject? @object)
    {
        if ((@object!.get_object_type() & OBJ_SOLARS) != 0)
        {
            active.append(@object);
        }
    }

    public void remove_active(GameObject? @object)
    {
        MetaNode<GameObject>? node = null;
        while (active.traverse(ref node))
        {
            if (node!.data == @object)
            {
                active.remove(ref node);
                return;
            }
        }
    }

    public GameObject? find_solar(uint nickname)
    {
        MetaNode<GameObject>? node = null;
        while (solars.traverse(ref node))
        {
            if (CObjectCast<CSolar>(node!.data)!.nickname == nickname)
            {
                return node.data;
            }
        }
        return null;
    }

    public GameObject? find(uint id)
    {
        if ((id & ID_MASK) == 0)
        {
            return null;
        }

        if ((id & SysDB.solarHashConst) != 0)
        {
            foreach (ObjectList list in new ObjectList[] { solars, asteroids })
            {
                MetaNode<GameObject>? node = list.find(id);
                if (node != null)
                {
                    return node.data;
                }
            }
        }
        else
        {
            foreach (ObjectList list in new ObjectList[] { ships, loot, guided, mines, counterMeasures })
            {
                MetaNode<GameObject>? node = list.find(id);
                if (node != null)
                {
                    return node.data;
                }
            }
        }
        return null;
    }

    public GameObject? find(uint id, uint types)
    {
        if ((id & ID_MASK) == 0)
        {
            return null;
        }

        if (types == OBJ_ALL)
        {
            return find(id);
        }

        ObjectList list;
        if ((types & OBJ_SHIPS) != 0)
        {
            list = ships;
        }
        else if ((types & OBJ_LOOT) != 0)
        {
            list = loot;
        }
        else if ((types & OBJ_SOLARS) != 0)
        {
            list = solars;
        }
        else if ((types & OBJ_MINE) != 0)
        {
            list = mines;
        }
        else if ((types & OBJ_GUIDED) != 0)
        {
            list = guided;
        }
        else if ((types & OBJ_COUNTERMEASURE) != 0)
        {
            list = counterMeasures;
        }
        else if ((types & OBJ_ASTEROIDS) != 0)
        {
            list = asteroids;
        }
        else
        {
            return null;
        }

        MetaNode<GameObject>? node = list.find(id);
        return node != null ? node.data : null;
    }

    public void jump_out(GameObject? @object, EqObj? gate)
    {
        Ship ship = (Ship)@object!;
        if (ship.jumpGate != 0)
        {
            return;
        }

        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            if (node!.data!.csimple()!.GetOwnerPlayer() != 0)
            {
                continue;
            }

            IBehaviorManager? behavior = CObjectCast<CShip>(node.data)!.get_behavior_interface();
            if (behavior != null)
            {
                ObjectGoneEvent data = new();
                data.ship = @object.get_id();
                data.gate = gate!.get_id();
                gate.get_type(ref data.gateType);

                BehaviorEvent message = new();
                message.type = BEHAVIOR_MSG_OBJECT_GONE;
                message.data = data;
                behavior.receive(message);
            }
        }

        JumpOutMessage message1 = new();
        message1.ship = @object.get_id();
        message1.gate = gate!.get_id();
        message1.system = system!.get_id();
        SendControllerMessage((int)CONTROLLER_MSG_JUMP_OUT, message1);

        foreach (var observer in observers)
        {
            observer.switch_out(@object.get_id(), gate.get_id());
        }

        ship.jumpGate = gate.get_id();

        bool gateOrHole = (gate.get_object_type() & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0;
        if (@object.csimple()!.GetOwnerPlayer() == 0)
        {
            if (SinglePlayer())
            {
                CObjectCast<CShip>(@object)!.launchClear = false;
            }
            else
            {
                CObjectCast<CShip>(@object)!.enable_collisions_r(false);
                ship.jumpTimer = gateOrHole ? JUMP_TIME : NO_JUMP_TIME;
            }
        }
        else if (gateOrHole)
        {
            Invulnerability invulnerability = default;
            invulnerability.id = 2;
            invulnerability.invulnerable = true;
            invulnerability.playerProof = true;
            invulnerability.maxHitPtsLoss = 0.0f;
            @object.set_invulnerability(invulnerability);
        }
    }

    public void jump_in(GameObject? ship, GameObject? gate, in Vector position, in Matrix3 orientation)
    {
        uint type = 0;
        if (gate != null)
        {
            type = gate.get_object_type();
        }

        if (ship!.csimple()!.GetOwnerPlayer() == 0)
        {
            if ((type & OBJ_JUMP_GATE) != 0 || (type & OBJ_JUMP_HOLE) != 0)
            {
                CObjectCast<CShip>(ship)!.jump_in(ship, position, orientation, 0.5f);
            }
            else if ((type & OBJ_AIRLOCK_GATE) != 0)
            {
                CObjectCast<CShip>(ship)!.airlock_in(position, orientation);
            }
        }

        FLPACKET_SYSTEM_SWITCH_IN info = new();
        info.unknown00 = ship.get_id();
        info.unknown04 = type;
        info.unknown08 = position;
        info.unknown14 = new Quaternion(orientation);
        foreach (var observer in observers)
        {
            if (observer.knows(ship))
            {
                pClient!.Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(observer.client, info);
            }
        }
    }

    public void find_docking(StdList<IObjRW?> objects, uint @base)
    {
        MetaNode<GameObject>? node = null;
        while (solars.traverse(ref node))
        {
            GameObject @object = node!.data!;
            CSolar? solar = CObjectCast<CSolar>(@object);
            if (solar!.dockTarget != 0)
            {
                if (@base == 0 || solar.dockTarget == @base)
                {
                    objects.push_back(@object);
                }
            }
            else if (solar.type == (solar.type & OBJ_GATES) && @base == 0)
            {
                objects.push_back(@object);
            }
        }

        node = null;
        while (ships.traverse(ref node))
        {
            GameObject @object = node!.data!;
            CEqObj? eqobj = AsEqObj(@object);
            if (eqobj!.dockTarget != 0 && (@base == 0 || eqobj.dockTarget == @base))
            {
                objects.push_back(@object);
            }
        }
    }

    public void launch(GameObject? ship, GameObject? from, int dock)
    {
        if (ship!.csimple()!.GetOwnerPlayer() != 0)
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 1930, "%s", "StarSystem::launch() called on a player!");
            return;
        }

        CObjectCast<CShip>(ship)!.launch(ship, AsEqObj(from), dock);
        ((Ship)ship).set_launch_invulnerable();
    }

    public void remove_object(uint id)
    {
        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            node!.data!.notify_behavior((int)id);
        }

        node = null;
        while (solars.traverse(ref node))
        {
            node!.data!.notify_behavior((int)id);
        }
    }

    public void remove_ship(GameObject? ship, PhySys.CreateParms? parms)
    {
        uint client = ship!.csimple()!.GetOwnerPlayer();
        foreach (var observer in observers)
        {
            if (observer.client != client)
            {
                observer.destroy_object(ship, (uint)VANISH);
            }
        }

        ForgetObject(ship.get_id());

        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            if (node!.data == ship)
            {
                ships.remove(ref node);
                break;
            }
        }

        ship.disconnect(parms);
    }

    public void add_ship(GameObject? ship, PhySys.CreateParms? parms, in Vector position, in Matrix3 orientation)
    {
        parms!.system = get_id();

        CObject? cobject = ship!.CBase_state.cobj;
        cobject!.transform.Translation = position;
        cobject.transform.Orientation = orientation;
        DALib.Engine.UpdateInstance(cobject.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

        ship.connect(this, parms);
        ships.add(ship);

        CShipCreateInfo info = new();
        CShip? cship = CObjectCast<CShip>(ship);
        if (cship != null)
        {
            FillShipInfo(info, cship);
        }

        foreach (var observer in observers)
        {
            info.flagged = ship.has_flag(observer.client);
            observer.create_ship(info, ship);
        }
    }

    public void queue_dock(GameObject? @object, EqObj? host, uint target, bool lands)
    {
        Pending docking = new();
        docking.@object.CopyFrom(@object);
        docking.host.CopyFrom(host);
        docking.target = target;
        docking.lands = lands;
        pending.push_back(docking);
    }

    public bool activate(GameObject? @object, bool active, uint index)
    {
        EqObj? eqobj = @object as EqObj;
        if (eqobj == null)
        {
            return false;
        }

        int state = eqobj.activate(active, index);
        if (state == 0)
        {
            return false;
        }

        if (state == 1)
        {
            bool solar = CObjectCast<CSolar>(@object!.cobject()) != null;

            FLPACKET_ACTIVATEOBJECT info = new();
            info.id = @object.get_id();
            info.active = active;
            info.index = index;
            foreach (var observer in observers)
            {
                if (solar || observer.knows(@object))
                {
                    pClient!.Send_FLPACKET_SERVER_ACTIVATEOBJECT(observer.client, info);
                }
            }
        }
        return true;
    }

    public void munition_collision(SSPMunitionCollisionInfo info)
    {
        GameObject? target = find(info.unknown08);
        GameObject? attacker = find(info.unknown04);
        if (!allowPvP && attacker != null && attacker.is_player() && (target == null || target.is_player()))
        {
            return;
        }
        if (target == null || target.is_dead())
        {
            return;
        }

        Archetype.Equipment? munition = Archetype.GetEquipment(info.unknown00);
        if (munition == null || munition.get_class_type() != Archetype.AClassType.MUNITION)
        {
            return;
        }

        MunitionImpact impact = new();
        impact.munition = (Archetype.Munition)munition;
        impact.attackerID = info.unknown04;
        impact.subObj = (ushort)info.unknown0C;
        impact.position = info.pos;

        DamageList damage = new();
        uint type = impact.munition.type;
        if (type == OBJ_BULLET)
        {
            damage.set_cause(DC_GUN);
        }
        else
        {
            damage.set_cause(type == OBJ_GUIDED ? (DamageCause)3 : DC_COLLISION);
        }
        damage.set_inflictor_id(info.unknown04);
        if (attacker != null)
        {
            damage.set_inflictor_owner_player(attacker.csimple()!.GetOwnerPlayer());
        }

        target.process_munition_impact(impact, damage);
        target.apply_damage_list(damage);
    }

    public void badlands_collision(in SSPBadLandsObjCollisionInfo info)
    {
        GameObject? @object = find(info.unknown04);
        if (@object != null && !@object.is_dead() && !@object.is_invulnerable())
        {
            @object.object_destroyed(FUSE, info.unknown00);
        }
    }

    public void object_collision(in SSPObjCollisionInfo info, GameObject? @object)
    {
        GameObject? other = find(info.unknown00);
        if (!allowPvP && other != null && other.is_player() && (@object == null || @object.is_player()))
        {
            return;
        }
        if (@object == null || @object.is_dead())
        {
            return;
        }

        DamageHit hit = default;
        hit.subObj = (ushort)info.unknown0C;
        hit.damage = info.unknown10;
        hit.attackerID = info.unknown00;

        DamageList damage = new();
        damage.set_cause(DC_COLLISION);
        damage.set_inflictor_id(hit.attackerID);
        if (other != null)
        {
            damage.set_inflictor_owner_player(other.csimple()!.GetOwnerPlayer());
        }

        @object.process_damage_hit(hit, damage);
        @object.apply_damage_list(damage);
    }

    public void find_collider(CObject? @object, uint part, ref GameObject? found, ref ushort sub_obj)
    {
        found = null;
        sub_obj = SUBOBJ_ID_NONE;

        CSimple? root = CObjectCast<CSimple>(GetRoot(@object));
        if (root == null)
        {
            return;
        }

        if (CObjectCast<CBeam>(root) == null)
        {
            found = find(root.get_id());
        }
        else
        {
            MetaNode<GameObject>? node = null;
            while (bullets.traverse(ref node))
            {
                if (node!.data!.cobject() == @object)
                {
                    found = node.data;
                    break;
                }
            }
        }

        if (found == null)
        {
            return;
        }

        CEqObj? eqobj = AsEqObj(found);
        if (eqobj == null)
        {
            sub_obj = SUBOBJ_ID_ROOT;
            return;
        }

        int instance = @object!.part_to_inst(part);
        if (instance == -1)
        {
            instance = @object.get_index();
        }
        sub_obj = eqobj.inst_to_subobj_id(instance);

        if (!SubObjectID.IsShieldEquipID(sub_obj))
        {
            CEShield? shield = CEShield.cast(eqobj.equipManager.FindFirst(EQUIP_SHIELD));
            if (shield != null && shield.IsFunctioning())
            {
                sub_obj = shield.GetID();
            }
        }
    }

    public void process_collisions()
    {
        MetaNode<GameObject>? node = null;
        while (bullets.traverse(ref node))
        {
            PhySys.GenerateCollisions(CObjectCast<CBeam>(node!.data));
        }

        PhySys.GetCollisions(get_id(), out global::System.ReadOnlySpan<PhySys.CollisionEvent> events);
        for (int i = 0; i < events.Length; i++)
        {
            PhySys.CollisionEvent @event = events[i];

            GameObject? a = null;
            ushort subA = 0;
            find_collider(@event.objA, @event.partA, ref a, ref subA);
            if (a == null)
            {
                continue;
            }

            GameObject? b = null;
            ushort subB = 0;
            find_collider(@event.objB, @event.partB, ref b, ref subB);
            if (b == null)
            {
                continue;
            }

            ObjCollision collision = new();
            collision.subObj = subA;
            collision.other = b;
            collision.otherSubObj = subB;
            collision.position = @event.position;
            collision.normal = @event.normal;
            collision.impulse = @event.impulse;
            a.process_collision(collision);

            ObjCollision reverse = new();
            reverse.subObj = subB;
            reverse.other = a;
            reverse.otherSubObj = subA;
            reverse.position = @event.position;
            reverse.normal = -@event.normal;
            reverse.impulse = -@event.impulse;
            b.process_collision(reverse);
        }
    }

    public override IObjRW? find_object(uint id)
    {
        return find(id);
    }

    public override IObjRW? traverse(IObjDB.Iterator it)
    {
        IObjRW? @object = null;
        if ((it.types & OBJ_SHIPS) != 0 &&
            (@object = TraverseList(it.types, ships, ref it.node, ref it.list, (it.types & OBJ_SHIPS) != OBJ_SHIPS)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_SOLARS) != 0 &&
            (@object = TraverseList(it.types, solars, ref it.node, ref it.list, (it.types & OBJ_SOLARS) != OBJ_SOLARS)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_LOOT) != 0 && (@object = TraverseList(it.types, loot, ref it.node, ref it.list, false)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_GUIDED) != 0 && (@object = TraverseList(it.types, guided, ref it.node, ref it.list, false)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_BULLET) != 0 && (@object = TraverseList(it.types, bullets, ref it.node, ref it.list, false)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_MINE) != 0 && (@object = TraverseList(it.types, mines, ref it.node, ref it.list, false)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_COUNTERMEASURE) != 0 && (@object = TraverseList(it.types, counterMeasures, ref it.node, ref it.list, false)) != null)
        {
            return @object;
        }
        if ((it.types & OBJ_ASTEROID) != 0)
        {
            @object = TraverseList(it.types, asteroids, ref it.node, ref it.list, false);
        }
        return @object;
    }

    public void send_cargo(GameObject? @object)
    {
        foreach (var observer in observers)
        {
            if (@object!.csimple()!.GetOwnerPlayer() != observer.client)
            {
                observer.send_equipment(@object);
            }
        }
    }

    public void spawn_loot(in Vector position, uint crate, uint contents, uint units)
    {
        LootLaunch loot = new();
        loot.id = CFLIDMaker.GetInstance()!.AllocateObjectID();
        loot.contents = Archetype.GetEquipment(contents);
        if (loot.contents == null)
        {
            return;
        }

        loot.contentsHitPts = loot.contents.hitPoints;
        loot.units = units;
        if (crate != 0)
        {
            loot.crate = Archetype.GetEquipment(crate);
        }
        if (loot.crate == null)
        {
            loot.crate = loot.contents.get_loot_appearance();
        }
        if (loot.crate == null)
        {
            return;
        }

        loot.hitPts = loot.crate.hitPoints;
        loot.position = position;
        loot.orientation = Matrix3.Identity;
        loot.velocity = random_inside_sphere(20.0f);
        loot.angularVelocity = random_inside_sphere(3.0f);
        create_loot(0, LOOT_SPAWNED, [loot], 1);
    }

    public void send_comm(uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int line_count, uint type, float radio_silence, bool global)
    {
        Vector position = default;
        bool noSender = (sender & ID_MASK) == 0;
        if (!noSender)
        {
            GameObject? @object = find(sender);
            if (@object == null)
            {
                return;
            }
            position = @object.get_position();
        }

        foreach (var observer in observers)
        {
            uint client = observer.client;
            if (!Players.is_valid(client))
            {
                continue;
            }

            uint ship = Players[client].ship;
            if (noSender)
            {
                if (Pub.SinglePlayer() || receiver == ship || global)
                {
                    observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
                }
            }
            else if (receiver == ship)
            {
                observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
                if (!global)
                {
                    return;
                }
            }
            else if (global)
            {
                GameObject? @object = find(ship);
                if (@object != null && (@object.get_position() - position).MagnitudeSquared() <= 100000000.0f)
                {
                    observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
                }
            }
        }
    }

    public void go_tradelane(uint ship, uint ring1, uint ring2, bool instant, float position)
    {
        uint client = 0;
        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            GameObject @object = node!.data!;
            if (@object.get_id() == ship)
            {
                client = @object.csimple()!.GetOwnerPlayer();

                TradelaneMessage message = new();
                message.ship = ship;
                message.ring1 = ring1;
                message.ring2 = ring2;
                message.system = system!.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_TRADELANE_ENTER, message);

                CShip? cship = CObjectCast<CShip>(@object);
                if (cship != null)
                {
                    cship.use_tradelane(true);
                }
            }
            else if (@object.csimple()!.GetOwnerPlayer() == 0)
            {
                IBehaviorManager? behavior = CObjectCast<CShip>(@object)!.get_behavior_interface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.TradelaneEvent @event = new();
                    @event.enter = true;
                    @event.exitLane = false;
                    @event.instant = instant;
                    @event.position = position;
                    @event.unknown08 = 0;
                    @event.ship = ship;
                    @event.target = ring1;
                    @event.nextRing = (int)ring2;
                    BehaviorEvent message = new();
                    message.type = BEHAVIOR_MSG_TRADELANE;
                    message.data = @event;
                    behavior.receive(message);
                }
            }
        }

        XGoTradelane info = new();
        info.ship = ship;
        info.ring1 = ring1;
        info.ring2 = ring2;
        info.instant = instant;
        foreach (var observer in observers)
        {
            if (observer.client != client && observer.knows(ship))
            {
                pClient!.Send_FLPACKET_COMMON_GOTRADELANE(observer.client, info);
            }
        }
    }

    public void stop_tradelane(uint ship, uint ring1, uint ring2)
    {
        uint client = 0;
        MetaNode<GameObject>? node = null;
        while (ships.traverse(ref node))
        {
            GameObject @object = node!.data!;
            if (@object.get_id() == ship)
            {
                client = @object.csimple()!.GetOwnerPlayer();

                TradelaneMessage message = new();
                message.ship = ship;
                message.ring1 = ring1;
                message.ring2 = ring2;
                message.system = system!.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_TRADELANE_LEAVE, message);

                CShip? cship = CObjectCast<CShip>(@object);
                if (cship != null)
                {
                    cship.use_tradelane(false);
                }
            }

            if (@object.csimple()!.GetOwnerPlayer() == 0 && !@object.is_dead())
            {
                IBehaviorManager? behavior = CObjectCast<CShip>(@object)!.get_behavior_interface();
                if (behavior != null)
                {
                    global::Liberty.Game.Common.TradelaneEvent @event = new();
                    @event.enter = false;
                    @event.exitLane = false;
                    @event.instant = false;
                    @event.position = 0.0f;
                    @event.unknown08 = 0;
                    @event.ship = ship;
                    @event.target = ring1;
                    @event.nextRing = 0;
                    BehaviorEvent message = new();
                    message.type = BEHAVIOR_MSG_TRADELANE;
                    message.data = @event;
                    behavior.receive(message);
                }
            }
        }

        foreach (var observer in observers)
        {
            if (observer.client != client && observer.knows(ship))
            {
                pClient!.Send_FLPACKET_COMMON_STOPTRADELANE(observer.client, ship, ring1, ring2);
            }
        }
    }

    public void guns_fired(uint shooter, StdVector<ushort> guns, in Vector target, uint client)
    {
        XFireWeaponInfo info = new();
        info.@object = shooter;
        info.target = target;
        info.hpIds.CopyFrom(guns);
        foreach (var observer in observers)
        {
            if (observer.client != client && observer.knows(shooter))
            {
                pClient!.Send_FLPACKET_COMMON_FIREWEAPON(observer.client, info);
            }
        }
    }

    public void activate_equip(uint ship, ushort id, bool activate, int client)
    {
        foreach (var observer in observers)
        {
            if (observer.client != (uint)client && observer.knows(ship))
            {
                XActivateEquip info = new();
                info.ship = ship;
                info.id = id;
                info.activate = activate;
                pClient!.Send_FLPACKET_COMMON_ACTIVATEEQUIP(observer.client, info);
            }
        }
    }

    public void toggle_cruise(uint ship, bool activate, bool disrupted, int client)
    {
        foreach (var observer in observers)
        {
            if (observer.client != (uint)client && observer.knows(ship))
            {
                XActivateCruise info = new();
                info.ship = ship;
                info.activate = activate;
                info.unknown05 = disrupted;
                pClient!.Send_FLPACKET_COMMON_ACTIVATECRUISE(observer.client, info);
            }
        }
    }

    public void toggle_thrusters(uint ship, bool activate, int client)
    {
        foreach (var observer in observers)
        {
            if (observer.client != (uint)client && observer.knows(ship))
            {
                XActivateThrusters info = new();
                info.ship = ship;
                info.activate = activate;
                pClient!.Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(observer.client, info);
            }
        }
    }

    public void set_gun_target(uint ship, ushort gun, IObjRW? target, ushort sub_target, int client)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object == null)
        {
            return;
        }

        foreach (var observer in observers)
        {
            if (observer.client == (uint)client)
            {
                continue;
            }

            uint type = 0;
            @object.get_type(ref type);
            if ((type & OBJ_SOLARS) != 0 || observer.knows(@object))
            {
                XSetTarget info = new();
                info.ship = ship;
                info.target = target != null ? target.get_id() : 0;
                info.subObjID = sub_target;
                info.slot = gun;
                pClient!.Send_FLPACKET_COMMON_SETTARGET(observer.client, info);
            }
        }
    }

    public void burn_fuse(FLPACKET_BURNFUSE info)
    {
        foreach (var observer in observers)
        {
            if (observer.knows(info.unknown04))
            {
                pClient!.Send_FLPACKET_SERVER_BURNFUSE(observer.client, info);
            }
        }
    }

    public void tractor_objects(int client, XTractorObjects info)
    {
        foreach (var observer in observers)
        {
            if (observer.client == (uint)client || !observer.knows(info.ship))
            {
                continue;
            }

            XTractorObjects packet = new();
            packet.ship = info.ship;
            packet.unknown04 = info.unknown04;
            foreach (uint @object in info.objects)
            {
                if (observer.knows(@object))
                {
                    packet.objects.push_back(@object);
                }
            }
            pClient!.Send_FLPACKET_COMMON_TRACTOROBJECTS(observer.client, packet);
        }
    }

    public ushort add_cargo(GameObject? @object, uint arch_id, uint count, float status, bool mission)
    {
        EqObj eqObject = (EqObj)@object!;
        uint client = @object.csimple()!.GetOwnerPlayer();
        CECargo? cargo = null;

        CEquip? stack = null;
        if (arch_is_combinable(arch_id) && !mission)
        {
            CEqObj? eqobj = eqObject.ceqobj();
            CEquipTraverser traverser = new((int)EQUIP_CARGO);
            for (CEquip? equip = eqobj!.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
            {
                if (equip.EquipArch()!.get_id() == arch_id)
                {
                    stack = equip;
                    break;
                }
            }

            if (stack != null && ((CECargo)stack).GetCount() == 0)
            {
                eqobj.equipManager.CleanUp();
                stack = null;
            }
        }

        if (stack != null)
        {
            cargo = (CECargo)stack;
            cargo.AddToStack(count, status);
            if (Players.is_valid_ship_owner(client, @object.get_id()))
            {
                Players[client].add_cargo(arch_id, (int)count, status, false, false);
            }
        }
        else
        {
            ushort id;
            if (Players.is_valid_ship_owner(client, @object.get_id()))
            {
                id = Players[client].add_cargo(arch_id, (int)count, status, mission, false);
            }
            else
            {
                id = ((Ship)@object).allocate_equip_id();
            }

            EquipDesc item = new();
            item.set_id(id);
            item.set_arch_id(arch_id);
            item.set_count((int)count);
            item.set_status(status);
            item.set_equipped(false);
            item.set_temporary(mission);
            item.make_internal();
            if (eqObject.ceqobj()!.add_item(item))
            {
                cargo = CECargo.cast(eqObject.ceqobj()!.equipManager.FindByID(id));
            }
        }

        EquipDesc item1 = new();
        if (cargo != null && cargo.GetEquipDesc(item1))
        {
            foreach (var observer in observers)
            {
                if (observer.knows(@object))
                {
                    pClient!.Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(observer.client, @object.get_id(), item1);
                }
            }
        }
        else
        {
            SERVER_ERROR("Server/Space/StarSys.cpp", 2715, "%s", "StarSys::add_cargo().  Failed to get client cargo description.");
        }

        return cargo != null ? cargo.GetID() : SUBOBJ_ID_NONE;
    }

    public void remove_cargo(GameObject? @object, ushort id, uint count)
    {
        CEquip? equip = ((EqObj)@object!).ceqobj()!.equipManager.FindByID(id);
        CECargo? cargo = equip != null ? CECargo.cast(equip) : null;
        if (cargo == null || cargo.GetCount() == 0)
        {
            return;
        }

        EquipDesc item = new();
        cargo.GetEquipDesc(item);
        cargo.RemoveFromStack(count);
        item.set_count((int)cargo.GetCount());
        item.set_status(cargo.GetRelativeHealth());

        uint client = @object.csimple()!.GetOwnerPlayer();
        if (Players.is_valid_ship_owner(client, @object.get_id()))
        {
            Players[client].remove_item(id, (int)count, false);
        }

        foreach (var observer in observers)
        {
            if (observer.knows(@object))
            {
                pClient!.Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(observer.client, @object.get_id(), item);
            }
        }
    }

    public void tractor_in(GameObject? @object, EqObj? ship, int count, ushort tractor)
    {
        CLoot? cloot = CObjectCast<CLoot>(@object);
        Archetype.Equipment? contents = cloot!.contentsArch;
        uint archID = contents!.get_id();
        uint units = cloot.units;
        uint taken = (uint)count;
        if (taken > units)
        {
            taken = units;
        }

        float status = 1.0f;
        if (!arch_is_combinable(archID))
        {
            status = cloot.contentsHitPts / contents.hitPoints;
        }
        else if (contents.get_class_type() == Archetype.AClassType.COMMODITY &&
            ((Archetype.Commodity)contents).get_decay_per_second() > 0.0f && taken == units)
        {
            float hitPts = cloot.contentsHitPts - ((Loot)@object!).decay;
            status = (hitPts < 0.0f ? 0.0f : hitPts) / contents.hitPoints;
        }

        ushort id = add_cargo(ship, archID, taken, status, cloot.temporary);

        TractoredMessage message = new();
        message.loot = @object!.get_id();
        message.ship = ship!.get_id();
        message.good = Arch2Good(archID);
        message.id = id;
        message.count = taken;
        SendControllerMessage((int)CONTROLLER_MSG_TRACTORED, message);

        FLPACKET_ITEMTRACTORED info = new();
        info.loot = @object.get_id();
        info.ship = ship.get_id();
        info.tractor = tractor;
        info.count = (ushort)taken;
        foreach (var observer in observers)
        {
            if (observer.knows(info.ship))
            {
                pClient!.Send_FLPACKET_SERVER_ITEMTRACTORED(observer.client, info);
            }
        }

        if (taken != units)
        {
            cloot.units = units - taken;
            return;
        }

        if (ship.csimple()!.GetOwnerPlayer() == 0 || !SinglePlayer())
        {
            CETractor? beam = CETractor.cast(CObjectCast<CShip>(ship)!.equipManager.FindByID(tractor));
            if (beam != null)
            {
                beam.RemoveTarget(@object.get_id());
            }
        }
        @object.object_destroyed((DestroyType)2, ship.get_id());
        cloot.units = 0;
    }

    public void use_item(GameObject? ship, ushort id, uint count)
    {
        uint client = ship!.csimple()!.GetOwnerPlayer();
        if (Players.is_valid_ship_owner(client, ship.get_id()))
        {
            Players[client].remove_item(id, (int)count, false);
        }

        FLPACKET_USEITEM info = new();
        info.unknown00 = ship.get_id();
        info.unknown04 = id;
        info.unknown06 = (ushort)count;
        foreach (var observer in observers)
        {
            if (observer.knows(info.unknown00))
            {
                pClient!.Send_FLPACKET_SERVER_USE_ITEM(observer.client, info);
            }
        }
    }

    public void jettison_cargo(GameObject? ship, ushort id, uint count)
    {
        uint client = ship!.csimple()!.GetOwnerPlayer();
        uint shipID = ship.get_id();
        if (Players.is_valid_ship_owner(client, shipID))
        {
            Players[client].remove_item(id, (int)count, false);
        }

        XJettisonCargo info = new();
        info.ship = shipID;
        info.slot = id;
        info.count = count;
        foreach (var observer in observers)
        {
            if (observer.knows(info.ship))
            {
                pClient!.Send_FLPACKET_COMMON_JETTISONCARGO(observer.client, info);
            }
        }
    }
}

public static partial class Globals
{

    public static void FillShipInfo(CShipCreateInfo info, CShip? ship)
    {
        info.usingTradelane = ship!.is_using_tradelane();
        info.archID = ship.get_archetype()!.get_id();
        info.pos = ship.get_position();
        info.orientation = new Quaternion(ship.get_orientation());
        info.velocity = ship.get_velocity();
        info.angularVelocity = ship.get_angular_velocity();
        info.id = ship.get_id();
        info.unknown6C = 0;
        ship.get_equip_desc_list(info.equipment);
        ship.get_collision_group_description(info.collisionGroups);
        info.throttle = ship.throttle;
        info.vibe = ship.vibe;
        info.costume = ship.commCostume;
        info.voiceID = ship.voiceID;
        info.groupName = ship.groupName;
        info.ownerPlayer = ship.GetOwnerPlayer();
        info.@base = ship.@base;
        info.groupID = ship.groupID;
        info.hitPts = FloatToInt(ship.get_hit_pts());

        uint rank = 0;
        Reputation.Vibe.GetRank(ship.vibe, ref rank);
        info.rank = rank;

    }

    public static void FillSolarInfo(CSolarCreateInfo info, CSolar? solar)
    {
        info.archID = solar!.get_archetype()!.get_id();
        info.pos = solar.get_position();
        info.orientation = new Quaternion(solar.get_orientation());
        info.id = solar.get_id();
        info.unknown6C = 0;
        solar.get_equip_desc_list(info.equipment);
        solar.get_collision_group_description(info.collisionGroups);
        info.vibe = solar.vibe;
        info.costume = solar.commCostume;
        info.voiceID = solar.voiceID;
        info.@base = solar.@base;
        info.destructible = solar.destructible;
        info.dynamic = solar.dynamic;
        info.hitPts = FloatToInt(solar.get_hit_pts());
    }

    public static void FillLootInfo(FLPACKET_CREATELOOT_ITEM info, CLoot? loot)
    {
        info.id = loot!.get_id();
        info.contentsArchID = loot.contentsArch!.get_id();
        info.contentsHitPts = loot.contentsHitPts;
        info.units = loot.units;
        info.archID = loot.get_archetype()!.get_id();
        info.hitPts = loot.get_hit_pts();

        uint name = loot.get_name();
        if (name != loot.contentsArch.idsName)
        {
            info.name = name;
        }

        info.position = loot.get_position();
        info.orientation = new Quaternion(loot.get_orientation());
        info.velocity = loot.get_velocity();
        info.temporary = loot.temporary;
    }

    public static void FillProjectileInfo(FLPACKET_CREATEMINE info, CProjectile? projectile)
    {
        info.id = projectile!.get_id();
        info.archID = projectile.get_archetype()!.get_id();
        info.launcherID = SUBOBJ_ID_NONE;
        info.orientation = new Quaternion(projectile.get_orientation());
        info.ownerID = projectile.get_owner();
        info.position = projectile.get_position();
        info.unknown44 = 0;
        info.velocity = projectile.get_velocity();
    }

    public static void FillGuidedInfo(FLPACKET_CREATEGUIDED info, CGuided? guided)
    {
        info.archID = guided!.get_archetype()!.get_id();
        info.unknown2C = 0;
        info.id = guided.get_id();
        info.position = guided.get_position();
        info.orientation = new Quaternion(guided.get_orientation());
        info.ownerID = guided.get_owner();
        info.targetID = guided.get_target() != null ? guided.get_target()!.get_id() : 0;
        info.targetSubObj = guided.get_sub_target();
        info.launcherID = SUBOBJ_ID_NONE;
    }
}

internal static partial class StarSys_cpp
{
    internal const float JUMP_TIME = 12.0f;
    internal const float NO_JUMP_TIME = 0.0f;
    internal const float MAX_STEP = 0.2f;
    internal static float activeRange = 10000.0f;

    public partial class TradelaneEvent
    {
        public bool enter;
        public bool exitLane;
        public bool instant;
        public float position;
        public int unknown08;
        public uint ship;
        public uint ring1;
        public uint ring2;
    }

    internal static void DestructObserver(Observer observer)
    {
        foreach (var remote in observer.remotes)
        {
            remote.Delete();
        }
    }

    internal static bool CollisionFilter(CObject? objectA, CObject? objectB)
    {
        if (SinglePlayer())
        {
            return true;
        }

        if (objectA == null || objectB == null)
        {
            return true;
        }

        return CObjectCast<CMunition>(objectA) != null || CObjectCast<CMunition>(objectB) != null;
    }

    internal static IObjRW? TraverseList(uint types, ObjectList? objects, ref object? node, ref object? list, bool filtered)
    {
        if (list != null && !ReferenceEquals(list, objects))
        {
            return null;
        }

        MetaNode<GameObject>? current = (MetaNode<GameObject>?)node;
        GameObject? @object = null;
        while (objects!.traverse(ref current))
        {
            uint type = 0;
            if (!filtered || (current!.data!.get_type(ref type) == 0 && (types & type) != 0))
            {
                @object = current!.data;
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
        for (uint i = 0; i < count; i++)
        {
            if (objects[(int)i] == null)
            {
                continue;
            }

            for (uint j = i + 1; j < count; j++)
            {
                if (objects[(int)i] == objects[(int)j])
                {
                    objects[(int)j] = null;
                    break;
                }
            }
            objects[(int)kept++] = objects[(int)i];
        }
        return kept;
    }

    internal static void DeleteObjects(ObjectList objects)
    {
        MetaNode<GameObject>? node = null;
        while (objects.traverse(ref node))
        {
            uint id = node!.data!.get_id();
            if (id != 0)
            {
                if ((id & SysDB.solarHashConst) != 0)
                {
                    SysDB.globalSolarMap.Remove(id);
                }
                else
                {
                    SysDB.globalNonSolarMap.Remove(id);
                }
            }

            node.data.Delete();
            node.data = null;
        }
        objects.free();
    }

    internal static CEqObj? AsEqObj(GameObject? @object)
    {
        return CObjectCast<CEqObj>(@object);
    }
}
