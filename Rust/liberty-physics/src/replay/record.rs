#[repr(u8)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Record {
    Call = 1,
    Result = 2,
    Callback = 3,
    Answer = 4,
    Snapshot = 5,
}
