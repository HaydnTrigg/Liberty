
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Offers_cpp;

public static partial class Globals
{
    public static bool ReadNpc(ref ID_String nickname, NpcRecord npc, INI_Reader ini, uint @base)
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
                npc.missions.push_back(mission);
            }
            else if (ini.is_value("bribe"))
            {
                BribeRecord bribe = new();
                if (bribe.read(ini))
                {
                    npc.bribes.push_back(bribe);
                }
            }
            else if (ini.is_value("know"))
            {
                KnowRecord know = new();
                if (know.read(ini))
                {
                    npc.knows.push_back(know);
                }
            }
            else if (ini.is_value("rumor") || ini.is_value("rumor_type2"))
            {
                RumorRecord rumor = new();
                if (rumor.read(ini))
                {
                    npc.rumors.push_back(rumor);
                }
            }
            else if (ini.is_value("room"))
            {
                npc.rooms.push_back(Pub.GF.FindLocation(@base, ini.get_value_string()));
            }
        }

        return !nickname.IsEmpty() && npc.is_valid();
    }
}

public partial class NpcRecord
{
    public void make_offer(Offer offer, MPlayer? player)
    {
        offer.type = Offer.NONE;

        weighted_vector<int> choices = new();
        choices.reserve(5);
        if (AreMissionOffersOn() && !missions.empty())
        {
            choices.push_back(new StdPair<int, float>(Offer.MISSION, MISSION_OFFER_WEIGHT));
        }

        float reputation = 0.0f;
        Pub.Reputation.GetReputation(player!.get_rep(), affiliation, ref reputation);

        foreach (BribeRecord bribe in bribes)
        {
            if (bribe.is_available(player))
            {
                choices.push_back(new StdPair<int, float>(Offer.BRIBE, BRIBE_OFFER_WEIGHT));
                break;
            }
        }

        foreach (KnowRecord know in knows)
        {
            if (know.is_available(player, reputation))
            {
                choices.push_back(new StdPair<int, float>(Offer.KNOWLEDGE, KNOWLEDGE_OFFER_WEIGHT));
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
            choices.push_back(new StdPair<int, float>(Offer.RUMOR, (float)best));
        }

        if (choices.empty())
        {
            return;
        }

        switch (choices.Pick().Value.first)
        {
        case Offer.MISSION:
            {
                StdVector<NpcMission>.Iterator mission = RandomElement(ref missions);
                uint ship = 0;
                Pub.Player.GetShipID(player.get_client(), ref ship);
                if (mission == missions.end() || ship == 0)
                {
                    break;
                }

                MissionCreateInfo info = new();
                if (CreateNpcMission(mission.Value, player, player.get_base()!.@base, affiliation, info))
                {
                    offer.type = Offer.MISSION;
                    offer.mission = new MissionOffer(info);
                }
                else
                {
                    info.mission!.destroy_parms(info.parms);
                    ((IRefCounted)info.mission).Release();
                }
            }
            break;

        case Offer.BRIBE:
            {
                StdVector<BribeRecord> candidates = bribes.CloneDeep();
                StdVector<BribeRecord>.Iterator bribe = RandomElement(ref candidates);
                while (!bribe.Value.is_available(player))
                {
                    candidates.erase(bribe);
                    bribe = RandomElement(ref candidates);
                }

                BribeOffer bribe_offer = new();
                bribe_offer.reputation = GetBribeReputation(player.get_rep(), bribe.Value.faction, REP_FRIENDLY);
                bribe_offer.cost = (uint)FloatToInt(bribe.Value.cost * bribe_offer.reputation * 10.0f);
                bribe_offer.cost = RoundPrice(bribe_offer.cost);
                bribe_offer.faction = bribe.Value.faction;
                bribe_offer.text = bribe.Value.text;
                GetFactionNames(bribe_offer.faction, bribe_offer.faction_names, 3);
                offer.bribe = bribe_offer;
                offer.type = Offer.BRIBE;
            }
            break;

        case Offer.KNOWLEDGE:
            {
                StdVector<KnowRecord> candidates = knows.CloneDeep();
                StdVector<KnowRecord>.Iterator know = RandomElement(ref candidates);
                while (!know.Value.is_available(player, reputation))
                {
                    candidates.erase(know);
                    know = RandomElement(ref candidates);
                }

                KnowRecord found = know.Value;
                offer.know = Std.find_if(knows.begin(), knows.end(), record => record.Equal(found)).Value;
                offer.type = Offer.KNOWLEDGE;
            }
            break;

        case Offer.RUMOR:
            {
                weighted_vector<RumorRecord> candidates = new();
                candidates.reserve(rumors.size());
                foreach (RumorRecord rumor in rumors)
                {
                    uint weight = rumor.get_weight(player, reputation);
                    if (weight != 0)
                    {
                        candidates.push_back(new StdPair<RumorRecord, float>(rumor, (float)weight));
                    }
                }

                offer.rumor = candidates.Pick().Value.first;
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
            ((IRefCounted)@object).Release();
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
