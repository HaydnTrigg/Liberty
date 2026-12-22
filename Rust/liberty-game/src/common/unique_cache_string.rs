use crate::common::StringCache;
use std::fmt;

#[derive(Clone, Default)]
pub struct UniqueCacheString {
    pub value: String,
}

impl UniqueCacheString {
    pub fn new() -> Self {
        Self {
            value: StringCache::allocate(Some(""), false),
        }
    }
    pub fn new_text(text: Option<&str>) -> Self {
        Self {
            value: StringCache::allocate(text, true),
        }
    }
    pub fn value(&self) -> String {
        self.value.clone()
    }
    pub fn set_value(&mut self, value: String) {
        self.value = value;
    }
}

impl fmt::Display for UniqueCacheString {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str(&self.value)
    }
}

impl From<&str> for UniqueCacheString {
    fn from(value: &str) -> UniqueCacheString {
        UniqueCacheString::new_text(Some(value))
    }
}
