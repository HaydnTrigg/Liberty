using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Bases;

public class NpcRecord : NpcCharacter
{
    public List<NpcMission> Missions = new();
    public List<BribeRecord> Bribes = new();
    public List<KnowRecord> Knows = new();
    public List<RumorRecord> Rumors = new();
    public List<RoomId> Rooms = new();

    public void MakeOffer(Offer offer, ContentPlayer player)
    {
        offer.Clear();

        WeightedVector<OfferType> choices = [];
        if (Missions.Count != 0)
        {
            choices.Add((OfferType.Mission, Offer.MissionOfferWeight));
        }

        float reputation = 0.0f;
        Reputations.GetReputation(player.GetReputation(), Affiliation, ref reputation);

        foreach (BribeRecord bribe in Bribes)
        {
            if (bribe.IsAvailable(player))
            {
                choices.Add((OfferType.Bribe, Offer.BribeOfferWeight));
                break;
            }
        }

        foreach (KnowRecord know in Knows)
        {
            if (know.IsAvailable(player, reputation))
            {
                choices.Add((OfferType.Knowledge, Offer.KnowledgeOfferWeight));
                break;
            }
        }

        uint bestRumorWeight = 0;
        foreach (RumorRecord rumor in Rumors)
        {
            uint weight = rumor.GetWeight(player, reputation);
            bestRumorWeight = bestRumorWeight < weight ? weight : bestRumorWeight;
        }
        if (bestRumorWeight != 0)
        {
            choices.Add((OfferType.Rumor, (float)bestRumorWeight));
        }

        if (choices.Count == 0)
        {
            return;
        }

        switch (choices[choices.Pick()].value)
        {
        case OfferType.Mission:
            {
                int missionIndex = GameRandom.ElementIndex(Missions);
                ArchetypeId ship = ArchetypeId.None;
                Player.GetShipId(player.GetClient(), ref ship);
                if (missionIndex == -1 || ship == ArchetypeId.None)
                {
                    break;
                }

                MissionCreateInfo info = new();
                if (VendorMissions.CreateNpcMission(Missions[missionIndex], player, player.RequiredBase.Base, Affiliation, info))
                {
                    offer.Content = new MissionOffer(info);
                }
                else
                {
                    info.RequiredCreator.DestroyParameters();
                    ((IReferenceCounted)info.RequiredCreator).Release();
                }
            }
            break;

        case OfferType.Bribe:
            {
                List<BribeRecord> candidates = Bribes.ConvertAll(record => record.Clone());
                int picked = GameRandom.ElementIndex(candidates);
                while (!candidates[picked].IsAvailable(player))
                {
                    candidates.RemoveAt(picked);
                    picked = GameRandom.ElementIndex(candidates);
                }
                BribeRecord bribe = candidates[picked];

                BribeOffer bribeOffer = new();
                bribeOffer.Reputation = Empathy.GetBribeReputation(player.GetReputation(), bribe.Faction, ReputationScale.Friendly);
                bribeOffer.Cost = (uint)FloatToInt(bribe.Cost * bribeOffer.Reputation * 10.0f);
                bribeOffer.Cost = TraderCargo.RoundPrice(bribeOffer.Cost);
                bribeOffer.Faction = bribe.Faction;
                bribeOffer.TextId = bribe.TextId;
                Empathy.GetResentfulGroups(bribeOffer.Faction, bribeOffer.ResentfulGroups, 3);
                offer.Content = bribeOffer;
            }
            break;

        case OfferType.Knowledge:
            {
                List<KnowRecord> candidates = Knows.ConvertAll(record => record.Clone());
                int picked = GameRandom.ElementIndex(candidates);
                while (!candidates[picked].IsAvailable(player, reputation))
                {
                    candidates.RemoveAt(picked);
                    picked = GameRandom.ElementIndex(candidates);
                }

                KnowRecord pickedKnow = candidates[picked];
                offer.Content = Knows.Find(record => record.Equal(pickedKnow));
            }
            break;

        case OfferType.Rumor:
            {
                WeightedVector<RumorRecord> candidates = [];
                foreach (RumorRecord rumor in Rumors)
                {
                    uint weight = rumor.GetWeight(player, reputation);
                    if (weight != 0)
                    {
                        candidates.Add((rumor, (float)weight));
                    }
                }

                offer.Content = candidates[candidates.Pick()].value;
            }
            break;

        default:
            break;
        }
    }

    public static void ReadNpc(ref IdString nickname, NpcRecord npc, IniFileReader ini, BaseId @base)
    {
        while (ini.ReadValue())
        {
            if (npc.ReadValue(ini, ref nickname))
            {
                continue;
            }

            if (ini.IsValue("misn"))
            {
                NpcMission mission = new();
                mission.SetType(ini.GetValueString(0));
                mission.MinDifficulty = Difficulty.Clamp(ini.GetValueFloat(1));
                mission.MaxDifficulty = Difficulty.Clamp(ini.GetValueFloat(2));
                npc.Missions.Add(mission);
            }
            else if (ini.IsValue("bribe"))
            {
                BribeRecord bribe = new();
                if (bribe.Read(ini))
                {
                    npc.Bribes.Add(bribe);
                }
            }
            else if (ini.IsValue("know"))
            {
                KnowRecord know = new();
                if (know.Read(ini))
                {
                    npc.Knows.Add(know);
                }
            }
            else if (ini.IsValue("rumor") || ini.IsValue("rumor_type2"))
            {
                RumorRecord rumor = new();
                if (rumor.Read(ini))
                {
                    npc.Rumors.Add(rumor);
                }
            }
            else if (ini.IsValue("room"))
            {
                npc.Rooms.Add(Gameflow.FindLocation(@base, ini.GetValueString()));
            }
        }
    }
}
