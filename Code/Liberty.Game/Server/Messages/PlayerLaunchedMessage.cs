namespace Liberty.Game.Server.Messages;

public sealed class PlayerLaunchedMessage : ControllerMessage
{
    public SystemId System;
    public ClientId Client;
    public ObjectId DockObject;
    public int DockIndex;
}
