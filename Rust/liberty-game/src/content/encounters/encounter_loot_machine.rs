use crate::GameRandom;
use crate::common::ClientId;
use crate::common::GoodList;
use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ObjectId;
use crate::common::StateMachineEvent;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::content::ControlledObject;
use crate::content::StateMachineEvents;
use crate::content::encounters::EncounterDropLootMessage;
use crate::content::encounters::EncounterLoot;
use crate::content::encounters::EncounterLootAllGoneMessage;
use crate::content::encounters::EncounterLootCreatedMessage;
use crate::content::encounters::EncounterLootDestroyedMessage;
use crate::content::encounters::EncounterLootDockedMessage;
use crate::content::encounters::EncounterLootDroppedMessage;
use crate::content::encounters::EncounterLootTractoredMessage;
use crate::content::encounters::EncounterLootVanishedMessage;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectMachine;
use crate::content::encounters::EncounterObjectMachineBase;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::LootGoal;
use crate::content::players::ContentPlayer;
use crate::server::DestroyType;
use crate::server::messages::DockedMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::SystemUnloadedMessage;
use crate::server::messages::TractoredMessage;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsLootInfo;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterLootMachine {
    pub this: Weak<Self>,
    pub base: EncounterObjectMachineBase,
    pub loot: Rc<EncounterObjectList>,
}

impl EncounterLootMachine {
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
            loot: EncounterObjectList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find(&self, object_id: ObjectId) -> Option<Rc<dyn EncounterObject>> {
        self.loot.find(object_id)
    }
    pub fn get(&self, object_id: ObjectId) -> Rc<dyn EncounterObject> {
        self.loot.require(object_id)
    }
    pub fn add(&self, record: &Rc<EncounterLoot>) {
        let copy: Rc<dyn EncounterObject> = EncounterLoot::duplicate(record);
        self.loot.base.borrow_mut().push(copy);
        let created: Rc<dyn StateMachineMessage> = EncounterLootCreatedMessage::new_object_ship(
            record.base.object.get(),
            ObjectId::default(),
        );
        self.send_immediate_message_state_machine_message_u32(&created, self.base.owner.get());
    }
    pub fn find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
        &self,
        goal: Option<LootGoal>,
        kind: Option<EncounterPartKind>,
        owner: ObjectId,
        state: Option<EncounterObjectState>,
        client: ClientId,
    ) -> Rc<EncounterObjectList> {
        let result = EncounterObjectList::new();
        for encounter_object in self.loot.base.borrow().iter() {
            let loot = encounter_object.cast::<EncounterLoot>();
            if (owner == ObjectId::none() || loot.owner.get() == owner)
                && (client == ClientId::all() || loot.carrier_client.get() == client)
                && (goal.is_none() || Some(loot.goal.get()) == goal)
                && (kind.is_none() || Some(loot.kind.get()) == kind)
                && (state.is_none() || Some(loot.base.state.get()) == state)
            {
                result.base.borrow_mut().push(encounter_object.clone());
            }
        }
        result
    }
    fn critical_loot_alive(&self) -> Rc<EncounterObjectList> {
        self.find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
            None,
            Some(EncounterPartKind::CriticalLoot),
            ObjectId::none(),
            Some(EncounterObjectState::Alive),
            ClientId::all(),
        )
    }
    fn send_to_owner(&self, message: Rc<dyn StateMachineMessage>) {
        self.send_immediate_message_state_machine_message_u32(&message, self.base.owner.get());
    }
}

impl EncounterObjectMachine for EncounterLootMachine {
    fn encounter_object_machine_base(&self) -> &EncounterObjectMachineBase {
        &self.base
    }
    fn encounter_object_machine_rc(&self) -> Rc<dyn EncounterObjectMachine> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.loot.delete_all();
        crate::content::encounters::encounter_object_machine_destruct_default(self);
    }
}

impl IStateMachineMessageHandler for EncounterLootMachine {}

impl IStateMachine for EncounterLootMachine {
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
        let drop = StateMachineEvents::get_state_message::<EncounterDropLootMessage>(
            event,
            self.get_state(),
        );
        if let Some(drop) = drop {
            let ship = drop.base.ship;
            let player = ContentPlayer::require_by_ship(ship);
            let loot = self.get(drop.base.object).cast::<EncounterLoot>();
            Player::remove_cargo(loot.carrier_client.get(), loot.cargo_id.get(), 1);
            let info = SpaceObjectsLootInfo::new();
            info.system.set(player.required_system().get_id());
            info.archetype_id
                .set(GoodList::get_archetype_id(loot.good.get()));
            info.owner.set(player.get_ship_id());
            let mut velocity = Vector::default();
            let mut spin = Vector::default();
            SpaceObjects::get_motion(info.owner.get(), &mut velocity, &mut spin);
            info.position
                .set(player.required_ship().get_position() + Vector::new(0.0, 10.0, 0.0));
            info.velocity.set(velocity + Vector::new(0.0, 10.0, 0.0));
            info.angular_velocity.set(spin);
            info.count.set(1);
            info.hit_points_fraction
                .set(GameRandom::next_single_minimum_limit(0.5, 1.0));
            info.can_ai_tractor.set(false);
            info.is_mission_loot.set(true);
            let mut object = loot.base.object.get();
            SpaceObjects::create_loot(&mut object, &info);
            loot.base.object.set(object);
            loot.base.state.set(EncounterObjectState::Alive);
            loot.count.set(info.count.get() as i32);
            loot.carrier_client.set(ClientId::none());
            loot.cargo_id.set(SubObjectIds::NONE);
            self.send_to_owner(EncounterLootDroppedMessage::new_object_ship(
                loot.base.object.get(),
                ship,
            ));
            return true;
        }
        let destroyed_message =
            StateMachineEvents::get_controller_message::<ObjectDestroyedMessage>(event);
        if let Some(destroyed_message) = destroyed_message {
            let loot = self
                .find(destroyed_message.object.get())
                .map(|loot| loot.cast::<EncounterLoot>());
            if let Some(loot) = loot {
                let r#type = destroyed_message.r#type.get();
                loot.base.state.set(
                    if r#type == DestroyType::Fuse || r#type == DestroyType::Vanish {
                        EncounterObjectState::Destroyed
                    } else {
                        EncounterObjectState::Carried
                    },
                );
                if r#type == DestroyType::Fuse {
                    self.send_to_owner(EncounterLootDestroyedMessage::new_object_ship(
                        loot.base.object.get(),
                        ObjectId::default(),
                    ));
                } else if r#type == DestroyType::Vanish {
                    self.send_to_owner(EncounterLootVanishedMessage::new_object_ship(
                        loot.base.object.get(),
                        ObjectId::default(),
                    ));
                }
                if loot.kind.get() == EncounterPartKind::CriticalLoot
                    && self.critical_loot_alive().base.borrow().is_empty()
                {
                    self.send_to_owner(EncounterLootAllGoneMessage::new_object_ship(
                        loot.base.object.get(),
                        destroyed_message.killer.get(),
                    ));
                }
            }
            return true;
        }
        let tractored_message =
            StateMachineEvents::get_controller_message::<TractoredMessage>(event);
        if let Some(tractored_message) = tractored_message {
            let loot = self
                .find(tractored_message.loot.get())
                .map(|loot| loot.cast::<EncounterLoot>());
            if let Some(loot) = loot {
                loot.count.set(
                    loot.count
                        .get()
                        .wrapping_sub(tractored_message.count.get() as i32),
                );
                loot.good.set(tractored_message.good.get());
                loot.cargo_id.set(tractored_message.cargo_id.get());
                loot.carrier_client
                    .set(ContentPlayer::require_by_ship(tractored_message.ship.get()).client);
                if loot.count.get() == 0 {
                    self.send_to_owner(EncounterLootTractoredMessage::new_object_ship(
                        loot.base.object.get(),
                        tractored_message.ship.get(),
                    ));
                    if loot.kind.get() == EncounterPartKind::CriticalLoot
                        && self.critical_loot_alive().base.borrow().is_empty()
                    {
                        self.send_to_owner(EncounterLootAllGoneMessage::new_object_ship(
                            loot.base.object.get(),
                            tractored_message.ship.get(),
                        ));
                    }
                }
            }
            return true;
        }
        let docked_message = StateMachineEvents::get_controller_message::<DockedMessage>(event);
        if let Some(docked_message) = docked_message {
            if let Some(player) = ContentPlayer::find_by_ship(docked_message.ship.get()) {
                let carried = self
                    .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                        None,
                        Some(EncounterPartKind::CriticalLoot),
                        ObjectId::none(),
                        Some(EncounterObjectState::Carried),
                        player.client,
                    );
                let carried = carried.base.borrow().clone();
                for encounter_object in carried {
                    self.send_to_owner(EncounterLootDockedMessage::new_object_ship_target(
                        encounter_object.encounter_object_base().object.get(),
                        docked_message.ship.get(),
                        docked_message.target.get(),
                    ));
                }
            }
            return true;
        }
        let unloaded = StateMachineEvents::get_controller_message::<SystemUnloadedMessage>(event);
        if let Some(unloaded) = unloaded {
            let critical_loot_left = self.critical_loot_alive();
            let first = critical_loot_left.base.borrow().first().cloned();
            if let Some(first) = first {
                let object_id = first.encounter_object_base().object.get();
                let mut system = SystemId::none();
                SpaceObjects::get_system(object_id, &mut system);
                if system == unloaded.system {
                    SpaceObjects::destroy(object_id, DestroyType::Vanish);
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

impl IMessageHandler for EncounterLootMachine {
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
