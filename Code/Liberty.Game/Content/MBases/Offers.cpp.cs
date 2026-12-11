
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Offers_cpp;

public static partial class Globals
{
    public static void ReadNpc(ref ID_String nickname, NpcRecord npc, INI_Reader ini, uint @base)
    {
        while (ini.read_value())
        {
            if (npc.read_value(ini, ref nickname))
            {
                continue;
            }

            if (ini.is_value("misn"))
            {
                NpcMission mission = new();
                mission.set_type(ini.get_value_string(0));
                mission.min_difficulty = ClampDifficulty(ini.get_value_float(1));
                mission.max_difficulty = ClampDifficulty(ini.get_value_float(2));
                npc.missions.Add(mission);
            }
            else if (ini.is_value("bribe"))
            {
                BribeRecord bribe = new();
                if (bribe.read(ini))
                {
                    npc.bribes.Add(bribe);
                }
            }
            else if (ini.is_value("know"))
            {
                KnowRecord know = new();
                if (know.read(ini))
                {
                    npc.knows.Add(know);
                }
            }
            else if (ini.is_value("rumor") || ini.is_value("rumor_type2"))
            {
                RumorRecord rumor = new();
                if (rumor.read(ini))
                {
                    npc.rumors.Add(rumor);
                }
            }
            else if (ini.is_value("room"))
            {
                npc.rooms.Add(Pub.GF.FindLocation(@base, ini.get_value_string()));
            }
        }
    }
}

public partial class NpcRecord
{
    public void make_offer(Offer offer, MPlayer? player)
    {
        offer.type = Offer.NONE;

        weighted_vector<int> choices = [];
        if (missions.Count != 0)
        {
            choices.Add((Offer.MISSION, MISSION_OFFER_WEIGHT));
        }

        float reputation = 0.0f;
        Pub.Reputation.GetReputation(player!.get_rep(), affiliation, ref reputation);

        foreach (BribeRecord bribe in bribes)
        {
            if (bribe.is_available(player))
            {
                choices.Add((Offer.BRIBE, BRIBE_OFFER_WEIGHT));
                break;
            }
        }

        foreach (KnowRecord know in knows)
        {
            if (know.is_available(player, reputation))
            {
                choices.Add((Offer.KNOWLEDGE, KNOWLEDGE_OFFER_WEIGHT));
                break;
            }
        }

        uint best = 0;
        foreach (RumorRecord rumor in rumors)
        {
            uint weight = rumor.get_weight(player, reputation);
            best = best < weight ? weight : best;
        }
        if (best != 0)
        {
            choices.Add((Offer.RUMOR, (float)best));
        }

        if (choices.Count == 0)
        {
            return;
        }

        switch (choices[choices.Pick()].value)
        {
        case Offer.MISSION:
            {
                int mission = RandomElementIndex(missions);
                uint ship = 0;
                Pub.Player.GetShipID(player.get_client(), ref ship);
                if (mission == -1 || ship == 0)
                {
                    break;
                }

                MissionCreateInfo info = new();
                if (CreateNpcMission(missions[mission], player, player.get_base()!.@base, affiliation, info))
                {
                    offer.type = Offer.MISSION;
                    offer.mission = new MissionOffer(info);
                }
                else
                {
                    info.mission!.destroy_parms();
                    ((RefCounted)info.mission).Release();
                }
            }
            break;

        case Offer.BRIBE:
            {
                List<BribeRecord> candidates = bribes.ConvertAll(record => record.Clone());
                int picked = RandomElementIndex(candidates);
                while (!candidates[picked].is_available(player))
                {
                    candidates.RemoveAt(picked);
                    picked = RandomElementIndex(candidates);
                }
                BribeRecord bribe = candidates[picked];

                BribeOffer bribe_offer = new();
                bribe_offer.reputation = GetBribeReputation(player.get_rep(), bribe.faction, REP_FRIENDLY);
                bribe_offer.cost = (uint)FloatToInt(bribe.cost * bribe_offer.reputation * 10.0f);
                bribe_offer.cost = RoundPrice(bribe_offer.cost);
                bribe_offer.faction = bribe.faction;
                bribe_offer.text = bribe.text;
                GetFactionNames(bribe_offer.faction, bribe_offer.faction_names, 3);
                offer.bribe = bribe_offer;
                offer.type = Offer.BRIBE;
            }
            break;

        case Offer.KNOWLEDGE:
            {
                List<KnowRecord> candidates = knows.ConvertAll(record => record.Clone());
                int picked = RandomElementIndex(candidates);
                while (!candidates[picked].is_available(player, reputation))
                {
                    candidates.RemoveAt(picked);
                    picked = RandomElementIndex(candidates);
                }

                KnowRecord found = candidates[picked];
                offer.know = knows.Find(record => record.Equal(found));
                offer.type = Offer.KNOWLEDGE;
            }
            break;

        case Offer.RUMOR:
            {
                weighted_vector<RumorRecord> candidates = [];
                foreach (RumorRecord rumor in rumors)
                {
                    uint weight = rumor.get_weight(player, reputation);
                    if (weight != 0)
                    {
                        candidates.Add((rumor, (float)weight));
                    }
                }

                offer.rumor = candidates[candidates.Pick()].value;
                offer.type = Offer.RUMOR;
            }
            break;

        default:
            break;
        }
    }
}

public partial class MissionOffer
{
    public MissionOffer(MissionCreateInfo info)
    {
        CopyFrom(info);
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();
}

public partial class Offer
{
    public void clear()
    {
        if ((type == MISSION || type == BRIBE) && @object != null)
        {
            ((RefCounted)@object).Release();
        }
        @object = null;
        type = NONE;
    }

    public uint get_rumor_text()
    {
        return rumor!.texts[0];
    }

    public bool accept(MPlayer? player, Character? character)
    {
        bool accepted = true;

        switch (type)
        {
        case BRIBE:
            {
                int cash = 0;
                Pub.Player.InspectCash(player!.get_client(), ref cash);
                if ((uint)cash >= bribe!.cost)
                {
                    Pub.Player.AdjustCash(player.get_client(), -(int)bribe.cost);
                    ApplyBribe(player.get_rep(), bribe.reputation, bribe.faction, true);
                    NotifyBribe(player);
                }
                else
                {
                    accepted = false;
                }
            }
            break;

        case MISSION:
            {
                if (player!.get_group_mission() != 0)
                {
                    accepted = false;
                }
                else
                {
                    MissionCreateInfo info = mission!;
                    uint controller = Pub.Controller.Create("content.dll", info.name, info.parms,
                        (Pub.Controller.PRIORITY)1);
                    player.start_mission(controller, player.get_base()!.@base, in character!.nickname, false, 0);

                    MissionResponseMessage message = new();
                    message.id = controller;
                    message.type = 0;
                    message.accepted = true;
                    message.client = player.get_client();
                    Pub.Controller._SendMessage(controller, (int)CONTROLLER_MSG_MISSION_RESPONSE, message);
                }
            }
            break;

        case KNOWLEDGE:
            {
                int cash = 0;
                Pub.Player.InspectCash(player!.get_client(), ref cash);
                if ((uint)cash >= know!.cost)
                {
                    Pub.Player.AdjustCash(player.get_client(), -(int)know.cost);
                    player.learn(know.knowledge);
                }
                else
                {
                    accepted = false;
                }
            }
            break;
        }

        return accepted;
    }
}

internal static partial class Offers_cpp
{
    internal const float MISSION_OFFER_WEIGHT = 30.0f;
    internal const float BRIBE_OFFER_WEIGHT = 20.0f;
    internal const float KNOWLEDGE_OFFER_WEIGHT = 15.0f;
}
