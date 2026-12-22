use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ObjectId;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::content::StateMachineEvents;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectMachine;
use crate::content::encounters::EncounterObjectMachineBase;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterShip;
use crate::content::encounters::EncounterShipDestroyedMessage;
use crate::content::encounters::EncounterShipGroupDestroyedMessage;
use crate::content::encounters::EncounterShipLastDestroyedMessage;
use crate::content::encounters::EncounterShipRole;
use crate::server::messages::ObjectDestroyedMessage;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterShipMachine {
    pub this: Weak<Self>,
    pub base: EncounterObjectMachineBase,
    pub ships: Rc<EncounterObjectList>,
}

impl EncounterShipMachine {
    pub fn new(owner: u32) -> Rc<Self> {
        let machine = Self::new_unregistered(owner);
        let handler: Rc<dyn IStateMachineMessageHandler> = machine.clone();
        <dyn IStateMachineMessageHandler>::construct_i_state_machine_message_handler(&handler);
        machine
    }
    pub fn new_unregistered(owner: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EncounterObjectMachineBase::new(owner),
            ships: EncounterObjectList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find(&self, object_id: ObjectId) -> Option<Rc<dyn EncounterObject>> {
        self.ships.find(object_id)
    }
    pub fn get(&self, object_id: ObjectId) -> Rc<dyn EncounterObject> {
        self.ships.require(object_id)
    }
    pub fn add(&self, record: &Rc<EncounterShip>) {
        let copy: Rc<dyn EncounterObject> = EncounterShip::duplicate(record);
        self.ships.base.borrow_mut().push(copy);
    }
    pub fn find_role_state_targets_only(
        &self,
        role: Option<EncounterShipRole>,
        state: EncounterObjectState,
        targets_only: bool,
    ) -> Rc<EncounterObjectList> {
        let result = EncounterObjectList::new();
        for ship in self.ships.base.borrow().iter() {
            let base = ship.encounter_object_base();
            if (role.is_none() || Some(ship.cast::<EncounterShip>().role.get()) == role)
                && base.state.get() == state
                && (!targets_only || base.is_target.get())
            {
                result.base.borrow_mut().push(ship.clone());
            }
        }
        result
    }
    pub fn find_group(&self, group: i32) -> Rc<EncounterObjectList> {
        let result = EncounterObjectList::new();
        if group != -1 {
            for ship in self.ships.base.borrow().iter() {
                if ship.cast::<EncounterShip>().group_id.get() == group {
                    result.base.borrow_mut().push(ship.clone());
                }
            }
        }
        result
    }
}

impl EncounterObjectMachine for EncounterShipMachine {
    fn encounter_object_machine_base(&self) -> &EncounterObjectMachineBase {
        &self.base
    }
    fn encounter_object_machine_rc(&self) -> Rc<dyn EncounterObjectMachine> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.ships.delete_all();
        crate::content::encounters::encounter_object_machine_destruct_default(self);
    }
}

impl IStateMachineMessageHandler for EncounterShipMachine {}

impl IStateMachine for EncounterShipMachine {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        crate::content::encounters::encounter_object_machine_state_machine_state(self)
    }
    fn delete(&self) {
        crate::content::encounters::encounter_object_machine_delete(self)
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        crate::content::encounters::encounter_object_machine_process(self, event)
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        if state != 0 {
            return false;
        }
        let destroyed_message =
            StateMachineEvents::get_controller_message::<ObjectDestroyedMessage>(event);
        if let Some(destroyed_message) = destroyed_message {
            let ship = self
                .find(destroyed_message.object.get())
                .map(|ship| ship.cast::<EncounterShip>());
            if let Some(ship) = ship {
                ship.base.state.set(EncounterObjectState::Destroyed);
                let owner = self.base.owner.get();
                let destroyed: Rc<dyn StateMachineMessage> =
                    EncounterShipDestroyedMessage::new_object(ship.base.object.get());
                self.send_immediate_message_state_machine_message_u32(&destroyed, owner);
                let group = self.find_group(ship.group_id.get());
                let mut destroyed_count: u32 = 0;
                let mut targets_left = false;
                for other in group.base.borrow().iter() {
                    let other = other.encounter_object_base();
                    if other.state.get() == EncounterObjectState::Destroyed {
                        destroyed_count += 1;
                    }
                    if other.state.get() == EncounterObjectState::Alive && other.is_target.get() {
                        targets_left = true;
                    }
                }
                if destroyed_count == group.base.borrow().len() as u32 {
                    let group_destroyed: Rc<dyn StateMachineMessage> =
                        EncounterShipGroupDestroyedMessage::new_object(ship.base.object.get());
                    self.send_immediate_message_state_machine_message_u32(
                        &group_destroyed,
                        self.base.owner.get(),
                    );
                }
                if ship.base.is_target.get() && !targets_left {
                    let last: Rc<dyn StateMachineMessage> =
                        EncounterShipLastDestroyedMessage::new_object(ship.base.object.get());
                    self.send_immediate_message_state_machine_message_u32(
                        &last,
                        self.base.owner.get(),
                    );
                }
            }
            return true;
        }
        false
    }
    fn handle_state_change(&self) {
        crate::content::encounters::encounter_object_machine_handle_state_change(self)
    }
    fn get_state(&self) -> i32 {
        crate::content::encounters::encounter_object_machine_get_state(self)
    }
    fn start(&self) {
        crate::content::encounters::encounter_object_machine_start(self)
    }
}

impl IMessageHandler for EncounterShipMachine {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        crate::content::encounters::encounter_object_machine_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        crate::content::encounters::encounter_object_machine_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        crate::content::encounters::encounter_object_machine_get_id(self)
    }
}
