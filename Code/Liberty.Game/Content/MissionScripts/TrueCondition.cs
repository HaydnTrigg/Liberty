namespace Liberty.Game.Content.MissionScripts;

public class TrueCondition : TriggerCondition
{
    public override void Read(IniFileReader ini)
    {
    }

    public TrueCondition(MissionBase mission) : base(mission)
    {
    }

    public override bool Test(ControllerMessage? message)
    {
        return true;
    }
}
