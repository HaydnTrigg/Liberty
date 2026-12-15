namespace Liberty.Game.Common.Notifications;

public sealed class EquipDebrisNotification(AttachedEquip equip) : Notification
{
    public AttachedEquip Equip { get; } = equip;
}
