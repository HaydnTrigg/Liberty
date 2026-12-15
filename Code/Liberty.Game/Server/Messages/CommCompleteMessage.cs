namespace Liberty.Game.Server.Messages;

public sealed class CommCompleteMessage : ControllerMessage
{
    public ObjectId Sender;
    public ObjectId Receiver;
    public SystemId System;
    public uint Line;
    public CommResult Result;
}
