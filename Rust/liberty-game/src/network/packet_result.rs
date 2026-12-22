#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PacketResult {
    #[default]
    Ok = 0,
    InvalidArgument = 1,
    WriteFailed = 2,
    ReadFailed = 3,
    TooLong = 4,
}
