use super::{IdentityKey, ValueHash, ValueHashStoreElement};

pub trait HashStoreKey: IdentityKey {
    fn key_number(&self) -> i32 {
        self.identity_hash()
    }
}

pub trait HashStoreValue: Clone {
    fn empty() -> Self;
    fn is_empty(&self) -> bool;
}

impl HashStoreValue for i32 {
    fn empty() -> i32 {
        0
    }

    fn is_empty(&self) -> bool {
        *self == 0
    }
}

impl<T: Clone> HashStoreValue for Option<T> {
    fn empty() -> Option<T> {
        None
    }

    fn is_empty(&self) -> bool {
        self.is_none()
    }
}

pub struct ValueHashStore<K, V> {
    pub size: i32,
    pub size_mask: i32,
    pub element_count: i32,
    pub elements: Vec<ValueHashStoreElement<K, V>>,
}

impl<K: Clone + HashStoreKey, V: HashStoreValue> ValueHashStore<K, V> {
    pub fn are_same_key(first: &Option<K>, second: &K) -> bool {
        first.as_ref().is_some_and(|first| first.is_same(second))
    }

    pub fn key_to_hash_index(key: &K) -> i32 {
        let key_number = key.key_number();
        ValueHash::hash_index_int(key_number)
    }

    pub fn is_empty(value: &V) -> bool {
        value.is_empty()
    }

    fn empty_elements(size: i32) -> Vec<ValueHashStoreElement<K, V>> {
        (0..size)
            .map(|_| ValueHashStoreElement {
                hash_index: 0,
                key: None,
                value: V::empty(),
            })
            .collect()
    }

    pub fn delete(&mut self) {
        self.elements = Vec::new();
    }

    pub fn new(size: i32) -> ValueHashStore<K, V> {
        ValueHashStore {
            size,
            size_mask: size - 1,
            element_count: 0,
            elements: Self::empty_elements(size),
        }
    }

    fn rehash(&mut self, new_size: i32) {
        let old_elements = std::mem::take(&mut self.elements);
        let old_size = self.size;

        self.size = new_size;
        self.size_mask = new_size - 1;
        self.elements = Self::empty_elements(new_size);

        let mut old_slot = 0usize;
        let old_element_count = self.element_count;
        let mut remaining = old_size - 1;
        while remaining >= 0 {
            let old_element = &old_elements[old_slot];
            if !Self::is_empty(&old_element.value) {
                self.add_with_hash_index(
                    old_element.key.clone(),
                    old_element.value.clone(),
                    old_element.hash_index as i32,
                );
            }
            old_slot += 1;
            remaining -= 1;
        }
        self.element_count = old_element_count;
    }

    pub fn add(&mut self, key: K, value: V) {
        let hash_index = Self::key_to_hash_index(&key);
        self.add_with_hash_index(Some(key), value, hash_index);
    }

    pub fn add_with_hash_index(&mut self, mut key: Option<K>, mut value: V, mut hash_index: i32) {
        if self.element_count + self.element_count >= self.size {
            self.rehash(self.size + self.size);
        }

        let mut ideal_slot = hash_index & self.size_mask;
        let mut slot = ideal_slot;
        self.element_count += 1;
        loop {
            let size_mask = self.size_mask;
            let entry = &mut self.elements[slot as usize];
            if entry.key.is_none() {
                break;
            }
            let entry_ideal_slot = (entry.hash_index & (size_mask as u32)) as i32;
            if ideal_slot >= entry_ideal_slot {
                slot = (slot + 1) & size_mask;
                continue;
            }

            let displaced_key = std::mem::replace(&mut entry.key, key);
            let displaced_value = std::mem::replace(&mut entry.value, value);
            let displaced_hash_index = entry.hash_index as i32;
            entry.hash_index = hash_index as u32;
            key = displaced_key;
            value = displaced_value;
            hash_index = displaced_hash_index;
            ideal_slot = entry_ideal_slot;
            slot = (slot + 1) & size_mask;
        }
        let entry = &mut self.elements[slot as usize];
        entry.key = key;
        entry.value = value;
        entry.hash_index = hash_index as u32;
    }

    pub fn remove(&mut self, key: &K) -> V {
        let hash_index = Self::key_to_hash_index(key);
        self.remove_with_hash_index(key, hash_index as u32)
    }

    pub fn remove_with_hash_index(&mut self, key: &K, hash_index: u32) -> V {
        let index = (hash_index & (self.size_mask as u32)) as i32;
        let mut slot = index;

        loop {
            let entry = &self.elements[slot as usize];
            if (entry.hash_index | ValueHash::TOUCH_BIT) == hash_index
                && Self::are_same_key(&entry.key, key)
            {
                break;
            }
            slot = (slot + 1) & self.size_mask;
        }
        let removed_value = self.elements[slot as usize].value.clone();
        self.element_count -= 1;
        let mut free_slot = slot;

        let mut ideal_slot_of_last_element = self.size_mask;
        if self.elements[self.size_mask as usize].key.is_some() {
            ideal_slot_of_last_element = (self.elements[self.size_mask as usize].hash_index
                & (self.size_mask as u32)) as i32;
        }

        slot = (slot + 1) & self.size_mask;
        loop {
            let next_entry = &self.elements[slot as usize];
            if next_entry.key.is_none() {
                break;
            }
            let ideal_slot = (next_entry.hash_index & (self.size_mask as u32)) as i32;

            let mut keep = false;
            if slot > free_slot {
                if ideal_slot < ideal_slot_of_last_element {
                    if ideal_slot > free_slot {
                        keep = true;
                    }
                } else if ideal_slot == ideal_slot_of_last_element
                    && ideal_slot <= slot
                    && ideal_slot > free_slot
                {
                    keep = true;
                }
            } else {
                if free_slot != self.size_mask {
                    break;
                }
                if ideal_slot < ideal_slot_of_last_element {
                    keep = true;
                }
            }

            if !keep {
                self.elements[free_slot as usize] = self.elements[slot as usize].clone();
                free_slot = slot;
            }
            slot = (slot + 1) & self.size_mask;
        }
        self.elements[free_slot as usize].key = None;
        self.elements[free_slot as usize].hash_index = 0;

        removed_value
    }

    pub fn find(&self, key: &K) -> V {
        let hash_index = Self::key_to_hash_index(key) as u32;
        self.find_with_hash_index(key, hash_index)
    }

    pub fn find_with_hash_index(&self, key: &K, hash_index: u32) -> V {
        match self.find_slot(key, hash_index) {
            Some(slot) => self.elements[slot].value.clone(),
            None => V::empty(),
        }
    }

    fn find_slot(&self, key: &K, hash_index: u32) -> Option<usize> {
        let mut slot = (hash_index & (self.size_mask as u32)) as i32;
        let mut searched_so_far = 0;

        loop {
            if searched_so_far >= self.size {
                break;
            }
            searched_so_far += 1;
            let entry = &self.elements[slot as usize];
            if Self::is_empty(&entry.value) {
                break;
            }
            if (entry.hash_index | ValueHash::TOUCH_BIT) != hash_index
                || !Self::are_same_key(&entry.key, key)
            {
                slot = (slot + 1) & self.size_mask;
                continue;
            }
            return Some(slot as usize);
        }
        None
    }

    pub fn change_value(&mut self, key: &K, new_value: V) {
        let hash_index = Self::key_to_hash_index(key) as u32;
        if let Some(slot) = self.find_slot(key, hash_index) {
            self.elements[slot].value = new_value;
        }
    }
}
