use std::cell::RefCell;

use indexmap::IndexMap;

use crate::ThnValue;

pub struct ThnTable {
    entries: RefCell<IndexMap<ThnValue, ThnValue>>,
}

impl ThnTable {
    pub fn new(_capacity: i32) -> ThnTable {
        ThnTable {
            entries: RefCell::new(IndexMap::new()),
        }
    }

    pub fn get(&self, key: &ThnValue) -> ThnValue {
        self.entries.borrow().get(key).cloned().unwrap_or_default()
    }

    pub fn entries(&self) -> Vec<(ThnValue, ThnValue)> {
        self.entries
            .borrow()
            .iter()
            .map(|(key, value)| (key.clone(), value.clone()))
            .collect()
    }

    pub(crate) fn set(&self, key: ThnValue, value: ThnValue) {
        if value.is_nil() {
            self.entries.borrow_mut().shift_remove(&key);
        } else {
            self.entries.borrow_mut().insert(key, value);
        }
    }
}
