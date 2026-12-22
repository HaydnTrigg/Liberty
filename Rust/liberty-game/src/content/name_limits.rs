pub struct NameLimits;

impl NameLimits {
    pub const NICKNAME: i32 = 47;
    pub const LONG_NAME: i32 = 63;
    pub const SHORT_NAME: i32 = 31;
    pub const FILE_NAME: i32 = 127;
    pub const MISSION_NAME: i32 = 59;
    pub const MISSION_TYPE: i32 = 23;
    pub const LINE: i32 = 255;
    pub fn cut(text: Option<&str>, max_length: i32) -> Option<String> {
        let text = text?;
        let units: Vec<u16> = text.encode_utf16().collect();
        if units.len() <= max_length as usize {
            return Some(text.to_string());
        }
        Some(String::from_utf16_lossy(&units[..max_length as usize]))
    }
}
