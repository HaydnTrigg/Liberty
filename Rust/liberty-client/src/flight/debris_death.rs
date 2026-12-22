#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DebrisDeath {
    #[default]
    Exploding = 0,
    Vanishing = 1,
}
