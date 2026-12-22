#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PromptAnswer {
    #[default]
    No = 0,
    Yes = 1,
    FirstChoice = 2,
    SecondChoice = 3,
}
