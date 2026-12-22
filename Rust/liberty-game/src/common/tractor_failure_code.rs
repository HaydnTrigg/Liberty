#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TractorFailureCode {
    #[default]
    Ok = 0,
    NoTarget = 1,
    OutOfRange = 2,
    NoCargoRoom = 3,
    NoBatteryRoom = 4,
    NoRepairKitRoom = 5,
    NoAmmoRoom = 6,
}
