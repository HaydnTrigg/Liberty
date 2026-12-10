
namespace Liberty.Game.Common;

public abstract partial class IMessageRouter
{
    public abstract void send_message(StateMachineMessage? message, float delay, uint receiver, uint sender, int state);

    public abstract uint register_handler(MessageHandler? handler);

    public abstract void unregister_handler(MessageHandler? handler);

    public abstract MessageHandler? find_handler(uint id);
}
