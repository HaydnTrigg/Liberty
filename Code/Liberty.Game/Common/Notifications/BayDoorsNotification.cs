namespace Liberty.Game.Common.Notifications;

public sealed class BayDoorsNotification(bool open) : Notification
{
    public bool Open { get; } = open;
}
