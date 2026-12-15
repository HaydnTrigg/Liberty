namespace Liberty.Game.Common.Notifications;

public sealed class CollisionGroupVanishedNotification(CollisionGroupInstance group) : Notification
{
    public CollisionGroupInstance Group { get; } = group;
}
