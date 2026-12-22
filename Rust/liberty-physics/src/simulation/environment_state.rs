#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum EnvironmentState {
    #[default]
    Psi = 0,
    PsiHull = 1,
    PsiShort = 2,
    PsiCritical = 3,
    AnyTime = 4,
}
