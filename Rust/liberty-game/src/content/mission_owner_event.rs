#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionOwnerEvent {
    #[default]
    State = 0,
    End = 1,
}
