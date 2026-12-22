#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum Visibility {
    #[default]
    Undetermined,

    NotVisible,

    SubPixel,

    PartiallyVisible,

    FullyVisible,
}
