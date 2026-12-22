use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineGroup;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::MessageRouter;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineEventBase;
use crate::common::StateMachineEventType;
use crate::common::StateMachineGroupState;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct TriggerGroupBase {
    pub triggers: RefCell<Vec<u32>>,
    pub state_triggers: RefCell<Vec<u32>>,
    pub state_machine_group_state: Rc<StateMachineGroupState>,
    pub state_machine_state: Rc<StateMachineState>,
    pub message_handler_state: Rc<MessageHandlerState>,
}

impl TriggerGroupBase {
    pub fn new(router: &Rc<dyn MessageRouter>) -> Self {
        Self {
            triggers: RefCell::new(Vec::new()),
            state_triggers: RefCell::new(Vec::new()),
            state_machine_group_state: StateMachineGroupState::new(),
            state_machine_state: StateMachineState::new(),
            message_handler_state: MessageHandlerState::new(router),
        }
    }
    pub fn construct(this: &Rc<dyn TriggerGroup>) {
        let group: Rc<dyn IStateMachineGroup> = this.clone();
        <dyn IStateMachineGroup>::construct_i_state_machine_group(&group);
    }
}

pub trait TriggerGroup: Any + IStateMachineGroup {
    fn trigger_group_base(&self) -> &TriggerGroupBase;
    fn trigger_group_rc(&self) -> Rc<dyn TriggerGroup>;
    fn remove_all(&self, ids: &mut Vec<u32>) {
        while !ids.is_empty() {
            self.remove_state_machine_by_id(ids[0]);
            ids.remove(0);
        }
    }
    fn get_next_state_default(&self) -> i32 {
        let machine: Rc<dyn IStateMachine> = self.trigger_group_rc();
        <dyn IStateMachine>::get_next_state(&machine)
    }
    fn set_state_i32(&self, state: i32) {
        let machine: Rc<dyn IStateMachine> = self.trigger_group_rc();
        <dyn IStateMachine>::set_state(&machine, state);
    }
    fn is_state_change_pending_default(&self) -> bool {
        let machine: Rc<dyn IStateMachine> = self.trigger_group_rc();
        <dyn IStateMachine>::is_state_change_pending(&machine)
    }
    fn complete_state_change_default(&self) {
        let machine: Rc<dyn IStateMachine> = self.trigger_group_rc();
        <dyn IStateMachine>::complete_state_change(&machine);
    }
    fn send_immediate_message_state_machine_message_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        receiver: u32,
    ) {
        trigger_group_send_immediate_message_state_machine_message_u32(self, message, receiver)
    }
    fn send_delayed_message_state_machine_message_f32_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
    ) {
        trigger_group_send_delayed_message_state_machine_message_f32_u32(
            self, message, delay, receiver,
        )
    }
    fn send_delayed_message_to_self(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        scope: SmMessageScope,
        state: i32,
    ) {
        let handler: Rc<dyn IStateMachineMessageHandler> = self.trigger_group_rc();
        <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, message, delay, scope, state);
    }
    fn add_state_machine_i_state_machine_message_handler(
        &self,
        machine: &Rc<dyn IStateMachineMessageHandler>,
    ) {
        trigger_group_add_state_machine_i_state_machine_message_handler(self, machine)
    }
    fn remove_state_machine_by_id(&self, id: u32) {
        trigger_group_emove_state_machine_by_id(self, id)
    }
    fn destruct_default(&self) {
        trigger_group_destruct_default(self)
    }
    fn remove_trigger(&self, id: u32) {
        self.remove_state_machine_by_id(id);

        let base = self.trigger_group_base();
        let before = base.state_triggers.borrow().len();
        base.state_triggers
            .borrow_mut()
            .retain(|trigger| *trigger != id);
        if base.state_triggers.borrow().len() < before {
            return;
        }
        base.triggers.borrow_mut().retain(|trigger| *trigger != id);
    }
    fn add_state_trigger(&self, machine: &Rc<dyn IStateMachineMessageHandler>) {
        self.add_state_machine_i_state_machine_message_handler(machine);
        self.trigger_group_base()
            .state_triggers
            .borrow_mut()
            .push(machine.get_id());
    }
    fn add_trigger(&self, machine: &Rc<dyn IStateMachineMessageHandler>) {
        self.add_state_machine_i_state_machine_message_handler(machine);
        self.trigger_group_base()
            .triggers
            .borrow_mut()
            .push(machine.get_id());
    }
}

pub fn trigger_group_state_machine_group_state<This: TriggerGroup + ?Sized>(
    this: &This,
) -> Rc<StateMachineGroupState> {
    this.trigger_group_base().state_machine_group_state.clone()
}

pub fn trigger_group_state_machine_state<This: TriggerGroup + ?Sized>(
    this: &This,
) -> Rc<StateMachineState> {
    this.trigger_group_base().state_machine_state.clone()
}

pub fn trigger_group_message_handler_state<This: TriggerGroup + ?Sized>(
    this: &This,
) -> Rc<MessageHandlerState> {
    this.trigger_group_base().message_handler_state.clone()
}

pub fn trigger_group_handle_event<This: TriggerGroup + ?Sized>(
    _this: &This,
    _event: &Rc<dyn StateMachineEvent>,
    _state: i32,
) -> bool {
    panic!("TriggerGroup.HandleEvent is abstract; the subclass implements it.")
}

pub fn trigger_group_process<This: TriggerGroup + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::process_i_state_machine_group_state_machine_event(&group, event);
}

pub fn trigger_group_get_state<This: TriggerGroup + ?Sized>(this: &This) -> i32 {
    let machine: Rc<dyn IStateMachine> = this.trigger_group_rc();
    <dyn IStateMachine>::get_state_self(&machine)
}

pub fn trigger_group_start<This: TriggerGroup + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.trigger_group_rc();
    <dyn IStateMachine>::start_self(&machine);
}

pub fn trigger_group_send_immediate_message_state_machine_message_u32<
    This: TriggerGroup + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.trigger_group_rc();
    <dyn IMessageHandler>::send_immediate_message(&handler, message, receiver);
}

pub fn trigger_group_send_delayed_message_state_machine_message_f32_u32<
    This: TriggerGroup + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    delay: f32,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.trigger_group_rc();
    <dyn IMessageHandler>::send_delayed_message(&handler, message, delay, receiver);
}

pub fn trigger_group_get_id<This: TriggerGroup + ?Sized>(this: &This) -> u32 {
    let handler: Rc<dyn IMessageHandler> = this.trigger_group_rc();
    <dyn IMessageHandler>::get_id_self(&handler)
}

pub fn trigger_group_eceive_message<This: TriggerGroup + ?Sized>(
    this: &This,
    message: Option<&Rc<dyn StateMachineMessage>>,
) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.trigger_group_rc();
    <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
}

pub fn trigger_group_add_state_machine_i_state_machine_message_handler<
    This: TriggerGroup + ?Sized,
>(
    this: &This,
    machine: &Rc<dyn IStateMachineMessageHandler>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::add_state_machine(&group, machine);
}

pub fn trigger_group_emove_state_machine<This: TriggerGroup + ?Sized>(
    this: &This,
    machine: Option<&Rc<dyn IStateMachineMessageHandler>>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::remove_state_machine_self(&group, machine);
}

pub fn trigger_group_emove_state_machine_by_id<This: TriggerGroup + ?Sized>(this: &This, id: u32) {
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::remove_state_machine_self_id(&group, id);
}

pub fn trigger_group_emove_dying_machines<This: TriggerGroup + ?Sized>(this: &This) {
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::remove_dying_machines_self(&group);
}

pub fn trigger_group_destruct_default<This: TriggerGroup + ?Sized>(this: &This) {
    let base = this.trigger_group_base();
    remove_all_cell(this, &base.triggers);
    remove_all_cell(this, &base.state_triggers);
    let group: Rc<dyn IStateMachineGroup> = this.trigger_group_rc();
    <dyn IStateMachineGroup>::destruct_i_state_machine_group(&group);
}

pub fn trigger_group_delete<This: TriggerGroup + ?Sized>(this: &This) {
    this.destruct_default();
}

pub fn trigger_group_handle_state_change<This: TriggerGroup + ?Sized>(this: &This) {
    while this.is_state_change_pending_default() {
        let exit_event: Rc<dyn StateMachineEvent> =
            StateMachineEventBase::new_rc(StateMachineEventType::Exit);
        this.handle_event(&exit_event, this.get_state());
        remove_all_cell(this, &this.trigger_group_base().state_triggers);

        this.complete_state_change_default();

        let enter_event: Rc<dyn StateMachineEvent> =
            StateMachineEventBase::new_rc(StateMachineEventType::Enter);
        this.handle_event(&enter_event, this.get_state());
    }
}

fn remove_all_cell<This: TriggerGroup + ?Sized>(this: &This, ids: &RefCell<Vec<u32>>) {
    loop {
        let first = match ids.borrow().first() {
            Some(first) => *first,
            None => break,
        };
        this.remove_state_machine_by_id(first);
        ids.borrow_mut().remove(0);
    }
}
