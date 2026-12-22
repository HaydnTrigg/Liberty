use crate::GameRandom;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WeightedList<T> {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<(T, f32)>>,
    pub phantom_t: PhantomData<T>,
}

impl<T: 'static> WeightedList<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
            phantom_t: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pick(&self) -> i32 {
        let entries = self.base.borrow();
        let mut sum = 0.0f32;
        for entry in entries.iter() {
            sum += entry.1;
        }
        if sum == 0.0 {
            return -1;
        }

        let pick = GameRandom::next_single() * sum;
        sum = 0.0;
        for index in 0..entries.len() {
            sum += entries[index].1;
            if pick <= sum {
                return index as i32;
            }
        }
        -1
    }
}
