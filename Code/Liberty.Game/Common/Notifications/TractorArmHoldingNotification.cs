namespace Liberty.Game.Common.Notifications;

public sealed class TractorArmHoldingNotification(TractorArm arm) : Notification
{
    public TractorArm Arm { get; } = arm;
}
