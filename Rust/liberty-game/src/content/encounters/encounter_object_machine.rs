use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::content::ContentModule;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

pub struct EncounterObjectMachineBase {
    pub owner: Cell<u32>,
    pub state_machine_state: Rc<StateMachineState>,
    pub message_handler_state: Rc<MessageHandlerState>,
}

impl EncounterObjectMachineBase {
    pub fn new(owner: u32) -> Self {
        Self {
            owner: Cell::new(owner),
            state_machine_state: StateMachineState::new(),
            message_handler_state: MessageHandlerState::new(
                &ContentModule::current().required_message_router(),
            ),
        }
    }
}

pub trait EncounterObjectMachine: Any + IStateMachineMessageHandler {
    fn encounter_object_machine_base(&self) -> &EncounterObjectMachineBase;
    fn encounter_object_machine_rc(&self) -> Rc<dyn EncounterObjectMachine>;
    fn send_immediate_message_state_machine_message_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        receiver: u32,
    ) {
        encounter_object_machine_send_immediate_message_state_machine_message_u32(
            self, message, receiver,
        )
    }
    fn destruct_default(&self) {
        encounter_object_machine_destruct_default(self)
    }
}

pub fn encounter_object_machine_state_machine_state<This: EncounterObjectMachine + ?Sized>(
    this: &This,
) -> Rc<StateMachineState> {
    this.encounter_object_machine_base()
        .state_machine_state
        .clone()
}

pub fn encounter_object_machine_message_handler_state<This: EncounterObjectMachine + ?Sized>(
    this: &This,
) -> Rc<MessageHandlerState> {
    this.encounter_object_machine_base()
        .message_handler_state
        .clone()
}

pub fn encounter_object_machine_process<This: EncounterObjectMachine + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
) {
    let machine: Rc<dyn IStateMachine> = this.encounter_object_machine_rc();
    <dyn IStateMachine>::process_self(&machine, event);
}

pub fn encounter_object_machine_handle_state_change<This: EncounterObjectMachine + ?Sized>(
    this: &This,
) {
    let machine: Rc<dyn IStateMachine> = this.encounter_object_machine_rc();
    <dyn IStateMachine>::handle_state_change_self(&machine);
}

pub fn encounter_object_machine_get_state<This: EncounterObjectMachine + ?Sized>(
    this: &This,
) -> i32 {
    this.current_state()
}

pub fn encounter_object_machine_start<This: EncounterObjectMachine + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.encounter_object_machine_rc();
    <dyn IStateMachine>::start_self(&machine);
}

pub fn encounter_object_machine_send_immediate_message_state_machine_message_u32<
    This: EncounterObjectMachine + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.encounter_object_machine_rc();
    <dyn IMessageHandler>::send_immediate_message(&handler, message, receiver);
}

pub fn encounter_object_machine_get_id<This: EncounterObjectMachine + ?Sized>(this: &This) -> u32 {
    this.encounter_object_machine_base()
        .message_handler_state
        .id
        .get()
}

pub fn encounter_object_machine_eceive_message<This: EncounterObjectMachine + ?Sized>(
    this: &This,
    message: Option<&Rc<dyn StateMachineMessage>>,
) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.encounter_object_machine_rc();
    <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
}

pub fn encounter_object_machine_destruct_default<This: EncounterObjectMachine + ?Sized>(
    this: &This,
) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.encounter_object_machine_rc();
    <dyn IStateMachineMessageHandler>::destruct_i_state_machine_message_handler(&handler);
}

pub fn encounter_object_machine_delete<This: EncounterObjectMachine + ?Sized>(this: &This) {
    this.destruct_default();
}
