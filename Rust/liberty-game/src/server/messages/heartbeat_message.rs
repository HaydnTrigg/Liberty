use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HeartbeatMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub seconds: f32,
}

impl HeartbeatMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            seconds: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for HeartbeatMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
