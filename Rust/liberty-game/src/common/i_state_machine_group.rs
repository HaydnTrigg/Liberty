use crate::LinkedListNode;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::StateMachineEvent;
use crate::common::StateMachineEventType;
use crate::common::StateMachineGroupState;
use std::any::Any;
use std::rc::Rc;

pub trait IStateMachineGroup: IStateMachineMessageHandler + Any {
    fn state_machine_group_state(&self) -> Rc<StateMachineGroupState>;
    fn machines(&self) -> Vec<Rc<dyn IStateMachineMessageHandler>> {
        self.state_machine_group_state().machines.values()
    }
    fn dying(&self) -> Vec<Rc<LinkedListNode<Rc<dyn IStateMachineMessageHandler>>>> {
        self.state_machine_group_state().dying.borrow().clone()
    }
    fn remove_state_machine(&self, machine: Option<&Rc<dyn IStateMachineMessageHandler>>);
    fn remove_dying_machines(&self);
}

impl dyn IStateMachineGroup {
    pub fn construct_i_state_machine_group(this_value: &Rc<dyn IStateMachineGroup>) {
        let handler: Rc<dyn IStateMachineMessageHandler> = this_value.clone();
        <dyn IStateMachineMessageHandler>::construct_i_state_machine_message_handler(&handler);
    }
    pub fn destruct_i_state_machine_group(this_value: &Rc<dyn IStateMachineGroup>) {
        let group = this_value.state_machine_group_state();
        while let Some(node) = group.machines.first() {
            node.value().delete();
            group.machines.remove_node(&node);
        }
        let handler: Rc<dyn IStateMachineMessageHandler> = this_value.clone();
        <dyn IStateMachineMessageHandler>::destruct_i_state_machine_message_handler(&handler);
    }
    pub fn add_state_machine(
        this_value: &Rc<dyn IStateMachineGroup>,
        machine: &Rc<dyn IStateMachineMessageHandler>,
    ) {
        this_value
            .state_machine_group_state()
            .machines
            .add_last(machine.clone());
        machine.start();
    }
    pub fn remove_state_machine_self(
        this_value: &Rc<dyn IStateMachineGroup>,
        machine: Option<&Rc<dyn IStateMachineMessageHandler>>,
    ) {
        let group = this_value.state_machine_group_state();
        let mut node = group.machines.first();
        while let Some(current) = node {
            if machine.is_some_and(|machine| Rc::ptr_eq(&current.value(), machine)) {
                group.dying.borrow_mut().push(current);
                return;
            }
            node = current.next();
        }
    }
    pub fn remove_state_machine_self_id(this_value: &Rc<dyn IStateMachineGroup>, id: u32) {
        let handler = this_value.router().find_handler(id);
        let machine = handler.and_then(|handler| {
            this_value
                .state_machine_group_state()
                .machines
                .values()
                .into_iter()
                .find(|machine| std::ptr::addr_eq(Rc::as_ptr(machine), Rc::as_ptr(&handler)))
        });
        this_value.remove_state_machine(machine.as_ref());
    }
    pub fn process_i_state_machine_group_state_machine_event(
        this_value: &Rc<dyn IStateMachineGroup>,
        event: &Rc<dyn StateMachineEvent>,
    ) {
        let machine: Rc<dyn IStateMachine> = this_value.clone();
        <dyn IStateMachine>::process_self(&machine, event);
        this_value.remove_dying_machines();
        if event.get_event_type() != StateMachineEventType::Message {
            let mut node = this_value.state_machine_group_state().machines.first();
            while let Some(current) = node {
                current.value().process(event);
                node = current.next();
            }
            this_value.remove_dying_machines();
        }
    }
    pub fn remove_dying_machines_self(this_value: &Rc<dyn IStateMachineGroup>) {
        let group = this_value.state_machine_group_state();
        loop {
            let node = match group.dying.borrow().first() {
                Some(node) => node.clone(),
                None => break,
            };
            node.value().delete();
            group.machines.remove_node(&node);
            group.dying.borrow_mut().remove(0);
        }
    }
}
