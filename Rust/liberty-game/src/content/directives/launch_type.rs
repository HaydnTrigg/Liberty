use crate::common::TerminalType;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LaunchType {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub r#type: TerminalType,
}

impl LaunchType {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            r#type: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> Option<String> {
        self.name.clone()
    }
    pub fn r#type(&self) -> TerminalType {
        self.r#type
    }
}
