#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EquipmentValueType {
    #[default]
    Power = 0,
    HullDamage = 1,
    RefireDelay = 2,
    AmmoCount = 3,
    Capacity = 4,
    Range = 5,
    MunitionKind = 6,
    CargoScanRange = 7,
    MuzzleVelocity = 8,
    AutoTurret = 9,
    Seeking = 10,
    TargetId = 11,
}
