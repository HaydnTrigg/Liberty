#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PromptKind {
    #[default]
    TextEntry = 0,
    YesNo = 1,
    Choice = 2,
}
