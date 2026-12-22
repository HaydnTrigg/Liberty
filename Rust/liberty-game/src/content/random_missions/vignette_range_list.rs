use crate::content::random_missions::VignetteRange;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteRangeList {
    pub this: Weak<Self>,
    pub ranges: RefCell<Vec<VignetteRange>>,
}

impl VignetteRangeList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ranges: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, other: &Rc<VignetteRangeList>) {
        let ranges = other.ranges.borrow().clone();
        for range in ranges {
            self.add_range(range);
        }
    }
    pub fn contains(&self, value: f32) -> bool {
        for range in self.ranges.borrow().iter() {
            if range.contains(value) {
                return true;
            }
        }
        false
    }
    pub fn overlaps(&self, other: VignetteRange) -> bool {
        for range in self.ranges.borrow().iter() {
            if range.overlaps(other) {
                return true;
            }
        }
        false
    }
    pub fn duplicate(&self) -> Rc<VignetteRangeList> {
        let copy = VignetteRangeList::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<VignetteRangeList>) {
        let ranges = other.ranges.borrow().clone();
        let mut own = self.ranges.borrow_mut();
        own.clear();
        own.extend(ranges);
    }
    pub fn add_range(&self, range: VignetteRange) {
        for existing in self.ranges.borrow().iter() {
            if *existing == range {
                return;
            }
        }
        self.ranges.borrow_mut().push(range);
    }
    pub fn shift(&self, range: VignetteRange) {
        if self.ranges.borrow().is_empty() {
            self.add_range(range);
            return;
        }
        for shifted_range in self.ranges.borrow_mut().iter_mut() {
            shifted_range.add_assign(range);
        }
    }
}
