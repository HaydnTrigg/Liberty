#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FireResult {
    #[default]
    ObjectDestroyed = 0,
    ObjectDisabled = 1,
    RefireDelay = 2,
    AmmoRequirements = 3,
    PowerRequirements = 4,
    GunAngle = 5,
    CruiseActive = 6,
    Tradelane = 7,
    CloakActive = 8,
    Success = 9,
}
