
namespace Liberty.Game.Common;

public partial interface MessageHandler
{
    MessageHandler_State MessageHandler_state { get; }

    ref IMessageRouter? router => ref MessageHandler_state.router;

    void receive_message(StateMachineMessage? message);

    uint get_id();

    static uint get_id(MessageHandler self)
    {
        return self.MessageHandler_state.id;
    }
}

public partial class MessageHandler_State
{
    internal IMessageRouter? router;
    internal uint id;
}
