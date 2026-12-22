use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::SystemId;
use crate::content::StateTrigger;
use crate::content::StateTriggerBase;
use crate::content::StateTriggerTriggerState;
use crate::content::encounters::BattleTrigger;
use crate::content::players::ContentPlayer;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct PlayerFarTrigger {
    pub this: Weak<Self>,
    pub base: StateTriggerBase,
    pub position: Vector,
    pub radius_squared: f32,
    pub system: SystemId,
    pub players: Vec<Rc<ContentPlayer>>,
}

impl PlayerFarTrigger {
    pub fn new(
        id: BattleTrigger,
        receiver: u32,
        system: SystemId,
        position: Vector,
        radius: f32,
        players: Vec<Rc<ContentPlayer>>,
    ) -> Rc<Self> {
        let trigger = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateTriggerBase::new(id, receiver, true, 1.0),
            position,
            radius_squared: radius * radius,
            system,
            players,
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

impl StateTrigger for PlayerFarTrigger {
    fn state_trigger_base(&self) -> &StateTriggerBase {
        &self.base
    }
    fn state_trigger_rc(&self) -> Rc<dyn StateTrigger> {
        self.rc()
    }
    fn on_wait(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState) {
        if state != StateTriggerTriggerState::TriggerWait || !StateTriggerBase::is_heartbeat(event)
        {
            return;
        }

        let mut last: Option<Rc<ContentPlayer>> = None;
        for player in &self.players {
            let mut distance_squared = 0.0f32;
            if !StateTriggerBase::get_player_distance(
                player,
                self.system,
                self.position,
                &mut distance_squared,
            ) {
                continue;
            }
            if distance_squared <= self.radius_squared {
                return;
            }
            if distance_squared < 1.0e10 {
                last = Some(player.clone());
            }
        }

        if let Some(last) = last {
            self.base.ship.set(last.get_ship_id());
        }
        self.set_state_trigger_state(StateTriggerTriggerState::TriggerFire);
    }
}

impl IStateMachineMessageHandler for PlayerFarTrigger {}

impl IStateMachine for PlayerFarTrigger {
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

impl IMessageHandler for PlayerFarTrigger {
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
