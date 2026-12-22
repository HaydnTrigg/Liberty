use crate::flight::EffectReference;
use std::rc::Rc;
use std::rc::Weak;

pub struct EngineNozzle {
    pub this: Weak<Self>,
    pub archetype_group: u16,
    pub flame: Rc<EffectReference>,
    pub trail: Rc<EffectReference>,
}

impl EngineNozzle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype_group: 0,
            flame: EffectReference::new(),
            trail: EffectReference::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
