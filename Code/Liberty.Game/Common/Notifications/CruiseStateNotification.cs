namespace Liberty.Game.Common.Notifications;

public sealed class CruiseStateNotification(EngineEquip.CruiseState state) : Notification
{
    public EngineEquip.CruiseState State { get; } = state;
}
