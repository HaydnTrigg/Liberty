using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class WatchTriggerCondition : TriggerCondition
{
    public IdString WatchedTrigger = new();

    public IdString WatchedState = new();

    public WatchTriggerCondition(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        WatchedTrigger.Id = NicknameId.Create(ini.GetString(0));
        WatchedState.Id = NicknameId.Create(ini.GetString(1));
    }

    public override bool Test(ControllerMessage? message)
    {
        if (!Mission.Triggers.TryGetValue(WatchedTrigger.Id, out MissionTrigger? trigger))
        {
            return false;
        }

        MissionTriggerState current = trigger.State;

        return (WatchedState.Id == TriggerCondition.s_activeStateId && current == MissionTriggerState.Active) ||
            (WatchedState.Id == TriggerCondition.s_inactiveStateId && current == MissionTriggerState.Inactive) ||
            (WatchedState.Id == TriggerCondition.s_completeStateId && current == MissionTriggerState.Complete) ||
            (WatchedState.Id == TriggerCondition.s_onStateId && current == MissionTriggerState.Active) ||
            (WatchedState.Id == TriggerCondition.s_offStateId && (current == MissionTriggerState.Inactive || current == MissionTriggerState.Complete));
    }
}
