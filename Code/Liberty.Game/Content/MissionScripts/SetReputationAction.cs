using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SetReputationAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint Faction;

    public float Value;

    public SetReputationAction(MissionBase? mission) : base(mission)
    {
        Object = "";
        Faction = 0;
        Value = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Reputations.GetReputationGroup(ref Faction, ini.GetValueString(1));

        if (ini.IsNumber(ini.GetValueString(2)))
        {
            Value = ini.GetValueFloat(2);
        }
        else
        {
            Value = Mission!.GetReputationValue(NameLimits.Cut(ini.GetValueString(2), NameLimits.LongName));
        }
    }

    public override void Execute()
    {
        uint id = Mission!.FindObjectId(Object);
        bool player = Object == PlayerShip.ScriptNickname;

        if (NicknameId.IsNull(id) && !player)
        {
            return;
        }
        if (NicknameId.IsNull(Faction))
        {
            return;
        }

        int reputation = 0;
        bool result;
        if (player && ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            result = Player.GetReputation(Mission.OwnerClient, ref reputation);
        }
        else
        {
            result = SpaceObjects.GetReputation(id, ref reputation);
        }

        if (result)
        {
            Reputations.SetReputation(reputation, Faction, Value);
        }
    }
}
