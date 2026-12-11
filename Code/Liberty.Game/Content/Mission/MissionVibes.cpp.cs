
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.MissionVibes_cpp;

public partial class Mission
{
    public void make_vibes()
    {
        vibes.Clear();

        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        SystemInfo? system = owner_player!.get_system();
        if (system == null)
        {
            return;
        }

        foreach (KeyValuePair<uint, NpcShip?> it in npc_ships)
        {
            if (!HasVibes(it.Value))
            {
                continue;
            }

            if (FindPlayer(owner_client) != null)
            {
                vibes.Add(new MissionVibe(it.Value!.get_nickname(), PLAYER_NICKNAME,
                    GetPlayerAttitude(it.Key, owner_client)));
            }

            foreach (KeyValuePair<uint, NpcShip?> other in npc_ships)
            {
                if (!HasVibes(other.Value))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (GetShipAttitude(it.Key, other.Key, ref attitude))
                {
                    vibes.Add(new MissionVibe(it.Value!.get_nickname(), other.Value!.get_nickname(), attitude));
                }
            }

            foreach (MissionSolar solar in solars)
            {
                if (system.get_id() == solar.system && solar.state == 1)
                {
                    float attitude = 0.0f;
                    if (GetShipAttitude(it.Key, solar.id, ref attitude))
                    {
                        vibes.Add(new MissionVibe(it.Value!.get_nickname(), solar.name, attitude));
                    }
                }
            }

            AddGroupVibes(vibes, vibe_groups, it.Key, it.Value!.nickname);
        }

        foreach (MissionSolar solar in solars)
        {
            if (system.get_id() != solar.system || solar.state != 1)
            {
                continue;
            }

            if (FindPlayer(owner_client) != null)
            {
                vibes.Add(new MissionVibe(solar.name, PLAYER_NICKNAME, GetPlayerAttitude(solar.id, owner_client)));
            }

            foreach (KeyValuePair<uint, NpcShip?> it in npc_ships)
            {
                if (!HasVibes(it.Value))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (GetShipAttitude(solar.id, it.Key, ref attitude))
                {
                    vibes.Add(new MissionVibe(solar.name, it.Value!.get_nickname(), attitude));
                }
            }

            foreach (MissionSolar other in solars)
            {
                if (system.get_id() == other.system && other.state == 1)
                {
                    float attitude = 0.0f;
                    if (GetShipAttitude(solar.id, other.id, ref attitude))
                    {
                        vibes.Add(new MissionVibe(solar.name, other.name, attitude));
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
            vibes.Add(vibe);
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

            if (!string.Equals(ini.get_value_string(0), "empty", StringComparison.OrdinalIgnoreCase))
            {
                vibe.from = ini.get_value_string(0);
            }
            else
            {
                vibe_groups.AddUnique(ini.get_value_int(2));
            }

            if (!string.Equals(ini.get_value_string(1), "empty", StringComparison.OrdinalIgnoreCase))
            {
                vibe.to = ini.get_value_string(1);
            }
            else
            {
                vibe_groups.AddUnique(ini.get_value_int(3));
            }

            vibe.from_rep = ini.get_value_int(2);
            vibe.to_rep = ini.get_value_int(3);
            vibe.attitude = ini.get_value_float(4);
            vibes.Add(vibe);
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

    internal static void AddGroupVibes(List<MissionVibe> vibes, VectorSet<int> groups, uint @object, string name)
    {
        int rep = -1;
        Pub.SpaceObj.GetRep(@object, ref rep);
        foreach (int group in groups)
        {
            MissionVibe vibe = new();
            vibe.from_rep = group;
            vibe.to = name;
            Pub.Reputation.GetAttitude(group, rep, ref vibe.attitude);
            vibes.Add(vibe);

            MissionVibe back = new();
            back.from = name;
            back.to_rep = group;
            Pub.Reputation.GetAttitude(rep, group, ref back.attitude);
            vibes.Add(back);
        }
    }
}
