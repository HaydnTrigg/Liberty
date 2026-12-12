namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationAction : TriggerAction
{
    public bool Enabled;

    public RandomPopulationAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Enabled = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        SpacePop.SetRandomPopulation(Enabled);
    }
}
