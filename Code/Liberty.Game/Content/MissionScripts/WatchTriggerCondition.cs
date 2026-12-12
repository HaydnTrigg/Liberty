namespace Liberty.Game.Content.MissionScripts;

public class WatchTriggerCondition : TriggerCondition
{
    public IdString WatchedTrigger = new();

    public IdString WatchedState = new();

    public WatchTriggerCondition(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        WatchedTrigger.Id = NicknameId.Create(ini.GetValueString(0));
        WatchedState.Id = NicknameId.Create(ini.GetValueString(1));
    }

    public override bool Test(int @event, object? data)
    {
        if (!Mission.Triggers.TryGetValue(WatchedTrigger.Id, out MissionTrigger? trigger))
        {
            return false;
        }

        int current = trigger.State;

        return (WatchedState.Id == TriggerCondition.s_activeStateId && current == MissionTrigger.Active) ||
            (WatchedState.Id == TriggerCondition.s_inactiveStateId && current == MissionTrigger.Inactive) ||
            (WatchedState.Id == TriggerCondition.s_completeStateId && current == MissionTrigger.Complete) ||
            (WatchedState.Id == TriggerCondition.s_onStateId && current == MissionTrigger.Active) ||
            (WatchedState.Id == TriggerCondition.s_offStateId && (current == MissionTrigger.Inactive || current == MissionTrigger.Complete));
    }
}
