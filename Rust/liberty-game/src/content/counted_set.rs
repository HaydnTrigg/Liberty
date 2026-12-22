use indexmap::IndexMap;
use std::cell::RefCell;
use std::hash::Hash;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CountedSet<TKey> {
    pub this: Weak<Self>,
    counts: RefCell<IndexMap<TKey, i32>>,
}

impl<TKey: Hash + Eq + Clone + 'static> CountedSet<TKey> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            counts: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count(&self) -> i32 {
        self.counts.borrow().len() as i32
    }
    pub fn contains(&self, key: &TKey) -> bool {
        self.counts.borrow().contains_key(key)
    }
    pub fn r#use(&self, key: &TKey) {
        let mut counts = self.counts.borrow_mut();
        let count = counts.get(key).copied().unwrap_or(0).wrapping_add(1);
        counts.insert(key.clone(), count);
    }
    pub fn release(&self, key: &TKey) -> i32 {
        let mut counts = self.counts.borrow_mut();
        let Some(mut count) = counts.get(key).copied() else {
            return 0;
        };
        count = count.wrapping_sub(1);
        if count == 0 {
            counts.shift_remove(key);
        } else {
            counts.insert(key.clone(), count);
        }
        count
    }
}
