#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum SubSolverStatus {
    #[default]
    Usable = 0,
    Unusable = 1,
    JustFailed = 2,
}
