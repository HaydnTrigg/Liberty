pub struct FixedField;

impl FixedField {
    pub fn text(text: &str, limit: i32) -> String {
        let units: Vec<u16> = text.encode_utf16().collect();
        let end = units.iter().position(|&unit| unit == 0);
        let length = (match end {
            Some(end) => end,
            None => units.len(),
        } as i32)
            .min(limit);
        String::from_utf16_lossy(&units[..length as usize])
    }
}
