using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class BaseEnterCondition : TriggerCondition
{
    public BaseEnterCondition(MissionBase mission) : base(mission)
    {
    }

    public BaseId Base;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadBase(ini, ref Base);
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is BaseEnterMessage enter && TriggerCondition.Matches(enter.Base, Base);
    }
}
