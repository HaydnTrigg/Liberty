use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ObjectId;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::content::SolarKind;
use crate::content::StateMachineEvents;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectMachine;
use crate::content::encounters::EncounterObjectMachineBase;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterSolar;
use crate::content::encounters::EncounterSolarDestroyedMessage;
use crate::server::messages::ObjectDestroyedMessage;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterSolarMachine {
    pub this: Weak<Self>,
    pub base: EncounterObjectMachineBase,
    pub solars: Rc<EncounterObjectList>,
}

impl EncounterSolarMachine {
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
            solars: EncounterObjectList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find(&self, object_id: ObjectId) -> Option<Rc<dyn EncounterObject>> {
        self.solars.find(object_id)
    }
    pub fn get(&self, object_id: ObjectId) -> Rc<dyn EncounterObject> {
        self.solars.require(object_id)
    }
    pub fn add(&self, record: &Rc<EncounterSolar>) {
        let copy: Rc<dyn EncounterObject> = EncounterSolar::duplicate(record);
        self.solars.base.borrow_mut().push(copy);
    }
    pub fn find_kind_state_targets_only(
        &self,
        kind: SolarKind,
        state: EncounterObjectState,
        targets_only: bool,
    ) -> Rc<EncounterObjectList> {
        let result = EncounterObjectList::new();
        for solar in self.solars.base.borrow().iter() {
            let base = solar.encounter_object_base();
            if (kind == SolarKind::None || solar.cast::<EncounterSolar>().kind.get() == kind)
                && base.state.get() == state
                && (!targets_only || base.is_target.get())
            {
                result.base.borrow_mut().push(solar.clone());
            }
        }
        result
    }
}

impl EncounterObjectMachine for EncounterSolarMachine {
    fn encounter_object_machine_base(&self) -> &EncounterObjectMachineBase {
        &self.base
    }
    fn encounter_object_machine_rc(&self) -> Rc<dyn EncounterObjectMachine> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.solars.delete_all();
        crate::content::encounters::encounter_object_machine_destruct_default(self);
    }
}

impl IStateMachineMessageHandler for EncounterSolarMachine {}

impl IStateMachine for EncounterSolarMachine {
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
            if let Some(solar) = self.find(destroyed_message.object.get()) {
                solar
                    .encounter_object_base()
                    .state
                    .set(EncounterObjectState::Destroyed);
                let destroyed: Rc<dyn StateMachineMessage> =
                    EncounterSolarDestroyedMessage::new_object(
                        solar.encounter_object_base().object.get(),
                    );
                self.send_immediate_message_state_machine_message_u32(
                    &destroyed,
                    self.base.owner.get(),
                );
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

impl IMessageHandler for EncounterSolarMachine {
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
