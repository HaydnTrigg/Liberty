using System;
using Liberty.Client.Bases;
using Liberty.Client.Screens;

namespace Liberty.Client.Test;

public static class MissionTest
{
    public static bool AcceptFirstJob()
    {
        if ((TestDriver.IdleInBase() ? LocationController.Instance.GetMissions(Player.GetBase()) : null) is not { } missions)
        {
            s_waitStart = (ulong)Environment.TickCount64;
            return false;
        }
        if (s_acceptedOfferKey == 0)
        {
            if (missions.RecordAt(0) is not { } mission)
            {
                if ((ulong)Environment.TickCount64 - s_waitStart > OfferTime)
                {
                    string why = $"the job board has no missions (reason {(int)NeuroNetMissionVendor.EmptyReason})";
                    TestDriver.Finish(false, why);
                }
                return false;
            }
            if (Player.GetObjectiveCount() > 0)
            {
                TestDriver.Finish(false, "the player has objectives before accepting a mission");
                return false;
            }
            s_acceptedOfferKey = mission.GetKey();
            s_waitStart = (ulong)Environment.TickCount64;
            TestDriver.Report($"{missions.Count()} missions; accepting offer {mission.OfferId} (type {mission.MissionType}, {mission.Reward} credits)");
            ClientMain.Server.MissionResponse(mission.OfferId, mission.ResponseType, true, Player.ClientId);
        }
        else if (missions.Find(s_acceptedOfferKey) == null && Player.GetObjectiveCount() > 0)
        {
            TestDriver.Report($"the mission started, {Player.GetObjectiveCount()} objective(s)");
            return true;
        }
        else if ((ulong)Environment.TickCount64 - s_waitStart > AnswerTime)
        {
            TestDriver.Finish(false, missions.Find(s_acceptedOfferKey) != null ? "the offer is still on the job board"
                : "the mission sent no objectives");
        }
        return false;
    }

    internal const ulong OfferTime = 10000;
    internal const ulong AnswerTime = 10000;
    internal static ulong s_waitStart;
    internal static uint s_acceptedOfferKey;
}
