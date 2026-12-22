#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum LoadSaveMode {
    #[default]
    None = 0,
    Load = 1,
    Save = 2,
    StoryLoad = 3,
}
