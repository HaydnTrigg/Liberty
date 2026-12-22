#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum UpdateLevel {
    #[default]
    Full = 0,
    NoScanner = 1,
    Dumb = 2,
}
