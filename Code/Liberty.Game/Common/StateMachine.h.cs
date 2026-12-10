
namespace Liberty.Game.Common;

public partial interface StateMachine
{
    StateMachine_State StateMachine_state { get; }

    ref int current_state => ref StateMachine_state.current_state;

    ref bool state_change_pending => ref StateMachine_state.state_change_pending;

    ref bool processing => ref StateMachine_state.processing;

    void Delete();

    void process(SMEventData? @event);

    bool handle_event(SMEventData? @event, int state);

    void handle_state_change();

    int get_state();

    static int get_state(StateMachine self)
    {
        return self.current_state;
    }

    int get_next_state();

    static int get_next_state(StateMachine self)
    {
        return self.StateMachine_state.next_state;
    }

    void reset();

    void start();

    void set_state(int state);

    bool is_state_change_pending();

    static bool is_state_change_pending(StateMachine self)
    {
        return self.state_change_pending;
    }

    void complete_state_change();

    static void complete_state_change(StateMachine self)
    {
        self.current_state = self.StateMachine_state.next_state;
        self.state_change_pending = false;
    }
}

public partial class StateMachine_State
{
    internal int current_state;
    internal int next_state;
    internal bool state_change_pending;
    internal bool processing;
}

public static partial class Globals
{
    public const int SM_ANY_STATE = -1;
}
