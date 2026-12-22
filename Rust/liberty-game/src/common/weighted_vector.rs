use crate::GameRandom;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WeightedVector<T> {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<(T, f32)>>,
    pub phantom_t: PhantomData<T>,
}

impl<T: 'static> WeightedVector<T> {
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
    pub fn get_sum_of_weights(&self) -> f32 {
        let mut sum = 0.0;
        for (_, weight) in self.base.borrow().iter() {
            sum += *weight;
        }
        sum
    }
    pub fn pick(&self) -> i32 {
        let sum = self.get_sum_of_weights();
        if sum == 0.0 {
            return -1;
        }
        let pick = GameRandom::next_single() * sum;
        let mut total = 0.0;
        for (index, (_, weight)) in self.base.borrow().iter().enumerate() {
            total += *weight;
            if pick <= total {
                return index as i32;
            }
        }
        -1
    }
}

impl<T: Clone + 'static> WeightedVector<T> {
    pub fn duplicate(&self) -> Rc<WeightedVector<T>> {
        let copy = WeightedVector::new();
        *copy.base.borrow_mut() = self.base.borrow().clone();
        copy
    }
    pub fn copy_from(&self, other: &Rc<WeightedVector<T>>) {
        let items = if std::ptr::eq(self, Rc::as_ptr(other)) {
            Vec::new()
        } else {
            other.base.borrow().clone()
        };
        let mut base = self.base.borrow_mut();
        base.clear();
        base.extend(items);
    }
}
