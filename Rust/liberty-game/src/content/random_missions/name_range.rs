use crate::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NameRange {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub ranges: RefCell<Vec<(StringId, StringId)>>,
}

impl NameRange {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(Default::default()),
            ranges: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, first: StringId, last: StringId) {
        self.ranges.borrow_mut().push((first, last));
        self.count.set(
            self.count
                .get()
                .wrapping_add(last.0.wrapping_sub(first.0).wrapping_add(1) as i32),
        );
    }
    pub fn get(&self, index: u32) -> StringId {
        let mut index = index;
        if index >= self.count.get() as u32 {
            return StringId::None;
        }
        let ranges = self.ranges.borrow();
        let mut range = 0usize;
        let mut size = ranges[range]
            .1
            .0
            .wrapping_sub(ranges[range].0.0)
            .wrapping_add(1);
        while size <= index {
            range += 1;
            index = index.wrapping_sub(size);
            size = ranges[range]
                .1
                .0
                .wrapping_sub(ranges[range].0.0)
                .wrapping_add(1);
        }
        StringId(ranges[range].0.0.wrapping_add(index))
    }
    pub fn empty(&self) -> bool {
        self.count.get() == 0
    }
}
