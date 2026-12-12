namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationAttackClampAction : TriggerAction
{
    public bool Enabled;

    public RandomPopulationAttackClampAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Enabled = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        ContentModule.Current._attackClamp = Enabled;
    }
}
