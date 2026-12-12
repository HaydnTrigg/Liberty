using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Personalities;

namespace Liberty.Game.Content;

public class NpcPersonality : ControlledObject, ICommReferrable, ShipAi.IContentCallback
{
    public bool InCombat;

    public int StateGraph;

    public ShipAi.Personality Personality = new();

    public bool HasPersonality;

    public CommReferrableState CommReferrableState { get; } = new();

    public static void ReadValue(IniFileReader ini, NpcPersonalityInfo info)
    {
        if (ini.IsValue("nickname"))
        {
            info.Nickname = ini.GetValueString();
        }
        else if (ini.IsValue("base"))
        {
            if (info.Base == null)
            {
                uint @base = 0;
                GameApi.GetBaseId(ref @base, ini.GetValueString());
                info.Base = BaseInfo.Find(@base);
            }
        }
        else if (ini.IsValue("reputation"))
        {
            Reputations.GetReputationGroup(ref info.ReputationGroup, ini.GetValueString());
        }
        else if (((ICommReferrable)info).ReadCommIniData(ini))
        {
        }
        else if (ini.IsValue("pilot"))
        {
            if (Pilots.LoadPersonality(NicknameId.Create(ini.GetValueString()), info.Personality))
            {
                info.HasPersonality = true;
            }
        }
        else if (ini.IsValue("behavior"))
        {
            info.StateGraph = StateGraphs.GetStateGraph(ini.GetValueString(), (StateGraphs.GraphType)0);
        }
        else
        {
            return;
        }
    }

    public NpcPersonality(NpcPersonalityInfo? info) : base(info)
    {
        InCombat = false;
        StateGraph = info!.StateGraph;

        HasPersonality = info.HasPersonality;
        if (HasPersonality)
        {
            Personality.CopyFrom(info.Personality);
        }

        Id = GameApi.GetNicknameId(Nickname);
        CommReferrableState.MessageIdPrefix = NameLimits.Cut(info.CommReferrableState.MessageIdPrefix, NameLimits.LongName);

        if ((Id & 0x3FFFFFFF) != 0 && info.ReputationGroup != unchecked((uint)-1))
        {
            Reputation = new NpcPersonalityReputation(Nickname, info.ReputationGroup);
        }
        else
        {
            Reputation = null;
        }
    }

    public void DeleteReputation()
    {
        Reputation?.Delete();
        Reputation = null;
    }

    public void SubmitState(bool submit)
    {
        if (Reputation != null && submit && StateGraph != -1)
        {
            ShipAi.SetPersonalityParameters parameters = new();
            parameters.StateGraph = StateGraph;
            parameters.ContentCallback = this;
            parameters.DirectiveCallback = null;
            parameters.PersonalityValid = HasPersonality;
            if (HasPersonality)
            {
                parameters.Personality.CopyFrom(Personality);
            }
            ShipAi.SubmitState(Id, parameters);
        }
    }

    public virtual bool IsInCombat()
    {
        return InCombat;
    }

    public virtual void CombatStateNotification(ShipAi.IContentCallback.CombatState type, uint sender, uint receiver)
    {
        CombatStateMessage message = new();
        message.Type = type;
        message.Sender = sender;
        message.Receiver = receiver;
        message.System = GetSystem()!.GetId();

        InCombat = (int)type == 0;
        ContentMessage.Send(ObjectIds.All, ContentMessage.CombatState, message);
    }

    public class NpcPersonalityReputation : ReputationInstance
    {
        public NpcPersonalityReputation(string? nickname, uint group)
        {
            Reputations.GetReputation(ref Reputation, nickname);
            Reputations.SetAffiliation(Reputation, group);
        }
    }
}
