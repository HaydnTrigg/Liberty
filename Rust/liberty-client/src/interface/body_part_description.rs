use liberty_rendering::characters::DeformPartDescription;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BodyPartDescription {
    pub this: Weak<Self>,
    pub base: RefCell<DeformPartDescription>,
}

impl BodyPartDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(DeformPartDescription {
                dynamic_lod_count: u32::MAX,
                ..Default::default()
            }),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<BodyPartDescription>) {
        let other = other.base.borrow().clone();
        *self.base.borrow_mut() = other;
    }
}
