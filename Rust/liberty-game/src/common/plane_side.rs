#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PlaneSide {
    #[default]
    Touching = 0,
    Front = 1,
    Behind = 2,
}
