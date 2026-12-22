#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum ResultCode {
    #[default]
    Fault = 0,
    Success = 1,
}
