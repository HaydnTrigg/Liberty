use crate::common::CostumePart;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BodyPartKey {
    pub this: Weak<Self>,
    pub key: Option<String>,
    pub part: CostumePart,
}

impl BodyPartKey {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            key: Default::default(),
            part: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn key(&self) -> Option<String> {
        self.key.clone()
    }
    pub fn part(&self) -> CostumePart {
        self.part
    }
}
