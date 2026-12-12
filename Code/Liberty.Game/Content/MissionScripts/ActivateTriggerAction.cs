using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class ActivateTriggerAction : TriggerAction
{
    public IdString Target = new();

    public ActivateTriggerAction(MissionBase? mission) : base(mission)
    {
        Target = new("");
    }

    public override void Read(IniFileReader ini)
    {
        Target.Id = NicknameId.Create(ini.GetValueString(0));
    }

    public override void Execute()
    {
        Mission.PendingTriggers.TryAdd(Target.Id, Trigger.Id);
    }
}
