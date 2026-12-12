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
    public List<uint> Rooms = new();

    public void MakeOffer(Offer offer, ContentPlayer? player)
    {
        offer.Type = Offer.None;

        WeightedVector<int> choices = [];
        if (Missions.Count != 0)
        {
            choices.Add((Offer.MissionType, Offer.MissionOfferWeight));
        }

        float reputation = 0.0f;
        Reputations.GetReputation(player!.GetReputation(), Affiliation, ref reputation);

        foreach (BribeRecord bribe in Bribes)
        {
            if (bribe.IsAvailable(player))
            {
                choices.Add((Offer.BribeType, Offer.BribeOfferWeight));
                break;
            }
        }

        foreach (KnowRecord know in Knows)
        {
            if (know.IsAvailable(player, reputation))
            {
                choices.Add((Offer.Knowledge, Offer.KnowledgeOfferWeight));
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
            choices.Add((Offer.RumorType, (float)bestRumorWeight));
        }

        if (choices.Count == 0)
        {
            return;
        }

        switch (choices[choices.Pick()].value)
        {
        case Offer.MissionType:
            {
                int missionIndex = GameRandom.ElementIndex(Missions);
                uint ship = 0;
                Player.GetShipId(player.GetClient(), ref ship);
                if (missionIndex == -1 || ship == 0)
                {
                    break;
                }

                MissionCreateInfo info = new();
                if (VendorMissions.CreateNpcMission(Missions[missionIndex], player, player.GetBase()!.Base, Affiliation, info))
                {
                    offer.Type = Offer.MissionType;
                    offer.Mission = new MissionOffer(info);
                }
                else
                {
                    info.Creator!.DestroyParameters();
                    ((IReferenceCounted)info.Creator).Release();
                }
            }
            break;

        case Offer.BribeType:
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
                offer.Bribe = bribeOffer;
                offer.Type = Offer.BribeType;
            }
            break;

        case Offer.Knowledge:
            {
                List<KnowRecord> candidates = Knows.ConvertAll(record => record.Clone());
                int picked = GameRandom.ElementIndex(candidates);
                while (!candidates[picked].IsAvailable(player, reputation))
                {
                    candidates.RemoveAt(picked);
                    picked = GameRandom.ElementIndex(candidates);
                }

                KnowRecord pickedKnow = candidates[picked];
                offer.Know = Knows.Find(record => record.Equal(pickedKnow));
                offer.Type = Offer.Knowledge;
            }
            break;

        case Offer.RumorType:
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

                offer.Rumor = candidates[candidates.Pick()].value;
                offer.Type = Offer.RumorType;
            }
            break;

        default:
            break;
        }
    }

    public static void ReadNpc(ref IdString nickname, NpcRecord npc, IniFileReader ini, uint @base)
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
