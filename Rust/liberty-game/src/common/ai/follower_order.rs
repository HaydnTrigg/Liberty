#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FollowerOrder {
    #[default]
    Regroup = 0,
    EndForceAttack = 1,
    ForceAttack = 2,
    RelayEndForceAttack = 3,
}
