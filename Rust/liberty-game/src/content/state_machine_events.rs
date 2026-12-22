use crate::common::ControllerEvent;
use crate::common::IStateMachine;
use crate::common::MessageEvent;
use crate::common::StateMachineEvent;
use crate::common::StateMachineEventType;
use crate::common::StateMachineMessage;
use crate::server::ControllerMessage;
use std::any::Any;
use std::rc::Rc;

pub struct StateMachineEvents;

impl StateMachineEvents {
    pub fn is_enter_event(event: &Rc<dyn StateMachineEvent>) -> bool {
        event.is_machine_event() && event.get_event_type() == StateMachineEventType::Enter
    }
    pub fn is_exit_event(event: &Rc<dyn StateMachineEvent>) -> bool {
        event.is_machine_event() && event.get_event_type() == StateMachineEventType::Exit
    }
    pub fn get_state_message<T: StateMachineMessage + 'static>(
        event: &Rc<dyn StateMachineEvent>,
        state: i32,
    ) -> Option<Rc<T>> {
        let message_event = (event.clone() as Rc<dyn Any>)
            .downcast::<MessageEvent>()
            .ok()?;
        let message = message_event.message.clone()?;
        let message = (message as Rc<dyn Any>).downcast::<T>().ok()?;
        let delivery_state = message.delivery_state();
        if delivery_state == <dyn IStateMachine>::ANY_STATE || delivery_state == state {
            Some(message)
        } else {
            None
        }
    }
    pub fn get_controller_message<T: ControllerMessage + 'static>(
        event: &Rc<dyn StateMachineEvent>,
    ) -> Option<Rc<T>> {
        let message = Self::get_any_controller_message(event)?;
        (message as Rc<dyn Any>).downcast::<T>().ok()
    }
    pub fn get_any_controller_message(
        event: &Rc<dyn StateMachineEvent>,
    ) -> Option<Rc<dyn ControllerMessage>> {
        if event.get_event_type() != StateMachineEventType::User {
            return None;
        }
        let controller_event = (event.clone() as Rc<dyn Any>)
            .downcast::<ControllerEvent>()
            .expect("Specified cast is not valid.");
        Some(controller_event.message.clone())
    }
}
