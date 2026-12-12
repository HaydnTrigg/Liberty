namespace Liberty.Game.Common;

public interface INotify
{
    public enum Event
    {
        DockAnimation = 0,
        SystemGate = 1,
        BayDoors = 2,
        EquipDecayed = 3,
        CargoDecayed = 4,
        EquipDebris = 5,
        EquipDetached = 6,
        CollisionGroupDetached = 7,
        CollisionGroupVanished = 8,
        CollisionGroupDamaged = 9,
        EquipDisconnecting = 10,
        EquipActivated = 11,
        EquipDeactivated = 12,
        CollisionGroupDestroyed = 13,
        CruiseState = 14,
        NotEnoughPower = 15,
        RemoveShieldGenerator = 16,
        SetShieldInternal = 17,
        ShieldOffline = 18,
        UpdateShieldHealth = 19,
        TractorRefused = 20,
        TractorArmFailed = 21,
        TractorArmHolding = 23,
        TractoredLootArrived = 24,
        CountermeasureAutoFire = 25,
    }

    void Notify(INotify.Event @event, object? data);
}
