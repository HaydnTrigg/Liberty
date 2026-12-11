
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.VendorMissions_cpp;

public static partial class Globals
{
    public static bool CreateNpcMission(NpcMission mission, MPlayer? player, uint @base, uint faction, MissionCreateInfo info)
    {
        info.name = mission.type;
        bool created = CreateMissionCreator(info);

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
        weighted_vector<uint> factions = [];
        GetVendorFactions(@base, player, factions);
        if (factions.Count == 0)
        {
            Pub.GF.ReportWhyMissionVendorEmpty(player!.get_client(), (MVEmptyReason)VENDOR_NO_FACTION);
            return;
        }

        List<MissionCreateInfo> missions = new();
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
            offer.info.mission!.destroy_parms();
            ((RefCounted)offer.info.mission).Release();
        }
        visit.offers.Clear();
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
        foreach ((BaseFaction faction, float weight) in @base!.factions)
        {
            if (weight > 0.0f && faction.missions.Count != 0)
            {
                factions.Add((faction.faction, weight));
            }
        }

        factions.RemoveAll(faction =>
        {
            Attitude attitude = GetAttitude(faction.value, player!.get_rep());
            return attitude != Attitude.Friendly && attitude != Attitude.Neutral;
        });
    }

    internal static int PickVendorMissions(List<MissionCreateInfo> missions, MPlayer? player, BaseInfo? @base, weighted_vector<uint> factions, int count)
    {
        int reason = VENDOR_HAS_OFFERS;

        missions.EnsureCapacity(count);
        if (factions.Count != 0)
        {
            uint tries = 20u < 2u * (uint)count ? 2u * (uint)count : 20u;

            LoadPendingSystem(player!.get_system()!.get_id());
            for (uint tried = 0; count != 0 && tried <= tries; ++tried)
            {
                uint faction = factions[factions.Pick()].value;
                weighted_vector<NpcMission> types = @base!.find_faction(faction)!.missions;
                int picked = types.Pick();
                if (picked == -1)
                {
                    continue;
                }
                NpcMission mission = types[picked].value;

                MissionCreateInfo create = new();
                create.name = mission.type;
                if (!CreateMissionCreator(create))
                {
                    continue;
                }

                MissionParams @params = default;
                @params.client = player.get_client();
                @params.@base = @base.@base;
                @params.faction = faction;
                @params.difficulty = GetMissionDifficulty(player, mission.min_difficulty, mission.max_difficulty);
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
                        missions.Add(create);
                        count--;
                        continue;
                    }
                }

                create.mission!.destroy_parms();
                ((RefCounted)create.mission).Release();
            }

            UnloadPendingSystems();
        }

        return missions.Count == 0 ? reason : VENDOR_HAS_OFFERS;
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
        visit!.offers.Add(offer);
    }
}
