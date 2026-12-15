using Liberty.Game.Common.Ai;

namespace Liberty.Game.Content.Messages;

public sealed class CombatStateMessage : ControllerMessage
{
    public CombatState Type;
    public ObjectId Sender;
    public ObjectId Receiver;
    public SystemId System;
}
