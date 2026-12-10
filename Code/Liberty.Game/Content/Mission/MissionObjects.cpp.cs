
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionObjects_cpp;

public partial class MissionFormation
{
    public MissionFormation()
    {
        system = null;
        rel_angle = 0.0f;
        rel_distance = 2500.0f;
        rel_pos = false;
        has_orientation = false;
        arrival_obj = 0;
        arrival_index = -1;
        formation = new ID_String("transport_liberty");
        transform = Transform.Identity;
    }
}

public partial class Mission
{

    public void add_ship(NpcShip? ship)
    {
        npc_ships.insert(new StdPair<uint, NpcShip?>(ship!.id, ship));
        ApplyInvulnerable(invulnerables, ship.nickname, ship.id);
        ApplyDecloaked(decloaked_objects, ship.nickname, ship.get_id());
    }

    public void update_wings(int message, object? data)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return;
        }

        foreach (MissionRandomEncounter encounter in random_encounters)
        {
            if (encounter.enabled && encounter.pzr.ptr!.handle_event(encounter.@params.ptr, message, data))
            {
                encounter.ships_joined = 0;
                encounter.@params.ptr!.spawn(true);
                encounter.enabled = false;
            }
        }
    }

    public MissionOwnedObject? find_owned_ship(string nickname)
    {
        foreach (MissionOwnedObject owned in jumpers)
        {
            if (nickname == owned.@object!.nickname)
            {
                return owned;
            }
        }
        return null;
    }

    public void remove_owned_ship(uint ship)
    {
        for (StdList<MissionOwnedObject>.Iterator it = jumpers.begin(); it != jumpers.end(); ++it)
        {
            if (it.Value.@object!.id == ship)
            {
                jumpers.erase(it);
                return;
            }
        }
    }

    public void on_jump_gate(uint ship)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return;
        }

        if (ship == owner_player.ship.id)
        {
            if (Pub.SpaceObj.GetJumpTarget(owner_player.ship.target, ref jump_system, ref jump_gate) == 0)
            {
                foreach (MissionOwnedObject owned in jumpers)
                {
                    if (owned.owned == 0)
                    {
                        owned.owned = 2;
                        ((NpcShip)owned.@object!).relocate(null, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(),
                            in global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
                    }
                }
            }
            return;
        }

        NpcShip? npc = find_ship(ship);
        if (npc != null)
        {
            MissionOwnedObject? owned = find_owned_ship(npc.nickname);
            if (owned != null)
            {
                owned.owned = 1;
                ((NpcShip)owned.@object!).relocate(null, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(),
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
            }
        }
    }

    public void update_jumpers(float delta)
    {
        if (!jumpers_waiting || jump_in_timer == -1.0f)
        {
            return;
        }

        if (jump_in_timer < jump_in_delay)
        {
            jump_in_timer += delta;
            return;
        }

        foreach (MissionOwnedObject owned in jumpers)
        {
            if (owned.owned != 2)
            {
                continue;
            }

            NpcShip npc = (NpcShip)owned.@object!;
            SystemInfo? system = GetSystemInfo(jump_system);
            system!.jump_in(npc, jump_gate);
            npc.cancel_directives();
            npc.set_behavior(null, false, false);

            ShipSystemEnterEvent @event = new();
            @event.ship = npc.id;
            @event.system = system.get_id();
            @event.gate = 0;
            on_ship_system_enter(@event);
            owned.owned = 0;
        }
        jumpers_waiting = false;
        jump_in_timer = -1.0f;
    }

    public void on_player_jumped(SystemEnterMessage message)
    {
        foreach (MissionOwnedObject owned in jumpers)
        {
            if (owned.owned == 2)
            {
                jumpers_waiting = true;
                continue;
            }
            if (owned.owned != 1)
            {
                continue;
            }

            uint type = 0;
            Pub.SpaceObj.GetType(message.gate, ref type);

            Transform transform = Transform.Identity;
            Pub.SpaceObj.PosSelectionType selection = POS_NEAR_PLACE;
            Vector position = default;
            Matrix3 orientation = default;

            if ((type & OBJ_JUMP_GATE) != 0)
            {
                Pub.SpaceObj.GetLocation(message.gate, ref position, ref orientation);
                position += new Vector(0.0f, 0.0f, JUMP_GATE_EXIT_HEIGHT);
                selection = POS_NEAR_JUMP;
                transform.Translation = position;
                transform.Orientation = orientation;
            }
            else if ((type & OBJ_JUMP_HOLE) != 0)
            {
                Pub.SpaceObj.GetLocation(message.gate, ref position, ref orientation);
                selection = POS_NEAR_JUMP;
                transform.Translation = position;
                transform.Orientation = orientation;
            }
            else if (FindPlayer(owner_client) != null)
            {
                Pub.SpaceObj.GetLocation(owner_player!.get_ship_id(), ref position, ref orientation);
                selection = POS_NEAR_PLACE;
                transform.Translation = position;
                transform.Orientation = orientation;
            }

            float radius = 0.0f;
            Pub.SpaceObj.GetRadius(message.gate, ref radius, ref position);
            float ship_radius = 0.0f;
            Vector center = default;
            Pub.SpaceObj.GetRadius(owned.@object!.get_id(), ref ship_radius, ref center);
            float distance = radius * 1.25f;

            if (Pub.SpaceObj.GetEmptyPos(message.system, transform, distance, ship_radius, selection, ref position) == 0)
            {
                NpcShip npc = (NpcShip)owned.@object;
                npc.relocate(GetSystemInfo(message.system), in position, in orientation);
                npc.cancel_directives();

                ShipSystemEnterEvent @event = new();
                @event.ship = npc.id;
                @event.system = message.system;
                @event.gate = message.gate;
                on_ship_system_enter(@event);
                owned.owned = 0;
            }
        }
    }

    public void add_to_wing(NpcShip? ship)
    {
        foreach (MissionRandomEncounter wing in random_encounters)
        {
            if (!ship!.has_label(wing.id.id))
            {
                continue;
            }

            ship.set_despawn_time(NPC_IN_WING);

            int leader = ship.leader;
            bool found = false;
            foreach (MissionWingGroup group in wing.groups)
            {
                if (leader == group.leader)
                {
                    ship.labels.push_back(group.member_label.id);
                    group.ships.push_back((int)ship.get_id());
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                string name = Text.Fit(CFormat.Sprintf("%s_frm%d", wing.name, wing.next_group), 63);

                MissionWingGroup group = new();
                group.label = new ID_String(name);
                group.member_label = new ID_String(name);
                group.leader = leader;
                group.ships.push_back((int)ship.get_id());
                ship.labels.push_back(group.member_label.id);
                wing.groups.push_back(group);
                wing.next_group++;
            }

            ++wing.ships_joined;
            if (wing.@params.ptr!.ships_created == wing.ships_joined)
            {
                if ((wing.@params.ptr.flags & 0x3FFFFFFF) != 0)
                {
                    StdList<NpcDirectives?> ships = new();
                    foreach (MissionWingGroup group in wing.groups)
                    {
                        StdMultiMap<uint, uint>.Iterator last = label_objects.upper_bound(group.member_label.id);
                        for (StdMultiMap<uint, uint>.Iterator member = label_objects.lower_bound(group.member_label.id);
                            member != last; ++member)
                        {
                            ships.push_back(find_ship(member.Value.second));
                        }
                    }

                    StdList<StdPair<RandomEncounterParams.ShipGroup, float>>.Iterator group2 =
                        (StdList<StdPair<RandomEncounterParams.ShipGroup, float>>.Iterator)wing.@params.ptr.groups.Pick();
                    if (!ships.empty() && group2 != wing.@params.ptr.groups.end())
                    {
                        FormShips(ships, group2.Value.first.formation, false);
                    }
                    else
                    {
                        BreakFormation(ship);
                    }
                }

                StdList<uint> wings = new();
                wings.push_back(wing.id.id);
                SendContentMessage(id, CONTENT_MSG_ENCOUNTER_LAUNCHED, wings);
                wing.ships_joined = 0;
            }
            return;
        }
    }

    public void remove_from_groups(uint ship)
    {
        foreach (MissionRandomEncounter wing in random_encounters)
        {
            for (StdList<MissionWingGroup>.Iterator group = wing.groups.begin(); group != wing.groups.end();
                ++group)
            {
                StdList<int>.Iterator it = Std.find(group.Value.ships.begin(), group.Value.ships.end(), (int)ship);
                if (it != group.Value.ships.end())
                {
                    group.Value.ships.erase(it);
                    if (group.Value.ships.empty())
                    {
                        wing.groups.erase(group);
                    }
                    break;
                }
            }

            if (wing.groups.empty())
            {
                wing.groups.clear();
                wing.next_group = 0;
            }
        }
    }

    public NpcShip? find_group_ship(string label)
    {
        foreach (MissionRandomEncounter wing in random_encounters)
        {
            foreach (MissionWingGroup group in wing.groups)
            {
                if (CRuntime.StrICmp(group.label.get_string(), label) != 0)
                {
                    continue;
                }

                foreach (int id in group.ships)
                {
                    for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
                    {
                        if (it.Value.second!.id == (uint)id)
                        {
                            NpcShip? npc = it.Value.second;
                            if (npc != null && IsLeader(npc))
                            {
                                return npc;
                            }
                            break;
                        }
                    }
                }
            }
        }
        return null;
    }

    public MissionShip? find_msn_ship(string nickname)
    {
        foreach (MissionFormation formation in formations)
        {
            foreach (MissionShip ship in formation.ships)
            {
                if (CRuntime.StrICmp(ship.nickname, nickname) == 0)
                {
                    return ship;
                }
            }
        }
        return null;
    }

    public MissionSolar? find_solar(string nickname)
    {
        foreach (MissionSolar solar in solars)
        {
            if (CRuntime.StrICmp(solar.name, nickname) == 0)
            {
                return solar;
            }
        }
        return null;
    }

    public ref Costume find_costume(string nickname)
    {
        MissionShip? ship = find_msn_ship(nickname);
        if (ship != null)
        {
            StdMap<uint, SpaceNpc>.Iterator it = npcs.find(ship.npc_nickname.id);
            if (it != npcs.end())
            {
                return ref it.Value.second.costume;
            }
            return ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>();
        }

        MissionSolar? solar = find_solar(nickname);
        if (solar != null)
        {
            return ref solar.costume;
        }
        return ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>();
    }

    public NpcShip? find_ship(uint ship)
    {
        StdMap<uint, NpcShip?>.Iterator it = npc_ships.find(ship);
        return it != npc_ships.end() ? it.Value.second : null;
    }

    public NpcShip? find_ship(string nickname)
    {
        if (FindPlayer(owner_client) != null && owner_player!.ship != null)
        {
            for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
            {
                if (CRuntime.StrICmp(it.Value.second!.nickname, nickname) == 0)
                {
                    if (it.Value.second != null)
                    {
                        return it.Value.second;
                    }
                    break;
                }
            }
        }
        return find_formation_ship(nickname);
    }

    public MissionFormation? find_formation(string nickname)
    {
        foreach (MissionFormation formation in formations)
        {
            if (CRuntime.StrICmp(formation.nickname, nickname) == 0)
            {
                return formation;
            }

            foreach (MissionShip ship in formation.ships)
            {
                if (CRuntime.StrICmp(ship.nickname, nickname) == 0)
                {
                    return formation;
                }
            }
        }
        return null;
    }

    public NpcShip? find_formation_ship(string nickname)
    {
        foreach (MissionFormation formation in formations)
        {
            if (CRuntime.StrICmp(formation.nickname, nickname) != 0)
            {
                continue;
            }

            foreach (MissionShip ship in formation.ships)
            {
                for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
                {
                    if (CRuntime.StrICmp(it.Value.second!.nickname, ship.nickname) == 0)
                    {
                        if (it.Value.second != null && IsLeader(it.Value.second))
                        {
                            return it.Value.second;
                        }
                        break;
                    }
                }
            }
        }
        return find_group_ship(nickname);
    }

    public uint find_ship_id(string nickname)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return 0;
        }

        if (CRuntime.StrICmp(nickname, PLAYER_NICKNAME) == 0)
        {
            return owner_player.ship.get_id();
        }

        NpcShip? npc = find_ship(nickname);
        return npc != null ? npc.get_id() : 0;
    }

    public MissionSolar? find_solar(uint solar)
    {
        foreach (MissionSolar entry in solars)
        {
            if (entry.id == solar)
            {
                return entry;
            }
        }
        return null;
    }

    public uint find_solar_id(string nickname)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return 0;
        }

        uint id = 0;
        foreach (MissionSolar solar in solars)
        {
            if (solar.name == nickname)
            {
                id = solar.id;
                break;
            }
        }

        if (IsNullID(id))
        {
            id = Pub.GetNicknameId(nickname);
            if (!IsSolar(id, owner_player.get_system()))
            {
                id = 0;
            }
        }
        return id;
    }

    public MissionLoot? find_loot(uint loot)
    {
        foreach (MissionLoot entry in loots)
        {
            if (entry.id == loot)
            {
                return entry;
            }
        }
        return null;
    }

    public uint find_loot_id(string nickname)
    {
        foreach (MissionLoot loot in loots)
        {
            if (loot.name == nickname)
            {
                return loot.id;
            }
        }
        return 0;
    }

    public uint find_object_id(string name)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return 0;
        }

        uint @object = find_ship_id(name);
        if (IsNullID(@object))
        {
            @object = find_loot_id(name);
        }
        if (IsNullID(@object))
        {
            @object = find_solar_id(name);
        }
        return @object;
    }

    public string get_object_name(uint @object)
    {
        string name = "";

        if (find_ship(@object) is NpcShip ship)
        {
            name = Text.Fit(ship.nickname, 47);
        }
        else if (find_solar(@object) is MissionSolar solar)
        {
            name = solar.name;
        }
        else if (FindPlayer(owner_client) != null)
        {
            if (owner_player!.ship != null && @object == owner_player.ship.id)
            {
                name = PLAYER_NICKNAME;
            }
            else if (find_loot(@object) is MissionLoot loot)
            {
                name = loot.name;
            }
        }
        return name;
    }

    public bool is_docked_client(uint id)
    {
        return Std.find(docked_clients.begin(), docked_clients.end(), id) != docked_clients.end();
    }

    public void spawn_formation(MissionFormation formation)
    {
        Transform leader = formation.transform;
        StdList<NpcShipInfo> created = new(() => new NpcShipInfo());

        for (StdVector<MissionShip>.Iterator ship = formation.ships.begin(); ship != formation.ships.end();
            ++ship)
        {
            StdMap<uint, SpaceNpc>.Iterator it = npcs.find(ship.Value.npc_nickname.id);
            if (it == npcs.end())
            {
                continue;
            }

            created.push_back(new NpcShipInfo());
            NpcShipInfo info = created.back();
            SpaceNpc npc = it.Value.second;
            NpcRepInfo name = new();

            if (ship.Value.random_name)
            {
                VoiceInfo? voice = npc.voice != 0 ? FindVoiceInfo(npc.voice) : null;
                if (voice != null && voice.has(VOICE_MALE))
                {
                    name.gender = 1;
                }
                else if (voice != null && voice.has(VOICE_FEMALE))
                {
                    name.gender = 2;
                }
                else
                {
                    PickNpcGender(npc.affiliation, name);
                }

                CreateNpcName(npc.affiliation, new NpcNameInfo(), name, false);
                CreateNpcRep(name, ref info.rep.Out());
            }
            else
            {
                CreateNpcRep(npc, ref info.rep.Out());
            }

            info.nickname = ship.Value.nickname;

            NpcShipArch? arch = FindNpcShipArch(npc.npc_ship_arch.id, npc_ship_archs);
            if (arch != null)
            {
                ApplyNpcShipArch(info, arch, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>(),
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>());
            }
            else if (!SetNpcShipArch(info, npc.npc_ship_arch.id, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>(),
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>()))
            {
                created.back().Delete();
                created.pop_back();
                continue;
            }

            info.voice = npc.voice;
            info.costume = npc.costume;

            if (IsNullID(npc.costume.head) || IsNullID(npc.voice))
            {
                FactionProps? props = FindFactionProps(npc.affiliation);
                if (props != null)
                {
                    if (IsNullID(npc.costume.head))
                    {
                        props.pick_costume(name.gender, ref info.costume);
                    }
                    if (IsNullID(npc.voice))
                    {
                        props.pick_voice((uint)name.gender, ref info.voice);
                    }
                }
            }

            Transform transform = Transform.Identity;
            if (!formation.rel_pos)
            {
                transform = formation.transform;
            }
            else
            {
                Transform origin = Transform.Identity;
                if (CRuntime.StrICmp(formation.rel_object, PLAYER_NICKNAME) == 0)
                {
                    if (FindPlayer(owner_client) != null && owner_player!.ship != null)
                    {
                        origin.Translation = owner_player.ship.get_position();
                        origin.Orientation = owner_player.ship.get_orientation();
                    }
                }
                else if (find_ship(formation.rel_object) is NpcShip @object)
                {
                    origin.Translation = @object.get_position();
                    origin.Orientation = @object.get_orientation();
                }

                if (!formation.has_orientation)
                {
                    GetRandomPlacement(origin, formation.rel_angle, formation.rel_distance, ref transform);
                }
                else
                {
                    Vector offset = new((float)(global::System.Math.Cos(formation.rel_angle) * formation.rel_distance), 0.0f,
                        (float)(-(global::System.Math.Sin(formation.rel_angle) * formation.rel_distance)));
                    transform.Translation = origin.RotateTranslate(offset);
                }
            }

            if (FindPlayer(owner_client) != null)
            {
                SystemInfo? system = owner_player!.get_system();
                if (system != null && ship.Value.radius > 0.0f)
                {
                    bool empty = true;
                    Pub.SpaceObj.IsPosEmpty(system.get_id(), transform.Translation, ship.Value.radius, ref empty);
                    if (!empty)
                    {
                        Pub.SpaceObj.GetEmptyPos(system.get_id(), transform, ship.Value.radius, ship.Value.radius,
                            POS_NEAR_PLACE, ref transform.Translation);
                    }
                }
            }

            if (ship == formation.ships.begin())
            {
                leader.Translation = transform.Translation;
                leader.Orientation = transform.Orientation;
            }

            info.position = transform.Translation;
            info.orientation = transform.Orientation;
            info.creation_type = 0;
            info.controller = id;
            info.labels.CopyFrom(ship.Value.labels);
            info.dock_index = formation.arrival_index;
            info.cargo.CopyFrom(ship.Value.cargo);
            info.priority = (Pub.AI.DirectivePriority)ship.Value.ol_priority;
            info.hit_points = ship.Value.hit_points;

            MissionShip? record = find_msn_ship(info.nickname);
            if (record != null)
            {
                record.jumper = ship.Value.jumper;
            }

            StdMap<uint, RefList>.Iterator objectives = obj_lists.find(ship.Value.init_objectives.id);
            if (objectives != obj_lists.end())
            {
                DirectiveList directives = ToDirectiveList(objectives.Value.second);
                info.directives.CopyFrom(directives);
                directives.Delete();
            }

            StdMap<uint, RefList>.Iterator behavior = meta_behaviors.find(ship.Value.init_metabehavior.id);
            if (behavior != meta_behaviors.end())
            {
                info.directives.release_all();
                info.behavior.Assign((MetaBehaviorInfo?)behavior.Value.second.items.front());
            }
        }

        bool failed = false;
        if (!formation.formation.IsEmpty())
        {
            Formation? shape = FindFormation(formation.formation.id);
            if (shape != null)
            {
                FormUpShips(created, shape, leader);
            }
            else
            {
                failed = true;
            }
        }

        uint queue = formation.arrival_obj;
        if (formation.arrival_object.Length != 0)
        {
            queue = find_solar_id(formation.arrival_object);
        }

        SystemInfo? system2 = formation.system;
        if (system2 == null && FindPlayer(owner_client) != null)
        {
            system2 = owner_player!.get_system();
        }
        if (system2 != null && !failed)
        {
            system2.create_ships(created, queue, null);
        }

        foreach (NpcShipInfo created_info in created)
        {
            created_info.Delete();
        }
    }

    public bool spawn_solar(MissionSolar solar)
    {
        if (FindPlayer(owner_client) == null)
        {
            return false;
        }

        SystemInfo? system = owner_player!.get_system();
        if (system == null)
        {
            return false;
        }

        Pub.SpaceObj.SolarInfo info = new();
        info.nickname = solar.name;
        solar.id = Pub.GetNicknameId(info.nickname);
        info.unknown00 = id;
        info.archID = solar.archetype;
        info.system = system.get_id();

        Vector position = solar.transform.Translation;
        if (solar.radius > 0.0f)
        {
            bool empty = true;
            Pub.SpaceObj.IsPosEmpty(system.get_id(), solar.transform.Translation, solar.radius, ref empty);
            if (!empty)
            {
                Pub.SpaceObj.GetEmptyPos(system.get_id(), solar.transform, solar.radius, solar.radius, POS_NEAR_PLACE,
                    ref position);
            }
        }

        info.position = position;
        info.orientation = solar.transform.Orientation;
        info.vibe = solar.vibe;
        info.loadout = solar.loadout;
        info.@base = solar.@base;
        info.voiceID = solar.voice;
        info.unknown80 = solar.visit != 0;
        info.costume = solar.costume;

        Pub.Reputation.Alloc(ref info.vibe, solar.text, new FmtStr());
        Pub.Reputation.SetAffiliation(info.vibe, solar.faction);

        if (IsNullID(solar.costume.head) || IsNullID(solar.voice))
        {
            FactionProps? props = FindFactionProps(solar.faction);
            if (props != null)
            {
                int gender = 0;
                props.pick_gender(ref gender);
                if (IsNullID(solar.costume.head))
                {
                    props.pick_costume(gender, ref info.costume);
                }
                if (IsNullID(solar.voice))
                {
                    props.pick_voice((uint)gender, ref info.voiceID);
                }
            }
        }

        if (Pub.SpaceObj.CreateSolar(ref solar.id, info) != 0)
        {
            return false;
        }

        Pub.AI.SetPersonalityParams @params = new();
        @params.stateGraph = Pub.StateGraph.get_state_graph("NOTHING", (Pub.StateGraph.Type)0);
        @params.directiveCallback = null;
        @params.contentCallback = null;
        if (solar.has_pilot)
        {
            @params.personalityValid = true;
            @params.personality.CopyFrom(solar.personality);
        }
        Pub.AI.SubmitState(solar.id, @params);
        solar.state = 1;

        foreach (uint label in solar.labels)
        {
            label_objects.insert(new StdPair<uint, uint>(label, solar.id));
        }
        ApplyInvulnerable(invulnerables, solar.name, solar.id);
        ApplyDecloaked(decloaked_objects, solar.name, solar.id);

        if (Std.find(marked_objects.begin(), marked_objects.end(), solar.name) != marked_objects.end())
        {
            Pub.Player.MarkObj(owner_client, solar.id, 1);
        }

        system.add_solar(solar.id);
        return true;
    }

    public void spawn_loot(MissionLoot loot)
    {
        if (FindPlayer(owner_client) == null || owner_player!.get_system() == null)
        {
            return;
        }

        loot.loot.system = owner_player.get_system()!.get_id();
        loot.loot.canAITractor = false;
        loot.loot.isMissionLoot = loot.mission_loot;

        if (loot.rel_pos)
        {
            uint @object = find_object_id(loot.rel_object);
            if (IsNullID(@object))
            {
                return;
            }

            Vector position = default;
            Matrix3 orientation = default;
            if (Pub.SpaceObj.GetLocation(@object, ref position, ref orientation) != 0)
            {
                return;
            }
            loot.loot.position = position + loot.rel_offset;
        }

        if (Pub.SpaceObj.CreateLoot(ref loot.id, loot.loot) != 0)
        {
            return;
        }

        loot.state = 1;
        foreach (uint label in loot.labels)
        {
            label_objects.insert(new StdPair<uint, uint>(label, loot.id));
        }
        ApplyInvulnerable(invulnerables, loot.name, loot.id);
    }

    public void reset_solars()
    {
        foreach (MissionSolar solar in solars)
        {
            solar.state = 0;
        }

        SystemInfo? system = owner_player!.get_system();
        if (system != null)
        {
            system.destroy_solars();
        }
    }

    public bool spawn_solar(string nickname, in Transform transform)
    {
        bool created = false;
        foreach (MissionSolar solar in solars)
        {
            if (CRuntime.StrICmp(solar.name, nickname) != 0)
            {
                continue;
            }

            Transform saved = solar.transform;
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in transform))
            {
                solar.transform.Translation = transform.Translation;
                solar.transform.Orientation = transform.Orientation;
            }
            created = spawn_solar(solar);
            solar.transform.Translation = saved.Translation;
            solar.transform.Orientation = saved.Orientation;
        }
        return created;
    }
}

internal static partial class MissionObjects_cpp
{
    internal const int EQ_CLOAK = 2;
    internal const Pub.SpaceObj.PosSelectionType POS_NEAR_JUMP = (Pub.SpaceObj.PosSelectionType)0;
    internal const Pub.SpaceObj.PosSelectionType POS_NEAR_PLACE = (Pub.SpaceObj.PosSelectionType)3;
    internal const float JUMP_GATE_EXIT_HEIGHT = 700.0f;

    internal static bool IsLeader(NpcShip? npc)
    {
        return npc!.formation_position == 0 || npc.leader == -1;
    }

    internal static void ApplyInvulnerable(StdList<MissionInvulnerable> invulnerables, string name, uint @object)
    {
        foreach (MissionInvulnerable invulnerable in invulnerables)
        {
            if (name == invulnerable.name)
            {
                Pub.SpaceObj.SetInvincible(@object, true, invulnerable.allow_player_damage, invulnerable.max_hp_loss);
            }
        }
    }

    internal static void ApplyDecloaked(StdList<string> decloaked, string name, uint @object)
    {
        foreach (string entry in decloaked)
        {
            if (name == entry)
            {
                Pub.SpaceObj.EQInfo info = new();
                info.type = EQ_CLOAK;
                info.activate = false;
                Pub.SpaceObj.ActivateEquipment(@object, info);
            }
        }
    }
}
