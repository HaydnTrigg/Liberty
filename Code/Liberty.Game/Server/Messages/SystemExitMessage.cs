namespace Liberty.Game.Server.Messages;

public sealed class SystemExitMessage : ControllerMessage
{
    public SystemId System;
    public SystemId ToSystem;
    public ClientId Client;
}
