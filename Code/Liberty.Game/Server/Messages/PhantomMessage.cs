using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Messages;

public abstract class PhantomMessage : ControllerMessage
{
    public ObjectId Object;
    public required Phantom.Listener Phantom;
    public SystemId System;
}
