use crate::Log;

pub struct HResult;

impl HResult {
    pub const OK: i32 = 0;

    pub const FAIL: i32 = 0x80004005_u32 as i32;

    #[track_caller]
    pub fn check(result: i32, what: &str) -> bool {
        if result >= 0 {
            return true;
        }
        Log::error(&format!("{what} failed: 0x{result:08X}"));
        false
    }
}
