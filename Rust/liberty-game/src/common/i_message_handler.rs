use crate::common::MessageHandlerState;
use crate::common::MessageRouter;
use crate::common::StateMachineMessage;
use std::any::Any;
use std::rc::Rc;

pub trait IMessageHandler: Any {
    fn message_handler_state(&self) -> Rc<MessageHandlerState>;
    fn router(&self) -> Rc<dyn MessageRouter> {
        self.message_handler_state().router.clone()
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>);
    fn get_id(&self) -> u32;
}

impl dyn IMessageHandler {
    pub fn get_id_self(this_value: &Rc<dyn IMessageHandler>) -> u32 {
        this_value.message_handler_state().id.get()
    }
    pub fn construct(this_value: &Rc<dyn IMessageHandler>) {
        let id = this_value.router().register_handler(this_value);
        this_value.message_handler_state().id.set(id);
    }
    pub fn destruct(this_value: &Rc<dyn IMessageHandler>) {
        this_value.router().unregister_handler(this_value);
    }
    pub fn send_immediate_message(
        this_value: &Rc<dyn IMessageHandler>,
        message: &Rc<dyn StateMachineMessage>,
        receiver: u32,
    ) {
        this_value
            .router()
            .send_message(message, 0.0, receiver, this_value.get_id(), -1);
    }
    pub fn send_delayed_message(
        this_value: &Rc<dyn IMessageHandler>,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
    ) {
        this_value
            .router()
            .send_message(message, delay, receiver, this_value.get_id(), -1);
    }
    pub fn send_delayed_message_to_me(
        this_value: &Rc<dyn IMessageHandler>,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        state: i32,
    ) {
        this_value.router().send_message(
            message,
            delay,
            this_value.get_id(),
            this_value.get_id(),
            state,
        );
    }
}
