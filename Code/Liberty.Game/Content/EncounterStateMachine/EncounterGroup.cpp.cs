
namespace Liberty.Game.Content;
using static Liberty.Game.Content.EncounterGroup_cpp;

public partial class EncounterGroup
{
    public EncounterGroup(EncounterDesc? desc) : base(g_message_router)
    {
        objectives_changed = false;
        mission = desc!.mission;
        description = new EncounterDescRef(desc);
        position = new Vector(0.0f, 0.0f, 0.0f);
        radius = BATTLE_RADIUS;
        defensive_spawned = false;
        big_ship_spawned = false;
        friendly_spawned = false;
        engaged = false;
        result = 0;

        if (!Pub.SinglePlayer())
        {
            g_battle_return_time = BATTLE_RETURN_TIME_MP;
        }

        solars = new EncounterSolarMachine(get_id());
        StateMachineGroup.add_state_machine(this, solars);
        ships = new EncounterShipMachine(get_id());
        StateMachineGroup.add_state_machine(this, ships);
        loot = new EncounterLootMachine(get_id());
        StateMachineGroup.add_state_machine(this, loot);
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        switch (state)
        {
            case ENCOUNTER_START:
                on_start(@event, state);
                break;
            case ENCOUNTER_WAIT:
                on_wait(@event, state);
                break;
            case ENCOUNTER_READY:
                on_ready(@event, state);
                break;
        }
        return false;
    }

    public virtual void clean_up()
    {
    }

    public virtual bool is_running()
    {
        return get_state() != ENCOUNTER_SUCCESS && get_state() != ENCOUNTER_FAILED && get_state() != ENCOUNTER_DONE;
    }

    public virtual bool on_start(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_START && IsEnterEvent(@event))
        {
            set_state(ENCOUNTER_WAIT);
            return true;
        }
        return false;
    }

    public virtual bool on_wait(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_WAIT && GetStateMessage(@event, get_state(), MSG_ENCOUNTER_START) != null)
        {
            set_state(ENCOUNTER_READY);
            return true;
        }
        return false;
    }

    public virtual bool on_ready(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_READY && IsEnterEvent(@event))
        {
            set_state(ENCOUNTER_BEGIN);
            return true;
        }
        return false;
    }

    public virtual uint get_system()
    {
        if (!tasks.empty())
        {
            uint system = 0;
            foreach (EncounterObjective? objective in objectives)
            {
                if (objective!.get_system(ref system))
                {
                    return system;
                }
            }
        }
        return description.desc!.system!.get_id();
    }

    public virtual EncounterObject? find_solar(string name)
    {
        return solars!.solars.find(name);
    }

    public virtual EncounterObject? find_ship(string name)
    {
        return ships!.ships.find(name);
    }

    public StdVector<MPlayer?> get_players()
    {
        return mission!.get_players();
    }

    public StdMap<uint, MPlayer?> get_player_map()
    {
        return mission!.get_player_map();
    }

    public virtual bool test_rule(bool done, EncounterCommLine? rule, MPlayer? player)
    {
        if (done)
        {
            switch (rule!.speaker)
            {
                case COMM_BASE:
                    rule.sender = 0;
                    rule.costume = description.desc!.mc_costume;
                    rule.voice = description.desc.voice;
                    rule.sender_name = 13015;
                    return true;

                case COMM_BIG_SOLAR:
                {
                    EncounterObjectList list = solars!.find(0, OBJECT_ALIVE, 0);
                    if (list.empty())
                    {
                        return false;
                    }
                    rule.sender = list.front()!.get_object();
                    return true;
                }

                case COMM_BIG_SHIP:
                    foreach (EncounterObject? ship in ships!.ships)
                    {
                        if (((EncounterShip)ship!).role == SHIP_ROLE_BIG)
                        {
                            rule.sender = ship.get_object();
                            return true;
                        }
                    }
                    return false;

                case COMM_DEFENSIVE_SHIP:
                    foreach (EncounterObject? ship in ships!.ships)
                    {
                        if (((EncounterShip)ship!).role == SHIP_ROLE_DEFENSIVE && ship.state == OBJECT_ALIVE)
                        {
                            rule.sender = ship.get_object();
                            return true;
                        }
                    }
                    return false;

                case COMM_FRIENDLY_SHIP:
                    foreach (EncounterObject? ship in ships!.ships)
                    {
                        if (ship!.attitude > REP_NEUTRAL && ship.state == OBJECT_ALIVE)
                        {
                            rule.sender = ship.get_object();
                            return true;
                        }
                    }
                    return false;
            }
            return false;
        }

        switch (rule!.audience)
        {
            case COMM_PLAYER:
                rule.clients.push_back(player!.get_client());
                return true;

            case COMM_ALL_PLAYERS:
                foreach (MPlayer? other in get_players())
                {
                    rule.clients.push_back(other!.get_client());
                }
                return true;

            case COMM_PLAYERS_IN_SYSTEM:
            case COMM_PLAYERS_OUT_OF_SYSTEM:
            {
                bool in_system = rule.audience == COMM_PLAYERS_IN_SYSTEM;
                foreach (MPlayer? other in get_players())
                {
                    if (other!.has_ship() && (other.get_system()!.get_id() == get_system()) == in_system)
                    {
                        rule.clients.push_back(other.get_client());
                    }
                }
                return true;
            }

            case COMM_PLAYERS_IN_RANGE:
            case COMM_PLAYERS_OUT_OF_RANGE:
            {
                bool in_range = rule.audience == COMM_PLAYERS_IN_RANGE;
                Vector center = player != null ? player.get_ship()!.get_position() : position;
                foreach (MPlayer? other in get_players())
                {
                    if (other!.has_ship())
                    {
                        float distance = (other.get_ship()!.get_position() - center).MagnitudeSquared();
                        if (in_range ? distance <= BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
                        {
                            rule.clients.push_back(other.get_client());
                        }
                    }
                }
                return true;
            }
        }
        return false;
    }

    public void add_objective(int type, EncounterObjective? objective)
    {
        objective!.type = type;

        MissionObjective? task = objective.create(mission, this);
        task!.update_text();
        objectives.push_back(objective);
        tasks.push_back(task);
        objectives_changed = true;
        update_objectives();
    }

    public void insert_objective(int type, EncounterObjective? objective, StdVector<EncounterObjective?>.Iterator where)
    {
        objective!.type = type;

        MissionObjective? task = objective.create(mission, this);
        task!.update_text();

        StdList<MissionObjective?>.Iterator at = FindTask(tasks, where - objectives.begin());
        objectives.insert(where, objective);
        tasks.insert(at, task);
        objectives_changed = true;
        update_objectives();
    }

    public bool restart_objective(int type)
    {
        StdVector<EncounterObjective?>.Iterator it = find_objective(type);
        if (it == objectives.end())
        {
            return false;
        }

        StdList<MissionObjective?>.Iterator at = FindTask(tasks, it - objectives.begin());
        EncounterObjective? objective = it.Value;
        it = objectives.erase(it);
        tasks.delete_range(at, Std.next(at));
        insert_objective(type, objective, it);
        return true;
    }

    public bool remove_objective(int type)
    {
        StdVector<EncounterObjective?>.Iterator it = find_objective(type);
        if (it == objectives.end())
        {
            return false;
        }

        StdList<MissionObjective?>.Iterator at = FindTask(tasks, it - objectives.begin());
        objectives.erase(it);
        tasks.delete_range(at, Std.next(at));
        objectives_changed = true;
        update_objectives();
        return true;
    }

    public StdVector<EncounterObjective?>.Iterator find_objective(int type)
    {
        for (StdVector<EncounterObjective?>.Iterator it = objectives.begin(); it != objectives.end(); ++it)
        {
            if (it.Value!.get_type() == type)
            {
                return it;
            }
        }
        return objectives.end();
    }

    public bool has_ship_objectives()
    {
        return find_objective(OBJECTIVE_KILL_BIG_SHIPS) != objectives.end() ||
            find_objective(OBJECTIVE_KILL_BIG_SOLAR) != objectives.end() ||
            find_objective(OBJECTIVE_KILL_SHIPS) != objectives.end() ||
            find_objective(OBJECTIVE_KILL_OTHER_SOLARS) != objectives.end();
    }

    public bool has_loot_objectives()
    {
        return find_objective(OBJECTIVE_DESTROY_LOOT) != objectives.end() ||
            find_objective(OBJECTIVE_TRACTOR_LOOT) != objectives.end() ||
            find_objective(OBJECTIVE_RETURN_LOOT) != objectives.end() ||
            find_objective(OBJECTIVE_JETTISON_LOOT) != objectives.end();
    }

    public virtual void update_objectives()
    {
        StdVector<MPlayer?> players = get_players().Clone();
        foreach (MPlayer? player in players)
        {
            if (player!.get_system_id() == get_system())
            {
                update_player(player.get_client());
            }
        }
        objectives_changed = false;
    }

    public virtual void send_temporary_objectives()
    {
        StdVector<MPlayer?> players = get_players().Clone();
        foreach (MPlayer? player in players)
        {
            mission!.get_player(player!.get_client())!.send_temporary_objective();
        }
    }

    public virtual void update_player(uint client)
    {
        MissionPlayer? player = mission!.get_player(client);
        if (player == null)
        {
            return;
        }

        ObjectiveListEx list = player.objectives;
        MPlayer? owner = player.record;
        bool changed = false;

        StdList<MissionObjective?>.Iterator first = list.begin();
        if (!owner!.has_ship() && first != list.end())
        {
            ++first;
        }
        while (first != list.end() && first.Value!.get_type() == 5)
        {
            ++first;
        }

        StdList<MissionObjective?>.Iterator last = first;
        while (last != list.end() && last.Value!.get_type() != 8 && last.Value.get_type() != 5)
        {
            ++last;
        }

        if (!EqualObjectives(first, last, tasks.begin(), tasks.end()))
        {
            list.delete_range(first, last);
            list.insert_clones(last, tasks, mission);
            changed = true;
        }

        if (owner.get_system()!.get_id() != get_system())
        {
            return;
        }

        bool path_changed = false;
        if (owner.has_ship() && owner.get_ship()!.in_trade_lane())
        {
            if (!player.in_trade_lane)
            {
                player.in_trade_lane = true;
                if (!list.empty())
                {
                    MissionObjective? objective = list.front();
                    if (objective!.get_type() == 5 &&
                        (owner.get_position() - ((ObjectObjective)objective).marker.pos).MagnitudeSquared() < 1000000.0f)
                    {
                        list.delete_front();
                        path_changed = true;
                    }
                }
            }
        }
        else
        {
            player.in_trade_lane = false;
            update_path(player, ref path_changed);
            if (path_changed)
            {
                StdList<MissionObjective?>.Iterator it = list.begin();
                int count = 0;
                while (it != list.end() && it.Value!.get_type() == 5)
                {
                    ++it;
                    ++count;
                }
                if (count == 1 && it != list.end())
                {
                    it.Value!.objective.unknown00 |= 0x50;
                }
            }
        }

        bool mission_changed = false;
        if (!Pub.SinglePlayer())
        {
            mission.update_players_left_objective(player, ref mission_changed);
        }
        if (changed || path_changed || mission_changed)
        {
            player.send_objectives();
        }
    }

    public virtual bool update_path(MissionPlayer? player, ref bool changed)
    {
        ObjectiveList list = player!.objectives;

        Vector target = default;
        if (objectives.empty() || !objectives.front()!.get_position(ref target))
        {
            if (!list.empty())
            {
                DropPathObjectives(list, ref changed);
            }
            return changed;
        }

        EncounterObjective? objective = objectives.front();
        SystemInfo? system = GetSystemInfo(get_system());
        MPlayer? owner = player.record;
        if (owner!.get_position().Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f))
        {
            return changed;
        }

        StdList<GuideWaypoint> waypoints = new(() => new GuideWaypoint());
        PlanWaypoints(system, owner.get_position(), target, waypoints, 25, 0.1f, true);

        int first_ids = 0;
        switch (description.desc!.kind)
        {
            case 1:
                first_ids = RandomIndex(3) + 13063;
                break;
            case 2:
                first_ids = RandomIndex(3) + 13060;
                break;
            case 3:
                first_ids = RandomIndex(3) + 13066;
                break;
        }

        StdList<MissionObjective?>.Iterator first = list.begin();
        StdList<MissionObjective?>.Iterator? after = null;
        if (!owner.has_ship() && !list.empty())
        {
            after = first;
        }

        uint nearest = 0;
        if (objective!.type == OBJECTIVE_RETURN_LOOT)
        {
            global::System.Span<uint> found = stackalloc uint[32];
            uint count = 0;
            Pub.System.ScanObjects(system!.get_id(), found, 32, target, 0.0f, DOCK_OBJECTS, ref count);
            nearest = found[0];
        }

        changed = mission!.set_route_objectives(system, waypoints, list, first_ids, 1, 1, nearest, (owner.has_ship() ? 0x50 : 0) | 0x0A, 9,
            10, after);
        return changed;
    }

    public virtual void on_player(MPlayer? player)
    {
        EncounterObjectList ship_list = ships!.find(0, OBJECT_ALIVE, 0);
        foreach (EncounterObject? ship in ship_list)
        {
            if (ship!.attitude != ENCOUNTER_NO_ATTITUDE)
            {
                Pub.Reputation.SetAttitude(ship.npc!.get_rep(), player!.get_rep(), ship.attitude);
            }
        }

        EncounterObjectList solar_list = solars!.find(-1, OBJECT_ALIVE, 0);
        foreach (EncounterObject? solar in solar_list)
        {
            if (solar!.attitude != ENCOUNTER_NO_ATTITUDE)
            {
                Pub.Reputation.SetAttitude(((EncounterSolar)solar).rep, player!.get_rep(), solar.attitude);
            }
        }
    }

    public virtual void on_player_ship(uint client)
    {
        on_player(FindPlayer(client));

        for (int i = 0; i < objectives.size(); i++)
        {
            if (objectives[i]!.get_kind() == 3)
            {
                EncounterObjectsObjective objective = (EncounterObjectsObjective)objectives[i]!;
                uint system = 0;
                Vector at = default;
                objective.get_system(ref system);
                objective.get_position(ref at);
                objective.set_object_ids(objective.ids, get_players(), system, at);
                restart_objective(objective.type);
            }
        }
        update_objectives();
    }

    public void start_main_battle()
    {
        remove_objective(OBJECTIVE_KILL_SHIPS);
        remove_objective(OBJECTIVE_KILL_BIG_SHIPS);

        EncounterObjectList list = ships!.find(0, OBJECT_ALIVE, OBJECT_TARGET);
        foreach (EncounterObject? it in list)
        {
            EncounterObject? ship = ships.find(it!.@object);
            ship!.flags = 0;
            foreach (MPlayer? player in get_players())
            {
                Pub.Player.MarkObj(player!.get_client(), ship.@object, 0);
            }
        }
    }

    public void start_solars()
    {
        remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
        remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);

        EncounterObjectList list = solars!.find(-1, OBJECT_ALIVE, OBJECT_TARGET);
        foreach (EncounterObject? it in list)
        {
            EncounterObject? solar = solars.find(it!.@object);
            solar!.flags = 0;
            foreach (MPlayer? player in get_players())
            {
                Pub.Player.MarkObj(player!.get_client(), solar.@object, 0);
            }
        }
    }

    public void on_ship_group_destroyed(uint ship)
    {
        int role = ((EncounterShip)ships!.find(ship)!).role;
        if (role == SHIP_ROLE_BIG)
        {
            if (ships.find(SHIP_ROLE_BIG, OBJECT_ALIVE, OBJECT_TARGET).empty())
            {
                remove_objective(OBJECTIVE_KILL_BIG_SHIPS);
            }
        }
        else if (role == SHIP_ROLE_DEFENSIVE)
        {
            if (ships.find(SHIP_ROLE_DEFENSIVE, OBJECT_ALIVE, OBJECT_TARGET).empty())
            {
                remove_objective(OBJECTIVE_KILL_SHIPS);
            }
        }
    }

    public void add_ship_objectives(EncounterObjectList ships, EncounterRuleTable table)
    {
        bool done = false;
        uint system = description.desc!.system!.get_id();

        foreach (EncounterObject? @object in ships)
        {
            if ((@object!.flags & OBJECT_TARGET) == 0)
            {
                continue;
            }

            EncounterShip ship = (EncounterShip)@object;
            int type = ship.role == SHIP_ROLE_DEFENSIVE ? OBJECTIVE_KILL_SHIPS : OBJECTIVE_KILL_BIG_SHIPS;
            StdVector<EncounterObjective?>.Iterator objective = find_objective(type);
            if (objective == objectives.end())
            {
                StdMap<int, EncounterObjective?>.Iterator rule = table.find(type);
                if (rule != table.end())
                {
                    ((EncounterObjectsObjective)rule.Value.second!).set_objects(ships, get_players(), OBJECT_TARGET,
                        system, position);
                    add_objective(type, rule.Value.second);
                }
            }
            else
            {
                EncounterObjectList list = this.ships!.find(ship.role, OBJECT_ALIVE, OBJECT_TARGET);
                ((EncounterObjectsObjective)objective.Value!).set_objects(list, get_players(), OBJECT_TARGET,
                    system, position);
                restart_objective(objective.Value!.get_type());
            }

            remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
            done = true;
            break;
        }

        if (!ships.empty() && ships.front()!.attitude < REP_NEUTRAL && table.find(OBJECTIVE_DONT_KILL_SHIPS) != table.end() && !done &&
            find_objective(OBJECTIVE_DONT_KILL_SHIPS) == objectives.end() &&
            find_objective(OBJECTIVE_KILL_SHIPS) == objectives.end() &&
            find_objective(OBJECTIVE_KILL_BIG_SHIPS) == objectives.end())
        {
            add_objective(OBJECTIVE_DONT_KILL_SHIPS, table[OBJECTIVE_DONT_KILL_SHIPS]);
        }
    }

    public virtual void on_ship_destroyed(EncounterObject? ship)
    {
        foreach (EncounterObjectPart part in ship!.parts)
        {
            part.loot.owner = ship.@object;
            spawn_loot(part);
        }
    }

    public virtual bool spawn_loot(EncounterObjectPart? part)
    {
        SystemInfo? system = description.desc!.system;
        if (system == null)
        {
            return false;
        }

        part!.loot.system = system.get_id();
        if (part.kind == PART_CRITICAL_LOOT)
        {
            part.loot.isMissionLoot = true;
        }
        if (part.critical_loot != null)
        {
            part.loot.infocard = (uint)(part.critical_loot.name + 330680);
        }

        if (!part.rel_pos)
        {
            Pub.SpaceObj.CreateLoot(ref part.id, part.loot);
        }
        else if ((part.loot.owner & 0x3FFFFFFF) != 0)
        {
            Vector at = default;
            Matrix3 orientation = default;
            Vector velocity = default;
            Vector angular = default;
            Pub.SpaceObj.GetLocation(part.loot.owner, ref at, ref orientation);
            Pub.SpaceObj.GetMotion(part.loot.owner, ref velocity, ref angular);
            part.loot.position = at + part.rel_offset;
            part.loot.velocity = velocity;
            part.loot.angularVelocity = angular;
            part.loot.orientation = Matrix3.Identity;
            Pub.SpaceObj.CreateLoot(ref part.id, part.loot);
        }

        EncounterLoot record = new();
        record.@object = part.id;
        record.owner = part.loot.owner;
        record.count = (int)part.loot.count;
        record.goal = part.goal;
        record.kind = part.kind;
        if (record.kind == PART_CRITICAL_LOOT)
        {
            record.flags = OBJECT_TARGET;
            if (record.goal != LOOT_GOAL_DESTROY)
            {
                Pub.SpaceObj.SetInvincible2(record.@object, false, true, 1.0f);
            }
            loot!.add(record);
        }
        return true;
    }

    public virtual bool spawn_ships(EncounterShipGroup? group, bool main)
    {
        group!.spawned = true;

        StdList<NpcShipInfo> created = new(() => new NpcShipInfo());
        StdVector<EncounterShip> records = new(() => new EncounterShip());
        records.reserve(group.ships.size());

        uint system_id = group.system!.get_id();
        Vector place = default;
        if (!main)
        {
            Pub.SpaceObj.PosSelectionType type = (Pub.SpaceObj.PosSelectionType)3;
            if (Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation), 350.0f, 50.0f, type, ref place) != 0)
            {
                Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation + new Vector(0.0f, 250.0f, 0.0f)),
                    350.0f, 50.0f, type, ref place);
            }
        }
        else
        {
            Pub.SpaceObj.PosSelectionType type = (Pub.SpaceObj.PosSelectionType)2;
            if (Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation), 2625.0f, 1000.0f, type,
                ref place) != 0)
            {
                Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation + new Vector(0.0f, 150.0f, 0.0f)),
                    2625.0f, 250.0f, type, ref place);
            }
        }

        for (StdVector<EncounterShipSpawn>.Iterator spawn = group.ships.begin(); spawn != group.ships.end(); ++spawn)
        {
            created.push_back(new NpcShipInfo());
            records.push_back(new EncounterShip());

            EncounterShip ship = records.back();
            NpcShipInfo info = created.back();
            SpaceNpc npc = spawn.Value.npc;

            NpcRepInfo name = new();
            if (spawn.Value.name != null)
            {
                name.CopyFrom(spawn.Value.name);
                CreateNpcRep(name, ref info.rep.Out());
            }
            else if (spawn.Value.random_name)
            {
                PickNpcGender(npc.affiliation, name);
                CreateNpcName(npc.affiliation, new NpcNameInfo(), name, true);
                CreateNpcRep(name, ref info.rep.Out());
            }
            else
            {
                CreateNpcRep(npc, ref info.rep.Out());
            }

            info.nickname = spawn.Value.nickname;
            SetNpcShipArch(info, npc.npc_ship_arch.id, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>(),
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>());
            PickNpcLooks(npc.affiliation, name.gender, info);
            info.creation_type = 1;
            info.orientation = group.transform.Orientation;
            info.controller = mission!.id;
            info.labels.CopyFrom(spawn.Value.labels);
            info.dock_index = group.dock_index;
            info.cargo.CopyFrom(spawn.Value.cargo);
            info.priority = (Pub.AI.DirectivePriority)spawn.Value.ol_priority;
            info.hit_points = spawn.Value.hit_points;

            ship.name = spawn.Value.nickname;
            ship.state = OBJECT_ALIVE;
            ship.parts.CopyFromDeep(spawn.Value.parts);
            ship.group = group.get_id();
            ship.flags = spawn.Value.flags;
            ship.attitude = group.attitude;
            ship.role = spawn.Value.role;
            ship.hostile = npc.affiliation == description.desc!.enemy_group;

            using ComPtr<NpcDirective> stay = new();
            ref NpcDirective? stay_slot = ref stay.Out();
            object? stay_made = stay_slot;
            CreateDirective(NPC_DIRECTIVE_STAY_IN_RANGE, ref stay_made);
            stay_slot = (NpcDirective?)stay_made;
            ((NpcStayInRangeDirective)stay.ptr!).set_target(group.transform.Translation, BATTLE_STAY_RANGE);
            info.directives.add(stay.ptr);

            if (spawn == group.ships.begin())
            {
                using ComPtr<NpcDirective> go = new();
                ref NpcDirective? go_slot = ref go.Out();
                object? go_made = go_slot;
                CreateDirective(NPC_DIRECTIVE_GOTO_VEC, ref go_made);
                go_slot = (NpcDirective?)go_made;
                NpcGotoDirective go_to = (NpcGotoDirective)go.ptr!;
                go_to.set_target(group.transform.Translation, 500.0f, NO_TIME, 0, false, false);
                go_to.op.fireWeapons = 1;
                info.directives.add(go.ptr);
            }
        }

        if (!group.formation.IsEmpty())
        {
            FormUpShips(created, FindFormation(group.formation.id), new Transform(place));
        }

        uint queue = group.queue;
        if (group.launch_solar.Length != 0)
        {
            queue = solars!.solars.find(group.launch_solar)!.get_object();
        }

        StdList<NpcShip?> spawned = new();
        group.system.create_ships(created, queue, spawned);

        if (queue != 0)
        {
            foreach (NpcShipInfo created_info in created)
            {
                created_info.Delete();
            }
            return false;
        }

        StdList<NpcShip?>.Iterator npc2 = spawned.begin();
        for (StdVector<EncounterShip>.Iterator it = records.begin(); it != records.end(); ++it, ++npc2)
        {
            it.Value.@object = npc2.Value!.get_id();
            it.Value.npc = npc2.Value;

            Pub.AI.Personality personality = npc2.Value.get_personality()!.Clone();
            float range = 2.0f * BATTLE_STAY_RANGE;
            personality.job.flee_scene_threat_style = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.scene_toughness_threshold = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.flee_when_hull_damaged_percent = 0.0f;
            personality.job.flee_when_leader_flees_style = false;
            personality.job.flee_no_weapons_style = false;
            personality.job.range_threshold = 0;
            personality.job.attack_order[0].type = 0;
            personality.job.attack_order[0].distance = range;
            personality.job.attack_order[0].weapons = 1;
            personality.job.attack_order[1].type = 8;
            personality.job.attack_order[1].distance = range;
            personality.job.attack_order[1].weapons = 15;
            personality.job.attack_order[2].type = 10;
            personality.job.attack_order[2].distance = range;
            personality.job.attack_order[2].weapons = 15;
            personality.job.attack_order[3].type = 11;
            personality.job.attack_order[3].distance = range;
            personality.job.attack_order[3].weapons = 15;
            personality.job.attack_order[4].type = 12;

            Pub.AI.SetPersonalityParams @params = new();
            @params.personalityValid = true;
            @params.personality.CopyFrom(personality);
            @params.stateGraph = Pub.AI.get_state_graph_id(npc2.Value.get_id());
            Pub.AI.SubmitState(npc2.Value.get_id(), @params);

            ships!.add(it.Value);
        }

        StdVector<MPlayer?> players = get_players();
        foreach (EncounterShip ship in records)
        {
            if (ship.attitude == ENCOUNTER_NO_ATTITUDE)
            {
                continue;
            }

            foreach (MPlayer? player in players)
            {
                Pub.Reputation.SetAttitude(ship.npc!.get_rep(), player!.get_rep(), ship.attitude);
            }

            foreach (EncounterObject? other in ships!.ships)
            {
                if (other!.state == OBJECT_ALIVE && other.get_object() != ship.get_object() &&
                    other.attitude != ship.attitude)
                {
                    Pub.Reputation.SetAttitude(ship.npc!.get_rep(), other.npc!.get_rep(), ENCOUNTER_HOSTILE_ATTITUDE);
                    Pub.Reputation.SetAttitude(other.npc.get_rep(), ship.npc.get_rep(), ENCOUNTER_HOSTILE_ATTITUDE);
                }
            }
        }

        foreach (NpcShipInfo created_info in created)
        {
            created_info.Delete();
        }
        return true;
    }

    public virtual void spawn_solars(StdList<EncounterSolarGroup>? groups)
    {
        foreach (EncounterSolarGroup group in groups!)
        {
            spawn_solar(group);
        }
    }

    public virtual bool spawn_solar(EncounterSolarGroup? group)
    {
        if (description.desc!.system == null)
        {
            return false;
        }

        Pub.SpaceObj.SolarInfo info = new();
        SystemInfo? system = GetSystemInfo(group!.system);
        info.nickname = group.name;
        info.unknown00 = mission!.id;
        info.archID = group.archetype;
        info.hitPts = group.hit_points;
        info.system = system != null ? system.get_id() : 0;
        info.position = group.transform.Translation;
        info.orientation = group.transform.Orientation;
        info.loadout = group.loadout;
        info.@base = group.@base;
        info.voiceID = group.voice;
        if (group.costume_id != 0)
        {
            Pub.GF.GetCostumeByID((int)group.costume_id, ref info.costume);
        }
        info.unknown80 = false;

        FmtStr name = new();
        name.begin_mad_lib((uint)(group.solar!.string_id + 329680));
        name.end_mad_lib();
        Pub.Reputation.Alloc(ref info.vibe, name, new FmtStr());

        EncounterSolar solar = new();
        solar.name = group.name;
        solar.state = OBJECT_ALIVE;
        solar.parts.CopyFromDeep(group.parts);
        solar.kind = group.kind;
        solar.flags = group.flags;
        solar.attitude = group.attitude;
        solar.rep = info.vibe;
        solar.hostile = true;
        Pub.Reputation.SetAffiliation(info.vibe, group.faction);

        if (Pub.SpaceObj.CreateSolar(ref solar.@object, info) != 0)
        {
            return false;
        }

        Pub.AI.SetPersonalityParams @params = new();
        @params.stateGraph = Pub.StateGraph.get_state_graph("NOTHING", (Pub.StateGraph.Type)0);
        @params.directiveCallback = null;
        @params.contentCallback = null;
        if (group.has_pilot)
        {
            @params.personalityValid = true;
            @params.personality.CopyFrom(group.personality);
        }
        Pub.AI.SubmitState(solar.@object, @params);

        if ((group.flags & OBJECT_INVINCIBLE) != 0)
        {
            Pub.SpaceObj.SetInvincible(solar.@object, true, group.invincible.from_players, group.invincible.health);
        }

        if (solar.attitude != ENCOUNTER_NO_ATTITUDE)
        {
            foreach (MPlayer? player in get_players())
            {
                Pub.Reputation.SetAttitude(info.vibe, player!.get_rep(), solar.attitude);
            }
        }

        solars!.add(solar);
        system!.add_solar(solar.@object);
        return true;
    }
}

internal static partial class EncounterGroup_cpp
{
    internal const uint DOCK_OBJECTS = 6295008;

    internal static void DropPathObjectives(ObjectiveList list, ref bool changed)
    {
        if (list.front_type() == 5)
        {
            changed = true;
        }
        while (!list.empty() && list.front_type() == 5)
        {
            list.delete_front();
        }
    }

    internal static bool EqualObjectives(StdList<MissionObjective?>.Iterator first, StdList<MissionObjective?>.Iterator last, StdList<MissionObjective?>.Iterator first2, StdList<MissionObjective?>.Iterator last2)
    {
        for (; first != last && first2 != last2; ++first, ++first2)
        {
            if (!first.Value!.equals(first2.Value!))
            {
                return false;
            }
        }
        return first == last && first2 == last2;
    }

    internal static StdList<MissionObjective?>.Iterator FindTask(ObjectiveList tasks, int index)
    {
        foreach (MissionObjective? task in tasks)
        {
            if (task!.get_type() == 5)
            {
                index++;
                break;
            }
        }
        StdList<MissionObjective?>.Iterator at = tasks.begin();
        Std.advance(ref at, index);
        return at;
    }
}
