
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ShipAttitudes_cpp;

public partial class SpaceSupport
{
    public void update_solar_attitudes(ControllerArgs? args)
    {
        uint ship = 0;

        Pub.Player.GetShip(args.client, ref ship);
        if (ship == 0)
        {
            return;
        }

        uint[] objects = new uint[1000];
        uint count = 0;

        Pub.System.ScanObjects(args.id, objects, 1000, new Vector(0.0f, 0.0f, 0.0f), float.MaxValue, OBJ_SOLARS, ref count);

        int player_rep = -1;

        if (Pub.SpaceObj.GetRep(ship, ref player_rep) != 0 || player_rep == -1)
        {
            return;
        }

        for (uint i = 0; i < count; i++)
        {
            int solar_rep = -1;
            uint affiliation = unchecked((uint)-1);

            if (Pub.SpaceObj.GetSolarRep(objects[i], ref solar_rep) == 0 &&
                Pub.Reputation.GetAffiliation(solar_rep, ref affiliation) == 0)
            {
                float attitude = 0.0f;
                float reputation = 0.0f;

                Pub.Reputation.GetAttitude(solar_rep, player_rep, ref attitude);
                Pub.Reputation.GetReputation(player_rep, affiliation, ref reputation);
                if (global::System.MathF.Abs(attitude - reputation) > 0.01)
                {
                    Pub.Reputation.SetAttitude(solar_rep, player_rep, reputation);
                }
            }
        }
    }
}

public static partial class Globals
{
    public static void SetShipAttitude(SystemInfo? system, uint ship1, uint ship2, bool group, bool mutual, float attitude)
    {
        if (!group)
        {
            int rep1 = 0;
            int rep2 = 0;

            if (Pub.SpaceObj.GetRep(ship1, ref rep1) == 0 && Pub.SpaceObj.GetRep(ship2, ref rep2) == 0)
            {
                if (FindPlayerByShip(ship1) == null)
                {
                    Pub.Reputation.SetAttitude(rep1, rep2, attitude);
                }
                if (mutual && FindPlayerByShip(ship2) == null)
                {
                    Pub.Reputation.SetAttitude(rep2, rep1, attitude);
                }
            }
            return;
        }

        StdVector<NpcDirectives?> group1 = new();

        CollectGroup(system.find_ship(ship1), group1);

        uint type = 0;

        Pub.SpaceObj.GetType(ship2, ref type);
        if ((type & OBJ_SHIPS) != 0)
        {
            StdVector<NpcDirectives?> group2 = new();

            CollectGroup(system.find_ship(ship2), group2);
            foreach (NpcDirectives? npc1 in group1)
            {
                foreach (NpcDirectives? npc2 in group2)
                {
                    if (npc1.is_npc_ship())
                    {
                        Pub.Reputation.SetAttitude(npc1.rep.get_rep(), GetNpcRep(npc2), attitude);
                        if (mutual && npc2.is_npc_ship())
                        {
                            Pub.Reputation.SetAttitude(npc2.rep.get_rep(), npc1.rep.get_rep(), attitude);
                        }
                    }
                    else if (mutual && npc2.is_npc_ship())
                    {
                        Pub.Reputation.SetAttitude(npc2.rep.get_rep(), GetNpcRep(npc1), attitude);
                    }
                }
            }
            return;
        }

        int rep2_2 = 0;

        if (Pub.SpaceObj.GetRep(ship2, ref rep2_2) != 0)
        {
            return;
        }
        foreach (NpcDirectives? npc1 in group1)
        {
            if (npc1.is_npc_ship())
            {
                Pub.Reputation.SetAttitude(npc1.rep.get_rep(), rep2_2, attitude);
            }
            if (mutual)
            {
                Pub.Reputation.SetAttitude(rep2_2, GetNpcRep(npc1), attitude);
            }
        }
    }

    public static bool IsInGroup(NpcDirectives? npc, uint ship)
    {
        NpcDirectives? other = npc.get_system().find_ship(ship);

        if (other == null)
        {
            return false;
        }
        if (other.leader != -1 && other.leader == npc.leader)
        {
            return true;
        }
        return npc.id == other.id;
    }

    public static float SetRandomAttitude(uint ship1, uint ship2, float min, float max)
    {
        int rep1 = 0;
        int rep2 = 0;
        int result1 = Pub.SpaceObj.GetRep(ship1, ref rep1);
        int result2 = Pub.SpaceObj.GetRep(ship2, ref rep2);

        if (result1 != 0 || result2 != 0)
        {
            return -2.0f;
        }

        float attitude = min;

        if (min != max)
        {
            attitude = RandomBetween(min, max);
        }
        Pub.Reputation.SetAttitude(rep1, rep2, attitude);
        return attitude;
    }

    public static bool GetShipAttitude(uint ship1, uint ship2, ref float attitude)
    {
        int rep1 = 0;
        int rep2 = 0;

        Pub.SpaceObj.GetRep(ship1, ref rep1);
        Pub.SpaceObj.GetRep(ship2, ref rep2);
        return Pub.Reputation.GetAttitude(rep1, rep2, ref attitude) == 0;
    }

    public static bool IsSolar(uint @object, SystemInfo? arg1)
    {
        uint type = 0;

        return Pub.SpaceObj.GetType(@object, ref type) == 0 && (type & OBJ_SOLARS) != 0;
    }
}

internal static partial class ShipAttitudes_cpp
{
    internal static void CollectGroup(NpcDirectives? npc, StdVector<NpcDirectives?> group)
    {
        if (npc.get_leader_id() == -1)
        {
            group.push_back(npc);
        }
        else
        {
            group.reserve(5);
            CollectFollowers(group, npc.get_leader_id());
        }
    }

    internal static int GetNpcRep(NpcDirectives? npc)
    {
        if (npc.is_npc_ship())
        {
            return npc.rep.get_rep();
        }

        int rep = 0;

        Pub.SpaceObj.GetRep(npc.get_id(), ref rep);
        return rep;
    }
}
