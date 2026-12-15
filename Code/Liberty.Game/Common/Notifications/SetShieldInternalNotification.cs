namespace Liberty.Game.Common.Notifications;

public sealed class SetShieldInternalNotification(bool online) : Notification
{
    public bool Online { get; } = online;
}
