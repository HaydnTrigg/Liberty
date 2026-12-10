
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VendorMissions_cpp;

public static partial class Globals
{
    public static bool CreateNpcMission(NpcMission mission, MPlayer? player, uint @base, uint faction, MissionCreateInfo info)
    {
        info.name = mission.type;
        bool created = CreateMissionCreator(mission.type, info);

        MissionParams @params = default;
        @params.client = player!.get_client();
        @params.@base = @base;
        @params.faction = faction;

        int result = 0;
        for (int i = 0; i < NPC_MISSION_TRIES; i++)
        {
            @params.difficulty = GetMissionDifficulty(player, mission.min_difficulty, mission.max_difficulty);
            if (@params.difficulty == DIFFICULTY_MIN)
            {
                return false;
            }

            result = info.mission!.create(in @params, ref info.parms);
            if (result == 0 || result == 1 || result == 3)
            {
                break;
            }
        }

        return created && result == 0;
    }

    public static void LoadVendorOffers(BaseInfo? @base, BaseVisit? visit, MPlayer? player)
    {
        weighted_vector<uint> factions = new();
        GetVendorFactions(@base, player, factions);
        if (factions.empty())
        {
            Pub.GF.ReportWhyMissionVendorEmpty(player!.get_client(), (MVEmptyReason)VENDOR_NO_FACTION);
            return;
        }

        StdVector<MissionCreateInfo> missions = new(() => new MissionCreateInfo());
        int count = (int)RandomRange(@base!.offers.min_offers, @base.offers.max_offers);
        int reason = PickVendorMissions(missions, player, @base, factions, count);
        Pub.GF.ReportWhyMissionVendorEmpty(player!.get_client(), (MVEmptyReason)reason);

        foreach (MissionCreateInfo mission in missions)
        {
            AddVendorOffer(visit, player, mission);
        }
    }

    public static void ClearVendorOffers(BaseVisit? visit)
    {
        foreach (MissionVendorOffer offer in visit!.offers)
        {
            Pub.GF.MissionVendorOfferDestroy(ref offer.handle);
            offer.info.mission!.destroy_parms(offer.info.parms);
            ((IRefCounted)offer.info.mission).Release();
        }
        visit.offers.clear();
    }
}

internal static partial class VendorMissions_cpp
{
    internal const int VENDOR_HAS_OFFERS = 0;
    internal const int VENDOR_NO_FACTION = 1;
    internal const int VENDOR_NO_DIFFICULTY = 2;
    internal const int VENDOR_NOT_CREATED = 3;
    internal const int VENDOR_FAILED = 4;
    internal const int NPC_MISSION_TRIES = 5;

    internal static void GetVendorFactions(BaseInfo? @base, MPlayer? player, weighted_vector<uint> factions)
    {
        factions.reserve(@base!.factions.size());
        foreach (ref StdPair<BaseFaction, float> faction in @base.factions)
        {
            if (faction.second > 0.0f && !faction.first.missions.empty())
            {
                factions.push_back(new StdPair<uint, float>(faction.first.faction, faction.second));
            }
        }

        for (StdVector<StdPair<uint, float>>.Iterator faction = factions.begin(); faction != factions.end();)
        {
            int attitude = GetAttitude(faction.Value.first, player!.get_rep());
            if (attitude == ATTITUDE_FLAG_FRIENDLY || attitude == ATTITUDE_FLAG_NEUTRAL)
            {
                ++faction;
            }
            else
            {
                faction = factions.erase(faction);
            }
        }
    }

    internal static int PickVendorMissions(StdVector<MissionCreateInfo> missions, MPlayer? player, BaseInfo? @base, weighted_vector<uint> factions, int count)
    {
        int reason = VENDOR_HAS_OFFERS;

        missions.reserve(count);
        if (!factions.empty())
        {
            uint tries = 20u < 2u * (uint)count ? 2u * (uint)count : 20u;

            LoadPendingSystem(player!.get_system()!.get_id());
            for (uint tried = 0; count != 0 && tried <= tries; ++tried)
            {
                StdVector<StdPair<uint, float>>.Iterator faction = factions.Pick();
                weighted_vector<NpcMission> types = @base!.find_faction(faction.Value.first)!.missions;
                StdVector<StdPair<NpcMission, float>>.Iterator mission = types.Pick();
                if (mission == types.end())
                {
                    continue;
                }

                MissionCreateInfo create = new();
                create.name = mission.Value.first.type;
                if (!CreateMissionCreator(create.name, create))
                {
                    continue;
                }

                MissionParams @params = default;
                @params.client = player.get_client();
                @params.@base = @base.@base;
                @params.faction = faction.Value.first;
                @params.difficulty = GetMissionDifficulty(player, mission.Value.first.min_difficulty, mission.Value.first.max_difficulty);
                if (@params.difficulty == DIFFICULTY_MIN)
                {
                    if (reason == VENDOR_HAS_OFFERS)
                    {
                        reason = VENDOR_NO_DIFFICULTY;
                    }
                }
                else
                {
                    int result = create.mission!.create(in @params, ref create.parms);
                    if (result == 3)
                    {
                        reason = VENDOR_NOT_CREATED;
                    }
                    else if (result != 0)
                    {
                        reason = VENDOR_FAILED;
                    }

                    if (result == 0)
                    {
                        missions.push_back(create);
                        count--;
                        continue;
                    }
                }

                create.mission!.destroy_parms(create.parms);
                ((IRefCounted)create.mission).Release();
            }

            UnloadPendingSystems();
        }

        return missions.empty() ? reason : VENDOR_HAS_OFFERS;
    }

    internal static void AddVendorOffer(BaseVisit? visit, MPlayer? player, MissionCreateInfo info)
    {
        MissionVendorOfferDescription description = new();
        info.mission!.describe(info.parms, description);
        description.responseType = 2;
        description.offerID = (uint)player!.next_offer_id();

        MissionVendorOffer offer = new();
        offer.handle = Pub.GF.MissionVendorOfferCreate(description);
        offer.id = description.offerID;
        offer.info.CopyFrom(info);
        visit!.offers.push_back(offer);
    }
}
