
namespace Liberty.Game.Common;

public partial interface INotify
{
    public enum Event
    {
        DOCK_ANIMATION = 0,
        SYSTEM_GATE = 1,
        BAY_DOORS = 2,
        EQUIP_DECAYED = 3,
        CARGO_DECAYED = 4,
        EQUIP_DEBRIS = 5,
        EQUIP_DETACHED = 6,
        ARCH_GROUP_DETACHED = 7,
        ARCH_GROUP_VANISHED = 8,
        ARCH_GROUP_DAMAGED = 9,
        EQUIP_DISCONNECTING = 10,
        EQUIP_ACTIVATED = 11,
        EQUIP_DEACTIVATED = 12,
        ARCH_GROUP_DESTROYED = 13,
        CRUISE_STATE = 14,
        NOT_ENOUGH_POWER = 15,
        REMOVE_SHIELD_GENERATOR = 16,
        SET_SHIELD_INTERNAL = 17,
        SHIELD_OFFLINE = 18,
        UPDATE_SHIELD_HEALTH = 19,
        TRACTOR_REFUSED = 20,
        TRACTOR_ARM_FAILED = 21,
        TRACTOR_ARM_HOLDING = 23,
        TRACTORED_LOOT_ARRIVED = 24,
        COUNTERMEASURE_AUTOFIRE = 25,
    }

    void notify(INotify.Event @event, object? data);
}
