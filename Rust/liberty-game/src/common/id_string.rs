use crate::common::NicknameId;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct IdString {
    pub id: u32,
}

impl IdString {
    pub fn new() -> Self {
        let mut value = Self { id: 0 };
        value.clear();
        value
    }
    pub fn new_name(name: Option<&str>) -> Self {
        Self {
            id: NicknameId::create(name),
        }
    }
    pub fn copy_from(&mut self, name: Option<&str>) {
        self.id = NicknameId::create(name);
    }
    pub fn get_id(&self) -> u32 {
        self.id
    }
    pub fn clear(&mut self) {
        self.id = 0;
    }
    pub fn is_empty(&self) -> bool {
        self.id == 0
    }
    pub fn get_string(&self) -> String {
        format!("0x{:x}", self.id)
    }
}

impl PartialEq for IdString {
    fn eq(&self, other: &Self) -> bool {
        self.id == other.id
    }
}

impl Eq for IdString {}

impl Hash for IdString {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (self.id as i32).hash(state);
    }
}

impl From<&str> for IdString {
    fn from(value: &str) -> IdString {
        IdString::new_name(Some(value))
    }
}
