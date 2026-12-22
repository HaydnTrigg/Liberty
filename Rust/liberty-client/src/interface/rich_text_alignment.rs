#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum RichTextAlignment {
    #[default]
    Scroll = 0,
    Top = 1,
    Center = 2,
    Bottom = 3,
}
