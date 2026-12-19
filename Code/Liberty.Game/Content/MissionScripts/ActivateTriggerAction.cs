using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class ActivateTriggerAction : TriggerAction
{
    public IdString Target = new();

    public ActivateTriggerAction(MissionBase mission) : base(mission)
    {
        Target = new("");
    }

    public override void Read(IniReader ini)
    {
        Target.Id = NicknameId.Create(ini.GetString(0));
    }

    public override void Execute()
    {
        Mission.PendingTriggers.TryAdd(Target.Id, Trigger.Id);
    }
}
