namespace Liberty.Game.Common.Notifications;

public sealed class TractorArmFailedNotification(TractorArm arm) : Notification
{
    public TractorArm Arm { get; } = arm;
}
