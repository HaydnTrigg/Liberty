use crate::common::ResourceStrings;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WString {
    pub this: Weak<Self>,
    pub value: RefCell<Option<String>>,
    pub capacity: Cell<u32>,
}

impl WString {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            value: RefCell::new(Default::default()),
            capacity: Cell::new(Default::default()),
        })
    }
    pub fn new_text(text: Option<&str>) -> Rc<Self> {
        let text_string = WString::new();
        text_string.assign(text, !0u32);
        text_string
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.destroy();
    }
    pub fn copy_from(&self, other: &Rc<WString>) {
        let value = other.value.borrow().clone();
        self.assign(value.as_deref(), !0u32);
    }
    pub fn copy_from_text(&self, text: Option<&str>) {
        self.assign(text, !0u32);
    }
    pub fn destroy(&self) {
        if self.value.borrow().is_some() {
            *self.value.borrow_mut() = None;
            self.capacity.set(0);
        }
    }
    pub fn clear(&self) {
        let has_text = self
            .value
            .borrow()
            .as_ref()
            .is_some_and(|value| !value.is_empty());
        if has_text {
            *self.value.borrow_mut() = Some(String::new());
        }
    }
    pub fn reserve(&self, count: u32) {
        if count > self.capacity.get() {
            if self.value.borrow().is_none() {
                *self.value.borrow_mut() = Some(String::new());
            }
            self.capacity.set(count);
        }
    }
    pub fn empty(&self) -> bool {
        self.value
            .borrow()
            .as_ref()
            .is_none_or(|value| value.is_empty())
    }
    pub fn required_text(&self) -> String {
        self.value
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The string has no text."))
    }
    pub fn length(&self) -> u32 {
        self.value.borrow().as_deref().map_or(0, utf16_length)
    }
    pub fn append(&self, text: String) {
        let count = utf16_length(&text);
        if count > 0 {
            let start = self.length();
            self.reserve(start + count + 1);
            self.value
                .borrow_mut()
                .get_or_insert_with(String::new)
                .push_str(&text);
        }
    }
    pub fn add_assign(&self, text: &str) {
        self.append(text.to_string());
    }
    pub fn not_equal(&self, text: Option<&str>) -> bool {
        let value = self.value.borrow();
        if value.is_none() && text.is_none() {
            return false;
        }
        text.unwrap_or("") != value.as_deref().unwrap_or("")
    }
    pub fn assign(&self, text: Option<&str>, length: u32) {
        if let Some(text) = text {
            let mut length = length;
            let text_length = utf16_length(text);
            if length == !0u32 {
                length = text_length;
            }
            self.reserve(length + 1);
            let value = if length < text_length {
                utf16_prefix(text, length as usize)
            } else {
                text.to_string()
            };
            *self.value.borrow_mut() = Some(value);
        } else {
            self.clear();
        }
    }
    pub fn assign_resource(text: &Rc<WString>, id: StringId) {
        let buffer = ResourceStrings::load(id, 4096);
        if buffer.is_empty() {
            text.assign(Some("IDS?"), !0u32);
        } else {
            text.assign(Some(&buffer), utf16_length(&buffer));
        }
    }
}

pub(crate) fn utf16_length(text: &str) -> u32 {
    text.encode_utf16().count() as u32
}

pub(crate) fn utf16_prefix(text: &str, length: usize) -> String {
    let units: Vec<u16> = text.encode_utf16().take(length).collect();
    String::from_utf16_lossy(&units)
}

pub(crate) fn utf16_substring(text: &str, start: usize, length: usize) -> String {
    let units: Vec<u16> = text.encode_utf16().skip(start).take(length).collect();
    String::from_utf16_lossy(&units)
}
