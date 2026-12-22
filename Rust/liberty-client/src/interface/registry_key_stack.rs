use crate::common::registry_store::RegistryStore;
use crate::common::registry_store::RegistryValue;
use liberty_files::ini::Numbers;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

fn sub_key(parent: &str, name: Option<&str>) -> String {
    let name = name.unwrap_or_default().trim_end_matches('\\');
    if name.is_empty() {
        parent.to_string()
    } else {
        format!("{parent}\\{name}")
    }
}

#[derive(Default)]
pub struct RegistryKeyStack {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub keys: RefCell<Vec<Option<String>>>,
}

impl RegistryKeyStack {
    pub const MAX_KEYS: i32 = 32;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(0),
            keys: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.close();
    }
    pub fn dispose(&self) {
        self.delete();
    }
    pub fn set_root(&self, root: Option<&str>) {
        self.close();
        self.push(root);
    }
    pub fn top(&self) -> Option<String> {
        self.keys.borrow().last().cloned().flatten()
    }
    pub fn push(&self, key: Option<&str>) {
        self.keys.borrow_mut().push(key.map(str::to_string));
        self.count.set(self.count.get() + 1);
    }
    pub fn pop(&self) -> Option<String> {
        let key = self.keys.borrow_mut().pop()?;
        self.count.set(self.count.get() - 1);
        key
    }
    pub fn close_top(&self) {
        self.pop();
    }
    pub fn close(&self) {
        self.keys.borrow_mut().clear();
        self.count.set(0);
    }
    fn push_sub_key(&self, name: Option<&str>, find: fn(&str) -> bool) -> Option<String> {
        let parent = self.top()?;
        if self.count.get() >= Self::MAX_KEYS {
            return None;
        }

        let key = sub_key(&parent, name);
        if !find(&key) {
            return None;
        }
        self.push(Some(&key));
        Some(key)
    }
    pub fn value(&self, name: Option<&str>) -> Option<RegistryValue> {
        RegistryStore::get_value(&self.top()?, name.unwrap_or_default())
    }
    pub fn set_value(&self, name: Option<&str>, value: RegistryValue) {
        if let Some(key) = self.top() {
            RegistryStore::set_value(&key, name.unwrap_or_default(), value);
        }
    }
    pub fn open(&self, name: Option<&str>) -> Option<String> {
        self.push_sub_key(name, RegistryStore::open_key)
    }
    pub fn create(&self, name: Option<&str>) -> Option<String> {
        self.push_sub_key(name, RegistryStore::create_key)
    }
    pub fn remove(&self, name: Option<&str>) -> bool {
        let Some(parent) = self.top() else {
            return false;
        };
        RegistryStore::delete_key(&sub_key(&parent, name)).unwrap_or(false)
    }
    pub fn get_string_size(&self, name: Option<&str>) -> i32 {
        match self.value(name) {
            Some(RegistryValue::String(text)) => text.encode_utf16().count() as i32 + 1,
            _ => -1,
        }
    }
    pub fn get_string(&self, name: Option<&str>, buffer: &mut String, size: u32) -> i32 {
        let Some(RegistryValue::String(text)) = self.value(name) else {
            return -1;
        };
        let length = text.encode_utf16().count() as i32 + 1;
        if length as u32 > size {
            return -1;
        }
        *buffer = text;
        length
    }
    pub fn get_int(&self, name: Option<&str>, value: &mut i32) -> bool {
        const SIZE: usize = 32 - 1;
        match self.value(name) {
            Some(RegistryValue::DWord(data)) => *value = data,
            Some(RegistryValue::String(text)) if text.encode_utf16().count() < SIZE => {
                *value = Numbers::parse_clamped_int(&text)
            }
            _ => return false,
        }
        true
    }
    pub fn set_string(&self, name: Option<&str>, value: &str) {
        self.set_value(name, RegistryValue::String(value.to_string()));
    }
    pub fn set_int(&self, name: Option<&str>, value: i32) {
        self.set_value(name, RegistryValue::DWord(value));
    }
}
