use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::TimeoutStateMessage;
use crate::content::StateMachineEvents;
use crate::content::StateTrigger;
use crate::content::StateTriggerBase;
use crate::content::StateTriggerTriggerState;
use crate::content::encounters::BattleTrigger;
use std::rc::Rc;
use std::rc::Weak;

pub struct TimerTrigger {
    pub this: Weak<Self>,
    pub base: StateTriggerBase,
    pub time: f32,
}

impl TimerTrigger {
    pub fn new(id: BattleTrigger, receiver: u32, time: f32) -> Rc<Self> {
        let trigger = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateTriggerBase::new(id, receiver, true, 1.0),
            time,
        });
        StateTriggerBase::construct(&(trigger.clone() as Rc<dyn StateTrigger>));
        trigger
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateTrigger for TimerTrigger {
    fn state_trigger_base(&self) -> &StateTriggerBase {
        &self.base
    }
    fn state_trigger_rc(&self) -> Rc<dyn StateTrigger> {
        self.rc()
    }
    fn on_wait(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState) {
        if state != StateTriggerTriggerState::TriggerWait {
            return;
        }

        if StateMachineEvents::is_enter_event(event) {
            let timeout = TimeoutStateMessage::new();
            self.send_delayed_message_to_self(
                &(timeout as Rc<dyn StateMachineMessage>),
                self.time,
                SmMessageScope::CurrentState,
                0,
            );
            return;
        }

        if StateMachineEvents::get_state_message::<TimeoutStateMessage>(event, self.get_state())
            .is_none()
        {
            return;
        }
        self.set_state_trigger_state(StateTriggerTriggerState::TriggerFire);
    }
}

impl IStateMachineMessageHandler for TimerTrigger {}

impl IStateMachine for TimerTrigger {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        crate::content::state_trigger_state_machine_state(self)
    }
    fn delete(&self) {
        crate::content::state_trigger_delete(self)
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        crate::content::state_trigger_process(self, event)
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        crate::content::state_trigger_handle_event(self, event, state)
    }
    fn handle_state_change(&self) {
        crate::content::state_trigger_handle_state_change(self)
    }
    fn get_state(&self) -> i32 {
        crate::content::state_trigger_get_state(self)
    }
    fn start(&self) {
        crate::content::state_trigger_start(self)
    }
}

impl IMessageHandler for TimerTrigger {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        crate::content::state_trigger_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        crate::content::state_trigger_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        crate::content::state_trigger_get_id(self)
    }
}
