
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.Vibes_cpp;

public partial class MissionBase
{
    public float get_rep_value(string name)
    {
        if (string.Equals(name, "REP_HOSTILE_MAXIMUM", StringComparison.OrdinalIgnoreCase))
        {
            return REP_HOSTILE_MAXIMUM;
        }
        if (string.Equals(name, "REP_HOSTILE_THRESHOLD", StringComparison.OrdinalIgnoreCase))
        {
            return REP_HOSTILE;
        }
        if (string.Equals(name, "REP_NEUTRAL_HOSTILE", StringComparison.OrdinalIgnoreCase))
        {
            return ATTITUDE_NEUTRAL_MIN;
        }
        if (string.Equals(name, "REP_NEUTRAL", StringComparison.OrdinalIgnoreCase))
        {
            return REP_NEUTRAL;
        }
        if (string.Equals(name, "REP_NEUTRAL_FRIENDLY", StringComparison.OrdinalIgnoreCase))
        {
            return ATTITUDE_NEUTRAL_MAX;
        }
        if (string.Equals(name, "REP_FRIEND_THRESHOLD", StringComparison.OrdinalIgnoreCase))
        {
            return REP_FRIENDLY;
        }
        if (string.Equals(name, "REP_FRIEND_MAXIMUM", StringComparison.OrdinalIgnoreCase))
        {
            return REP_FRIEND_MAXIMUM;
        }
        return -2.0f;
    }

    public void set_vibe(uint object1, uint object2, float min, float max)
    {
        float attitude = SetRandomAttitude(object1, object2, min, max);

        NpcShip? ship = find_ship(object1);
        if (ship != null && (ship.formation_position == 0 || ship.leader == -1))
        {
            List<NpcDirectives?> followers = CollectFollowers(ship.get_leader_id());
            foreach (NpcDirectives? follower in followers)
            {
                SetRandomAttitude(follower!.get_id(), object2, attitude, attitude);
            }
        }

        AddSolarRep(this, object1);
        AddSolarRep(this, object2);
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

    public override void execute()
    {
        uint object1_id = mission!.find_object_id(object1);
        uint object2_id = mission.find_object_id(object2);

        if (!IsNullID(object1_id) && !IsNullID(object2_id))
        {
            mission.set_vibe(object1_id, object2_id, min, max);
        }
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

    public override void execute()
    {
        foreach (NpcShip? ship in mission!.npc_ships.Values)
        {
            if (!ship!.has_label(label1.id))
            {
                continue;
            }

            foreach (NpcShip? target in mission.npc_ships.Values)
            {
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

            foreach (NpcShip? target in mission.npc_ships.Values)
            {
                if (target!.has_label(label2.id) && !IsNullID(solar.id) && !IsNullID(target.get_id()))
                {
                    mission.set_vibe(solar.id, target.get_id(), min, max);
                }
            }
        }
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

    public override void execute()
    {
        uint id = mission!.find_object_id(@object);

        for (LinkedListNode<uint>? it = mission.label_objects.First(label.id); it != null; it = it.Next)
        {
            if (!IsNullID(it.Value) && !IsNullID(id))
            {
                mission.set_vibe(it.Value, id, min, max);
            }
        }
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

    public override void execute()
    {
        uint id = mission!.find_object_id(@object);

        for (LinkedListNode<uint>? it = mission.label_objects.First(label.id); it != null; it = it.Next)
        {
            if (!IsNullID(id) && !IsNullID(it.Value))
            {
                mission.set_vibe(id, it.Value, min, max);
            }
        }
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

    public override void execute()
    {
        if (mission!.owner_player != null && FindPlayer(mission.owner_client) != null && mission.owner_player.ship != null)
        {
            int base_rep = -1;
            int player_rep = -1;
            if (Pub.SpaceObj.GetSolarRep(@base, ref base_rep) && Pub.Player.GetRep(mission.owner_client, ref player_rep))
            {
                Pub.Reputation.SetAttitude(base_rep, player_rep, REP_FRIEND_MAXIMUM);
            }
        }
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
        Pub.Reputation.GetReputationGroup(ref faction, ini.get_value_string(1));

        if (ini.is_number(ini.get_value_string(2)))
        {
            value = ini.get_value_float(2);
        }
        else
        {
            value = mission!.get_rep_value(CutText(ini.get_value_string(2), MaxLongNameLength));
        }
    }

    public override void execute()
    {
        uint id = mission!.find_object_id(@object);
        bool player = @object == PLAYER_NICKNAME;

        if (IsNullID(id) && !player)
        {
            return;
        }
        if (IsNullID(faction))
        {
            return;
        }

        int rep = 0;
        bool result;
        if (player && FindPlayer(mission.owner_client) != null)
        {
            result = Pub.Player.GetRep(mission.owner_client, ref rep);
        }
        else
        {
            result = Pub.SpaceObj.GetRep(id, ref rep);
        }

        if (result)
        {
            Pub.Reputation.SetReputation(rep, faction, value);
        }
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
        return mission!.get_rep_value(CutText(ini.get_value_string(index), MaxLongNameLength));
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

        ObjectType type = OBJ_NONE;
        Pub.SpaceObj.GetType(@object, ref type);
        if ((type & OBJ_SOLARS) != 0 && mission.find_solar(@object) == null)
        {
            int rep = -1;
            Pub.SpaceObj.GetSolarRep(@object, ref rep);
            mission.vibe_groups.AddUnique(rep);
        }
    }
}
