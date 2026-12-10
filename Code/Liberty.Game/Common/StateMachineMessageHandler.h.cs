global using static Liberty.Game.Common.SM_MESSAGE_SCOPE;

namespace Liberty.Game.Common;

public enum SM_MESSAGE_SCOPE
{
    SM_SCOPE_ANY_STATE = 0,
    SM_SCOPE_CURRENT_STATE = 1,
    SM_SCOPE_GIVEN_STATE = 2,
}

public partial interface StateMachineMessageHandler : StateMachine, MessageHandler
{
    void send_delayed_message_to_me(StateMachineMessage? message, float delay, SM_MESSAGE_SCOPE scope, int state);
}
