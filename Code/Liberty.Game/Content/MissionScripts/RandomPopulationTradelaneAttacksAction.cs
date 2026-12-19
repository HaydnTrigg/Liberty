using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationTradelaneAttacksAction : TriggerAction
{
    public bool Enabled;

    public RandomPopulationTradelaneAttacksAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Enabled = ini.GetBool(0);
    }

    public override void Execute()
    {
        SpacePop.SetTradelaneAttacks(Enabled);
    }
}
