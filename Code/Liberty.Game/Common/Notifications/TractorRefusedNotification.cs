namespace Liberty.Game.Common.Notifications;

public sealed class TractorRefusedNotification(TractorFailureCode code) : Notification
{
    public TractorFailureCode Code { get; } = code;
}
