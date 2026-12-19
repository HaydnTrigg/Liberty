using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class HasMissionCondition : TriggerCondition
{
    public HasMissionCondition(MissionBase mission) : base(mission)
    {
        ExpectsMission = true;
    }

    public bool ExpectsMission;

    public override void Read(IniReader ini)
    {
        string name = NameLimits.Cut(ini.GetString(0), NameLimits.LongName);

        if (name == "yes")
        {
            ExpectsMission = true;
        }
        else if (name == "no")
        {
            ExpectsMission = false;
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            if (NicknameId.IsNull(Mission.RequiredOwnerPlayer.Mission))
            {
                return !ExpectsMission;
            }
            return ExpectsMission;
        }
        return false;
    }
}
