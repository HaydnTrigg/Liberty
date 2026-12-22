use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::MessageEvent;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use std::any::Any;
use std::rc::Rc;

pub trait IStateMachineMessageHandler: IStateMachine + IMessageHandler + Any {}

impl dyn IStateMachineMessageHandler {
    pub fn construct_i_state_machine_message_handler(
        this_value: &Rc<dyn IStateMachineMessageHandler>,
    ) {
        let machine: Rc<dyn IStateMachine> = this_value.clone();
        <dyn IStateMachine>::construct(&machine);
        let handler: Rc<dyn IMessageHandler> = this_value.clone();
        <dyn IMessageHandler>::construct(&handler);
    }
    pub fn destruct_i_state_machine_message_handler(
        this_value: &Rc<dyn IStateMachineMessageHandler>,
    ) {
        let handler: Rc<dyn IMessageHandler> = this_value.clone();
        <dyn IMessageHandler>::destruct(&handler);
    }
    pub fn receive_message_i_state_machine_message_handler_state_machine_message(
        this_value: &Rc<dyn IStateMachineMessageHandler>,
        message: Option<&Rc<dyn StateMachineMessage>>,
    ) {
        let event: Rc<dyn StateMachineEvent> = MessageEvent::new(message.cloned());
        this_value.process(&event);
    }
    pub fn send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(
        this_value: &Rc<dyn IStateMachineMessageHandler>,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        scope: SmMessageScope,
        state: i32,
    ) {
        let handler: Rc<dyn IMessageHandler> = this_value.clone();
        if scope == SmMessageScope::CurrentState {
            <dyn IMessageHandler>::send_delayed_message_to_me(
                &handler,
                message,
                delay,
                this_value.get_state(),
            );
        } else if scope == SmMessageScope::AnyState {
            <dyn IMessageHandler>::send_delayed_message_to_me(
                &handler,
                message,
                delay,
                <dyn IStateMachine>::ANY_STATE,
            );
        } else if scope == SmMessageScope::GivenState {
            <dyn IMessageHandler>::send_delayed_message_to_me(&handler, message, delay, state);
        }
    }
}
