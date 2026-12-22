use crate::common::StringCache;
use std::fmt;

#[derive(Clone, Default)]
pub struct CacheString {
    pub value: String,
}

impl CacheString {
    pub fn new() -> Self {
        let mut value = Self {
            value: String::new(),
        };
        value.clear();
        value
    }
    pub fn new_text(text: Option<&str>) -> Self {
        Self {
            value: StringCache::allocate(text, false),
        }
    }
    pub fn get_string(&self) -> String {
        self.value.clone()
    }
    pub fn value(&self) -> String {
        self.value.clone()
    }
    pub fn set_value(&mut self, value: String) {
        self.value = value;
    }
    pub fn clear(&mut self) {
        self.value = StringCache::with_empty_string(|empty| empty.borrow().clone());
    }
}

impl fmt::Display for CacheString {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str(&self.value)
    }
}

impl From<&str> for CacheString {
    fn from(value: &str) -> CacheString {
        CacheString::new_text(Some(value))
    }
}
