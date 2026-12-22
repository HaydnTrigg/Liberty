use crate::common::IMessageHandler;
use crate::common::StateMachineMessage;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct MessageRouterBase;

impl MessageRouterBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait MessageRouter: Any {
    fn message_router_base(&self) -> &MessageRouterBase;
    fn message_router_rc(&self) -> Rc<dyn MessageRouter>;
    fn send_message(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
        sender: u32,
        state: i32,
    );
    fn register_handler(&self, handler: &Rc<dyn IMessageHandler>) -> u32;
    fn unregister_handler(&self, handler: &Rc<dyn IMessageHandler>);
    fn find_handler(&self, id: u32) -> Option<Rc<dyn IMessageHandler>>;
}
