using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Bases;

public class Offer
{
    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public IOfferContent? Content;

    public void CopyFrom(Offer other)
    {
        Clear();
        Content = other.Content;
        if (Content is IReferenceCounted counted)
        {
            counted.AddReference();
        }
    }

    public void Clear()
    {
        if (Content is IReferenceCounted counted)
        {
            counted.Release();
        }
        Content = null;
    }

    public bool Accept(ContentPlayer player, Character character)
    {
        bool accepted = true;

        switch (Content)
        {
        case BribeOffer bribe:
            {
                int cash = 0;
                Player.InspectCash(player.GetClient(), ref cash);
                if ((uint)cash >= bribe.Cost)
                {
                    Player.AdjustCash(player.GetClient(), -(int)bribe.Cost);
                    Empathy.ApplyBribe(player.GetReputation(), bribe.Reputation, bribe.Faction, true);
                    BaseSupport.NotifyBribe(player);
                }
                else
                {
                    accepted = false;
                }
            }
            break;

        case MissionOffer mission:
            {
                if (player.GetGroupMission() != 0)
                {
                    accepted = false;
                }
                else
                {
                    uint controller = Controllers.Create("content.dll", mission.ControllerName, mission.Parameters,
                        Controllers.Priority.PriorityAboveNormal);
                    player.StartMission(controller, player.RequiredBase.Base, in character.Nickname, false, StringId.None);

                    MissionResponseMessage message = new();
                    message.Id = controller;
                    message.Type = OfferResponseType.None;
                    message.Accepted = true;
                    message.Client = player.GetClient();
                    Controllers.SendMessage(controller, message);
                }
            }
            break;

        case KnowRecord know:
            {
                int cash = 0;
                Player.InspectCash(player.GetClient(), ref cash);
                if ((uint)cash >= know.Cost)
                {
                    Player.AdjustCash(player.GetClient(), -(int)know.Cost);
                    player.Learn(know.Knowledge);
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

    internal const float MissionOfferWeight = 30.0f;
    internal const float BribeOfferWeight = 20.0f;
    internal const float KnowledgeOfferWeight = 15.0f;
}
