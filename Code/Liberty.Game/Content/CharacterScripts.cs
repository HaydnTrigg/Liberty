using System;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content;

public static class CharacterScripts
{
    public static void AddScriptString(CharacterBehaviorDescription behavior, string? script, SequenceScriptType type)
    {
        if (script != null && script.Length != 0)
        {
            behavior.AddString(script, type);
        }
    }

    public static void AddScript(CharacterBehaviorDescription behavior, ScriptSegment segment, Character character, Posture posture, SequenceScriptType type = SequenceScriptType.Next)
    {
        AddScriptString(behavior, GenericScripts.Get(segment, character.Gender, posture, character.Voice), type);
    }

    public static void StartCharacterScript(Character character)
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

    private static bool IsDealer(string fixtureType)
    {
        return string.Equals("trader", fixtureType, StringComparison.OrdinalIgnoreCase) || string.Equals("shipdealer", fixtureType, StringComparison.OrdinalIgnoreCase) ||
            string.Equals("equipment", fixtureType, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBartender(string fixtureType)
    {
        return string.Equals("bartender", fixtureType, StringComparison.OrdinalIgnoreCase);
    }

    private static void AddFirstMeetingScripts(CharacterBehaviorDescription behavior, Character character, Posture posture, string fixtureType)
    {
        if (IsBartender(fixtureType))
        {
            AddScript(behavior, ScriptSegment.W01bB, character, posture);
            AddScript(behavior, ScriptSegment.W03bB, character, posture);
            AddScript(behavior, ScriptSegment.W04bP, character, posture);

            bool news = RandomPercent() < 25;
            if (GameApi.SinglePlayer() && news)
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture);
                AddScript(behavior, ScriptSegment.D02aP, character, posture);
                AddScript(behavior, ScriptSegment.D04bB, character, posture);
                AddScript(behavior, ScriptSegment.D05aP, character, posture);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture);
                AddScript(behavior, ScriptSegment.D02aPm, character, posture);
            }

            if (RandomPercent() < 20)
            {
                AddScript(behavior, ScriptSegment.W02aF, character, posture);
            }
        }
        else if (!IsDealer(fixtureType))
        {
            AddScript(behavior, ScriptSegment.W01cG, character, posture);
            AddScript(behavior, ScriptSegment.W04cP, character, posture);

            bool news = RandomPercent() < 25;
            if (GameApi.SinglePlayer() && news)
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture);
                AddScript(behavior, ScriptSegment.D02aP, character, posture);
                AddScript(behavior, ScriptSegment.D04aG, character, posture);
                AddScript(behavior, ScriptSegment.D05aP, character, posture);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01aN, character, posture);
                AddScript(behavior, ScriptSegment.D02aPm, character, posture);
            }

            AddScript(behavior, ScriptSegment.D06aG, character, posture);

            ReputationGroupId faction = ContentPlayer.Require(character.Client).RequiredBase.LocalFaction;
            if (faction == character.Affiliation)
            {
                AddScript(behavior, ScriptSegment.D07aG, character, posture);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D07bG, character, posture);
            }
        }
    }

    private static void AddApproachScripts(CharacterBehaviorDescription behavior, Character character, Posture posture)
    {
        AddScript(behavior, ScriptSegment.A01aG, character, posture);
        AddScript(behavior, ScriptSegment.A02dG, character, posture);
    }

    private static void AddHostileScripts(CharacterBehaviorDescription behavior, Character character, Posture posture, int meetings)
    {
        if (meetings == 0)
        {
            AddScript(behavior, ScriptSegment.A01aG, character, posture);
        }
        AddScript(behavior, ScriptSegment.A02cG, character, posture);
        if (meetings != 0)
        {
            AddScript(behavior, ScriptSegment.A03aG, character, posture);
            AddScript(behavior, ScriptSegment.A04aG, character, posture);
        }
    }

    private static void AddRepeatScripts(CharacterBehaviorDescription behavior, Character character, Posture posture, int meetings)
    {
        if (character.TalkCount != 0)
        {
            AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.D01fG : ScriptSegment.D01fGm, character, posture);
            AddScript(behavior, ScriptSegment.D02dP, character, posture);
        }
        else if (!GameApi.SinglePlayer())
        {
            AddScript(behavior, ScriptSegment.D01kGm, character, posture);
            AddScript(behavior, ScriptSegment.D05bP, character, posture);
        }
        else if (meetings > 1)
        {
            AddScript(behavior, ScriptSegment.D01kG, character, posture);
            AddScript(behavior, ScriptSegment.D05bP, character, posture);
        }
        else
        {
            AddScript(behavior, ScriptSegment.D01hG, character, posture);
            AddScript(behavior, ScriptSegment.D02eP, character, posture);
            AddScript(behavior, ScriptSegment.D03aN, character, posture);
            AddScript(behavior, ScriptSegment.D05bP, character, posture);
        }
    }

    private static bool AddMeetingScripts(CharacterBehaviorDescription behavior, Character character, Posture posture, int meetings)
    {
        string fixtureType = character.Fixture;
        if (IsDealer(fixtureType))
        {
            return true;
        }

        if (IsBartender(fixtureType))
        {
            AddRepeatScripts(behavior, character, posture, meetings);
            return true;
        }

        ContentPlayer player = ContentPlayer.Require(character.Client);
        VisitedMissionState missionState = VisitedMissionState.None;
        player.GetVnpcState(player.RequiredBase.Base, in character.Nickname, ref missionState);

        if (missionState == VisitedMissionState.None)
        {
            AddRepeatScripts(behavior, character, posture, meetings);
        }
        else if (missionState == VisitedMissionState.Running)
        {
            AddScript(behavior, ScriptSegment.D01dG, character, posture);
            return false;
        }
        else if (GameApi.SinglePlayer())
        {
            if (missionState == VisitedMissionState.Succeeded)
            {
                AddScript(behavior, ScriptSegment.D01cG, character, posture);
                AddScript(behavior, ScriptSegment.D05bP, character, posture);
            }
            else
            {
                AddScript(behavior, ScriptSegment.D01bG, character, posture);
                AddScript(behavior, ScriptSegment.D02bP, character, posture);
            }
        }
        return true;
    }

    private static void DescribeBribe(FormattedText text, BribeOffer bribe)
    {
        text.BeginMadLib(bribe.TextId);
        text.AppendReputationGroup(bribe.Faction);
        text.AppendInt(bribe.Cost);

        for (uint factionIndex = 0; factionIndex < 3 && bribe.ResentfulGroups[factionIndex] != ReputationGroupId.None; factionIndex++)
        {
            text.AppendReputationGroup(bribe.ResentfulGroups[factionIndex]);
        }
    }

    private static void DescribeKnowledge(CharacterBehaviorDescription behavior, KnowRecord know)
    {
        behavior.OfferInformation.BeginMadLib(IdsKnowledgeInformation);
        behavior.OfferInformation.AppendString(know.Knowledge);

        behavior.OfferText.BeginMadLib(IdsKnowledgeOffer);
        behavior.OfferText.AppendString(know.Text);
        behavior.OfferText.AppendInt(know.Cost);
    }

    private static void AddBribeScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, BribeOffer bribe)
    {
        AddScript(behavior, ScriptSegment.F01fG, character, posture);
        AddScript(behavior, ScriptSegment.F02aP, character, posture);
        AddScript(behavior, ScriptSegment.C01aR, character, posture, SequenceScriptType.Offer);
        AddScript(behavior, ScriptSegment.F07aP, character, posture, SequenceScriptType.Accepted);
        AddScript(behavior, ScriptSegment.F07cP, character, posture, SequenceScriptType.Declined);

        int cash = 0;
        Player.InspectCash(character.Client, ref cash);

        bool cannotPay = (uint)cash < bribe.Cost;
        AddScript(behavior, cannotPay ? ScriptSegment.F08dR : ScriptSegment.F10aR, character, posture, SequenceScriptType.Accepted);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, SequenceScriptType.Declined);
        DescribeBribe(behavior.OfferText, bribe);
    }

    private static void AddKnowledgeScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, KnowRecord know)
    {
        AddScript(behavior, IsBartender(character.Fixture) ? ScriptSegment.F01bB : ScriptSegment.F01eG, character, posture);
        AddScript(behavior, ScriptSegment.F02aP, character, posture);

        switch (know.ReputationLevel)
        {
            case OfferReputationLevel.Level0:
            case OfferReputationLevel.Level1:
                AddScript(behavior, ScriptSegment.F03aR, character, posture);
                break;
            case OfferReputationLevel.Level2:
                AddScript(behavior, ScriptSegment.F03bR, character, posture);
                break;
            case OfferReputationLevel.Level3:
                AddScript(behavior, ScriptSegment.F03cR, character, posture);
                break;
        }
        AddScript(behavior, ScriptSegment.C01aR, character, posture, SequenceScriptType.Offer);

        int cash = 0;
        Player.InspectCash(character.Client, ref cash);
        if ((uint)cash < know.Cost)
        {
            AddScript(behavior, ScriptSegment.F08dR, character, posture, SequenceScriptType.Accepted);
        }
        else
        {
            AddScript(behavior, ScriptSegment.C01aR, character, posture, SequenceScriptType.Information);
            AddScript(behavior, ScriptSegment.F09bP, character, posture, SequenceScriptType.Accepted);
            AddScript(behavior, ScriptSegment.F10aR, character, posture, SequenceScriptType.Accepted);
        }
        AddScript(behavior, ScriptSegment.F07bP, character, posture, SequenceScriptType.Declined);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, SequenceScriptType.Declined);
        DescribeKnowledge(behavior, know);
    }

    private static void AddRumorScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, RumorRecord rumor)
    {
        AddScript(behavior, IsBartender(character.Fixture) ? ScriptSegment.F01aB : ScriptSegment.F01dG, character, posture);
        AddScript(behavior, ScriptSegment.F02aP, character, posture);
        AddScript(behavior, ScriptSegment.F08bR, character, posture);
        AddScript(behavior, ScriptSegment.C01aR, character, posture, SequenceScriptType.Offer);
        AddScript(behavior, ScriptSegment.F09bP, character, posture);
        AddScript(behavior, ScriptSegment.F10aR, character, posture);

        behavior.OfferInformation.BeginMadLib(rumor.Texts[0]);

        for (int textIndex = 1; textIndex < rumor.Texts.Length && rumor.Texts[textIndex] != StringId.None; textIndex++)
        {
            behavior.OfferInformation.AppendString(rumor.Texts[textIndex]);
        }
    }

    private static void AddOfferScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, ContentPlayer player, bool metBefore)
    {
        switch (character.Offer.Content)
        {
            case MissionOffer mission:
                AddMissionScripts(character, behavior, posture, player, mission);
                break;

            case BribeOffer bribe:
                AddBribeScripts(character, behavior, posture, bribe);
                behavior.OfferKind = BehaviorOfferKind.Bribe;
                break;

            case KnowRecord know:
                AddKnowledgeScripts(character, behavior, posture, know);
                behavior.OfferKind = BehaviorOfferKind.Information;
                break;

            case RumorRecord rumor:
                AddRumorScripts(character, behavior, posture, rumor);
                behavior.OfferKind = BehaviorOfferKind.Rumor;
                break;

            default:
            {
                string fixtureType = character.Fixture;
                if (IsBartender(fixtureType))
                {
                    AddScript(behavior, ScriptSegment.A02eB, character, posture);
                }
                else if (!IsDealer(fixtureType))
                {
                    if (!metBefore)
                    {
                        AddScript(behavior, ScriptSegment.A01aG, character, posture);
                    }
                    AddScript(behavior, ScriptSegment.A02aG, character, posture);
                }
                break;
            }
        }
    }

    private static uint CreateBehavior(CharacterBehaviorDescription behavior)
    {
        if (behavior.StringCount == 0)
        {
            return Character.NoBehavior;
        }
        return Gameflow.CharacterBehaviorCreate(behavior);
    }

    private static uint CreateCharacterScript(Character character)
    {
        string fixtureType = character.Fixture;

        CharacterBehaviorDescription behavior = new();
        behavior.Location = character.Location;
        behavior.Autoplay = false;
        behavior.Skippable = true;
        behavior.BindCharacter = true;
        behavior.PlaceEntities = false;
        behavior.CharacterCount = 0;
        behavior.RelocateLocation = RoomId.None;
        behavior.StartRoom = RoomId.None;
        behavior.OfferKind = IsDealer(fixtureType) ? BehaviorOfferKind.Rumor : BehaviorOfferKind.Blowoff;
        behavior.User = character.Handle;
        behavior.ResponseType = OfferResponseType.Character;
        behavior.Client = character.Client;

        ContentPlayer player = ContentPlayer.Require(character.Client);

        Posture posture = Posture.Stand;
        Gameflow.GetCharacterPlacementPosture(character.Location, character.Placement, ref posture);

        int meetings = player.GetMeetingCount(player.RequiredBase.Base, character.Nickname.Id);

        float reputation = 0;
        Reputations.GetReputation(player.GetReputation(), character.Affiliation, ref reputation);
        bool friendly = reputation >= 0.0f;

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
            else if (character.Offer.Content != null && RandomPercent() < 20 && !IsDealer(fixtureType) && !IsBartender(fixtureType))
            {
                AddApproachScripts(behavior, character, posture);
            }
            if (!silent)
            {
                AddOfferScripts(character, behavior, posture, player, meetings != 0);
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
                AddOfferScripts(character, behavior, posture, player, meetings != 0);
            }
        }

        return CreateBehavior(behavior);
    }

    public static void AddMissionScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, ContentPlayer player, MissionOffer offer)
    {
        behavior.OfferKind = BehaviorOfferKind.Mission;
        AddScript(behavior, ScriptSegment.F01jG, character, posture);

        if (!NicknameId.IsNull(player.GetMission()))
        {
            AddScript(behavior, ScriptSegment.F04fG, character, posture);
            return;
        }

        FormattedText text = new();

        if (offer.RequiredCreator.Accept(text))
        {
            AddMissionAcceptScripts(character, behavior, posture, player, offer);
            return;
        }

        AddScript(behavior, ScriptSegment.F04aG, character, posture);
    }

    private static void AddMissionAcceptScripts(Character character, CharacterBehaviorDescription behavior, Posture posture, ContentPlayer player, MissionOffer offer)
    {
        RandomMissionInfo info = (RandomMissionInfo)(offer.Parameters ?? throw new InvalidOperationException("The mission has no parameters."));

        if (!GameApi.SinglePlayer())
        {
            AddScript(behavior, ScriptSegment.F06aP, character, posture);
        }
        else
        {
            AddScript(behavior, ScriptSegment.F04gP, character, posture);

            int difficulty = MissionDifficulty.CompareToPlayer(player, info.Difficulty);
            if (difficulty < 0)
            {
                AddScript(behavior, ScriptSegment.F05aG, character, posture);
            }
            else if (difficulty == 0)
            {
                AddScript(behavior, ScriptSegment.F05bG, character, posture);
            }
            else
            {
                AddScript(behavior, ScriptSegment.F05cG, character, posture);
            }
        }

        AddScript(behavior, ScriptSegment.C01aR, character, posture, SequenceScriptType.Offer);
        AddScript(behavior, ScriptSegment.F07aP, character, posture, SequenceScriptType.Accepted);
        AddScript(behavior, ScriptSegment.F10aR, character, posture, SequenceScriptType.Accepted);
        AddScript(behavior, ScriptSegment.F07cP, character, posture, SequenceScriptType.Declined);
        AddScript(behavior, GameApi.SinglePlayer() ? ScriptSegment.F10bR : ScriptSegment.F10bRm, character, posture, SequenceScriptType.Declined);
        AddScript(behavior, ScriptSegment.F04fG, character, posture, SequenceScriptType.Group);
        behavior.OfferText.CopyFrom(info.Text);
    }

    private const StringId IdsKnowledgeInformation = (StringId)0x3EFE;

    private const StringId IdsKnowledgeOffer = (StringId)0x3EFD;
}
