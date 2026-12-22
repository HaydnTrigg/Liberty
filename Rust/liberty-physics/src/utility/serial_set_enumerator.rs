use std::marker::PhantomData;

use super::ValueHash;

pub struct SerialSetEnumerator<T> {
    index: i32,
    marker: PhantomData<fn() -> T>,
}

impl<T: Clone> SerialSetEnumerator<T> {
    pub fn new(hash: &ValueHash<T>) -> SerialSetEnumerator<T> {
        SerialSetEnumerator {
            index: hash.slot_count() - 1,
            marker: PhantomData,
        }
    }

    pub fn get_next_element(&mut self, hash: &ValueHash<T>) -> Option<T> {
        loop {
            if self.index < 0 {
                return None;
            }
            let element = hash.element_at(self.index);
            self.index -= 1;
            if element.is_some() {
                return element;
            }
        }
    }
}
