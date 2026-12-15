namespace Liberty.Game.Common.Notifications;

public sealed class SystemGateNotification(Solar.GateNotice notice) : Notification
{
    public Solar.GateNotice Notice { get; } = notice;
}
