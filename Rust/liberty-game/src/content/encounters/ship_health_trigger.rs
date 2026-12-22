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
use crate::content::encounters::EncounterShip;
use crate::content::encounters::EncounterShipRole;
use crate::server::messages::DamageMessage;
use crate::server::space::SpaceObjects;
use liberty_platform::FloatConversion;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipHealthTrigger {
    pub this: Weak<Self>,
    pub base: StateTriggerBase,
    pub ships: Rc<EncounterObjectList>,
    pub percent: i32,
    pub role: EncounterShipRole,
}

impl ShipHealthTrigger {
    pub fn new(
        id: BattleTrigger,
        receiver: u32,
        ships: Rc<EncounterObjectList>,
        percent: i32,
        role: EncounterShipRole,
    ) -> Rc<Self> {
        let trigger = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateTriggerBase::new(id, receiver, true, 1.0),
            ships,
            percent,
            role,
        });
        StateTriggerBase::construct(&(trigger.clone() as Rc<dyn StateTrigger>));
        trigger
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn lowest_health(&self) -> i32 {
        let mut lowest = -1;
        let ships = self.ships.base.borrow().clone();
        for ship in ships {
            let base = ship.encounter_object_base();
            if base.hostile.get()
                && base.state.get() == EncounterObjectState::Alive
                && ship.cast::<EncounterShip>().role.get() == self.role
            {
                let mut health = 0.0f32;
                let mut max_health = 0.0f32;
                SpaceObjects::get_health(base.object.get(), &mut health, &mut max_health);
                let percent = FloatConversion::float_to_int(health / max_health * 100.0);
                if lowest == -1 || percent < lowest {
                    lowest = percent;
                }
            }
        }
        lowest
    }
}

impl StateTrigger for ShipHealthTrigger {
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
            let health = self.lowest_health();
            if health != -1 && health <= self.percent {
                self.set_state_trigger_state(StateTriggerTriggerState::TriggerFire);
            }
            return;
        }
        let hit = StateMachineEvents::get_controller_message::<DamageMessage>(event);
        if let Some(hit) = hit {
            let ships = self.ships.base.borrow().clone();
            for ship in ships {
                let object = ship.encounter_object_base().object.get();
                if object == hit.object.get() {
                    if ship.cast::<EncounterShip>().role.get() == self.role {
                        let mut health = 0.0f32;
                        let mut max_health = 0.0f32;
                        SpaceObjects::get_health(object, &mut health, &mut max_health);
                        if FloatConversion::float_to_int(hit.relative_damage.get() * -100.0)
                            - FloatConversion::float_to_int(health / max_health * -100.0)
                            < self.percent
                        {
                            self.base.ship.set(object);
                            self.set_state_trigger_state(StateTriggerTriggerState::TriggerFire);
                        }
                    }
                    break;
                }
            }
        }
    }
}

impl IStateMachineMessageHandler for ShipHealthTrigger {}

impl IStateMachine for ShipHealthTrigger {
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

impl IMessageHandler for ShipHealthTrigger {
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
