using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public static class MissionNags
{
    public const float NagDistance = 4000.0f;

    internal const float NagTime = 20.0f;

    internal const float NagApproach = 900.0f;

    internal const int NagCount = 4;

    internal static SpaceNpc? FindNagNpc(MissionBase mission, string objectName)
    {
        if (string.Equals(objectName, "none", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        MissionShip? ship = mission.FindMissionShip(objectName);
        if (ship == null)
        {
            return null;
        }

        bool found = mission.Npcs.TryGetValue(ship.NpcNickname.Id, out SpaceNpc? npc);
        if (!found)
        {
            return null;
        }
        return npc;
    }

    internal static void SetNagSpeaker(MissionNag nag, MissionBase mission, SpaceNpc? npc)
    {
        nag.Client = mission.OwnerClient;
        nag.System = mission.OwnerSystem.GetId();
        nag.Costume = npc != null ? npc.Costume : null;
        nag.Voice = npc != null ? npc.Voice : 0;
        nag.IndividualName = npc != null ? npc.IndividualName : FormattedStringIds.IdsSpace;
    }

    internal static void ReadNagCombat(IniReader ini, uint index, ref bool inCombat, ref bool outOfCombat)
    {
        if (ini.IsEmpty(index))
        {
            return;
        }

        string value = ini.GetString(index);
        if (string.Equals(value, "NAG_IN_COMBAT", StringComparison.OrdinalIgnoreCase))
        {
            inCombat = true;
            outOfCombat = false;
        }
        else if (string.Equals(value, "NAG_OUT_OF_COMBAT", StringComparison.OrdinalIgnoreCase))
        {
            inCombat = false;
            outOfCombat = true;
        }
        else if (string.Equals(value, "NAG_ALWAYS", StringComparison.OrdinalIgnoreCase))
        {
            inCombat = true;
            outOfCombat = true;
        }
    }
}
