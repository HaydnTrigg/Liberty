use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::PhantomMessage;
use crate::server::messages::PhantomMessageBase;
use crate::server::space::PhantomListener;
use std::rc::Rc;
use std::rc::Weak;

pub struct PhantomEnterMessage {
    pub this: Weak<Self>,
    pub base: PhantomMessageBase,
}

impl PhantomEnterMessage {
    pub fn new(object: ObjectId, phantom: Rc<PhantomListener>, system: SystemId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PhantomMessageBase::new(object, phantom, system),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for PhantomEnterMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl PhantomMessage for PhantomEnterMessage {
    fn phantom_message_base(&self) -> &PhantomMessageBase {
        &self.base
    }
    fn phantom_message_rc(&self) -> Rc<dyn PhantomMessage> {
        self.rc()
    }
}
