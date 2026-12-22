use std::rc::Rc;
use std::sync::atomic::{AtomicI32, Ordering};

use super::{MinHashElement, identity_hash, same};

pub trait IdentityKey {
    fn identity_hash(&self) -> i32;
    fn is_same(&self, other: &Self) -> bool;
}

impl<T: ?Sized> IdentityKey for Rc<T> {
    fn identity_hash(&self) -> i32 {
        identity_hash(self)
    }

    fn is_same(&self, other: &Rc<T>) -> bool {
        same(self, other)
    }
}

static SORT_COUNTER: AtomicI32 = AtomicI32::new(1);

pub struct MinHash<T> {
    pub bucket_count: u32,
    minimum_tree: Vec<Option<usize>>,
    pub buckets: Vec<Option<usize>>,
    free: Option<usize>,
    pool: Vec<MinHashElement<T>>,
    pub element_count: i32,
}

impl<T: Clone + IdentityKey> MinHash<T> {
    pub fn find_min_element(&self) -> Option<T> {
        self.minimum_tree[1].and_then(|minimum| self.pool[minimum].element.clone())
    }

    fn minimum(&self) -> usize {
        self.minimum_tree[1].expect("The hash is empty.")
    }

    pub fn find_min_value(&self) -> f32 {
        self.pool[self.minimum()].value
    }

    fn bucket_index(&self, key: &T) -> i32 {
        let identity_hash = key.identity_hash();
        let scaled = identity_hash.wrapping_mul(101) as u32;
        let mixed = (scaled >> 8).wrapping_add(identity_hash.wrapping_mul(1001) as u32);
        (mixed & (self.bucket_count.wrapping_sub(1))) as i32
    }

    pub fn new(size: i32) -> MinHash<T> {
        let bucket_count = size as u32;
        MinHash {
            bucket_count,
            minimum_tree: vec![None; (bucket_count * 2) as usize],
            buckets: vec![None; bucket_count as usize],
            free: None,
            pool: Vec::new(),
            element_count: 0,
        }
    }

    pub fn element(&self, element: usize) -> &MinHashElement<T> {
        &self.pool[element]
    }

    fn update_tree_for_new_minimum(&mut self, element: usize, index: i32) {
        let value = self.pool[element].value;
        let mut index = index + self.bucket_count as i32;
        self.minimum_tree[index as usize] = Some(element);
        let mut height = self.bucket_count >> 1;
        while height > 0 {
            index >>= 1;
            if let Some(minimum) = self.minimum_tree[index as usize]
                && value >= self.pool[minimum].value
            {
                break;
            }
            self.minimum_tree[index as usize] = Some(element);
            height >>= 1;
        }
    }

    fn is_less(&self, first: usize, second: usize) -> bool {
        let first = &self.pool[first];
        let second = &self.pool[second];
        first.value < second.value
            || (first.value == second.value && first.sort_index < second.sort_index)
    }

    fn update_tree_for_removed_minimum(&mut self, element: usize, index: i32) {
        let mut new_minimum = self.buckets[index as usize];
        if let Some(mut minimum) = new_minimum {
            let mut candidate = self.pool[minimum].next;
            while let Some(current) = candidate {
                if self.is_less(current, minimum) {
                    minimum = current;
                }
                candidate = self.pool[current].next;
            }
            new_minimum = Some(minimum);
        }
        self.minimum_tree[(self.bucket_count as i32 + index) as usize] = new_minimum;

        let mut index = index + self.bucket_count as i32;
        let mut height = self.bucket_count >> 1;
        while height > 0 {
            index >>= 1;
            if self.minimum_tree[index as usize] != Some(element) {
                break;
            }
            let left_child = (index * 2) as usize;
            let left = self.minimum_tree[left_child];
            let right = self.minimum_tree[left_child + 1];
            self.minimum_tree[index as usize] = match (left, right) {
                (None, _) => right,
                (Some(_), None) => left,
                (Some(left_element), Some(right_element)) => {
                    if self.is_less(left_element, right_element) {
                        left
                    } else {
                        right
                    }
                }
            };
            height >>= 1;
        }
    }

    pub fn clear(&mut self) {
        for bucket_index in 0..self.bucket_count as usize {
            while let Some(element) = self.buckets[bucket_index] {
                self.buckets[bucket_index] = self.pool[element].next;
                self.free_element(element);
            }
        }
        self.minimum_tree.fill(None);
        self.element_count = 0;
    }

    fn free_element(&mut self, element: usize) {
        self.pool[element].element = None;
        self.pool[element].next = self.free;
        self.free = Some(element);
    }

    pub fn add(&mut self, element: T, value: f32) {
        let bucket_index = self.bucket_index(&element);
        let new_element = match self.free {
            Some(free) => free,
            None => {
                self.pool.push(MinHashElement {
                    next: None,
                    value: 0.0,
                    sort_index: 0,
                    element: None,
                });
                self.pool.len() - 1
            }
        };
        self.free = self.pool[new_element].next;
        let entry = &mut self.pool[new_element];
        entry.element = Some(element);
        entry.sort_index = SORT_COUNTER.fetch_add(1, Ordering::Relaxed);
        entry.next = self.buckets[bucket_index as usize];
        self.buckets[bucket_index as usize] = Some(new_element);
        self.pool[new_element].value = value;
        self.element_count += 1;
        let bucket_minimum = self.minimum_tree[(self.bucket_count as i32 + bucket_index) as usize];
        if bucket_minimum.is_none_or(|minimum| value < self.pool[minimum].value) {
            self.update_tree_for_new_minimum(new_element, bucket_index);
        }
    }

    pub fn remove(&mut self, element: &T) {
        let bucket_index = self.bucket_index(element);
        let mut previous: Option<usize> = None;
        let mut current = self.buckets[bucket_index as usize];
        while let Some(entry) = current {
            if self.pool[entry]
                .element
                .as_ref()
                .is_some_and(|stored| stored.is_same(element))
            {
                let next = self.pool[entry].next;
                match previous {
                    Some(previous) => self.pool[previous].next = next,
                    None => self.buckets[bucket_index as usize] = next,
                }
                if self.minimum_tree[(self.bucket_count as i32 + bucket_index) as usize]
                    == Some(entry)
                {
                    self.update_tree_for_removed_minimum(entry, bucket_index);
                }
                self.free_element(entry);
                self.element_count -= 1;
                return;
            }
            previous = Some(entry);
            current = self.pool[entry].next;
        }
    }

    pub fn remove_min(&mut self) {
        if let Some(minimum) = self.find_min_element() {
            self.remove(&minimum);
        }
    }
}
