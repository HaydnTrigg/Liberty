#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FireStyle {
    #[default]
    Multiple = 0,
    Single = 1,
}
