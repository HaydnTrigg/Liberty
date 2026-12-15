namespace Liberty.Game.Content.Encounters;

public enum EncounterState
{
    Any = IStateMachine.AnyState,
    Start,
    Wait,
    Ready,
    Begin,
    Success,
    Failed,
    Done,
    ToPreBattle,
    PreBattle,
    ToMainBattle,
    MainBattle,
    Loot,
}
