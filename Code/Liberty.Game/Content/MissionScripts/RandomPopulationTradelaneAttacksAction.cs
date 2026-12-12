namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationTradelaneAttacksAction : TriggerAction
{
    public bool Enabled;

    public RandomPopulationTradelaneAttacksAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Enabled = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        SpacePop.SetTradelaneAttacks(Enabled);
    }
}
