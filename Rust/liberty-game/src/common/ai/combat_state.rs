#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CombatState {
    #[default]
    Attacking = 0,
    TooHostile = 1,
    NoTarget = 2,
}
