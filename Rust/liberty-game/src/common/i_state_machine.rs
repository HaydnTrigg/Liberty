use crate::common::StateMachineEvent;
use crate::common::StateMachineEventBase;
use crate::common::StateMachineEventType;
use crate::common::StateMachineState;
use std::any::Any;
use std::rc::Rc;

pub trait IStateMachine: Any {
    fn state_machine_state(&self) -> Rc<StateMachineState>;
    fn current_state(&self) -> i32 {
        self.state_machine_state().current_state.get()
    }
    fn state_change_pending(&self) -> bool {
        self.state_machine_state().state_change_pending.get()
    }
    fn delete(&self);
    fn process(&self, event: &Rc<dyn StateMachineEvent>);
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool;
    fn handle_state_change(&self);
    fn get_state(&self) -> i32;
    fn start(&self);
}

impl dyn IStateMachine {
    pub const ANY_STATE: i32 = -1;
    pub fn get_state_self(this_value: &Rc<dyn IStateMachine>) -> i32 {
        this_value.current_state()
    }
    pub fn get_next_state(this_value: &Rc<dyn IStateMachine>) -> i32 {
        this_value.state_machine_state().next_state.get()
    }
    pub fn is_state_change_pending(this_value: &Rc<dyn IStateMachine>) -> bool {
        this_value.state_change_pending()
    }
    pub fn complete_state_change(this_value: &Rc<dyn IStateMachine>) {
        let state = this_value.state_machine_state();
        state.current_state.set(state.next_state.get());
        state.state_change_pending.set(false);
    }
    pub fn construct(this_value: &Rc<dyn IStateMachine>) {
        let state = this_value.state_machine_state();
        state.current_state.set(0);
        state.next_state.set(0);
        state.state_change_pending.set(false);
    }
    pub fn start_self(this_value: &Rc<dyn IStateMachine>) {
        let event: Rc<dyn StateMachineEvent> =
            StateMachineEventBase::new_rc(StateMachineEventType::Enter);
        this_value.process(&event);
    }
    pub fn set_state(this_value: &Rc<dyn IStateMachine>, state: i32) {
        if state != this_value.current_state() {
            let machine_state = this_value.state_machine_state();
            machine_state.next_state.set(state);
            machine_state.state_change_pending.set(true);
        }
    }
    pub fn process_self(this_value: &Rc<dyn IStateMachine>, event: &Rc<dyn StateMachineEvent>) {
        if !this_value.handle_event(event, this_value.current_state()) {
            this_value.handle_event(event, Self::ANY_STATE);
        }
        this_value.handle_state_change();
    }
    pub fn handle_state_change_self(this_value: &Rc<dyn IStateMachine>) {
        while this_value.state_change_pending() {
            let exit_event: Rc<dyn StateMachineEvent> =
                StateMachineEventBase::new_rc(StateMachineEventType::Exit);
            this_value.handle_event(&exit_event, this_value.current_state());
            let state = this_value.state_machine_state();
            state.current_state.set(state.next_state.get());
            state.state_change_pending.set(false);
            let enter_event: Rc<dyn StateMachineEvent> =
                StateMachineEventBase::new_rc(StateMachineEventType::Enter);
            this_value.handle_event(&enter_event, this_value.current_state());
        }
    }
}
