use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Clone, Default)]
pub struct StateMachineMessageBase {
    pub sender: Cell<u32>,
    pub receiver: Cell<u32>,
    pub delivery_state: Cell<i32>,
    pub delivery_time: Cell<f32>,
}

impl StateMachineMessageBase {
    pub fn new() -> Self {
        Self {
            sender: Cell::new(Default::default()),
            receiver: Cell::new(Default::default()),
            delivery_state: Cell::new(-1),
            delivery_time: Cell::new(Default::default()),
        }
    }
}

pub trait StateMachineMessage: Any {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase;
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage>;
    fn sender(&self) -> u32 {
        self.state_machine_message_base().sender.get()
    }
    fn set_sender(&self, value: u32) {
        self.state_machine_message_base().sender.set(value);
    }
    fn receiver(&self) -> u32 {
        self.state_machine_message_base().receiver.get()
    }
    fn set_receiver(&self, value: u32) {
        self.state_machine_message_base().receiver.set(value);
    }
    fn delivery_state(&self) -> i32 {
        self.state_machine_message_base().delivery_state.get()
    }
    fn set_delivery_state(&self, value: i32) {
        self.state_machine_message_base().delivery_state.set(value);
    }
    fn delivery_time(&self) -> f32 {
        self.state_machine_message_base().delivery_time.get()
    }
    fn set_delivery_time(&self, value: f32) {
        self.state_machine_message_base().delivery_time.set(value);
    }
    fn destruct(&self) {
        state_machine_message_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn clone_message(&self) -> Rc<dyn StateMachineMessage> {
        let copy = self.memberwise_clone();
        copy.copy_owned_data();
        copy
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        panic!(
            "{} does not implement memberwise_clone.",
            std::any::type_name::<Self>()
        )
    }
    fn copy_owned_data(&self) {
        state_machine_message_copy_owned_data(self)
    }
    fn set_delivery_options(
        &self,
        delivery_time: f32,
        sender: u32,
        receiver: u32,
        delivery_state: i32,
    ) {
        self.set_delivery_time(delivery_time);
        self.set_sender(sender);
        self.set_receiver(receiver);
        self.set_delivery_state(delivery_state);
    }
}

pub fn state_machine_message_destruct<This: StateMachineMessage + ?Sized>(_this: &This) {}

pub fn state_machine_message_copy_owned_data<This: StateMachineMessage + ?Sized>(_this: &This) {}
