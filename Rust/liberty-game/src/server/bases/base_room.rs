use crate::common::AmbientScriptProperties;
use crate::common::CharacterPlacementInfo;
use crate::common::CharacterProperties;
use crate::common::ClientId;
use crate::common::NicknameId;
use crate::common::Occupancy;
use crate::common::Posture;
use crate::common::ReputationGroupId;
use crate::common::RoomData;
use crate::common::RoomId;
use crate::common::ScriptBehavior;
use crate::common::StringId;
use crate::server::ServerModule;
use crate::server::bases::AmbientScriptRecord;
use crate::server::bases::BaseDatabase;
use crate::server::bases::BehaviorRecord;
use crate::server::bases::CharacterRecord;
use crate::server::bases::IBroadcastRecord;
use crate::server::bases::RecordList;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BaseRoom {
    pub this: Weak<Self>,
    pub id: RoomId,
    pub data: Rc<RoomData>,
    pub characters: Rc<RecordList<CharacterRecord>>,
    pub behaviors: Rc<RecordList<BehaviorRecord>>,
    pub ambients: Rc<RecordList<AmbientScriptRecord>>,
    pub clients: RefCell<Vec<ClientId>>,
}

impl BaseRoom {
    pub fn new(id: RoomId, data: Rc<RoomData>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            data,
            characters: RecordList::new(),
            behaviors: RecordList::new(),
            ambients: RecordList::new(),
            clients: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_id(&self) -> RoomId {
        self.id
    }
    pub fn get_data(&self) -> Rc<RoomData> {
        self.data.clone()
    }
    pub fn has_clients(&self) -> bool {
        !self.clients.borrow().is_empty()
    }
    pub fn add_player(&self, client: ClientId) {
        let player = ServerModule::current().players.get(client);
        let record = CharacterRecord::new();
        let properties = record.properties.clone();
        properties.id.set(BaseDatabase::allocate_character_id());
        properties.client.set(client);
        properties.room.set(self.id);
        properties.individual_name.set(StringId::None);
        properties.affiliation.set(ReputationGroupId::none());
        *properties.name.borrow_mut() = player.get_character_name();
        *properties.costume.borrow_mut() = player.get_costume();
        *properties.script.borrow_mut() = BaseDatabase::PLAYER_FIDGET_SCRIPT.to_string();
        properties.behavior.set(-1);
        let voice = player.voice.borrow().clone();
        properties.voice.set(NicknameId::create(Some(&voice)));
        properties.occupancy.set(Occupancy::Player);
        properties.posture.set(Posture::Stand);
        let clients = self.clients.borrow().clone();
        self.characters.add(&record, ClientId::all(), &clients);
    }
    pub fn remove_player(&self, client: ClientId) {
        for record in self.characters.get_records() {
            if record.properties.client.get() == client {
                let character = record.get_id();
                self.remove_character(character);
                return;
            }
        }
    }
    pub fn add_character(&self, properties: &Rc<CharacterProperties>, client: ClientId) -> u32 {
        let record = CharacterRecord::new();
        record.properties.copy_from(properties);
        let character = BaseDatabase::allocate_character_id();
        record.properties.id.set(character);
        let mut posture = Posture::None;
        let placement_name = properties.placement.borrow().clone();
        if !placement_name.is_empty() {
            let placement = self.get_placement(self.find_placement(Some(&placement_name)));
            if let Some(placement) = placement {
                posture = placement.posture.get();
            }
        }
        record.properties.occupancy.set(Occupancy::Npc);
        record.properties.posture.set(posture);
        let clients = self.clients.borrow().clone();
        self.characters.add(&record, client, &clients);
        character
    }
    pub fn remove_character(&self, character: u32) {
        let clients = self.clients.borrow().clone();
        self.characters.remove(character, &clients);
        BaseDatabase::free_character_id(character);
    }
    pub fn find_character(&self, character: u32) -> Option<Rc<CharacterRecord>> {
        self.characters.find(character)
    }
    pub fn add_behavior(&self, behavior: &Rc<ScriptBehavior>, client: ClientId) -> u32 {
        let record = BehaviorRecord::new();
        record.behavior.copy_from(behavior);
        let added = ServerModule::current().behavior_ids.allocate() as u32;
        record.behavior.id.set(added);
        let clients = self.clients.borrow().clone();
        self.behaviors.add(&record, client, &clients);
        added
    }
    pub fn remove_behavior(&self, behavior: u32) {
        let clients = self.clients.borrow().clone();
        self.behaviors.remove(behavior, &clients);
        ServerModule::current().behavior_ids.free(behavior);
    }
    pub fn add_ambient(&self, properties: &Rc<AmbientScriptProperties>, client: ClientId) -> u32 {
        let record = AmbientScriptRecord::new();
        record.properties.copy_from(properties);
        let added = ServerModule::current().ambient_ids.allocate() as u32;
        record.properties.id.set(added);
        let clients = self.clients.borrow().clone();
        self.ambients.add(&record, client, &clients);
        added
    }
    pub fn remove_ambient(&self, ambient: u32) {
        let clients = self.clients.borrow().clone();
        self.ambients.remove(ambient, &clients);
        ServerModule::current().ambient_ids.free(ambient);
    }
    pub fn get_start_room(&self) -> RoomId {
        for record in self.behaviors.get_records() {
            if record.behavior.start_room.get() != RoomId::none() {
                return record.behavior.start_room.get();
            }
        }
        RoomId::none()
    }
    pub fn get_placement_count(&self) -> i32 {
        self.data.placements.count()
    }
    pub fn find_placement(&self, name: Option<&str>) -> i32 {
        let mut placement_index = 0;
        while placement_index < self.get_placement_count() {
            let placement = self
                .data
                .placements
                .get(placement_index)
                .name
                .borrow()
                .clone();
            if let Some(placement) = placement
                && name.is_some_and(|name| eq_ignore_case(&placement, name))
            {
                return placement_index;
            }
            placement_index += 1;
        }
        -1
    }
    pub fn get_placement(&self, index: i32) -> Option<Rc<CharacterPlacementInfo>> {
        if index < 0 || index >= self.get_placement_count() {
            return None;
        }
        Some(self.data.placements.get(index))
    }
    pub fn add_client(&self, client: ClientId) {
        let added = BaseDatabase::add_client_id(&mut self.clients.borrow_mut(), client);
        if added {
            self.characters.send_all(client);
            ServerModule::current()
                .client()
                .send_complete_character_list(client, self.id);
            self.behaviors.send_all(client);
            ServerModule::current()
                .client()
                .send_complete_script_behavior_list(client, self.id);
            self.ambients.send_all(client);
            ServerModule::current()
                .client()
                .send_complete_ambient_script_list(client, self.id);
        }
    }
    pub fn remove_client(&self, client: ClientId) {
        BaseDatabase::remove_client_id(&mut self.clients.borrow_mut(), client);
    }
    pub fn update(&self) {
        let clients = self.clients.borrow().clone();
        self.characters.update(&clients);
        self.behaviors.update(&clients);
        self.ambients.update(&clients);
    }
}
