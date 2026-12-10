
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Vibes_cpp;

public partial class MissionBase
{
    public float get_rep_value(string name)
    {
        if (CRuntime.StrICmp(name, "REP_HOSTILE_MAXIMUM") == 0)
        {
            return REP_HOSTILE_MAXIMUM;
        }
        if (CRuntime.StrICmp(name, "REP_HOSTILE_THRESHOLD") == 0)
        {
            return REP_HOSTILE;
        }
        if (CRuntime.StrICmp(name, "REP_NEUTRAL_HOSTILE") == 0)
        {
            return ATTITUDE_NEUTRAL_MIN;
        }
        if (CRuntime.StrICmp(name, "REP_NEUTRAL") == 0)
        {
            return REP_NEUTRAL;
        }
        if (CRuntime.StrICmp(name, "REP_NEUTRAL_FRIENDLY") == 0)
        {
            return ATTITUDE_NEUTRAL_MAX;
        }
        if (CRuntime.StrICmp(name, "REP_FRIEND_THRESHOLD") == 0)
        {
            return REP_FRIENDLY;
        }
        if (CRuntime.StrICmp(name, "REP_FRIEND_MAXIMUM") == 0)
        {
            return REP_FRIEND_MAXIMUM;
        }
        return -2.0f;
    }

    public float set_vibe(uint object1, uint object2, float min, float max)
    {
        float attitude = SetRandomAttitude(object1, object2, min, max);

        NpcShip? ship = find_ship(object1);
        if (ship != null && (ship.formation_position == 0 || ship.leader == -1))
        {
            VectorSet<NpcDirectives?> followers = new();
            CollectFollowers(followers, ship.get_leader_id());
            foreach (NpcDirectives? follower in followers)
            {
                SetRandomAttitude(follower!.get_id(), object2, attitude, attitude);
            }
        }

        AddSolarRep(this, object1);
        AddSolarRep(this, object2);
        return attitude;
    }
}

public partial class Act_SetVibe
{
    public Act_SetVibe(MissionBase? mission) : base(mission)
    {
        object1 = "";
        object2 = "";
        min = 0.0f;
        max = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        object1 = ini.get_value_string(0);
        object2 = ini.get_value_string(1);

        min = ReadRepValue(ini, 2, mission);
        max = min;
        if (!ini.is_value_empty(3))
        {
            max = ReadRepValue(ini, 3, mission);
        }
    }

    public override bool execute()
    {
        uint id1 = mission!.find_object_id(object1);
        uint id2 = mission.find_object_id(object2);

        if (!IsNullID(id1) && !IsNullID(id2))
        {
            mission.set_vibe(id1, id2, min, max);
        }
        return true;
    }
}

public partial class Act_SetVibeLbl
{
    public Act_SetVibeLbl(MissionBase? mission) : base(mission)
    {
        min = 0.0f;
        max = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        label1.CopyFrom(ini.get_value_string(0));
        label2.CopyFrom(ini.get_value_string(1));

        min = ReadRepValue(ini, 2, mission);
        max = min;
        if (!ini.is_value_empty(3))
        {
            max = ReadRepValue(ini, 3, mission);
        }
    }

    public override bool execute()
    {
        for (StdMap<uint, NpcShip?>.Iterator it = mission!.npc_ships.begin(); it != mission.npc_ships.end(); ++it)
        {
            NpcShip? ship = it.Value.second;
            if (!ship!.has_label(label1.id))
            {
                continue;
            }

            for (StdMap<uint, NpcShip?>.Iterator other = mission.npc_ships.begin();
                other != mission.npc_ships.end(); ++other)
            {
                NpcShip? target = other.Value.second;
                if (target != null && target.has_label(label2.id) && !IsNullID(ship.get_id()) &&
                    !IsNullID(target.get_id()))
                {
                    mission.set_vibe(ship.get_id(), target.get_id(), min, max);
                }
            }

            foreach (MissionSolar solar in mission.solars)
            {
                if (solar.has_label(label2.id) && !IsNullID(ship.get_id()) && !IsNullID(solar.id))
                {
                    mission.set_vibe(ship.get_id(), solar.id, min, max);
                }
            }
        }

        foreach (MissionSolar solar in mission.solars)
        {
            if (!solar.has_label(label1.id))
            {
                continue;
            }

            for (StdMap<uint, NpcShip?>.Iterator it = mission.npc_ships.begin(); it != mission.npc_ships.end();
                ++it)
            {
                NpcShip? target = it.Value.second;
                if (target!.has_label(label2.id) && !IsNullID(solar.id) && !IsNullID(target.get_id()))
                {
                    mission.set_vibe(solar.id, target.get_id(), min, max);
                }
            }
        }
        return true;
    }
}

public partial class Act_SetVibeLblToShip
{
    public Act_SetVibeLblToShip(MissionBase? mission) : base(mission)
    {
        @object = "";
    }

    public override void read(INI_Reader ini)
    {
        label.CopyFrom(ini.get_value_string(0));
        @object = ini.get_value_string(1);

        min = ReadRepValue(ini, 2, mission);
        max = min;
        if (!ini.is_value_empty(3))
        {
            max = ReadRepValue(ini, 3, mission);
        }
    }

    public override bool execute()
    {
        uint id = mission!.find_object_id(@object);

        for (StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(label.id);
            it != mission.label_objects.upper_bound(label.id); ++it)
        {
            if (!IsNullID(it.Value.second) && !IsNullID(id))
            {
                mission.set_vibe(it.Value.second, id, min, max);
            }
        }
        return true;
    }
}

public partial class Act_SetVibeShipToLbl
{
    public Act_SetVibeShipToLbl(MissionBase? mission) : base(mission)
    {
        @object = "";
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        label.CopyFrom(ini.get_value_string(1));

        min = ReadRepValue(ini, 2, mission);
        max = min;
        if (!ini.is_value_empty(3))
        {
            max = ReadRepValue(ini, 3, mission);
        }
    }

    public override bool execute()
    {
        uint id = mission!.find_object_id(@object);

        for (StdMultiMap<uint, uint>.Iterator it = mission.label_objects.lower_bound(label.id);
            it != mission.label_objects.upper_bound(label.id); ++it)
        {
            if (!IsNullID(id) && !IsNullID(it.Value.second))
            {
                mission.set_vibe(id, it.Value.second, min, max);
            }
        }
        return true;
    }
}

public partial class Act_SetVibeOfferBaseHack
{
    public Act_SetVibeOfferBaseHack(MissionBase? mission) : base(mission)
    {
        @base = 0;
    }

    public override void read(INI_Reader ini)
    {
        @base = Pub.GetNicknameId(ini.get_value_string(0));
    }

    public override bool execute()
    {
        if (mission!.owner_player != null && FindPlayer(mission.owner_client) != null && mission.owner_player.ship != null)
        {
            int base_rep = -1;
            int player_rep = -1;
            if (Pub.SpaceObj.GetSolarRep(@base, ref base_rep) == 0 && Pub.Player.GetRep(mission.owner_client, ref player_rep) == 0)
            {
                Pub.Reputation.SetAttitude(base_rep, player_rep, REP_FRIEND_MAXIMUM);
            }
        }
        return true;
    }
}

public partial class Act_SetRep
{
    public Act_SetRep(MissionBase? mission) : base(mission)
    {
        @object = "";
        faction = 0;
        value = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        faction_name = ini.get_value_string(1);
        Pub.Reputation.GetReputationGroup(ref faction, ini.get_value_string(1));

        if (ini.is_number(ini.get_value_string(2)))
        {
            value = ini.get_value_float(2);
        }
        else
        {
            value = mission!.get_rep_value(Text.Fit(ini.get_value_string(2), 63));
        }
    }

    public override bool execute()
    {
        uint id = mission!.find_object_id(@object);
        bool player = CRuntime.StrCmp(@object, PLAYER_NICKNAME) == 0;

        if (IsNullID(id) && !player)
        {
            return false;
        }
        if (IsNullID(faction))
        {
            return false;
        }

        int rep = 0;
        int result;
        if (player && FindPlayer(mission.owner_client) != null)
        {
            result = Pub.Player.GetRep(mission.owner_client, ref rep);
        }
        else
        {
            result = Pub.SpaceObj.GetRep(id, ref rep);
        }

        if (result == 0)
        {
            Pub.Reputation.SetReputation(rep, faction, value);
        }
        return true;
    }
}

public static partial class Globals
{
    public static float ReadRepValue(INI_Reader ini, uint index, MissionBase? mission)
    {
        if (IsNumber(ini.get_value_string(index)))
        {
            return ini.get_value_float(index);
        }
        return mission!.get_rep_value(Text.Fit(ini.get_value_string(index), 63));
    }
}

internal static partial class Vibes_cpp
{
    internal static void AddSolarRep(Mission mission, uint @object)
    {
        if (IsNullID(@object))
        {
            return;
        }

        uint type = 0;
        Pub.SpaceObj.GetType(@object, ref type);
        if ((type & OBJ_SOLARS) != 0 && mission.find_solar(@object) == null)
        {
            int rep = -1;
            Pub.SpaceObj.GetSolarRep(@object, ref rep);
            mission.vibe_groups.insert(rep);
        }
    }
}
