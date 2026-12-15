namespace Liberty.Game.Common.Notifications;

public sealed class TractoredLootArrivedNotification(TractorArm arm) : Notification
{
    public TractorArm Arm { get; } = arm;
}
