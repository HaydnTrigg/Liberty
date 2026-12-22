#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TextJustify {
    #[default]
    Left = 0,
    Center = 1,
    Right = 2,
}
