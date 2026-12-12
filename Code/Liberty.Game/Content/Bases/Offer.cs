using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Bases;

public class Offer
{
    public const int None = 0;
    public const int BribeType = 1;
    public const int MissionType = 2;
    public const int RumorType = 3;
    public const int Knowledge = 4;

    public Offer()
    {
        Type = None;
        Object = null;
    }

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public int Type;
    public object? Object;
    public BribeOffer? Bribe { get => (BribeOffer?)Object; set => Object = value; }
    public MissionOffer? Mission { get => (MissionOffer?)Object; set => Object = value; }
    public RumorRecord? Rumor { get => (RumorRecord?)Object; set => Object = value; }
    public KnowRecord? Know { get => (KnowRecord?)Object; set => Object = value; }

    public void CopyFrom(Offer other)
    {
        Clear();
        Type = other.Type;
        Object = other.Object;
        if ((Type == MissionType || Type == BribeType) && Object != null)
        {
            ((IReferenceCounted)Object).AddReference();
        }
    }

    public void Clear()
    {
        if ((Type == MissionType || Type == BribeType) && Object != null)
        {
            ((IReferenceCounted)Object).Release();
        }
        Object = null;
        Type = None;
    }

    public uint GetRumorText()
    {
        return Rumor!.Texts[0];
    }

    public bool Accept(ContentPlayer? player, Character? character)
    {
        bool accepted = true;

        switch (Type)
        {
        case BribeType:
            {
                int cash = 0;
                Player.InspectCash(player!.GetClient(), ref cash);
                if ((uint)cash >= Bribe!.Cost)
                {
                    Player.AdjustCash(player.GetClient(), -(int)Bribe.Cost);
                    Empathy.ApplyBribe(player.GetReputation(), Bribe.Reputation, Bribe.Faction, true);
                    BaseSupport.NotifyBribe(player);
                }
                else
                {
                    accepted = false;
                }
            }
            break;

        case MissionType:
            {
                if (player!.GetGroupMission() != 0)
                {
                    accepted = false;
                }
                else
                {
                    MissionCreateInfo info = Mission!;
                    uint controller = Controllers.Create("content.dll", info.ControllerName, info.Parameters,
                        (Controllers.Priority)1);
                    player.StartMission(controller, player.GetBase()!.Base, in character!.Nickname, false, 0);

                    MissionResponseMessage message = new();
                    message.Id = controller;
                    message.Type = 0;
                    message.Accepted = true;
                    message.Client = player.GetClient();
                    Controllers.SendMessage(controller, (int)ControllerMessage.MissionResponse, message);
                }
            }
            break;

        case Knowledge:
            {
                int cash = 0;
                Player.InspectCash(player!.GetClient(), ref cash);
                if ((uint)cash >= Know!.Cost)
                {
                    Player.AdjustCash(player.GetClient(), -(int)Know.Cost);
                    player.Learn(Know.Knowledge);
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
