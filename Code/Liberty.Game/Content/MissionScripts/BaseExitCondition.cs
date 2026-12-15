namespace Liberty.Game.Content.MissionScripts;

public class BaseExitCondition : TriggerCondition
{
    public BaseExitCondition(MissionBase mission) : base(mission)
    {
        Base = BaseId.None;
    }

    public BaseId Base;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadBase(ini, ref Base);
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is BaseExitMessage exit && TriggerCondition.Matches(exit.Base, Base);
    }
}
