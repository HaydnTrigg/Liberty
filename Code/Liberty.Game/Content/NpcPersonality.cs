using Liberty.Game.Common.Ai;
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
                BaseId @base = BaseId.None;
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
            info.StateGraph = StateGraphs.GetStateGraph(ini.GetValueString(), StateGraphs.GraphType.Leader);
        }
        else
        {
            return;
        }
    }

    public NpcPersonality(NpcPersonalityInfo info) : base(info)
    {
        InCombat = false;
        StateGraph = info.StateGraph;

        HasPersonality = info.HasPersonality;
        if (HasPersonality)
        {
            Personality.CopyFrom(info.Personality);
        }

        Id = ObjectId.FromNickname(Nickname);
        CommReferrableState.MessageIdPrefix = NameLimits.Cut(info.CommReferrableState.MessageIdPrefix, NameLimits.LongName);

        if (Id.IsValid && info.ReputationGroup != ReputationGroupId.None)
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

    public virtual void CombatStateNotification(CombatState type, ObjectId sender, ObjectId receiver)
    {
        CombatStateMessage message = new();
        message.Type = type;
        message.Sender = sender;
        message.Receiver = receiver;
        message.System = RequiredSystem.GetId();

        InCombat = type == CombatState.Attacking;
        Controllers.SendMessage(ObjectIds.All, message);
    }

    public class NpcPersonalityReputation : ReputationInstance
    {
        public NpcPersonalityReputation(string nickname, ReputationGroupId group)
        {
            Reputations.GetReputation(ref Reputation, nickname);
            Reputations.SetAffiliation(Reputation, group);
        }
    }
}
