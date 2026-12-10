
namespace Liberty.Game.Content;
using static Liberty.Game.Content.CharacterScripts_cpp;

public static partial class Globals
{
    public static void AddScript(CharacterBehaviorDescription desc, int segment, Character character, uint posture, int type)
    {
        AddScriptString(desc, GetGenericScript(segment, character.gender, posture, character.voice), type);
    }

    public static void StartCharacterScript(StdList<Character>.Iterator character)
    {
        if (character.Value.placement != -1)
        {
            character.Value.set_behavior(CreateCharacterScript(character.Value));
        }
    }
}

internal static partial class CharacterScripts_cpp
{
    internal static uint RandomPercent()
    {
        return (uint)(CRuntime.rand() * 101 / 0x8000);
    }

    internal static bool IsDealer(string? type)
    {
        return CRuntime.StrICmp("trader", type) == 0 || CRuntime.StrICmp("shipdealer", type) == 0 || CRuntime.StrICmp("equipment", type) == 0;
    }

    internal static bool IsBartender(string? type)
    {
        return CRuntime.StrICmp("bartender", type) == 0;
    }

    internal static void AddFirstMeetingScripts(CharacterBehaviorDescription desc, Character character, uint posture, string? type)
    {
        if (IsBartender(type))
        {
            AddScript(desc, SEGMENT_W01bB, character, posture, 0);
            AddScript(desc, SEGMENT_W03bB, character, posture, 0);
            AddScript(desc, SEGMENT_W04bP, character, posture, 0);

            bool news = RandomPercent() < 25;
            if (Pub.SinglePlayer() && news)
            {
                AddScript(desc, SEGMENT_D01aN, character, posture, 0);
                AddScript(desc, SEGMENT_D02aP, character, posture, 0);
                AddScript(desc, SEGMENT_D04bB, character, posture, 0);
                AddScript(desc, SEGMENT_D05aP, character, posture, 0);
            }
            else
            {
                AddScript(desc, SEGMENT_D01aN, character, posture, 0);
                AddScript(desc, SEGMENT_D02aPm, character, posture, 0);
            }

            if (RandomPercent() < 20)
            {
                AddScript(desc, SEGMENT_W02aF, character, posture, 0);
            }
        }
        else if (!IsDealer(type))
        {
            AddScript(desc, SEGMENT_W01cG, character, posture, 0);
            AddScript(desc, SEGMENT_W04cP, character, posture, 0);

            bool news = RandomPercent() < 25;
            if (Pub.SinglePlayer() && news)
            {
                AddScript(desc, SEGMENT_D01aN, character, posture, 0);
                AddScript(desc, SEGMENT_D02aP, character, posture, 0);
                AddScript(desc, SEGMENT_D04aG, character, posture, 0);
                AddScript(desc, SEGMENT_D05aP, character, posture, 0);
            }
            else
            {
                AddScript(desc, SEGMENT_D01aN, character, posture, 0);
                AddScript(desc, SEGMENT_D02aPm, character, posture, 0);
            }

            AddScript(desc, SEGMENT_D06aG, character, posture, 0);

            uint faction = FindPlayer(character.client).get_base().local_faction;
            if (faction == (uint)character.affiliation)
            {
                AddScript(desc, SEGMENT_D07aG, character, posture, 0);
            }
            else
            {
                AddScript(desc, SEGMENT_D07bG, character, posture, 0);
            }
        }
    }

    internal static void AddApproachScripts(CharacterBehaviorDescription desc, Character character, uint posture)
    {
        AddScript(desc, SEGMENT_A01aG, character, posture, 0);
        AddScript(desc, SEGMENT_A02dG, character, posture, 0);
    }

    internal static void AddHostileScripts(CharacterBehaviorDescription desc, Character character, uint posture, int meetings)
    {
        if (meetings == 0)
        {
            AddScript(desc, SEGMENT_A01aG, character, posture, 0);
        }
        AddScript(desc, SEGMENT_A02cG, character, posture, 0);
        if (meetings != 0)
        {
            AddScript(desc, SEGMENT_A03aG, character, posture, 0);
            AddScript(desc, SEGMENT_A04aG, character, posture, 0);
        }
    }

    internal static void AddRepeatScripts(CharacterBehaviorDescription desc, Character character, uint posture, int meetings)
    {
        if (character.talk_count != 0)
        {
            AddScript(desc, Pub.SinglePlayer() ? SEGMENT_D01fG : SEGMENT_D01fGm, character, posture, 0);
            AddScript(desc, SEGMENT_D02dP, character, posture, 0);
        }
        else if (!Pub.SinglePlayer())
        {
            AddScript(desc, SEGMENT_D01kGm, character, posture, 0);
            AddScript(desc, SEGMENT_D05bP, character, posture, 0);
        }
        else if (meetings > 1)
        {
            AddScript(desc, SEGMENT_D01kG, character, posture, 0);
            AddScript(desc, SEGMENT_D05bP, character, posture, 0);
        }
        else
        {
            AddScript(desc, SEGMENT_D01hG, character, posture, 0);
            AddScript(desc, SEGMENT_D02eP, character, posture, 0);
            AddScript(desc, SEGMENT_D03aN, character, posture, 0);
            AddScript(desc, SEGMENT_D05bP, character, posture, 0);
        }
    }

    internal static bool AddMeetingScripts(CharacterBehaviorDescription desc, Character character, uint posture, int meetings)
    {
        string? type = character.fixture;
        if (IsDealer(type))
        {
            return true;
        }

        if (IsBartender(type))
        {
            AddRepeatScripts(desc, character, posture, meetings);
            return true;
        }

        MPlayer? player = FindPlayer(character.client);
        int state = 0;
        if (!player.get_vnpc_state(player.get_base().@base, in character.nickname, ref state))
        {
            state = 0;
        }

        if (state == 0)
        {
            AddRepeatScripts(desc, character, posture, meetings);
        }
        else if (state == 1)
        {
            AddScript(desc, SEGMENT_D01dG, character, posture, 0);
            return false;
        }
        else if (Pub.SinglePlayer())
        {
            if (state == 2)
            {
                AddScript(desc, SEGMENT_D01cG, character, posture, 0);
                AddScript(desc, SEGMENT_D05bP, character, posture, 0);
            }
            else
            {
                AddScript(desc, SEGMENT_D01bG, character, posture, 0);
                AddScript(desc, SEGMENT_D02bP, character, posture, 0);
            }
        }
        return true;
    }

    internal static void DescribeBribe(FmtStr text, BribeOffer? bribe)
    {
        text.begin_mad_lib((uint)bribe.text);
        text.append_rep_group(bribe.faction);
        text.append_int(bribe.cost);
        for (uint i = 0; i < 3 && bribe.faction_names[i] != unchecked((uint)-1); i++)
        {
            text.append_rep_group(bribe.faction_names[i]);
        }
        text.end_mad_lib();
    }

    internal static void DescribeKnowledge(CharacterBehaviorDescription desc, KnowRecord? know)
    {
        desc.text2.begin_mad_lib(0x3EFE);
        desc.text2.append_string(know.knowledge);
        desc.text2.end_mad_lib();

        desc.text1.begin_mad_lib((uint)(CRuntime.rand() / 0x8000 + 0x3EFD));
        desc.text1.append_string((uint)know.text);
        desc.text1.append_int(know.cost);
        desc.text1.end_mad_lib();
    }

    internal static void AddBribeScripts(Character character, CharacterBehaviorDescription desc, uint posture)
    {
        AddScript(desc, SEGMENT_F01fG, character, posture, 0);
        AddScript(desc, SEGMENT_F02aP, character, posture, 0);
        AddScript(desc, SEGMENT_C01aR, character, posture, 1);
        AddScript(desc, SEGMENT_F07aP, character, posture, 2);
        AddScript(desc, SEGMENT_F07cP, character, posture, 3);

        BribeOffer? bribe = character.offer.bribe;
        int cash = 0;
        Pub.Player.InspectCash(character.client, ref cash);
        bool poor = (uint)cash < bribe.cost;
        AddScript(desc, poor ? SEGMENT_F08dR : SEGMENT_F10aR, character, posture, 2);
        AddScript(desc, Pub.SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
        DescribeBribe(desc.text1, bribe);
    }

    internal static void AddKnowledgeScripts(Character character, CharacterBehaviorDescription desc, uint posture)
    {
        AddScript(desc, IsBartender(character.fixture) ? SEGMENT_F01bB : SEGMENT_F01eG, character, posture, 0);
        AddScript(desc, SEGMENT_F02aP, character, posture, 0);

        KnowRecord? know = character.offer.know;
        switch (know.level)
        {
            case 0:
            case 1:
                AddScript(desc, SEGMENT_F03aR, character, posture, 0);
                break;
            case 2:
                AddScript(desc, SEGMENT_F03bR, character, posture, 0);
                break;
            case 3:
                AddScript(desc, SEGMENT_F03cR, character, posture, 0);
                break;
        }
        AddScript(desc, SEGMENT_C01aR, character, posture, 1);

        int cash = 0;
        Pub.Player.InspectCash(character.client, ref cash);
        if ((uint)cash < know.cost)
        {
            AddScript(desc, SEGMENT_F08dR, character, posture, 2);
        }
        else
        {
            AddScript(desc, SEGMENT_C01aR, character, posture, 4);
            AddScript(desc, SEGMENT_F09bP, character, posture, 2);
            AddScript(desc, SEGMENT_F10aR, character, posture, 2);
        }
        AddScript(desc, SEGMENT_F07bP, character, posture, 3);
        AddScript(desc, Pub.SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
        DescribeKnowledge(desc, know);
    }

    internal static void AddRumorScripts(Character character, CharacterBehaviorDescription desc, uint posture)
    {
        AddScript(desc, IsBartender(character.fixture) ? SEGMENT_F01aB : SEGMENT_F01dG, character, posture, 0);
        AddScript(desc, SEGMENT_F02aP, character, posture, 0);
        AddScript(desc, SEGMENT_F08bR, character, posture, 0);
        AddScript(desc, SEGMENT_C01aR, character, posture, 1);
        AddScript(desc, SEGMENT_F09bP, character, posture, 0);
        AddScript(desc, SEGMENT_F10aR, character, posture, 0);

        RumorRecord? rumor = character.offer.rumor;
        desc.text2.begin_mad_lib(rumor.texts[0]);
        for (int text = 1; text < rumor.texts.Length && rumor.texts[text] != 0; text++)
        {
            desc.text2.append_string(rumor.texts[text]);
        }
        desc.text2.end_mad_lib();
    }

    internal static void AddOfferScripts(Character character, CharacterBehaviorDescription desc, uint posture, MPlayer? player, bool met, int offer)
    {
        switch (offer)
        {
            case Offer.MISSION:
                AddMissionScripts(character, desc, posture, player);
                break;

            case Offer.BRIBE:
                AddBribeScripts(character, desc, posture);
                desc.offerType = 1;
                break;

            case Offer.KNOWLEDGE:
                AddKnowledgeScripts(character, desc, posture);
                desc.offerType = 4;
                break;

            case Offer.RUMOR:
                AddRumorScripts(character, desc, posture);
                desc.offerType = 2;
                break;

            default:
            {
                string? type = character.fixture;
                if (IsBartender(type))
                {
                    AddScript(desc, SEGMENT_A02eB, character, posture, 0);
                }
                else if (!IsDealer(type))
                {
                    if (!met)
                    {
                        AddScript(desc, SEGMENT_A01aG, character, posture, 0);
                    }
                    AddScript(desc, SEGMENT_A02aG, character, posture, 0);
                }
                break;
            }
        }
    }

    internal static uint CreateBehavior(CharacterBehaviorDescription desc)
    {
        if (desc.numStrings == 0)
        {
            return unchecked((uint)-1);
        }
        return Pub.GF.CharacterBehaviorCreate(desc);
    }

    internal static uint CreateCharacterScript(Character character)
    {
        string? type = character.fixture;

        CharacterBehaviorDescription desc = new();
        desc.location = character.location;
        desc.autoplay = false;
        desc.skippable = true;
        desc.bindCharacter = true;
        desc.placeEntities = false;
        desc.numCharacters = 0;
        desc.relocateLocation = 0;
        desc.startRoom = 0;
        desc.offerType = IsDealer(type) ? 2 : 0;
        desc.user = character.handle;
        desc.responseType = 1;
        desc.client = character.client;

        MPlayer? player = FindPlayer(character.client);

        uint posture = 0;
        Pub.GF.GetCharacterPlacementPosture(character.location, character.placement, ref posture);

        int meetings = player.get_meeting_count(player.get_base().@base, character.nickname.id);

        float reputation = 0;
        Pub.Reputation.GetReputation(player.get_rep(), (uint)character.affiliation, ref reputation);
        bool friendly = reputation >= 0.0f;
        int offer = character.offer.type;

        if (meetings == 0)
        {
            AddFirstMeetingScripts(desc, character, posture, type);
        }

        bool silent = false;
        if (friendly)
        {
            if (meetings != 0)
            {
                silent = !AddMeetingScripts(desc, character, posture, meetings);
            }
            else if (offer != Offer.NONE && RandomPercent() < 20 && !IsDealer(type) && !IsBartender(type))
            {
                AddApproachScripts(desc, character, posture);
            }
            if (!silent)
            {
                AddOfferScripts(character, desc, posture, player, meetings != 0, offer);
            }
        }
        else if (!IsDealer(type) && !IsBartender(type))
        {
            AddHostileScripts(desc, character, posture, meetings);
        }
        else
        {
            if (meetings != 0)
            {
                silent = !AddMeetingScripts(desc, character, posture, meetings);
            }
            if (!silent)
            {
                AddOfferScripts(character, desc, posture, player, meetings != 0, offer);
            }
        }

        return CreateBehavior(desc);
    }
}
