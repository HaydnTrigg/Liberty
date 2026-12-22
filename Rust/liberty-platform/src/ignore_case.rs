use std::cmp::Ordering;
use std::hash::{Hash, Hasher};

pub fn to_upper_ordinal(character: char) -> char {
    if character.is_ascii() {
        return character.to_ascii_uppercase();
    }
    let mut upper = character.to_uppercase();
    match (upper.next(), upper.next()) {
        (Some(single), None) => single,
        _ => character,
    }
}

fn upper_units(text: &str) -> impl Iterator<Item = u16> + '_ {
    text.chars().flat_map(|character| {
        let mut buffer = [0u16; 2];
        let units = to_upper_ordinal(character).encode_utf16(&mut buffer).len();
        (0..units).map(move |index| buffer[index])
    })
}

pub fn eq_ignore_case(left: &str, right: &str) -> bool {
    if left.is_ascii() && right.is_ascii() {
        return left.eq_ignore_ascii_case(right);
    }
    upper_units(left).eq(upper_units(right))
}

pub fn compare_ignore_case(left: &str, right: &str) -> Ordering {
    upper_units(left).cmp(upper_units(right))
}

pub fn starts_with_ignore_case(text: &str, prefix: &str) -> bool {
    let mut units = upper_units(text);
    upper_units(prefix).all(|unit| units.next() == Some(unit))
}

pub fn ends_with_ignore_case(text: &str, suffix: &str) -> bool {
    let text: Vec<u16> = upper_units(text).collect();
    let suffix: Vec<u16> = upper_units(suffix).collect();
    text.ends_with(&suffix)
}

pub fn find_ignore_case(text: &str, value: &str) -> Option<usize> {
    let needle: Vec<u16> = upper_units(value).collect();
    let mut offsets = Vec::new();
    let mut units = Vec::new();
    for (offset, character) in text.char_indices() {
        let mut buffer = [0u16; 2];
        for &unit in to_upper_ordinal(character).encode_utf16(&mut buffer).iter() {
            offsets.push(offset);
            units.push(unit);
        }
    }
    if needle.is_empty() {
        return Some(0);
    }
    units
        .windows(needle.len())
        .position(|window| window == needle.as_slice())
        .map(|index| offsets[index])
}

pub fn hash_ignore_case<H: Hasher>(text: &str, state: &mut H) {
    for unit in upper_units(text) {
        unit.hash(state);
    }
}

#[derive(Clone, Debug, Default)]
pub struct IgnoreCase(pub String);

impl IgnoreCase {
    pub fn new(text: &str) -> Self {
        Self(text.to_string())
    }
}

impl From<&str> for IgnoreCase {
    fn from(text: &str) -> Self {
        Self::new(text)
    }
}

impl PartialEq for IgnoreCase {
    fn eq(&self, other: &Self) -> bool {
        eq_ignore_case(&self.0, &other.0)
    }
}

impl Eq for IgnoreCase {}

impl Hash for IgnoreCase {
    fn hash<H: Hasher>(&self, state: &mut H) {
        hash_ignore_case(&self.0, state);
    }
}

impl PartialOrd for IgnoreCase {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for IgnoreCase {
    fn cmp(&self, other: &Self) -> Ordering {
        compare_ignore_case(&self.0, &other.0)
    }
}
