
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.EncounterGroup_cpp;

public partial class EncounterGroup
{
    public EncounterGroup(EncounterDesc? desc) : base(ContentModule.Current.g_message_router)
    {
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
            ContentModule.Current.g_battle_return_time = BATTLE_RETURN_TIME_MP;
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

    public virtual void on_start(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_START && IsEnterEvent(@event))
        {
            set_state(ENCOUNTER_WAIT);
            return;
        }
    }

    public virtual void on_wait(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_WAIT && GetStateMessage(@event, get_state(), MSG_ENCOUNTER_START) != null)
        {
            set_state(ENCOUNTER_READY);
            return;
        }
    }

    public virtual void on_ready(SMEventData? @event, int state)
    {
        if (state == ENCOUNTER_READY && IsEnterEvent(@event))
        {
            set_state(ENCOUNTER_BEGIN);
            return;
        }
    }

    public virtual uint get_system()
    {
        if (tasks.Count > 0)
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

    public List<MPlayer?> get_players()
    {
        return mission!.get_players();
    }

    public SortedDictionary<uint, MPlayer?> get_player_map()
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
                    EncounterObjectList list = solars!.find(0, OBJECT_ALIVE, EncounterObjectFlags.None);
                    if (list.Count == 0)
                    {
                        return false;
                    }
                    rule.sender = list[0]!.get_object();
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
                rule.clients.Add(player!.get_client());
                return true;

            case COMM_ALL_PLAYERS:
                foreach (MPlayer? other_player in get_players())
                {
                    rule.clients.Add(other_player!.get_client());
                }
                return true;

            case COMM_PLAYERS_IN_SYSTEM:
            case COMM_PLAYERS_OUT_OF_SYSTEM:
            {
                bool in_system = rule.audience == COMM_PLAYERS_IN_SYSTEM;
                foreach (MPlayer? other_player in get_players())
                {
                    if (other_player!.has_ship() && (other_player.get_system()!.get_id() == get_system()) == in_system)
                    {
                        rule.clients.Add(other_player.get_client());
                    }
                }
                return true;
            }

            case COMM_PLAYERS_IN_RANGE:
            case COMM_PLAYERS_OUT_OF_RANGE:
            {
                bool in_range = rule.audience == COMM_PLAYERS_IN_RANGE;
                Vector center = player != null ? player.get_ship()!.get_position() : position;
                foreach (MPlayer? other_player in get_players())
                {
                    if (other_player!.has_ship())
                    {
                        float distance = (other_player.get_ship()!.get_position() - center).MagnitudeSquared();
                        if (in_range ? distance <= BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
                        {
                            rule.clients.Add(other_player.get_client());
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
        objectives.Add(objective);
        tasks.Add(task);
        update_objectives();
    }

    public void insert_objective(int type, EncounterObjective? objective, int where)
    {
        objective!.type = type;

        MissionObjective? task = objective.create(mission, this);
        task!.update_text();

        int at = FindTask(tasks, where);
        objectives.Insert(where, objective);
        tasks.Insert(at, task);
        update_objectives();
    }

    public void restart_objective(int type)
    {
        int index = find_objective_index(type);
        if (index < 0)
        {
            return;
        }

        int at = FindTask(tasks, index);
        EncounterObjective? objective = objectives[index];
        objectives.RemoveAt(index);
        tasks.delete_range(at, at + 1);
        insert_objective(type, objective, index);
    }

    public void remove_objective(int type)
    {
        int index = find_objective_index(type);
        if (index < 0)
        {
            return;
        }

        int at = FindTask(tasks, index);
        objectives.RemoveAt(index);
        tasks.delete_range(at, at + 1);
        update_objectives();
    }

    public int find_objective_index(int type)
    {
        return objectives.FindIndex(objective => objective!.get_type() == type);
    }

    public EncounterObjective? find_objective(int type)
    {
        int index = find_objective_index(type);
        return index < 0 ? null : objectives[index];
    }

    public bool has_objective(int type)
    {
        return find_objective_index(type) >= 0;
    }

    public bool has_ship_objectives()
    {
        return has_objective(OBJECTIVE_KILL_BIG_SHIPS) ||
            has_objective(OBJECTIVE_KILL_BIG_SOLAR) ||
            has_objective(OBJECTIVE_KILL_SHIPS) ||
            has_objective(OBJECTIVE_KILL_OTHER_SOLARS);
    }

    public bool has_loot_objectives()
    {
        return has_objective(OBJECTIVE_DESTROY_LOOT) ||
            has_objective(OBJECTIVE_TRACTOR_LOOT) ||
            has_objective(OBJECTIVE_RETURN_LOOT) ||
            has_objective(OBJECTIVE_JETTISON_LOOT);
    }

    public virtual void update_objectives()
    {
        List<MPlayer?> players = new(get_players());
        foreach (MPlayer? player in players)
        {
            if (player!.get_system_id() == get_system())
            {
                update_player(player.get_client());
            }
        }
    }

    public virtual void send_temporary_objectives()
    {
        List<MPlayer?> players = new(get_players());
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

        int first = 0;
        if (!owner!.has_ship() && first != list.Count)
        {
            ++first;
        }
        while (first != list.Count && list[first]!.get_type() == 5)
        {
            ++first;
        }

        int last = first;
        while (last != list.Count && list[last]!.get_type() != 8 && list[last]!.get_type() != 5)
        {
            ++last;
        }

        if (!EqualObjectives(list, first, last, tasks))
        {
            list.delete_range(first, last);
            list.insert_clones(first, tasks, mission);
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
                if (list.Count > 0)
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
                int count = 0;
                while (count < list.Count && list[count]!.get_type() == 5)
                {
                    ++count;
                }
                if (count == 1 && count < list.Count)
                {
                    list[count]!.objective.changes |= Pub.Player.ObjectiveChanges.Queued | Pub.Player.ObjectiveChanges.QueueAgain;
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

    public virtual void update_path(MissionPlayer? player, ref bool changed)
    {
        ObjectiveList list = player!.objectives;

        Vector target = default;
        if (objectives.Count == 0 || !objectives[0]!.get_position(ref target))
        {
            if (list.Count > 0)
            {
                DropPathObjectives(list, ref changed);
            }
            return;
        }

        EncounterObjective? objective = objectives[0];
        SystemInfo? system = GetSystemInfo(get_system());
        MPlayer? owner = player.record;
        if (owner!.get_position().Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f))
        {
            return;
        }

        List<GuideWaypoint> waypoints = new();
        PlanWaypoints(system, owner.get_position(), target, waypoints, 0.1f);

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

        bool after_first = !owner.has_ship() && list.Count > 0;

        uint nearest = 0;
        if (objective!.type == OBJECTIVE_RETURN_LOOT)
        {
            global::System.Span<uint> found = stackalloc uint[32];
            uint count = 0;
            Pub.System.ScanObjects(system!.get_id(), found, 32, target, 0.0f, DOCK_OBJECTS, ref count);
            nearest = found[0];
        }

        changed = mission!.set_route_objectives(system, waypoints, list, first_ids, 1, 1, nearest, (owner.has_ship() ? 0x50 : 0) | 0x0A, 9,
            10, after_first);
    }

    public virtual void on_player(MPlayer? player)
    {
        EncounterObjectList ship_list = ships!.find(0, OBJECT_ALIVE, EncounterObjectFlags.None);
        foreach (EncounterObject? ship in ship_list)
        {
            if (ship!.attitude != ENCOUNTER_NO_ATTITUDE)
            {
                Pub.Reputation.SetAttitude(ship.npc!.get_rep(), player!.get_rep(), ship.attitude);
            }
        }

        EncounterObjectList solar_list = solars!.find(-1, OBJECT_ALIVE, EncounterObjectFlags.None);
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

        for (int i = 0; i < objectives.Count; i++)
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

        EncounterObjectList list = ships!.find(0, OBJECT_ALIVE, EncounterObjectFlags.Target);
        foreach (EncounterObject? it in list)
        {
            EncounterObject? ship = ships.find(it!.@object);
            ship!.flags = EncounterObjectFlags.None;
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

        EncounterObjectList list = solars!.find(-1, OBJECT_ALIVE, EncounterObjectFlags.Target);
        foreach (EncounterObject? it in list)
        {
            EncounterObject? solar = solars.find(it!.@object);
            solar!.flags = EncounterObjectFlags.None;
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
            if (ships.find(SHIP_ROLE_BIG, OBJECT_ALIVE, EncounterObjectFlags.Target).Count == 0)
            {
                remove_objective(OBJECTIVE_KILL_BIG_SHIPS);
            }
        }
        else if (role == SHIP_ROLE_DEFENSIVE)
        {
            if (ships.find(SHIP_ROLE_DEFENSIVE, OBJECT_ALIVE, EncounterObjectFlags.Target).Count == 0)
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
            if (!@object!.flags.HasFlag(EncounterObjectFlags.Target))
            {
                continue;
            }

            EncounterShip ship = (EncounterShip)@object;
            int type = ship.role == SHIP_ROLE_DEFENSIVE ? OBJECTIVE_KILL_SHIPS : OBJECTIVE_KILL_BIG_SHIPS;
            EncounterObjective? objective = find_objective(type);
            if (objective == null)
            {
                if (table.TryGetValue(type, out EncounterObjective? rule))
                {
                    ((EncounterObjectsObjective)rule!).set_objects(ships, get_players(), EncounterObjectFlags.Target,
                        system, position);
                    add_objective(type, rule);
                }
            }
            else
            {
                EncounterObjectList list = this.ships!.find(ship.role, OBJECT_ALIVE, EncounterObjectFlags.Target);
                ((EncounterObjectsObjective)objective).set_objects(list, get_players(), EncounterObjectFlags.Target,
                    system, position);
                restart_objective(objective.get_type());
            }

            remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
            done = true;
            break;
        }

        if (ships.Count > 0 && ships[0]!.attitude < REP_NEUTRAL && table.ContainsKey(OBJECTIVE_DONT_KILL_SHIPS) && !done &&
            !has_objective(OBJECTIVE_DONT_KILL_SHIPS) &&
            !has_objective(OBJECTIVE_KILL_SHIPS) &&
            !has_objective(OBJECTIVE_KILL_BIG_SHIPS))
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

    public virtual void spawn_loot(EncounterObjectPart? part)
    {
        SystemInfo? system = description.desc!.system;
        if (system == null)
        {
            return;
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
            record.flags = EncounterObjectFlags.Target;
            if (record.goal != LOOT_GOAL_DESTROY)
            {
                Pub.SpaceObj.SetInvincible2(record.@object, false, true, 1.0f);
            }
            loot!.add(record);
        }
    }

    public virtual void spawn_ships(EncounterShipGroup? group, bool main)
    {
        group!.spawned = true;

        List<NpcShipInfo> created = new();
        List<EncounterShip> records = new(group.ships.Count);

        uint system_id = group.system!.get_id();
        Vector place = default;
        if (!main)
        {
            Pub.SpaceObj.PosSelectionType type = (Pub.SpaceObj.PosSelectionType)3;
            if (!Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation), 350.0f, 50.0f, type, ref place))
            {
                Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation + new Vector(0.0f, 250.0f, 0.0f)),
                    350.0f, 50.0f, type, ref place);
            }
        }
        else
        {
            Pub.SpaceObj.PosSelectionType type = (Pub.SpaceObj.PosSelectionType)2;
            if (!Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation), 2625.0f, 1000.0f, type,
                ref place))
            {
                Pub.SpaceObj.GetEmptyPos(system_id, new Transform(group.transform.Translation + new Vector(0.0f, 150.0f, 0.0f)),
                    2625.0f, 250.0f, type, ref place);
            }
        }

        for (int index = 0; index < group.ships.Count; index++)
        {
            EncounterShipSpawn spawn = group.ships[index];
            NpcShipInfo info = new();
            created.Add(info);
            EncounterShip ship = new();
            records.Add(ship);

            SpaceNpc npc = spawn.npc;

            NpcRepInfo name = new();
            if (spawn.name != null)
            {
                name.CopyFrom(spawn.name);
                info.rep.release();
                CreateNpcRep(name, ref info.rep.@object);
            }
            else if (spawn.random_name)
            {
                PickNpcGender(npc.affiliation, name);
                CreateNpcName(npc.affiliation, new NpcNameInfo(), name, true);
                info.rep.release();
                CreateNpcRep(name, ref info.rep.@object);
            }
            else
            {
                info.rep.release();
                CreateNpcRep(npc, ref info.rep.@object);
            }

            info.nickname = spawn.nickname;
            SetNpcShipArch(info, npc.npc_ship_arch.id);
            PickNpcLooks(npc.affiliation, name.gender, info);
            info.creation_type = 1;
            info.orientation = group.transform.Orientation;
            info.controller = mission!.id;
            info.labels.Clear();
            info.labels.AddRange(spawn.labels);
            info.cargo.Clear();
            info.cargo.AddRange(spawn.cargo);
            info.priority = (Pub.AI.DirectivePriority)spawn.ol_priority;
            info.hit_points = spawn.hit_points;

            ship.state = OBJECT_ALIVE;
            EncounterObject.CopyParts(ship.parts, spawn.parts);
            ship.group = group.get_id();
            ship.flags = spawn.flags;
            ship.attitude = group.attitude;
            ship.role = spawn.role;
            ship.hostile = npc.affiliation == description.desc!.enemy_group;

            NpcDirective? stay = CreateDirective(NPC_DIRECTIVE_STAY_IN_RANGE);
            ((NpcStayInRangeDirective)stay).set_target(group.transform.Translation, BATTLE_STAY_RANGE);
            info.directives.Add(stay);

            if (index == 0)
            {
                NpcDirective? go = CreateDirective(NPC_DIRECTIVE_GOTO_VEC);
                NpcGotoDirective go_to = (NpcGotoDirective)go;
                go_to.set_target(group.transform.Translation, 500.0f, NO_TIME, 0, false, false);
                go_to.op.fireWeapons = 1;
                info.directives.Add(go);
            }
        }

        if (!group.formation.IsEmpty())
        {
            FormUpShips(created, FindFormation(group.formation.id), new Transform(place));
        }

        List<NpcShip?> spawned = new();
        group.system.create_ships(created, 0, spawned);

        for (int i = 0; i < records.Count; i++)
        {
            EncounterShip record = records[i];
            NpcShip spawned_ship = spawned[i]!;
            record.@object = spawned_ship.get_id();
            record.npc = spawned_ship;

            Pub.AI.Personality personality = spawned_ship.get_personality()!.Clone();
            float range = 2.0f * BATTLE_STAY_RANGE;
            personality.job.flee_scene_threat_style = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.scene_toughness_threshold = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.flee_when_hull_damaged_percent = 0.0f;
            personality.job.flee_when_leader_flees_style = false;
            personality.job.flee_no_weapons_style = false;
            personality.job.range_threshold = 0;
            personality.job.attack_order[0].type = 0;
            personality.job.attack_order[0].distance = range;
            personality.job.attack_order[0].weapons = AttackWeapons.GUNS;
            personality.job.attack_order[1].type = 8;
            personality.job.attack_order[1].distance = range;
            personality.job.attack_order[1].weapons = AttackWeapons.ALL;
            personality.job.attack_order[2].type = 10;
            personality.job.attack_order[2].distance = range;
            personality.job.attack_order[2].weapons = AttackWeapons.ALL;
            personality.job.attack_order[3].type = 11;
            personality.job.attack_order[3].distance = range;
            personality.job.attack_order[3].weapons = AttackWeapons.ALL;
            personality.job.attack_order[4].type = 12;

            Pub.AI.SetPersonalityParams @params = new();
            @params.personalityValid = true;
            @params.personality.CopyFrom(personality);
            @params.stateGraph = Pub.AI.get_state_graph_id(spawned_ship.get_id());
            Pub.AI.SubmitState(spawned_ship.get_id(), @params);

            ships!.add(record);
        }

        List<MPlayer?> players = get_players();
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
    }

    public virtual void spawn_solars(List<EncounterSolarGroup>? groups)
    {
        foreach (EncounterSolarGroup group in groups!)
        {
            spawn_solar(group);
        }
    }

    public virtual void spawn_solar(EncounterSolarGroup? group)
    {
        if (description.desc!.system == null)
        {
            return;
        }

        Pub.SpaceObj.SolarInfo info = new();
        SystemInfo? system = GetSystemInfo(group!.system);
        info.nickname = group.name;
        info.archID = group.archetype;
        info.hitPts = group.hit_points;
        info.system = system != null ? system.get_id() : 0;
        info.position = group.transform.Translation;
        info.orientation = group.transform.Orientation;
        info.loadout = group.loadout;
        info.@base = group.@base;
        info.voiceID = group.voice;
        info.visit = VisitFlags.NONE;

        FmtStr name = new();
        name.begin_mad_lib((uint)(group.solar!.string_id + 329680));
        Pub.Reputation.Alloc(ref info.vibe, name, new FmtStr());

        EncounterSolar solar = new();
        solar.state = OBJECT_ALIVE;
        EncounterObject.CopyParts(solar.parts, group.parts);
        solar.kind = group.kind;
        solar.flags = group.flags;
        solar.attitude = group.attitude;
        solar.rep = info.vibe;
        solar.hostile = true;
        Pub.Reputation.SetAffiliation(info.vibe, group.faction);

        if (!Pub.SpaceObj.CreateSolar(ref solar.@object, info))
        {
            return;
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

        if (group.flags.HasFlag(EncounterObjectFlags.Invincible))
        {
            Pub.SpaceObj.SetInvincible(solar.@object, true, false, 0.0f);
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
    }
}

internal static partial class EncounterGroup_cpp
{
    internal const ObjectType DOCK_OBJECTS = OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_TRADELANE_RING | OBJ_STATION | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_CAPITAL | OBJ_MINING;

    internal static void DropPathObjectives(ObjectiveList list, ref bool changed)
    {
        if (list.front_type() == 5)
        {
            changed = true;
        }
        while (list.Count > 0 && list.front_type() == 5)
        {
            list.delete_front();
        }
    }

    internal static bool EqualObjectives(ObjectiveList list, int first, int last, ObjectiveList tasks)
    {
        if (last - first != tasks.Count)
        {
            return false;
        }
        for (int index = 0; index < tasks.Count; index++)
        {
            if (!list[first + index]!.equals(tasks[index]!))
            {
                return false;
            }
        }
        return true;
    }

    internal static int FindTask(ObjectiveList tasks, int index)
    {
        foreach (MissionObjective? task in tasks)
        {
            if (task!.get_type() == 5)
            {
                index++;
                break;
            }
        }
        return index;
    }
}
