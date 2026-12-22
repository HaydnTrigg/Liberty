use crate::flight::EffectInstance;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct JumpGateGlow {
    pub this: Weak<Self>,
    pub created: Cell<bool>,
    pub create_time: Cell<f32>,
    pub position: Cell<Vector>,
    pub effect: Rc<EffectInstance>,
}

impl JumpGateGlow {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            created: Cell::new(false),
            create_time: Cell::new(0.0),
            position: Cell::new(Vector::default()),
            effect: EffectInstance::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.effect.delete();
    }
}
