namespace Liberty.Game.Server.Messages;

public sealed class ShipDestroyedMessage : ControllerMessage
{
    public SystemId System;
    public ClientId Client;
}
