
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionVibes_cpp;

public partial class Mission
{
    public void make_vibes()
    {
        vibes.clear();

        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        SystemInfo? system = owner_player!.get_system();
        if (system == null)
        {
            return;
        }

        for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
        {
            if (!HasVibes(it.Value.second))
            {
                continue;
            }

            if (FindPlayer(owner_client) != null)
            {
                vibes.push_back(new MissionVibe(it.Value.second!.get_nickname(), PLAYER_NICKNAME,
                    GetPlayerAttitude(it.Value.first, owner_client)));
            }

            for (StdMap<uint, NpcShip?>.Iterator other = npc_ships.begin(); other != npc_ships.end(); ++other)
            {
                if (!HasVibes(other.Value.second))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (GetShipAttitude(it.Value.first, other.Value.first, ref attitude))
                {
                    vibes.push_back(new MissionVibe(it.Value.second!.get_nickname(), other.Value.second!.get_nickname(), attitude));
                }
            }

            foreach (MissionSolar solar in solars)
            {
                if (system.get_id() == solar.system && solar.state == 1)
                {
                    float attitude = 0.0f;
                    if (GetShipAttitude(it.Value.first, solar.id, ref attitude))
                    {
                        vibes.push_back(new MissionVibe(it.Value.second!.get_nickname(), solar.name, attitude));
                    }
                }
            }

            AddGroupVibes(vibes, vibe_groups, it.Value.first, it.Value.second!.nickname);
        }

        foreach (MissionSolar solar in solars)
        {
            if (system.get_id() != solar.system || solar.state != 1)
            {
                continue;
            }

            if (FindPlayer(owner_client) != null)
            {
                vibes.push_back(new MissionVibe(solar.name, PLAYER_NICKNAME, GetPlayerAttitude(solar.id, owner_client)));
            }

            for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
            {
                if (!HasVibes(it.Value.second))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (GetShipAttitude(solar.id, it.Value.first, ref attitude))
                {
                    vibes.push_back(new MissionVibe(solar.name, it.Value.second!.get_nickname(), attitude));
                }
            }

            foreach (MissionSolar other in solars)
            {
                if (system.get_id() == other.system && other.state == 1)
                {
                    float attitude = 0.0f;
                    if (GetShipAttitude(solar.id, other.id, ref attitude))
                    {
                        vibes.push_back(new MissionVibe(solar.name, other.name, attitude));
                    }
                }
            }

            AddGroupVibes(vibes, vibe_groups, solar.id, solar.name);
        }

        int player_rep = -1;
        Pub.Player.GetRep(owner_client, ref player_rep);
        foreach (int group in vibe_groups)
        {
            MissionVibe vibe = new();
            vibe.from_rep = group;
            vibe.to = PLAYER_NICKNAME;
            Pub.Reputation.GetAttitude(group, player_rep, ref vibe.attitude);
            vibes.push_back(vibe);
        }
    }

    public void apply_vibes()
    {
        foreach (MissionVibe vibe in vibes)
        {
            int from = -1;
            int to = -1;

            if (vibe.from.Length != 0)
            {
                Pub.SpaceObj.GetRep(find_object_id(vibe.from), ref from);
            }
            else
            {
                from = vibe.from_rep;
            }

            if (vibe.to.Length != 0)
            {
                Pub.SpaceObj.GetRep(find_object_id(vibe.to), ref to);
            }
            else
            {
                to = vibe.to_rep;
            }

            Pub.Reputation.SetAttitude(from, to, vibe.attitude);
        }
    }

    public void read_vibe_info(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!ini.is_value("vibe"))
            {
                continue;
            }

            MissionVibe vibe = new();

            if (CRuntime.StrICmp(ini.get_value_string(0), "empty") != 0)
            {
                vibe.from = ini.get_value_string(0);
            }
            else
            {
                vibe_groups.insert(ini.get_value_int(2));
            }

            if (CRuntime.StrICmp(ini.get_value_string(1), "empty") != 0)
            {
                vibe.to = ini.get_value_string(1);
            }
            else
            {
                vibe_groups.insert(ini.get_value_int(3));
            }

            vibe.from_rep = ini.get_value_int(2);
            vibe.to_rep = ini.get_value_int(3);
            vibe.attitude = ini.get_value_float(4);
            vibes.push_back(vibe);
        }
    }
}

internal static partial class MissionVibes_cpp
{
    internal static bool HasVibes(NpcShip? npc)
    {
        return npc!.despawn_time == NPC_UNSET || npc.has_label(ID_MISSION_RANDOM_ENCOUNTER);
    }

    internal static float GetPlayerAttitude(uint @object, uint client)
    {
        float attitude = 0.0f;
        int rep = 0;
        int player_rep = 0;
        Pub.SpaceObj.GetRep(@object, ref rep);
        Pub.Player.GetRep(client, ref player_rep);
        Pub.Reputation.GetAttitude(rep, player_rep, ref attitude);
        return attitude;
    }

    internal static void AddGroupVibes(StdVector<MissionVibe> vibes, VectorSet<int> groups, uint @object, string name)
    {
        int rep = -1;
        Pub.SpaceObj.GetRep(@object, ref rep);
        foreach (int group in groups)
        {
            MissionVibe vibe = new();
            vibe.from_rep = group;
            vibe.to = name;
            Pub.Reputation.GetAttitude(group, rep, ref vibe.attitude);
            vibes.push_back(vibe);

            MissionVibe back = new();
            back.from = name;
            back.to_rep = group;
            Pub.Reputation.GetAttitude(rep, group, ref back.attitude);
            vibes.push_back(back);
        }
    }
}
