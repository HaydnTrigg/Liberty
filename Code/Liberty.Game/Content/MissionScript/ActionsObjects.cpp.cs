
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ActionsObjects_cpp;

public partial class Act_AdjHealth
{
    public Act_AdjHealth(MissionBase? mission) : base(mission)
    {
        amount = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        label.id = CreateID(ini.get_value_string(0));
        amount = ini.get_value_float(1);
    }

    public override bool execute()
    {
        StdMap<uint, float> healths = new();

        for (StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(label.id);
            it != mission.label_objects.upper_bound(label.id); ++it)
        {
            float health = 0.0f;
            Pub.SpaceObj.GetRelativeHealth(it.Value.second, ref health);
            health += amount;
            if (health < 0.0f)
            {
                health = 0.0f;
            }
            else if (health > 1.0f)
            {
                health = 1.0f;
            }
            healths.insert(new StdPair<uint, float>(it.Value.second, health));
        }

        foreach (ref StdPair<uint, float> health in healths)
        {
            Pub.SpaceObj.SetRelativeHealth(health.first, health.second);
        }
        return true;
    }
}

public partial class Act_Cloak
{
    public Act_Cloak(MissionBase? mission) : base(mission)
    {
        cloak = false;
    }

    public override void read(INI_Reader ini)
    {
        label = ini.get_value_string(0);
        cloak = ini.get_value_bool(1);
    }

    public override bool execute()
    {
        uint id = CreateID(label);

        for (StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(id);
            it != mission.label_objects.upper_bound(id); ++it)
        {
            string name = Text.Fit(mission.get_object_name(it.Value.second), 47);

            StdList<string>.Iterator decloaked = mission.decloaked_objects.begin();
            while (decloaked != mission.decloaked_objects.end() && !(CRuntime.StrCmp(decloaked.Value, name) == 0))
            {
                ++decloaked;
            }
            bool found = decloaked != mission.decloaked_objects.end();

            if (cloak)
            {
                if (found)
                {
                    mission.decloaked_objects.erase(decloaked);
                }
            }
            else if (!found)
            {
                mission.decloaked_objects.push_back(name);
            }

            Pub.SpaceObj.EQInfo info = new();
            info.type = 2;
            info.activate = cloak;
            Pub.SpaceObj.ActivateEquipment(it.Value.second, info);
        }
        return true;
    }
}

public partial class Act_LightFuse
{
    public Act_LightFuse(MissionBase? mission) : base(mission)
    {
        fuse = "";
        @object = "";
        delay = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        fuse = ini.get_value_string(1);
        if (!ini.is_value_empty(2))
        {
            delay = ini.get_value_float(2);
        }
    }

    public override bool execute()
    {
        uint id = mission.find_object_id(@object);
        if (IsNullID(id))
        {
            return false;
        }

        Pub.SpaceObj.LightFuse(id, fuse, delay);
        return true;
    }
}

public partial class Act_Destroy
{
    public Act_Destroy(MissionBase? mission) : base(mission)
    {
        @object = "";
        type = FUSE;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        if (!ini.is_value_empty(1))
        {
            if (CRuntime.StrICmp(ini.get_value_string(1), "EXPLODE") == 0)
            {
                type = FUSE;
            }
            else if (CRuntime.StrICmp(ini.get_value_string(1), "SILENT") == 0)
            {
                type = VANISH;
            }
        }
    }

    public override bool execute()
    {
        uint id = mission.find_object_id(@object);
        if (!IsNullID(id))
        {
            Pub.SpaceObj.Destroy(id, type);
        }
        return true;
    }
}

public partial class Act_DisableTradelane
{
    public Act_DisableTradelane(MissionBase? mission) : base(mission)
    {
        ring = 0;
    }

    public override void read(INI_Reader ini)
    {
        ring = Pub.GetNicknameId(ini.get_value_string(0));
    }

    public override bool execute()
    {
        Pub.SpaceObj.DrainShields(ring);
        return true;
    }
}

public partial class Act_Invulnerable
{
    public Act_Invulnerable(MissionBase? mission) : base(mission)
    {
        invulnerable = false;
        allow_player_damage = false;
        max_hp_loss = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        invulnerable = ini.get_value_bool(1);
        if (!ini.is_value_empty(2))
        {
            allow_player_damage = ini.get_value_bool(2);
        }
        if (!ini.is_value_empty(3))
        {
            max_hp_loss = ini.get_value_float(3);
        }
    }

    private static uint execute_ID_PLAYER;
    private static bool execute_ID_PLAYER_guard;

    public override bool execute()
    {
        if (!execute_ID_PLAYER_guard)
        {
            execute_ID_PLAYER = CreateID(PLAYER_NICKNAME);
            execute_ID_PLAYER_guard = true;
        }

        uint id = CreateID(@object);
        if (id == execute_ID_PLAYER)
        {
            if (FindPlayer(mission.owner_client) != null)
            {
                Pub.SpaceObj.SetInvincible(mission.owner_player.get_ship_id(), invulnerable, allow_player_damage,
                    max_hp_loss);
            }
            return true;
        }

        StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(id);
        if (it != mission.label_objects.upper_bound(id))
        {
            for (; it != mission.label_objects.upper_bound(id); ++it)
            {
                Pub.SpaceObj.SetInvincible(it.Value.second, invulnerable, allow_player_damage, max_hp_loss);

                string name = Text.Fit(mission.get_object_name(it.Value.second), 47);
                StdList<MissionInvulnerable>.Iterator entry = mission.invulnerables.begin();
                while (entry != mission.invulnerables.end() && !(CRuntime.StrCmp(entry.Value.name, name) == 0))
                {
                    ++entry;
                }

                if (invulnerable)
                {
                    if (entry == mission.invulnerables.end())
                    {
                        mission.invulnerables.push_back(new MissionInvulnerable(name, max_hp_loss, allow_player_damage));
                    }
                }
                else if (entry != mission.invulnerables.end())
                {
                    mission.invulnerables.erase(entry);
                }
            }
        }
        else if (FindPlayer(mission.owner_client) != null)
        {
            SystemInfo? system = mission.owner_player.get_system();
            if (system != null)
            {
                uint object_id = system.find_object_id(@object, mission.id);
                if (!IsNullID(object_id))
                {
                    Pub.SpaceObj.SetInvincible(object_id, invulnerable, allow_player_damage, max_hp_loss);
                }
            }
        }
        return true;
    }
}

public partial class Act_Jumper
{
    public Act_Jumper(MissionBase? mission) : base(mission)
    {
        jumper = false;
    }

    public override void read(INI_Reader ini)
    {
        label.id = CreateID(ini.get_value_string(0));
        jumper = ini.get_value_bool(1);
    }

    public override bool execute()
    {
        for (StdMap<uint, NpcShip?>.Iterator it = mission.npc_ships.begin(); it != mission.npc_ships.end(); ++it)
        {
            NpcShip? npc = it.Value.second;
            if (!npc.has_label(label.id))
            {
                continue;
            }

            MissionShip? ship = mission.find_msn_ship(npc.nickname);
            if (ship == null)
            {
                continue;
            }

            ship.jumper = jumper;
            if (jumper)
            {
                if (mission.find_owned_ship(npc.nickname) == null)
                {
                    mission.jumpers.push_back(new MissionOwnedObject(npc));
                }
            }
            else
            {
                mission.remove_owned_ship(npc.get_id());
            }
        }
        return true;
    }
}

public partial class Act_MarkObj
{
    public Act_MarkObj(MissionBase? mission) : base(mission)
    {
        name = "";
        mark = 0;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);
        mark = ini.get_value_int(1);
    }

    public override bool execute()
    {
        bool result = true;
        uint label = CreateID(name);

        StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(label);
        if (it != mission.label_objects.upper_bound(label))
        {
            for (; it != mission.label_objects.upper_bound(label); ++it)
            {
                if (!IsNullID(it.Value.second))
                {
                    mission.mark_obj(it.Value.second, mark, GetMissionObjectName(mission, it.Value.second));
                }
                else
                {
                    result = false;
                }
            }
        }
        else
        {
            uint @object = mission.find_object_id(name);
            if (!IsNullID(@object))
            {
                mission.mark_obj(@object, mark, name);
            }
            else
            {
                result = false;
            }
        }
        return result;
    }
}

public partial class Act_SetPriority
{
    public Act_SetPriority(MissionBase? mission) : base(mission)
    {
        priority = 0;
    }

    public override void read(INI_Reader ini)
    {
        label.id = CreateID(ini.get_value_string(0));

        if (CRuntime.StrICmp(ini.get_value_string(1), "NORMAL") == 0)
        {
            priority = 1;
        }
        else if (CRuntime.StrICmp(ini.get_value_string(1), "ALWAYS_EXECUTE") == 0)
        {
            priority = 0;
        }
    }

    public override bool execute()
    {
        for (StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(label.id);
            it != mission.label_objects.upper_bound(label.id); ++it)
        {
            NpcShip? npc = mission.find_ship(it.Value.second);
            if (npc != null)
            {
                npc.set_priority((Pub.AI.DirectivePriority)priority);
            }
        }
        return true;
    }
}

public partial class Act_SpawnShip
{
    public Act_SpawnShip(MissionBase? mission) : base(mission)
    {
        name = "";
        ship_name = "";
        has_position = false;
        has_orientation = false;
        has_name = false;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);

        if (!ini.is_value_empty(1))
        {
            objectives.id = CreateID(ini.get_value_string(1));
            has_position = ReadPlacement(ini, 2, ref transform, ref has_orientation);
        }
    }

    public override bool execute()
    {
        foreach (MissionFormation wing in mission.formations)
        {
            if (!(CRuntime.StrCmp(name, wing.nickname) == 0))
            {
                continue;
            }

            MissionFormation copy = wing.Clone();
            foreach (MissionShip ship in copy.ships)
            {
                ship.hit_points = ship.initial_hit_points;
            }

            if (!objectives.IsEmpty())
            {
                if (objectives.id != CreateID(NO_OBJECTIVES))
                {
                    copy.ships.front().init_objectives.id = objectives.id;
                }
                if (has_position)
                {
                    copy.rel_pos = false;
                    copy.transform.Translation = transform.Translation;
                }
                if (has_orientation)
                {
                    copy.transform.Orientation = transform.Orientation;
                }
                if (has_name)
                {
                    copy.ships.front().nickname = Text.Fit(ship_name, 47);
                }
            }
            mission.spawn_formation(copy);
            return true;
        }
        return true;
    }
}

public partial class Act_SpawnShipRel
{
    public Act_SpawnShipRel(MissionBase? mission) : base(mission)
    {
        mode = 0;
        unknownDC = false;
        has_name = false;
        angle = -1.0f;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);
        objectives.id = CreateID(ini.get_value_string(1));
        rel_object = ini.get_value_string(2);

        string? kind = ini.get_value_string(3);
        if (CRuntime.StrICmp(kind, "DIRECTIONAL") == 0)
        {
            mode = 1;
        }
        else if (CRuntime.StrICmp(kind, "POINT") == 0)
        {
            mode = 0;
        }
        else if (CRuntime.StrICmp(kind, "RELATIVE") == 0)
        {
            mode = 2;
        }

        float z = ini.get_value_float(6);
        float y = ini.get_value_float(5);
        float x = ini.get_value_float(4);
        transform.Translation = new Vector(x, y, z);
        if (!ini.is_value_empty(7))
        {
            angle = ini.get_value_float(7);
            if (!ini.is_value_empty(8))
            {
                has_name = true;
                ship_name = ini.get_value_string(8);
            }
        }
    }

    public override bool execute()
    {
        foreach (MissionFormation wing in mission.formations)
        {
            foreach (MissionShip ship in wing.ships)
            {
                if (!(CRuntime.StrCmp(name, ship.nickname) == 0) && !(CRuntime.StrCmp(name, wing.nickname) == 0))
                {
                    continue;
                }

                MissionFormation copy = wing.Clone();
                copy.ships.clear();
                copy.ships.push_back(ship.Clone());

                if (!objectives.IsEmpty())
                {
                    if (objectives.id != CreateID(NO_OBJECTIVES))
                    {
                        copy.ships.front().init_objectives.id = objectives.id;
                    }

                    uint @object = mission.find_object_id(rel_object);
                    PlaceRelative(mode, @object, transform, angle, ref copy.transform);
                    if (has_name)
                    {
                        copy.ships.front().nickname = Text.Fit(ship_name, 47);
                    }
                }
                mission.spawn_formation(copy);
                break;
            }
        }
        return true;
    }
}

public partial class Act_SpawnSolar
{
    public Act_SpawnSolar(MissionBase? mission) : base(mission)
    {
        name = "";
        has_position = false;
        has_orientation = false;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);
        has_position = ReadPlacement(ini, 1, ref transform, ref has_orientation);
    }

    public override bool execute()
    {
        foreach (MissionSolar solar in mission.solars)
        {
            if (!(CRuntime.StrCmp(solar.name, name) == 0))
            {
                continue;
            }

            if (has_position)
            {
                if (!has_orientation)
                {
                    transform.Orientation = solar.transform.Orientation;
                }
                mission.spawn_solar(name, in transform);
            }
            else
            {
                mission.spawn_solar(name, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Transform>());
            }
            break;
        }
        return true;
    }
}

public partial class Act_SpawnFormation
{
    public Act_SpawnFormation(MissionBase? mission) : base(mission)
    {
        name = "";
        has_position = false;
        has_orientation = false;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);
        has_position = ReadPlacement(ini, 1, ref transform, ref has_orientation);
    }

    public override bool execute()
    {
        foreach (MissionFormation wing in mission.formations)
        {
            if (!(CRuntime.StrCmp(name, wing.nickname) == 0))
            {
                continue;
            }

            foreach (MissionShip ship in wing.ships)
            {
                ship.hit_points = ship.initial_hit_points;
            }

            if (has_position)
            {
                MissionFormation copy = wing.Clone();
                copy.transform.Translation = transform.Translation;
                if (has_orientation)
                {
                    copy.transform.Orientation = transform.Orientation;
                }
                mission.spawn_formation(copy);
            }
            else
            {
                mission.spawn_formation(wing);
            }
            break;
        }
        return true;
    }
}

public partial class Act_SpawnLoot
{
    public Act_SpawnLoot(MissionBase? mission) : base(mission)
    {
        has_position = false;
        has_orientation = false;
    }

    public override void read(INI_Reader ini)
    {
        name = ini.get_value_string(0);
        has_position = ReadPlacement(ini, 1, ref transform, ref has_orientation);
    }

    public override bool execute()
    {
        foreach (MissionLoot loot in mission.loots)
        {
            if (!(CRuntime.StrCmp(name, loot.name) == 0))
            {
                continue;
            }

            if (has_position)
            {
                MissionLoot copy = loot.Clone();
                copy.loot.position = transform.Translation;
                if (has_orientation)
                {
                    copy.loot.orientation = transform.Orientation;
                }
                mission.spawn_loot(copy);
            }
            else
            {
                mission.spawn_loot(loot);
            }
            break;
        }
        return true;
    }
}

public partial class Act_RelocateForm
{
    public Act_RelocateForm(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        float z = ini.get_value_float(3);
        float y = ini.get_value_float(2);
        float x = ini.get_value_float(1);
        transform.Translation = new Vector(x, y, z);
        ReadOrientation(ini, 4, ref transform);
    }

    public override bool execute()
    {
        NpcShip? leader = mission.find_ship(ship);
        if (leader == null || FindPlayer(mission.owner_client) == null)
        {
            return false;
        }

        VectorSet<NpcDirectives?> followers = new();
        CollectFollowers(followers, leader.leader);

        Formation? formation = leader.formation;
        foreach (NpcDirectives? follower in followers)
        {
            Vector offset = default;
            Matrix3 orientation = default;
            formation.get_placement(follower.formation_position, ref offset, ref orientation);

            Transform place = transform;
            place.Translation = transform.RotateTranslate(offset);
            place.Orientation = transform.Orientation * orientation;

            uint system = mission.owner_player.get_system().get_id();
            RelocateShip(follower.get_id(), system, place.Translation, place.Orientation);
        }
        return true;
    }
}

public partial class Act_RelocateShip
{
    public Act_RelocateShip(MissionBase? mission) : base(mission)
    {
        ship = "";
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        float z = ini.get_value_float(3);
        float y = ini.get_value_float(2);
        float x = ini.get_value_float(1);
        transform.Translation = new Vector(x, y, z);
        ReadOrientation(ini, 4, ref transform);
    }

    public override bool execute()
    {
        uint id = mission.find_object_id(ship);
        if (IsNullID(id))
        {
            return false;
        }

        if (FindPlayer(mission.owner_client) != null)
        {
            uint system = mission.owner_player.get_system().get_id();
            RelocateShip(id, system, transform.Translation, transform.Orientation);
        }
        return true;
    }
}

public partial class Act_SetFlee
{
    public Act_SetFlee(MissionBase? mission) : base(mission)
    {
        mode = 2;
    }

    public override void read(INI_Reader ini)
    {
        string? kind = ini.get_value_string(0);
        if (CRuntime.StrICmp(kind, "CLEAR") == 0)
        {
            mode = 2;
        }
        else if (CRuntime.StrICmp(kind, "SET_POS") == 0)
        {
            mode = 0;
        }
        else if (CRuntime.StrICmp(kind, "SET_OBJ") == 0)
        {
            mode = 1;
        }

        ship = ini.get_value_string(1);

        switch (mode)
        {
            case 0:
            {
                float z = ini.get_value_float(4);
                float y = ini.get_value_float(3);
                float x = ini.get_value_float(2);
                position = new Vector(x, y, z);
                distance = ini.get_value_float(5);
                dock = ini.get_value_bool(6);
                break;
            }

            case 1:
                @object = ini.get_value_string(2);
                distance = ini.get_value_float(3);
                dock = ini.get_value_bool(4);
                break;
        }
    }

    public override bool execute()
    {
        NpcShip? npc = mission.find_ship(ship);
        if (npc == null)
        {
            return true;
        }

        switch (mode)
        {
            case 0:
                npc.set_flee_position(position, distance);
                break;

            case 1:
            {
                uint id = mission.find_object_id(@object);
                if (!IsNullID(id))
                {
                    npc.set_flee_object(id, distance, dock);
                }
                break;
            }

            case 2:
                npc.clear_flee();
                break;
        }
        return true;
    }
}

public partial class Act_SetLifeTime
{
    public Act_SetLifeTime(MissionBase? mission) : base(mission)
    {
        lifetime = 1.0f;
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        lifetime = ini.get_value_float(1);
    }

    public override bool execute()
    {
        NpcShip? npc = mission.find_ship(ship);
        if (npc != null)
        {
            npc.set_despawn_time(lifetime);
            npc.set_despawn_timer(lifetime);
            return true;
        }

        uint label = CreateID(ship);
        for (StdMap<uint, NpcShip?>.Iterator it = mission.npc_ships.begin(); it != mission.npc_ships.end(); ++it)
        {
            if (it.Value.second.has_label(label))
            {
                it.Value.second.set_despawn_time(lifetime);
                it.Value.second.set_despawn_timer(lifetime);
            }
        }
        return true;
    }
}

public partial class Act_PilotParams
{
    public Act_PilotParams(MissionBase? mission) : base(mission)
    {
        mode = 1;
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);

        string? value = ini.get_value_string(1);
        foreach (PilotParamName entry in PILOT_PARAM_NAMES)
        {
            if (CRuntime.StrICmp(value, entry.name) == 0)
            {
                mode = entry.mode;
                break;
            }
        }
    }

    public override bool execute()
    {
        NpcShip? npc = mission.find_ship(ship);
        if (npc != null)
        {
            mission.set_pilot_params(npc, mode);
        }
        return true;
    }
}

public partial class Act_GiveMB
{
    public Act_GiveMB(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        behavior.id = CreateID(ini.get_value_string(1));
    }

    public override bool execute()
    {
        NpcShip? npc = mission.find_ship(ship);
        if (npc == null)
        {
            return true;
        }

        StdMap<uint, RefList>.Iterator it = mission.meta_behaviors.find(behavior.id);
        if (it == mission.meta_behaviors.end())
        {
            return true;
        }

        npc.cancel_directives();

        StdList<RefCounted?>.Iterator first = it.Value.second.begin();
        if (first != it.Value.second.end())
        {
            MetaBehaviorInfo? info = (MetaBehaviorInfo?)first.Value;
            info.owner = npc;
            npc.set_behavior(info, true);
            info.owner = null;
        }
        return true;
    }
}

public partial class Act_GiveObjList
{
    public Act_GiveObjList(MissionBase? mission) : base(mission)
    {
        ship = "";
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        list.id = CreateID(ini.get_value_string(1));
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) == null)
        {
            return true;
        }

        NpcDirectives? npc = mission.find_ship(ship);
        if (npc == null && CRuntime.StrICmp(PLAYER_NICKNAME, ship) == 0)
        {
            npc = mission.owner_player.ship;
        }
        if (npc == null)
        {
            return true;
        }

        StdMap<uint, RefList>.Iterator it = mission.obj_lists.find(list.id);
        if (it == mission.obj_lists.end())
        {
            return true;
        }

        if (npc.get_id() != mission.owner_player.get_ship_id())
        {
            ((NpcShip)npc).set_behavior(null, true, false);
        }

        DirectiveList directives = new();
        foreach (RefCounted? directive in it.Value.second.items)
        {
            directives.add((NpcDirective?)directive);
        }
        npc.set_directives(directives, (Pub.AI.DirectivePriority)0);
        directives.Delete();
        return true;
    }
}

public partial class Act_CallThorn
{
    public Act_CallThorn(MissionBase? mission) : base(mission)
    {
        @object = "";
        script = "";
        position = new Vector(0.0f, 0.0f, 0.0f);
        mode = 0;
    }

    public override void read(INI_Reader ini)
    {
        script = ini.get_value_string(0);

        if (!ini.is_value_empty(2))
        {
            @object = PLAYER_NICKNAME;
            float z = (float)ini.get_value_int(3);
            float y = (float)ini.get_value_int(2);
            float x = (float)ini.get_value_int(1);
            position = new Vector(x, y, z);
            mode = 2;
        }
        else
        {
            if (!ini.is_value_empty(1))
            {
                @object = ini.get_value_string(1);
            }
            else
            {
                @object = PLAYER_NICKNAME;
            }
            mode = 1;
        }
    }

    public override bool execute()
    {
        uint id = mission.find_object_id(@object);
        if (IsNullID(id))
        {
            return false;
        }

        Pub.SpaceObj.RequestSpaceScript(id, position, (int)mode, mission.owner_client, script);
        mission.hold_player();
        return true;
    }
}

public static partial class Globals
{

    public static void PlaceRelative(int mode, uint @object, in Transform offset, float angle, ref Transform result)
    {
        const float PLACE_DISTANCE = 2500.0f;

        Vector position = default;
        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(@object, ref position, ref orientation);

        Matrix3 rotation = Matrix3.Identity;
        if (angle >= 0.0f)
        {
            rotation.SetYRotation(angle * MathConstants.DegreesToRadians);
        }
        rotation = rotation * orientation;

        switch (mode)
        {
            case 0:
            {
                Vector direction = position - offset.Translation;
                float inv_m = (float)(1.0 / global::System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y +
                    direction.Z * direction.Z));
                direction.X *= inv_m;
                direction.Y *= inv_m;
                direction.Z *= inv_m;
                result.Translation = position -
                    direction * (float)global::System.Math.Sqrt(PLACE_DISTANCE * PLACE_DISTANCE / direction.MagnitudeSquared());
                break;
            }

            case 1:
                result.Translation = position + offset.Translation;
                break;

            case 2:
                result.Translation = orientation * offset.Translation + position;
                break;
        }
        result.Orientation = rotation;
    }
}

internal static partial class ActionsObjects_cpp
{
    public partial class PilotParamName
    {
        public string? name;
        public int mode;
    }

    internal static PilotParamName[] PILOT_PARAM_NAMES =
    [
        new() { name = "no_flee", mode = 0 },
        new() { name = "normal_flee", mode = 1 },
    ];
    internal const string NO_OBJECTIVES = "no_ol";

    internal static bool ReadOrientation(INI_Reader ini, uint index, ref Transform transform)
    {
        if (ini.is_value_empty(index))
        {
            return false;
        }

        float z = ini.get_value_float(index + 3);
        float y = ini.get_value_float(index + 2);
        float x = ini.get_value_float(index + 1);
        float w = ini.get_value_float(index);
        Quaternion q = new(w, x, y, z);
        q.Normalize();
        transform.Orientation = new Matrix3(q);
        return true;
    }

    internal static bool ReadPlacement(INI_Reader ini, uint index, ref Transform transform, ref bool has_orientation)
    {
        if (ini.is_value_empty(index))
        {
            return false;
        }

        float z = ini.get_value_float(index + 2);
        float y = ini.get_value_float(index + 1);
        float x = ini.get_value_float(index);
        transform.Translation = new Vector(x, y, z);
        if (ReadOrientation(ini, index + 3, ref transform))
        {
            has_orientation = true;
        }
        return true;
    }

    internal static string GetMissionObjectName(Mission? mission, uint @object)
    {
        NpcShip? ship = mission.find_ship(@object);
        if (ship != null)
        {
            return ship.nickname;
        }

        MissionSolar? solar = mission.find_solar(@object);
        if (solar != null)
        {
            return solar.name;
        }

        MissionLoot? loot = mission.find_loot(@object);
        if (loot != null)
        {
            return loot.name;
        }
        return "";
    }
}
