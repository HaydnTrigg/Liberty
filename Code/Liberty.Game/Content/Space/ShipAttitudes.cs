using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class ShipAttitudes
{
    public static void SetShipAttitude(SystemInfo? system, uint firstShip, uint secondShip, bool group, bool mutual, float attitude)
    {
        if (!group)
        {
            int firstReputation = 0;
            int secondReputation = 0;

            if (SpaceObjects.GetReputation(firstShip, ref firstReputation) && SpaceObjects.GetReputation(secondShip, ref secondReputation))
            {
                if (ContentPlayer.FindByShip(firstShip) == null)
                {
                    Reputations.SetAttitude(firstReputation, secondReputation, attitude);
                }
                if (mutual && ContentPlayer.FindByShip(secondShip) == null)
                {
                    Reputations.SetAttitude(secondReputation, firstReputation, attitude);
                }
            }
            return;
        }

        List<NpcDirectives?> firstGroup = CollectGroup(system.FindShip(firstShip));

        ObjectType type = ObjectType.None;

        SpaceObjects.GetType(secondShip, ref type);
        if ((type & ObjectType.Ships) != 0)
        {
            List<NpcDirectives?> secondGroup = CollectGroup(system.FindShip(secondShip));
            foreach (NpcDirectives? firstNpc in firstGroup)
            {
                foreach (NpcDirectives? secondNpc in secondGroup)
                {
                    if (firstNpc.IsNpcShip())
                    {
                        Reputations.SetAttitude(firstNpc.Reputation.GetReputation(), GetNpcReputation(secondNpc), attitude);
                        if (mutual && secondNpc.IsNpcShip())
                        {
                            Reputations.SetAttitude(secondNpc.Reputation.GetReputation(), firstNpc.Reputation.GetReputation(), attitude);
                        }
                    }
                    else if (mutual && secondNpc.IsNpcShip())
                    {
                        Reputations.SetAttitude(secondNpc.Reputation.GetReputation(), GetNpcReputation(firstNpc), attitude);
                    }
                }
            }
            return;
        }

        int secondShipReputation = 0;

        if (!SpaceObjects.GetReputation(secondShip, ref secondShipReputation))
        {
            return;
        }
        foreach (NpcDirectives? firstNpc in firstGroup)
        {
            if (firstNpc.IsNpcShip())
            {
                Reputations.SetAttitude(firstNpc.Reputation.GetReputation(), secondShipReputation, attitude);
            }
            if (mutual)
            {
                Reputations.SetAttitude(secondShipReputation, GetNpcReputation(firstNpc), attitude);
            }
        }
    }

    public static bool IsInGroup(NpcDirectives? npc, uint ship)
    {
        NpcDirectives? other = npc.GetSystem().FindShip(ship);

        if (other == null)
        {
            return false;
        }
        if (other.Leader != -1 && other.Leader == npc.Leader)
        {
            return true;
        }
        return npc.Id == other.Id;
    }

    public static float SetRandomAttitude(uint firstShip, uint secondShip, float min, float max)
    {
        int firstReputation = 0;
        int secondReputation = 0;

        if (!SpaceObjects.GetReputation(firstShip, ref firstReputation) || !SpaceObjects.GetReputation(secondShip, ref secondReputation))
        {
            return -2.0f;
        }

        float attitude = min;

        if (min != max)
        {
            attitude = GameRandom.Between(min, max);
        }
        Reputations.SetAttitude(firstReputation, secondReputation, attitude);
        return attitude;
    }

    public static bool GetShipAttitude(uint firstShip, uint secondShip, ref float attitude)
    {
        int firstReputation = 0;
        int secondReputation = 0;

        SpaceObjects.GetReputation(firstShip, ref firstReputation);
        SpaceObjects.GetReputation(secondShip, ref secondReputation);
        return Reputations.GetAttitude(firstReputation, secondReputation, ref attitude);
    }

    public static bool IsSolar(uint objectId)
    {
        ObjectType type = ObjectType.None;

        return SpaceObjects.GetType(objectId, ref type) && (type & ObjectType.Solars) != 0;
    }

    internal static List<NpcDirectives?> CollectGroup(NpcDirectives? npc)
    {
        return npc.GetLeaderId() == -1 ? [npc] : NpcGroups.CollectFollowers(npc.GetLeaderId());
    }

    internal static int GetNpcReputation(NpcDirectives? npc)
    {
        if (npc.IsNpcShip())
        {
            return npc.Reputation.GetReputation();
        }

        int reputation = 0;

        SpaceObjects.GetReputation(npc.GetId(), ref reputation);
        return reputation;
    }
}
