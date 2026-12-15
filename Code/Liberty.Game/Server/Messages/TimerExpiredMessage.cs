namespace Liberty.Game.Server.Messages;

public sealed class TimerExpiredMessage : ControllerMessage
{
    public uint Id;
    public ReputationGroupId Group;

    public void CopyFrom(TimerExpiredMessage other)
    {
        Id = other.Id;
        Group = other.Group;
    }
}
