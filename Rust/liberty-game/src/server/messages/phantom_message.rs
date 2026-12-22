use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::space::PhantomListener;
use std::rc::Rc;

pub struct PhantomMessageBase {
    pub base: ControllerMessageBase,
    pub object: ObjectId,
    pub phantom: Rc<PhantomListener>,
    pub system: SystemId,
}

impl PhantomMessageBase {
    pub fn new(object: ObjectId, phantom: Rc<PhantomListener>, system: SystemId) -> Self {
        Self {
            base: ControllerMessageBase::new(),
            object,
            phantom,
            system,
        }
    }
}

pub trait PhantomMessage: ControllerMessage {
    fn phantom_message_base(&self) -> &PhantomMessageBase;
    fn phantom_message_rc(&self) -> Rc<dyn PhantomMessage>;
}
