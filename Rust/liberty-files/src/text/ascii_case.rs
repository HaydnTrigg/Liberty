pub struct AsciiCase;

impl AsciiCase {
    pub fn to_lower(character: u16) -> u16 {
        if (b'A' as u16..=b'Z' as u16).contains(&character) {
            character + 32
        } else {
            character
        }
    }

    pub fn equals_ignore_case(left: &str, right: &str) -> bool {
        left.eq_ignore_ascii_case(right)
    }
}
