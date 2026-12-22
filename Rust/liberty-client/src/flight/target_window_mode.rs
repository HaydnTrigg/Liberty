#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TargetWindowMode {
    None = -1,
    #[default]
    ContactList = 0,
    Target = 1,
    Formation = 2,
    Busy = 3,
}
