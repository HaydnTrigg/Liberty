using System;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content;

public static class CharacterScripts
{
    public static void AddScriptString(CharacterBehaviorDescription behavior, string? script, int type)
    {
        if (script != null && script.Length != 0)
        {
            behavior.AddString(script, type);
        }
    }

    public static void AddScript(CharacterBehaviorDescription behavior, int segment, Character character, uint posture, int type)
    {
        AddScriptString(behavior, GenericScripts.Get(segment, character.Gender, posture, character.Voice), type);
    }

    public static void StartCharacterScript(Character? character)
    {
        if (character.Placement != -1)
        {
            character.SetBehavior(CreateCharacterScript(character));
        }
    }

    private static uint RandomPercent()
    {
        return (uint)GameRandom.Next(101);
    }

    private static bool IsDealer(string? fixtureType)
    {
        return string.Equals("trader", fixtureType, StringComparison.OrdinalIgnoreCase) || string.Equals("shipdealer", fixtureType, StringComparison.OrdinalIgnoreCase) ||
            string.Equals("equipment", fixtureType, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBartender(string? fixtureType)
    {
        return string.Equals("bartender", fixtureType, StringComparison.OrdinalIgnoreCase);
    }

    private static void AddFirstMeetingScripts(CharacterBehaviorDescription behavior, Character character, uint posture, string? fixtureType)
    {
        if (IsBartender(fixtureType))
        {
            AddScript(behavior, ScriptSegment.W01bB, character, posture, 0);
            AddScript(behavior, ScriptSegment.W03bB, character, posture, 0);
            AddScript(behavior, ScriptSegment.W04bP, character, posture, 0);

            bool news = RandomPercent() < 25;
            if (GameApi.SinglePlayer() && news)
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture, 0);
                AddScript(behavior, ScriptSegment.D02aP, character, posture, 0);
                AddScript(behavior, ScriptSegment.D04bB, character, posture, 0);
                AddScript(behavior, ScriptSegment.D05aP, character, posture, 0);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture, 0);
                AddScript(behavior, ScriptSegment.D02aPm, character, posture, 0);
            }

            if (RandomPercent() < 20)
            {
                AddScript(behavior, ScriptSegment.W02aF, character, posture, 0);
            }
        }
        else if (!IsDealer(fixtureType))
        {
            AddScript(behavior, ScriptSegment.W01cG, character, posture, 0);
            AddScript(behavior, ScriptSegment.W04cP, character, posture, 0);

            bool news = RandomPercent() < 25;
            if (GameApi.SinglePlayer() && news)
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture, 0);
                AddScript(behavior, ScriptSegment.D02aP, character, posture, 0);
                AddScript(behavior, ScriptSegment.D04aG, character, posture, 0);
                AddScript(behavior, ScriptSegment.D05aP, character, posture, 0);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture, 0);
                AddScript(behavior, ScriptSegment.D02aPm, character, posture, 0);
            }

            AddScript(behavior, ScriptSegment.D06aG, character, posture, 0);

            uint faction = ContentPlayer.Find(character.Client).GetBase().LocalFaction;
            if (faction == (uint)character.Affiliation)
            {
                AddScript(behavior, ScriptSegment.D07aG, character, posture, 0);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D07bG, character, posture, 0);
            }
        }
    }

    private static void AddApproachScripts(CharacterBehaviorDescription behavior, Character character, uint posture)
    {
        AddScript(behavior, ScriptSegment.A01aG, character, posture, 0);
        AddScript(behavior, ScriptSegment.A02dG, character, posture, 0);
    }

    private static void AddHostileScripts(CharacterBehaviorDescription behavior, Character character, uint posture, int meetings)
    {
        if (meetings == 0)
        {
            AddScript(behavior, ScriptSegment.A01aG, character, posture, 0);
        }
        AddScript(behavior, ScriptSegment.A02cG, character, posture, 0);
        if (meetings != 0)
        {
            AddScript(behavior, ScriptSegment.A03aG, character, posture, 0);
            AddScript(behavior, ScriptSegment.A04aG, character, posture, 0);
        }
    }

    private static void AddRepeatScripts(CharacterBehaviorDescription behavior, Character character, uint posture, int meetings)
    {
        if (character.TalkCount != 0)
        {
            AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.D01fG : ScriptSegment.D01fGm, character, posture, 0);
            AddScript(behavior, ScriptSegment.D02dP, character, posture, 0);
        }
        else if (!GameApi.SinglePlayer())
        {
            AddScript(behavior, ScriptSegment.D01kGm, character, posture, 0);
            AddScript(behavior, ScriptSegment.D05bP, character, posture, 0);
        }
        else if (meetings > 1)
        {
            AddScript(behavior, ScriptSegment.D01kG, character, posture, 0);
            AddScript(behavior, ScriptSegment.D05bP, character, posture, 0);
        }
        else
        {
            AddScript(behavior, ScriptSegment.D01hG, character, posture, 0);
            AddScript(behavior, ScriptSegment.D02eP, character, posture, 0);
            AddScript(behavior, ScriptSegment.D03aN, character, posture, 0);
            AddScript(behavior, ScriptSegment.D05bP, character, posture, 0);
        }
    }

    private static bool AddMeetingScripts(CharacterBehaviorDescription behavior, Character character, uint posture, int meetings)
    {
        string? fixtureType = character.Fixture;
        if (IsDealer(fixtureType))
        {
            return true;
        }

        if (IsBartender(fixtureType))
        {
            AddRepeatScripts(behavior, character, posture, meetings);
            return true;
        }

        ContentPlayer? player = ContentPlayer.Find(character.Client);
        int missionState = 0;
        if (!player.GetVnpcState(player.GetBase().Base, in character.Nickname, ref missionState))
        {
            missionState = 0;
        }

        if (missionState == 0)
        {
            AddRepeatScripts(behavior, character, posture, meetings);
        }
        else if (missionState == 1)
        {
            AddScript(behavior, ScriptSegment.D01dG, character, posture, 0);
            return false;
        }
        else if (GameApi.SinglePlayer())
        {
            if (missionState == 2)
            {
                AddScript(behavior, ScriptSegment.D01cG, character, posture, 0);
                AddScript(behavior, ScriptSegment.D05bP, character, posture, 0);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01bG, character, posture, 0);
                AddScript(behavior, ScriptSegment.D02bP, character, posture, 0);
            }
        }
        return true;
    }

    private static void DescribeBribe(FormattedText text, BribeOffer? bribe)
    {
        text.BeginMadLib((uint)bribe.TextId);
        text.AppendReputationGroup(bribe.Faction);
        text.AppendInt(bribe.Cost);

        for (uint factionIndex = 0; factionIndex < 3 && bribe.ResentfulGroups[factionIndex] != unchecked((uint)-1); factionIndex++)
        {
            text.AppendReputationGroup(bribe.ResentfulGroups[factionIndex]);
        }
    }

    private static void DescribeKnowledge(CharacterBehaviorDescription behavior, KnowRecord? know)
    {
        behavior.OfferInformation.BeginMadLib(0x3EFE);
        behavior.OfferInformation.AppendString(know.Knowledge);

        behavior.OfferText.BeginMadLib(0x3EFD);
        behavior.OfferText.AppendString((uint)know.Text);
        behavior.OfferText.AppendInt(know.Cost);
    }

    private static void AddBribeScripts(Character character, CharacterBehaviorDescription behavior, uint posture)
    {
        AddScript(behavior, ScriptSegment.F01fG, character, posture, 0);
        AddScript(behavior, ScriptSegment.F02aP, character, posture, 0);
        AddScript(behavior, ScriptSegment.C01aR, character, posture, 1);
        AddScript(behavior, ScriptSegment.F07aP, character, posture, 2);
        AddScript(behavior, ScriptSegment.F07cP, character, posture, 3);

        BribeOffer? bribe = character.Offer.Bribe;
        int cash = 0;
        Player.InspectCash(character.Client, ref cash);

        bool cannotPay = (uint)cash < bribe.Cost;
        AddScript(behavior, cannotPay ? ScriptSegment.F08dR : ScriptSegment.F10aR, character, posture, 2);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, 3);
        DescribeBribe(behavior.OfferText, bribe);
    }

    private static void AddKnowledgeScripts(Character character, CharacterBehaviorDescription behavior, uint posture)
    {
        AddScript(behavior, IsBartender(character.Fixture) ? ScriptSegment.F01bB : ScriptSegment.F01eG, character, posture, 0);
        AddScript(behavior, ScriptSegment.F02aP, character, posture, 0);

        KnowRecord? know = character.Offer.Know;
        switch (know.ReputationLevel)
        {
            case 0:
            case 1:
                AddScript(behavior, ScriptSegment.F03aR, character, posture, 0);
                break;
            case 2:
                AddScript(behavior, ScriptSegment.F03bR, character, posture, 0);
                break;
            case 3:
                AddScript(behavior, ScriptSegment.F03cR, character, posture, 0);
                break;
        }
        AddScript(behavior, ScriptSegment.C01aR, character, posture, 1);

        int cash = 0;
        Player.InspectCash(character.Client, ref cash);
        if ((uint)cash < know.Cost)
        {
            AddScript(behavior, ScriptSegment.F08dR, character, posture, 2);
        }
        else
        {
            AddScript(behavior, ScriptSegment.C01aR, character, posture, 4);
            AddScript(behavior, ScriptSegment.F09bP, character, posture, 2);
            AddScript(behavior, ScriptSegment.F10aR, character, posture, 2);
        }
        AddScript(behavior, ScriptSegment.F07bP, character, posture, 3);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, 3);
        DescribeKnowledge(behavior, know);
    }

    private static void AddRumorScripts(Character character, CharacterBehaviorDescription behavior, uint posture)
    {
        AddScript(behavior, IsBartender(character.Fixture) ? ScriptSegment.F01aB : ScriptSegment.F01dG, character, posture, 0);
        AddScript(behavior, ScriptSegment.F02aP, character, posture, 0);
        AddScript(behavior, ScriptSegment.F08bR, character, posture, 0);
        AddScript(behavior, ScriptSegment.C01aR, character, posture, 1);
        AddScript(behavior, ScriptSegment.F09bP, character, posture, 0);
        AddScript(behavior, ScriptSegment.F10aR, character, posture, 0);

        RumorRecord? rumor = character.Offer.Rumor;
        behavior.OfferInformation.BeginMadLib(rumor.Texts[0]);

        for (int textIndex = 1; textIndex < rumor.Texts.Length && rumor.Texts[textIndex] != 0; textIndex++)
        {
            behavior.OfferInformation.AppendString(rumor.Texts[textIndex]);
        }
    }

    private static void AddOfferScripts(Character character, CharacterBehaviorDescription behavior, uint posture, ContentPlayer? player, bool metBefore, int offerType)
    {
        switch (offerType)
        {
            case Offer.MissionType:
                AddMissionScripts(character, behavior, posture, player);
                break;

            case Offer.BribeType:
                AddBribeScripts(character, behavior, posture);
                behavior.OfferType = 1;
                break;

            case Offer.Knowledge:
                AddKnowledgeScripts(character, behavior, posture);
                behavior.OfferType = 4;
                break;

            case Offer.RumorType:
                AddRumorScripts(character, behavior, posture);
                behavior.OfferType = 2;
                break;

            default:
            {
                string? fixtureType = character.Fixture;
                if (IsBartender(fixtureType))
                {
                    AddScript(behavior, ScriptSegment.A02eB, character, posture, 0);
                }
                else if (!IsDealer(fixtureType))
                {
                    if (!metBefore)
                    {
                        AddScript(behavior, ScriptSegment.A01aG, character, posture, 0);
                    }
                    AddScript(behavior, ScriptSegment.A02aG, character, posture, 0);
                }
                break;
            }
        }
    }

    private static uint CreateBehavior(CharacterBehaviorDescription behavior)
    {
        if (behavior.StringCount == 0)
        {
            return unchecked((uint)-1);
        }
        return Gameflow.CharacterBehaviorCreate(behavior);
    }

    private static uint CreateCharacterScript(Character character)
    {
        string? fixtureType = character.Fixture;

        CharacterBehaviorDescription behavior = new();
        behavior.Location = character.Location;
        behavior.Autoplay = false;
        behavior.Skippable = true;
        behavior.BindCharacter = true;
        behavior.PlaceEntities = false;
        behavior.CharacterCount = 0;
        behavior.RelocateLocation = 0;
        behavior.StartRoom = 0;
        behavior.OfferType = IsDealer(fixtureType) ? 2 : 0;
        behavior.User = character.Handle;
        behavior.ResponseType = 1;
        behavior.Client = character.Client;

        ContentPlayer? player = ContentPlayer.Find(character.Client);

        uint posture = 0;
        Gameflow.GetCharacterPlacementPosture(character.Location, character.Placement, ref posture);

        int meetings = player.GetMeetingCount(player.GetBase().Base, character.Nickname.Id);

        float reputation = 0;
        Reputations.GetReputation(player.GetReputation(), (uint)character.Affiliation, ref reputation);
        bool friendly = reputation >= 0.0f;
        int offerType = character.Offer.Type;

        if (meetings == 0)
        {
            AddFirstMeetingScripts(behavior, character, posture, fixtureType);
        }

        bool silent = false;
        if (friendly)
        {
            if (meetings != 0)
            {
                silent = !AddMeetingScripts(behavior, character, posture, meetings);
            }
            else if (offerType != Offer.None && RandomPercent() < 20 && !IsDealer(fixtureType) && !IsBartender(fixtureType))
            {
                AddApproachScripts(behavior, character, posture);
            }
            if (!silent)
            {
                AddOfferScripts(character, behavior, posture, player, meetings != 0, offerType);
            }
        }
        else if (!IsDealer(fixtureType) && !IsBartender(fixtureType))
        {
            AddHostileScripts(behavior, character, posture, meetings);
        }
        else
        {
            if (meetings != 0)
            {
                silent = !AddMeetingScripts(behavior, character, posture, meetings);
            }
            if (!silent)
            {
                AddOfferScripts(character, behavior, posture, player, meetings != 0, offerType);
            }
        }

        return CreateBehavior(behavior);
    }

    public static void AddMissionScripts(Character character, CharacterBehaviorDescription behavior, uint posture, ContentPlayer? player)
    {
        behavior.OfferType = 3;
        AddScript(behavior, ScriptSegment.F01jG, character, posture, 0);

        if (!NicknameId.IsNull(player!.GetMission()))
        {
            AddScript(behavior, ScriptSegment.F04fG, character, posture, 0);
            return;
        }

        MissionOffer? offer = character.Offer.Mission;
        FormattedText text = new();

        int reason = 0;
        if (offer!.Creator!.Accept(text, ref reason))
        {
            AddMissionAcceptScripts(character, behavior, posture, player, offer);
            return;
        }

        switch (reason)
        {
            case 1:
                AddScript(behavior, ScriptSegment.F04dG, character, posture, 0);
                break;
            case 2:
                AddScript(behavior, ScriptSegment.F04aG, character, posture, 0);
                break;
        }
    }

    private static void AddMissionAcceptScripts(Character character, CharacterBehaviorDescription behavior, uint posture, ContentPlayer? player, MissionOffer? offer)
    {
        RandomMissionInfo? info = (RandomMissionInfo?)offer!.Parameters;

        if (!GameApi.SinglePlayer())
        {
            AddScript(behavior, ScriptSegment.F06aP, character, posture, 0);
        }
        else
        {
            AddScript(behavior, ScriptSegment.F04gP, character, posture, 0);

            int difficulty = MissionDifficulty.CompareToPlayer(player, info!.Difficulty);
            if (difficulty < 0)
            {
                AddScript(behavior, ScriptSegment.F05aG, character, posture, 0);
            }
            else if (difficulty == 0)
            {
                AddScript(behavior, ScriptSegment.F05bG, character, posture, 0);
            }
            else
            {
                AddScript(behavior, ScriptSegment.F05cG, character, posture, 0);
            }
        }

        AddScript(behavior, ScriptSegment.C01aR, character, posture, 1);
        AddScript(behavior, ScriptSegment.F07aP, character, posture, 2);
        AddScript(behavior, ScriptSegment.F10aR, character, posture, 2);
        AddScript(behavior, ScriptSegment.F07cP, character, posture, 3);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, 3);
        AddScript(behavior, ScriptSegment.F04fG, character, posture, 6);
        behavior.OfferText.CopyFrom(info!.Text);
    }
}
