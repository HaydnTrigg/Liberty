use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::content::StateMachineEvents;
use crate::content::StateTrigger;
use crate::content::StateTriggerBase;
use crate::content::StateTriggerTriggerState;
use crate::content::encounters::BattleTrigger;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectState;
use crate::server::messages::ObjectDestroyedMessage;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipCountTrigger {
    pub this: Weak<Self>,
    pub base: StateTriggerBase,
    pub ships: Rc<EncounterObjectList>,
    pub count: i32,
}

impl ShipCountTrigger {
    pub fn new(
        id: BattleTrigger,
        receiver: u32,
        ships: Rc<EncounterObjectList>,
        count: i32,
    ) -> Rc<Self> {
        let trigger = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateTriggerBase::new(id, receiver, true, 1.0),
            ships,
            count,
        });
        StateTriggerBase::construct(&(trigger.clone() as Rc<dyn StateTrigger>));
        trigger
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count_ships(&self) -> i32 {
        let mut alive = 0;
        for ship in self.ships.base.borrow().iter() {
            let ship = ship.encounter_object_base();
            if ship.hostile.get() && ship.state.get() == EncounterObjectState::Alive {
                alive += 1;
            }
        }
        alive
    }
}

impl StateTrigger for ShipCountTrigger {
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
        if (StateMachineEvents::is_enter_event(event)
            || StateMachineEvents::get_controller_message::<ObjectDestroyedMessage>(event)
                .is_some())
            && self.count_ships() <= self.count
        {
            self.set_state_trigger_state(StateTriggerTriggerState::TriggerFire);
        }
    }
}

impl IStateMachineMessageHandler for ShipCountTrigger {}

impl IStateMachine for ShipCountTrigger {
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

impl IMessageHandler for ShipCountTrigger {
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
