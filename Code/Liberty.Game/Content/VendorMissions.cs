using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public static class VendorMissions
{
    public static bool CreateNpcMission(NpcMission mission, ContentPlayer? player, uint @base, uint faction, MissionCreateInfo info)
    {
        info.ControllerName = mission.Type;
        bool created = MissionBoard.CreateMissionCreator(info);

        MissionParameters parameters = default;
        parameters.Client = player!.GetClient();
        parameters.Base = @base;
        parameters.Faction = faction;

        int result = 0;
        for (int attempt = 0; attempt < NpcMissionTries; attempt++)
        {
            parameters.Difficulty = MissionDifficulty.ForPlayer(player, mission.MinDifficulty, mission.MaxDifficulty);
            if (parameters.Difficulty == Difficulty.Minimum)
            {
                return false;
            }

            result = info.Creator!.Create(in parameters, ref info.Parameters);
            if (result == 0 || result == 1 || result == 3)
            {
                break;
            }
        }

        return created && result == 0;
    }

    public static void LoadOffers(BaseInfo? @base, BaseVisit? visit, ContentPlayer? player)
    {
        WeightedVector<uint> factions = [];
        GetFactions(@base, player, factions);
        if (factions.Count == 0)
        {
            Gameflow.ReportWhyMissionVendorEmpty(player!.GetClient(), (MissionVendorEmptyReason)NoFaction);
            return;
        }

        List<MissionCreateInfo> missions = new();
        int count = (int)GameRandom.Range(@base!.Offers.MinOffers, @base.Offers.MaxOffers);
        int reason = PickMissions(missions, player, @base, factions, count);
        Gameflow.ReportWhyMissionVendorEmpty(player!.GetClient(), (MissionVendorEmptyReason)reason);

        foreach (MissionCreateInfo mission in missions)
        {
            AddOffer(visit, player, mission);
        }
    }

    public static void ClearOffers(BaseVisit? visit)
    {
        foreach (MissionVendorOffer offer in visit!.Offers)
        {
            Gameflow.MissionVendorOfferDestroy(ref offer.Handle);
            offer.Info.Creator!.DestroyParameters();
            ((IReferenceCounted)offer.Info.Creator).Release();
        }
        visit.Offers.Clear();
    }

    private const int HasOffers = 0;
    private const int NoFaction = 1;
    private const int NoDifficulty = 2;
    private const int NotCreated = 3;
    private const int Failed = 4;
    private const int NpcMissionTries = 5;

    private static void GetFactions(BaseInfo? @base, ContentPlayer? player, WeightedVector<uint> factions)
    {
        foreach ((BaseFaction faction, float weight) in @base!.Factions)
        {
            if (weight > 0.0f && faction.Missions.Count != 0)
            {
                factions.Add((faction.Faction, weight));
            }
        }

        factions.RemoveAll(faction =>
        {
            Attitude attitude = Factions.GetAttitude(faction.value, player!.GetReputation());
            return attitude != Attitude.Friendly && attitude != Attitude.Neutral;
        });
    }

    private static int PickMissions(List<MissionCreateInfo> missions, ContentPlayer? player, BaseInfo? @base, WeightedVector<uint> factions, int count)
    {
        int reason = HasOffers;

        missions.EnsureCapacity(count);
        if (factions.Count != 0)
        {
            uint tries = 20u < 2u * (uint)count ? 2u * (uint)count : 20u;

            MissionBoard.LoadPendingSystem(player!.GetSystem()!.GetId());
            for (uint tried = 0; count != 0 && tried <= tries; ++tried)
            {
                uint faction = factions[factions.Pick()].value;
                WeightedVector<NpcMission> types = @base!.FindFaction(faction)!.Missions;
                int picked = types.Pick();
                if (picked == -1)
                {
                    continue;
                }
                NpcMission mission = types[picked].value;

                MissionCreateInfo create = new();
                create.ControllerName = mission.Type;
                if (!MissionBoard.CreateMissionCreator(create))
                {
                    continue;
                }

                MissionParameters parameters = default;
                parameters.Client = player.GetClient();
                parameters.Base = @base.Base;
                parameters.Faction = faction;
                parameters.Difficulty = MissionDifficulty.ForPlayer(player, mission.MinDifficulty, mission.MaxDifficulty);
                if (parameters.Difficulty == Difficulty.Minimum)
                {
                    if (reason == HasOffers)
                    {
                        reason = NoDifficulty;
                    }
                }
                else
                {
                    int result = create.Creator!.Create(in parameters, ref create.Parameters);
                    if (result == 3)
                    {
                        reason = NotCreated;
                    }
                    else if (result != 0)
                    {
                        reason = Failed;
                    }

                    if (result == 0)
                    {
                        missions.Add(create);
                        count--;
                        continue;
                    }
                }

                create.Creator!.DestroyParameters();
                ((IReferenceCounted)create.Creator).Release();
            }

            MissionBoard.UnloadPendingSystems();
        }

        return missions.Count == 0 ? reason : HasOffers;
    }

    private static void AddOffer(BaseVisit? visit, ContentPlayer? player, MissionCreateInfo info)
    {
        MissionVendorOfferDescription description = new();
        info.Creator!.Describe(info.Parameters, description);
        description.ResponseType = 2;
        description.OfferId = (uint)player!.NextOfferId();

        MissionVendorOffer offer = new();
        offer.Handle = Gameflow.MissionVendorOfferCreate(description);
        offer.Id = description.OfferId;
        offer.Info.CopyFrom(info);
        visit!.Offers.Add(offer);
    }
}
