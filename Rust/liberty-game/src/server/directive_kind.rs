#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum DirectiveKind {
    #[default]
    Cancel = 0,
    Delay = 1,
    Dock = 2,
    Follow = 3,
    Goto = 4,
    Idle = 5,
}
