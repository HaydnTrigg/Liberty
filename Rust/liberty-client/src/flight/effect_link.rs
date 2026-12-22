use crate::flight::Effect;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectLink {
    pub this: Weak<Self>,
    pub next: RefCell<Option<Rc<EffectLink>>>,
    pub previous: RefCell<Option<Rc<EffectLink>>>,
    pub effect: RefCell<Option<Rc<dyn Effect>>>,
}

impl EffectLink {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(Default::default()),
            previous: RefCell::new(Default::default()),
            effect: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
