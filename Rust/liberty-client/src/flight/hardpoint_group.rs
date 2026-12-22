use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HardpointGroup {
    pub this: Weak<Self>,
    pub hardpoint: String,
    pub group: i32,
}

impl HardpointGroup {
    pub fn new(hardpoint: String, group: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoint,
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
