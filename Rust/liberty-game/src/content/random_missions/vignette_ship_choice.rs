use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteShipChoice {
    pub this: Weak<Self>,
    pub rank: Cell<i32>,
    pub count: Cell<i32>,
}

impl VignetteShipChoice {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rank: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn new_rank_count(rank: i32, count: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rank: Cell::new(rank),
            count: Cell::new(count),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<VignetteShipChoice>) {
        self.rank.set(other.rank.get());
        self.count.set(other.count.get());
    }
}
