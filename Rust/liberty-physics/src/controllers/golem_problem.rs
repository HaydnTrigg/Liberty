#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum GolemProblem {
    #[default]
    FarDistance = 0,
    BigAngle = 1,
}
