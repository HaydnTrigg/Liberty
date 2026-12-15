namespace Liberty.Game.Server.Messages;

public sealed class JettisonMessage : ControllerMessage
{
    public ObjectId Ship;
    public GoodId Good;
    public uint Count;
}
