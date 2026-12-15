namespace Liberty.Game.Common.Notifications;

public sealed class CollisionGroupDetachedNotification(CollisionGroupInstance group) : Notification
{
    public CollisionGroupInstance Group { get; } = group;
}
