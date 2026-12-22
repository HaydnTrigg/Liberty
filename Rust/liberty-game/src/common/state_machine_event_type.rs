#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum StateMachineEventType {
    #[default]
    Enter = 0,
    Exit = 1,
    Message = 2,
    User = 3,
}
