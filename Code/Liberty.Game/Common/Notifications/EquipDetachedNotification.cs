namespace Liberty.Game.Common.Notifications;

public sealed class EquipDetachedNotification(AttachedEquip equip) : Notification
{
    public AttachedEquip Equip { get; } = equip;
}
