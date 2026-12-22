use crate::flight::Effect;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectReference {
    pub this: Weak<Self>,
    pub effect: RefCell<Option<Rc<dyn Effect>>>,
}

impl EffectReference {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: Rc<dyn Effect>) {
        let same = self
            .effect
            .borrow()
            .as_ref()
            .is_some_and(|effect| std::ptr::addr_eq(Rc::as_ptr(effect), Rc::as_ptr(&other)));
        if !same {
            self.release();
            other.add_reference();
            *self.effect.borrow_mut() = Some(other);
        }
    }
    pub fn release(&self) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.release();
            *self.effect.borrow_mut() = None;
        }
    }
}
