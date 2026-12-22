#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum ContactPointBreakStatus {
    #[default]
    Normal = 0,
    NeedsRecheck = 1,
}
