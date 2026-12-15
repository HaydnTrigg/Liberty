using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.Comms;

public static class GcsSpeakers
{
    public static bool InGroup(NpcDirectives npc)
    {
        return NpcGroups.CollectFollowers(npc.GetLeaderId()).Count > 1;
    }

    public static bool IsFormationLeader(NpcDirectives npc)
    {
        return npc.FormationPosition == 0 || npc.Leader == -1;
    }

    public static bool IsTalker(NpcDirectives npc)
    {
        return npc.GetId().Value % 5 == 0;
    }
}
