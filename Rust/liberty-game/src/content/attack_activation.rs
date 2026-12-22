#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AttackActivation {
    #[default]
    None = 0,
    Location = 1,
    Time = 2,
}
