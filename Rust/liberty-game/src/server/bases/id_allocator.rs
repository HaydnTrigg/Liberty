use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct IdAllocator {
    pub this: Weak<Self>,
    used: RefCell<Vec<bool>>,
    last_allocated: Cell<u32>,
}

impl IdAllocator {
    const ID_COUNT: u32 = 4096;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            used: RefCell::new(vec![false; Self::ID_COUNT as usize]),
            last_allocated: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn allocate(&self) -> i32 {
        let mut used = self.used.borrow_mut();
        for step in 1..Self::ID_COUNT {
            let id = (self.last_allocated.get().wrapping_add(step)) % Self::ID_COUNT;
            if !used[id as usize] {
                used[id as usize] = true;
                self.last_allocated.set(id);
                return id as i32;
            }
        }
        -1
    }
    pub fn free(&self, id: u32) {
        if id < Self::ID_COUNT {
            self.used.borrow_mut()[id as usize] = false;
        }
    }
}
