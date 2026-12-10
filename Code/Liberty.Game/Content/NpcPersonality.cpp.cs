
namespace Liberty.Game.Content;
using static Liberty.Game.Content.NpcPersonality_cpp;

public partial class NpcPersonality
{
    public static bool read_value(INI_Reader ini, NpcPersonalityInfo info)
    {
        if (ini.is_value("nickname"))
        {
            info.nickname = ini.get_value_string();
        }
        else if (ini.is_value("base"))
        {
            if (info.@base == null)
            {
                uint @base = 0;
                Pub.GetBaseID(ref @base, ini.get_value_string());
                info.@base = FindBaseInfo(@base);
            }
        }
        else if (ini.is_value("reputation"))
        {
            Pub.Reputation.GetReputationGroup(ref info.rep_group, ini.get_value_string());
        }
        else if (((CommReferrable)info).read_comm_ini_data(ini))
        {
        }
        else if (ini.is_value("pilot"))
        {
            if (LoadPilotPersonality(CreateID(ini.get_value_string()), info.personality))
            {
                info.has_personality = true;
            }
        }
        else if (ini.is_value("behavior"))
        {
            info.state_graph = Pub.StateGraph.get_state_graph(ini.get_value_string(), (Pub.StateGraph.Type)0);
        }
        else
        {
            return false;
        }
        return true;
    }

    public NpcPersonality(NpcPersonalityInfo? info) : base(info)
    {
        CommReferrable.Construct(this);
        in_combat = false;
        state_graph = info!.state_graph;

        has_personality = info.has_personality;
        if (has_personality)
        {
            personality.CopyFrom(info.personality);
        }

        id = Pub.GetNicknameId(nickname);
        CommReferrable_state.msgIdPrefix = Text.Fit(info.CommReferrable_state.msgIdPrefix, 63);

        if ((id & 0x3FFFFFFF) != 0 && info.rep_group != unchecked((uint)-1))
        {
            rep = new NpcPersonalityRep(nickname, info.rep_group);
        }
        else
        {
            rep = null;
        }
    }

    public void delete_rep()
    {
        rep?.Delete();
        rep = null;
    }

    public void submit_state(bool submit)
    {
        if (rep != null && submit && state_graph != -1)
        {
            Pub.AI.SetPersonalityParams @params = new();
            @params.stateGraph = state_graph;
            @params.contentCallback = this;
            @params.directiveCallback = null;
            @params.personalityValid = has_personality;
            if (has_personality)
            {
                @params.personality.CopyFrom(personality);
            }
            Pub.AI.SubmitState(id, @params);
        }
    }

    public virtual bool is_in_combat()
    {
        return in_combat;
    }

    public virtual void combat_state_notification(Pub.AI.ContentCallback.CSNType type, uint sender, uint receiver)
    {
        CombatStateMessage message = new();
        message.type = type;
        message.sender = sender;
        message.receiver = receiver;
        message.system = get_system()!.get_id();

        in_combat = (int)type == 0;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_COMBAT_STATE, message);
    }
}

internal static partial class NpcPersonality_cpp
{
    public partial class NpcPersonalityRep : RepInstance
    {
        public NpcPersonalityRep(string? nickname, uint group) : base(nickname)
        {
            Pub.Reputation.GetReputation(ref rep, nickname);
            Pub.Reputation.SetAffiliation(rep, group);
        }
    }
}
