use std::ops::{Deref, DerefMut};

use super::{ISerialNumbered, IdentityKey, ValueHash};

pub struct SerialSet<T> {
    hash: ValueHash<T>,
}

impl<T: Clone + ISerialNumbered + IdentityKey> SerialSet<T> {
    fn are_equal(first: &T, second: &T) -> bool {
        first.is_same(second)
    }

    pub fn element_to_hash_index(&self, element: &T) -> i32 {
        ValueHash::fast_hash_index(element.serial_number())
    }

    pub fn add_element(&mut self, element: T) {
        let hash_index = self.element_to_hash_index(&element);
        self.hash.add_with_hash_index(element, hash_index);
    }

    pub fn remove_element(&mut self, element: &T) {
        let hash_index = self.element_to_hash_index(element) as u32;
        self.hash.remove_with_hash_index(element, hash_index);
    }

    pub fn new(initial_size: i32) -> SerialSet<T> {
        SerialSet {
            hash: ValueHash::new(initial_size, Self::are_equal),
        }
    }
}

impl<T> Deref for SerialSet<T> {
    type Target = ValueHash<T>;

    fn deref(&self) -> &ValueHash<T> {
        &self.hash
    }
}

impl<T> DerefMut for SerialSet<T> {
    fn deref_mut(&mut self) -> &mut ValueHash<T> {
        &mut self.hash
    }
}
