using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationAttackClampAction : TriggerAction
{
    public bool Enabled;

    public RandomPopulationAttackClampAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Enabled = ini.GetBool(0);
    }

    public override void Execute()
    {
        ContentModule.Current._attackClamp = Enabled;
    }
}
