#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GunFireCheck {
    #[default]
    Inactive = 0,
    CanFire = 1,
    NoTarget = 2,
    Powered = 3,
    NoAmmo = 4,
    OutOfRange = 5,
    Blocked = 6,
}
