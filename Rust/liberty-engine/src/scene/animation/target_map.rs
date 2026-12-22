use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

use super::{Target, TargetAffectors, TargetAffectorsRef};

pub(crate) struct TargetMap {
    entries: RefCell<Vec<(Target, TargetAffectorsRef)>>,
}

impl TargetMap {
    pub(crate) fn new() -> TargetMap {
        TargetMap {
            entries: RefCell::new(Vec::new()),
        }
    }

    fn binary_search(
        entries: &[(Target, TargetAffectorsRef)],
        key: &Target,
    ) -> Result<usize, usize> {
        let mut low = 0usize;
        let mut high = entries.len();
        while low < high {
            let middle = low + (high - low) / 2;
            match entries[middle].0.compare_to(key) {
                Ordering::Equal => return Ok(middle),
                Ordering::Less => low = middle + 1,
                Ordering::Greater => high = middle,
            }
        }
        Err(low)
    }

    pub(crate) fn count(&self) -> i32 {
        self.entries.borrow().len() as i32
    }

    pub(crate) fn try_get_value(&self, key: &Target) -> Option<TargetAffectorsRef> {
        let entries = self.entries.borrow();
        match Self::binary_search(&entries, key) {
            Ok(index) if entries[index].0.equals(key) => Some(entries[index].1.clone()),
            _ => None,
        }
    }

    pub(crate) fn get_or_add(&self, key: &Target) -> TargetAffectorsRef {
        if let Some(value) = self.try_get_value(key) {
            return value;
        }
        let mut entries = self.entries.borrow_mut();
        let value = Rc::new(TargetAffectors::new());
        match Self::binary_search(&entries, key) {
            Err(index) => entries.insert(index, (key.clone(), value.clone())),
            Ok(_) => panic!("Index must be within the bounds of the List. (Parameter 'index')"),
        }
        value
    }

    pub(crate) fn remove(&self, key: &Target) {
        let mut entries = self.entries.borrow_mut();
        if let Ok(index) = Self::binary_search(&entries, key)
            && entries[index].0.equals(key)
        {
            entries.remove(index);
        }
    }

    pub(crate) fn first_key(&self) -> Option<Target> {
        self.entries.borrow().first().map(|entry| entry.0.clone())
    }

    pub(crate) fn next_key(&self, after: &Target) -> Option<Target> {
        let entries = self.entries.borrow();
        let index = match Self::binary_search(&entries, after) {
            Ok(index) => index + 1,
            Err(index) => index,
        };
        entries.get(index).map(|entry| entry.0.clone())
    }
}
