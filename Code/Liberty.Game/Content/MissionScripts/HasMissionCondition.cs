using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class HasMissionCondition : TriggerCondition
{
    public HasMissionCondition(MissionBase? mission) : base(mission)
    {
        ExpectsMission = true;
    }

    public bool ExpectsMission;

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);

        if (name == "yes")
        {
            ExpectsMission = true;
        }
        else if (name == "no")
        {
            ExpectsMission = false;
        }
    }

    public override bool Test(int @event, object? data)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            if (NicknameId.IsNull(Mission.OwnerPlayer.GetMission()))
            {
                return !ExpectsMission;
            }
            return ExpectsMission;
        }
        return false;
    }
}
