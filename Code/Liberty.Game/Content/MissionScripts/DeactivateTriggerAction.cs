namespace Liberty.Game.Content.MissionScripts;

public class DeactivateTriggerAction : TriggerAction
{
    public IdString Target = new();

    public DeactivateTriggerAction(MissionBase? mission) : base(mission)
    {
        Target = new("");
    }

    public override void Read(IniFileReader ini)
    {
        Target.Id = NicknameId.Create(ini.GetValueString(0));
    }

    public override void Execute()
    {
        Mission.DeactivateTrigger(Target.Id);
    }
}
