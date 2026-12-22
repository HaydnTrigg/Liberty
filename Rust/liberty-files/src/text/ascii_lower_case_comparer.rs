use std::cmp::Ordering;
use std::hash::{Hash, Hasher};

use super::AsciiCase;

pub struct AsciiLowerCaseComparer;

impl AsciiLowerCaseComparer {
    pub fn compare(left: &str, right: &str) -> i32 {
        for (left_unit, right_unit) in left.encode_utf16().zip(right.encode_utf16()) {
            let difference =
                AsciiCase::to_lower(left_unit) as i32 - AsciiCase::to_lower(right_unit) as i32;
            if difference != 0 {
                return difference;
            }
        }
        left.encode_utf16().count() as i32 - right.encode_utf16().count() as i32
    }

    pub fn equals(left: &str, right: &str) -> bool {
        AsciiCase::equals_ignore_case(left, right)
    }

    pub fn hash<H: Hasher>(text: &str, state: &mut H) {
        for unit in text.encode_utf16() {
            AsciiCase::to_lower(unit).hash(state);
        }
    }
}

#[derive(Clone, Debug, Default)]
pub struct AsciiLowerCaseKey(pub String);

impl AsciiLowerCaseKey {
    pub fn new(text: &str) -> Self {
        Self(text.to_string())
    }
}

impl PartialEq for AsciiLowerCaseKey {
    fn eq(&self, other: &Self) -> bool {
        AsciiLowerCaseComparer::equals(&self.0, &other.0)
    }
}

impl Eq for AsciiLowerCaseKey {}

impl Hash for AsciiLowerCaseKey {
    fn hash<H: Hasher>(&self, state: &mut H) {
        AsciiLowerCaseComparer::hash(&self.0, state);
    }
}

impl PartialOrd for AsciiLowerCaseKey {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for AsciiLowerCaseKey {
    fn cmp(&self, other: &Self) -> Ordering {
        AsciiLowerCaseComparer::compare(&self.0, &other.0).cmp(&0)
    }
}
