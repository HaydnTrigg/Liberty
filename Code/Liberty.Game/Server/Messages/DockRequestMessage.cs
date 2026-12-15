namespace Liberty.Game.Server.Messages;

public sealed class DockRequestMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Target;
    public SystemId System;
    public bool NoTimeout;
}
