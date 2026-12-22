#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionTriggerState {
    #[default]
    Active = 0,
    Inactive = 1,
    Complete = 2,
}
