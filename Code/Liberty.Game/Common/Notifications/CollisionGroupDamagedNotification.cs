namespace Liberty.Game.Common.Notifications;

public sealed class CollisionGroupDamagedNotification(CollisionGroupInstance group) : Notification
{
    public CollisionGroupInstance Group { get; } = group;
}
