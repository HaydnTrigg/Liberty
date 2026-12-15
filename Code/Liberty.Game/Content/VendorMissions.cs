using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public static class VendorMissions
{
    public static bool CreateNpcMission(NpcMission mission, ContentPlayer player, BaseId @base, ReputationGroupId faction, MissionCreateInfo info)
    {
        info.ControllerName = mission.Type;
        bool created = MissionBoard.CreateMissionCreator(info);

        MissionParameters parameters = default;
        parameters.Client = player.GetClient();
        parameters.Base = @base;
        parameters.Faction = faction;

        MissionCreationResult result = MissionCreationResult.Created;
        for (int attempt = 0; attempt < NpcMissionTries; attempt++)
        {
            parameters.Difficulty = MissionDifficulty.ForPlayer(player, mission.MinDifficulty, mission.MaxDifficulty);
            if (parameters.Difficulty == Difficulty.Minimum)
            {
                return false;
            }

            result = info.RequiredCreator.Create(in parameters, ref info.Parameters);
            if (result == MissionCreationResult.Created || result == MissionCreationResult.NoEnemyFaction || result == MissionCreationResult.NoZone)
            {
                break;
            }
        }

        return created && result == MissionCreationResult.Created;
    }

    public static void LoadOffers(BaseInfo @base, BaseVisit visit, ContentPlayer player)
    {
        if (ContentModule.Current._forcedMission is (MissionKind forcedType, int forcedSeed))
        {
            AddForcedOffer(@base, visit, player, forcedType, forcedSeed);
            return;
        }

        WeightedVector<ReputationGroupId> factions = [];
        GetFactions(@base, player, factions);
        if (factions.Count == 0)
        {
            Gameflow.ReportWhyMissionVendorEmpty(player.GetClient(), MissionVendorEmptyReason.NoFaction);
            return;
        }

        List<MissionCreateInfo> missions = new();
        int count = (int)GameRandom.Range(@base.Offers.MinOffers, @base.Offers.MaxOffers);
        MissionVendorEmptyReason reason = PickMissions(missions, player, @base, factions, count);
        Gameflow.ReportWhyMissionVendorEmpty(player.GetClient(), reason);

        foreach (MissionCreateInfo mission in missions)
        {
            AddOffer(visit, player, mission);
        }
    }

    public static void ForceMission(MissionKind type, int seed)
    {
        ContentModule.Current._forcedMission = (type, seed);
    }

    private static void AddForcedOffer(BaseInfo @base, BaseVisit visit, ContentPlayer player, MissionKind type, int seed)
    {
        BaseFaction? faction = @base.FindFaction(@base.LocalFaction);
        if (faction == null || faction.Missions.Count == 0)
        {
            faction = null;
            float weight = float.MinValue;
            foreach ((BaseFaction entry, float entryWeight) in @base.Factions)
            {
                if (entry.Missions.Count != 0 && entryWeight > weight)
                {
                    faction = entry;
                    weight = entryWeight;
                }
            }
        }
        if (faction == null)
        {
            GameLog.Warning("VendorMissions: the base offers no missions");
            return;
        }
        NpcMission mission = faction.Missions[0].value;
        GameRandom.Seed(seed);
        MissionBoard.LoadPendingSystem(player.RequiredSystem.GetId());
        for (int attempt = 0; attempt < ForcedMissionTries; attempt++)
        {
            MissionCreateInfo create = new();
            create.ControllerName = mission.Type;
            if (!MissionBoard.CreateMissionCreator(create))
            {
                break;
            }
            float high = attempt < ForcedMissionTries / 4 ? mission.MaxDifficulty : global::System.Math.Max(mission.MaxDifficulty, 1.0f);
            MissionParameters parameters = default;
            parameters.Client = player.GetClient();
            parameters.Base = @base.Base;
            parameters.Faction = faction.Faction;
            parameters.Difficulty = mission.MinDifficulty + (high - mission.MinDifficulty) * GameRandom.NextSingle();
            if (create.RequiredCreator.Create(in parameters, ref create.Parameters) == MissionCreationResult.Created)
            {
                MissionVendorOfferDescription description = new();
                create.RequiredCreator.Describe(create.Parameters, description);
                if (description.MissionType == type)
                {
                    AddOffer(visit, player, create);
                    break;
                }
            }
            create.RequiredCreator.DestroyParameters();
            ((IReferenceCounted)create.RequiredCreator).Release();
        }
        MissionBoard.UnloadPendingSystems();
    }

    private const int ForcedMissionTries = 2000;

    public static void ClearOffers(BaseVisit visit)
    {
        foreach (MissionVendorOffer offer in visit.Offers)
        {
            Gameflow.MissionVendorOfferDestroy(ref offer.Handle);
            offer.Info.RequiredCreator.DestroyParameters();
            ((IReferenceCounted)offer.Info.RequiredCreator).Release();
        }
        visit.Offers.Clear();
    }

    private const int NpcMissionTries = 5;

    private static void GetFactions(BaseInfo @base, ContentPlayer player, WeightedVector<ReputationGroupId> factions)
    {
        foreach ((BaseFaction faction, float weight) in @base.Factions)
        {
            if (weight > 0.0f && faction.Missions.Count != 0)
            {
                factions.Add((faction.Faction, weight));
            }
        }

        factions.RemoveAll(faction =>
        {
            Attitude attitude = Factions.GetAttitude(faction.value, player.GetReputation());
            return attitude != Attitude.Friendly && attitude != Attitude.Neutral;
        });
    }

    private static BaseFaction GetFaction(BaseInfo @base, ReputationGroupId faction) =>
        @base.FindFaction(faction) ?? throw new System.InvalidOperationException("The base has no such faction.");

    private static MissionVendorEmptyReason PickMissions(List<MissionCreateInfo> missions, ContentPlayer player, BaseInfo @base, WeightedVector<ReputationGroupId> factions, int count)
    {
        MissionVendorEmptyReason reason = MissionVendorEmptyReason.HasOffers;

        missions.EnsureCapacity(count);
        if (factions.Count != 0)
        {
            uint tries = 20u < 2u * (uint)count ? 2u * (uint)count : 20u;

            MissionBoard.LoadPendingSystem(player.RequiredSystem.GetId());
            for (uint tried = 0; count != 0 && tried <= tries; ++tried)
            {
                ReputationGroupId faction = factions[factions.Pick()].value;
                WeightedVector<NpcMission> types = GetFaction(@base, faction).Missions;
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
                    if (reason == MissionVendorEmptyReason.HasOffers)
                    {
                        reason = MissionVendorEmptyReason.NoDifficulty;
                    }
                }
                else
                {
                    MissionCreationResult result = create.RequiredCreator.Create(in parameters, ref create.Parameters);
                    if (result == MissionCreationResult.NoZone)
                    {
                        reason = MissionVendorEmptyReason.NotCreated;
                    }
                    else if (result != MissionCreationResult.Created)
                    {
                        reason = MissionVendorEmptyReason.Failed;
                    }

                    if (result == MissionCreationResult.Created)
                    {
                        missions.Add(create);
                        count--;
                        continue;
                    }
                }

                create.RequiredCreator.DestroyParameters();
                ((IReferenceCounted)create.RequiredCreator).Release();
            }

            MissionBoard.UnloadPendingSystems();
        }

        return missions.Count == 0 ? reason : MissionVendorEmptyReason.HasOffers;
    }

    private static void AddOffer(BaseVisit visit, ContentPlayer player, MissionCreateInfo info)
    {
        MissionVendorOfferDescription description = new();
        info.RequiredCreator.Describe(info.Parameters, description);
        description.ResponseType = OfferResponseType.Vendor;
        description.OfferId = (uint)player.NextOfferId();

        MissionVendorOffer offer = new();
        offer.Handle = Gameflow.MissionVendorOfferCreate(description);
        offer.Id = description.OfferId;
        offer.Info.CopyFrom(info);
        visit.Offers.Add(offer);
    }
}
