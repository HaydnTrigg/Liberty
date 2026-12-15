namespace Liberty.Game.Common.Notifications;

public sealed class DockAnimationNotification(bool opening) : Notification
{
    public bool Opening { get; } = opening;
}
