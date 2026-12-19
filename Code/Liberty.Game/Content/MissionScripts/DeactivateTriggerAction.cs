using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DeactivateTriggerAction : TriggerAction
{
    public IdString Target = new();

    public DeactivateTriggerAction(MissionBase mission) : base(mission)
    {
        Target = new("");
    }

    public override void Read(IniReader ini)
    {
        Target.Id = NicknameId.Create(ini.GetString(0));
    }

    public override void Execute()
    {
        Mission.DeactivateTrigger(Target.Id);
    }
}
