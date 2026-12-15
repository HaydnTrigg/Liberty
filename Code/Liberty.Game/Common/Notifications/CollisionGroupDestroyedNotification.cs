namespace Liberty.Game.Common.Notifications;

public sealed class CollisionGroupDestroyedNotification(ushort group) : Notification
{
    public ushort Group { get; } = group;
}
