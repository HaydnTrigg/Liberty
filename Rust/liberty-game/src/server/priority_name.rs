use crate::server::ControllersPriority;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PriorityName {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub priority: ControllersPriority,
}

impl PriorityName {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            priority: Default::default(),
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
    pub fn priority(&self) -> ControllersPriority {
        self.priority
    }
}
