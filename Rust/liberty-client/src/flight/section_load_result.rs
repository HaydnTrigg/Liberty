#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SectionLoadResult {
    #[default]
    Found = 0,
    CannotOpen = 1,
    NoSection = 2,
}
