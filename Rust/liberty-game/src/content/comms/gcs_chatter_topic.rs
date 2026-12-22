#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GcsChatterTopic {
    #[default]
    SmallTalk = 0,
    WingStatus = 1,
    Rumor = 2,
}
