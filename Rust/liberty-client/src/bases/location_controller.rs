use crate::ClientMain;
use crate::ListServer;
use crate::ServerLocation;
use crate::bases::BaseCamera;
use crate::bases::LocationBaseEntry;
use crate::bases::LocationBaseState;
use crate::bases::LocationMarket;
use crate::bases::LocationRoomEntry;
use crate::bases::LocationRoomState;
use crate::bases::MirrorDatabase;
use crate::bases::MissionBriefing;
use crate::bases::NavBar;
use crate::bases::RoomObject;
use crate::bases::ScriptSequenceController;
use crate::bases::SupportObject;
use crate::common::Sound;
use crate::interface::WindowManager;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetInventory;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetStoryStar;
use crate::screens::Player;
use indexmap::IndexMap;
use liberty_game::GameRandom;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::BaseData;
use liberty_game::common::BaseDataList;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterProperties;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::RoomData;
use liberty_game::common::RoomId;
use liberty_game::common::ScriptBehavior;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::VisitState;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOCATION_CONTROLLER_INSTANCE: Rc<LocationController> = LocationController::initial_instance();
}

#[derive(Default)]
pub struct LocationController {
    pub this: Weak<Self>,
    pub bases: RefCell<Vec<Rc<LocationBaseEntry>>>,
    pub room_map: RefCell<IndexMap<RoomId, Rc<LocationRoomEntry>>>,
    pub base_map: RefCell<IndexMap<BaseId, Rc<LocationBaseEntry>>>,
    pub current_base: Cell<BaseId>,
    pub current_room: Cell<RoomId>,
    pub current_room_entry: RefCell<Option<Rc<LocationRoomEntry>>>,
    pub pending_location: Cell<RoomId>,
    pub pending_sounds: Cell<bool>,
    pub pending_elapsed: Cell<f32>,
    pub pending_delay: Cell<f32>,
    pub base_object: Cell<ObjectId>,
    pub base_entered: Cell<bool>,
    pub changing_location: Cell<bool>,
    pub offline: Cell<bool>,
}

impl LocationController {
    fn initial_instance() -> Rc<LocationController> {
        LocationController::new()
    }
    pub fn instance() -> Rc<LocationController> {
        LOCATION_CONTROLLER_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        let controller = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        controller.reset();
        controller
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.current_base.set(BaseId::none());
        self.current_room.set(RoomId::none());
        *self.current_room_entry.borrow_mut() = None;
        self.pending_location.set(RoomId::none());
        self.pending_sounds.set(false);
        self.pending_elapsed.set(0.0);
        self.pending_delay.set(0.0);
        self.changing_location.set(false);
    }
    pub fn refresh_inventory(&self) {
        if let Some(window) = WindowManager::find(Some("NN_Inventory"))
            && let Ok(inventory) = (window as Rc<dyn Any>).downcast::<NeuroNetInventoryBase>()
        {
            inventory.goods_changed();
        }
    }
    pub fn force_release_room(&self, entry: &Rc<LocationRoomEntry>) {
        let location = entry.room_data.room_id.get();
        let room_entry = self.require_room(location);
        if room_entry.reference_count.get() > 0 {
            self.release_room(location);
            room_entry.reference_count.set(0);
        }
    }
    pub fn force_release_base(&self, base_id: BaseId) {
        let entry = self.require_base(base_id);
        if entry.reference_count.get() > 0 {
            self.release_base(base_id);
            entry.reference_count.set(0);
        }
    }
    pub fn shutdown(&self) {
        let bases = self.bases.borrow().clone();
        for entry in bases {
            let rooms = entry.rooms.borrow().clone();
            for room_entry in rooms {
                self.force_release_room(&room_entry);
            }
            self.force_release_base(entry.base_data.get_base_id());
        }
        self.bases.borrow_mut().clear();
        self.room_map.borrow_mut().clear();
        self.base_map.borrow_mut().clear();
        NavBar::close();
    }
    pub fn startup(&self) {
        let bases = BaseDataList::required().bases.borrow().clone();
        for base_data in bases {
            let entry = LocationBaseEntry::new(base_data.clone());
            for room_data in base_data.room_data_list.borrow().iter() {
                entry
                    .rooms
                    .borrow_mut()
                    .push(LocationRoomEntry::new(room_data.clone()));
            }
            self.bases.borrow_mut().push(entry);
        }

        for entry in self.bases.borrow().iter() {
            self.base_map
                .borrow_mut()
                .entry(entry.base_data.get_base_id())
                .or_insert_with(|| entry.clone());
            for room_entry in entry.rooms.borrow().iter() {
                self.room_map
                    .borrow_mut()
                    .entry(room_entry.room_data.room_id.get())
                    .or_insert_with(|| room_entry.clone());
            }
        }
    }
    pub async fn update(&self, delta_time: f32) {
        if self.pending_location.get().is_valid() {
            self.pending_elapsed
                .set(self.pending_elapsed.get() + delta_time);
            if self.pending_elapsed.get() >= self.pending_delay.get() {
                self.go_to_location(self.pending_location.get()).await;
                if self.pending_sounds.get() {
                    self.play_room_sounds(self.pending_location.get());
                }
                self.pending_location.set(RoomId::none());
                self.pending_sounds.set(false);
            }
        }
    }
    pub fn find_base(&self, base_id: BaseId) -> Option<Rc<LocationBaseEntry>> {
        let entry = self.base_map.borrow().get(&base_id).cloned();
        if entry.is_none() {
            Log::error(&format!("Could not find base id {base_id}"));
        }
        entry
    }
    pub fn find_room(&self, location: RoomId) -> Option<Rc<LocationRoomEntry>> {
        let entry = self.room_map.borrow().get(&location).cloned();
        if entry.is_none() {
            Log::error(&format!("Could not find location id {location}"));
        }
        entry
    }
    pub fn require_base(&self, base_id: BaseId) -> Rc<LocationBaseEntry> {
        self.find_base(base_id).expect("There is no such base.")
    }
    pub fn require_room(&self, location: RoomId) -> Rc<LocationRoomEntry> {
        self.find_room(location)
            .expect("There is no such location.")
    }
    pub fn require_base_state(&self, base_id: BaseId) -> Rc<LocationBaseState> {
        self.base_state(base_id).expect("The base is not acquired.")
    }
    pub fn require_room_state(&self, location: RoomId) -> Rc<LocationRoomState> {
        self.room_state(location)
            .expect("The room is not acquired.")
    }
    pub fn require_market(&self, base_id: BaseId) -> Rc<LocationMarket> {
        self.get_market(base_id).expect("The base is not acquired.")
    }
    pub fn required_current_room(&self) -> Rc<RoomObject> {
        self.get_current_room().expect("The player is in no room.")
    }
    pub fn required_current_base_data(&self) -> Rc<BaseData> {
        self.get_current_base_data()
            .expect("The player is at no base.")
    }
    pub fn base_state(&self, base_id: BaseId) -> Option<Rc<LocationBaseState>> {
        self.find_base(base_id)
            .and_then(|entry| entry.state.borrow().clone())
    }
    pub fn room_state(&self, location: RoomId) -> Option<Rc<LocationRoomState>> {
        self.find_room(location)
            .and_then(|entry| entry.state.borrow().clone())
    }
    pub fn find_location_base(&self, location: RoomId) -> Option<Rc<LocationBaseEntry>> {
        if let Some(room_data) = BaseDataList::required().get_unloaded_room_data(location) {
            return self.find_base(room_data.base_id.get());
        }
        Log::error(&format!("Could not find location {location}"));
        None
    }
    pub fn dereference_room(&self, location: RoomId) {
        if let Some(entry) = self.find_room(location) {
            entry.reference_count.set(entry.reference_count.get() - 1);
            if entry.reference_count.get() == 0 {
                self.release_room(location);
            }
        }
    }
    pub async fn acquire_base(&self, base_id: BaseId) {
        let entry = self.require_base(base_id);
        let base_data = entry.base_data.clone();
        let state = LocationBaseState::new();
        *entry.state.borrow_mut() = Some(state.clone());
        let rooms = entry.rooms.borrow().clone();
        for room_entry in rooms {
            room_entry.room_data.load();
        }
        if self.offline.get() {
            return;
        }

        state.missions.reset();
        state.news.reset();
        if ClientMain::has_server() {
            ClientMain::server().base_info_request(base_id, Player::client_id(), true);
        }
        if !state.missions.synchronize().await || !state.news.synchronize().await {
            Self::synchronization_failed();
            return;
        }

        let count = state.news.count();
        if count > 0 {
            state.news.require_record_at(GameRandom::next(count));
        }
        state.market.init(base_data.price_variance.get(), None);

        self.base_object.set(Self::find_base_object(base_id));
        let base_object = self.base_object.get();
        if base_object != ObjectId::none() {
            let mut visited = VisitState::default();
            Player::get_visited_state(base_object.value, &mut visited);
            visited |= VisitState::Infocard
                | VisitState::Commodities
                | VisitState::Equipment
                | VisitState::Ships;
            Player::set_visited_state(base_object.value, visited, true);
        }
        NeuroNetStoryStar::forget_last_objective();
    }
    pub fn release_base(&self, base_id: BaseId) {
        let entry = self.require_base(base_id);
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().base_info_request(base_id, Player::client_id(), false);
        }
        *entry.state.borrow_mut() = None;
    }
    pub async fn acquire_room(&self, location: RoomId) {
        let entry = self.require_room(location);
        let base_id = self
            .require_base(entry.room_data.base_id.get())
            .base_data
            .get_base_id();
        let state = LocationRoomState::new();
        *entry.state.borrow_mut() = Some(state.clone());
        state.characters.reset();
        state.behaviors.reset();
        state.ambients.reset();
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().location_info_request(location, Player::client_id(), true);
        }
        let control = RoomObject::new();
        *entry.control.borrow_mut() = Some(control.clone());
        control.init(base_id, location);
        if !self.offline.get()
            && (!state.characters.synchronize().await
                || !state.behaviors.synchronize().await
                || !state.ambients.synchronize().await)
        {
            Self::synchronization_failed();
            return;
        }
        control.enter();
        NavBar::open();
    }
    pub fn release_room(&self, location: RoomId) {
        let entry = self.require_room(location);
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().location_info_request(location, Player::client_id(), false);
        }
        let control = entry.control.borrow().clone();
        if let Some(control) = control {
            control.delete();
        }
        *entry.control.borrow_mut() = None;
        *entry.state.borrow_mut() = None;
    }
    pub fn get_base_data(&self, base_id: BaseId) -> Option<Rc<BaseData>> {
        self.find_base(base_id).map(|entry| entry.base_data.clone())
    }
    pub fn is_room_loaded(&self, location: RoomId) -> bool {
        self.get_room_data(location)
            .is_some_and(|room_data| room_data.loaded.get())
    }
    pub fn get_room_data(&self, location: RoomId) -> Option<Rc<RoomData>> {
        self.find_room(location)
            .map(|entry| entry.room_data.clone())
    }
    pub fn get_current_room(&self) -> Option<Rc<RoomObject>> {
        if self.current_room.get().is_valid() {
            return self
                .require_room(self.current_room.get())
                .control
                .borrow()
                .clone();
        }
        None
    }
    pub fn location_id(&self, base_id: BaseId, room_name: Option<&str>) -> RoomId {
        BaseData::make_location_id(base_id, room_name)
    }
    pub fn get_market(&self, base_id: BaseId) -> Option<Rc<LocationMarket>> {
        self.base_state(base_id).map(|state| state.market.clone())
    }
    pub fn set_start_room(&self, base_id: BaseId, start_room: RoomId) {
        if let Some(state) = self.base_state(base_id) {
            state.start_room.set(start_room);
        }
    }
    pub fn get_news(&self, base_id: BaseId) -> Rc<MirrorDatabase<NewsBroadcastProperties>> {
        self.base_state(base_id)
            .expect("The player is not at the base.")
            .news
            .clone()
    }
    pub fn update_news_broadcast(&self, news: &Rc<NewsBroadcastProperties>) {
        if let Some(state) = self.base_state(news.base_2.get()) {
            state.news.update(news);
        }
    }
    pub fn destroy_news_broadcast(&self, base_id: BaseId, key: u32) {
        if let Some(state) = self.base_state(base_id) {
            state.news.destroy(key);
        }
    }
    pub fn complete_news_broadcast_list(&self, base_id: BaseId) {
        if let Some(state) = self.base_state(base_id) {
            state.news.complete();
        }
    }
    pub fn get_missions(&self, base_id: BaseId) -> Rc<MirrorDatabase<MissionVendorProperties>> {
        self.base_state(base_id)
            .expect("The player is not at the base.")
            .missions
            .clone()
    }
    pub fn update_mission_computer(&self, mission: &Rc<MissionVendorProperties>) {
        if let Some(state) = self.base_state(mission.base_2.get()) {
            state.missions.update(mission);
        }
    }
    pub fn destroy_mission_computer(&self, base_id: BaseId, key: u32) {
        if let Some(state) = self.base_state(base_id) {
            state.missions.destroy(key);
        }
    }
    pub fn complete_mission_computer_list(&self, base_id: BaseId) {
        if let Some(state) = self.base_state(base_id) {
            state.missions.complete();
        }
    }
    pub fn get_characters(
        &self,
        location: RoomId,
    ) -> Option<Rc<MirrorDatabase<CharacterProperties>>> {
        self.room_state(location)
            .map(|state| state.characters.clone())
    }
    pub fn update_character(&self, character: &Rc<CharacterProperties>) {
        let Some(entry) = self.find_room(character.room.get()) else {
            return;
        };
        let state = entry.state.borrow().clone();
        if let Some(state) = state {
            state.characters.update(character);
        }
        let control = entry.control.borrow().clone();
        if let Some(control) = control {
            control.update_character(character);
        }
    }
    pub fn complete_character_list(&self, location: RoomId) {
        if let Some(state) = self.room_state(location) {
            state.characters.complete();
        }
    }
    pub fn get_script_behaviors(
        &self,
        location: RoomId,
    ) -> Option<Rc<MirrorDatabase<ScriptBehavior>>> {
        self.room_state(location)
            .map(|state| state.behaviors.clone())
    }
    pub fn update_script_behavior(&self, behavior: &Rc<ScriptBehavior>) {
        if let Some(state) = self.room_state(behavior.room.get()) {
            state.behaviors.update(behavior);
        }
    }
    pub fn destroy_script_behavior(&self, location: RoomId, key: u32) {
        if let Some(state) = self.room_state(location) {
            state.behaviors.destroy(key);
        }
    }
    pub fn complete_script_behavior_list(&self, location: RoomId) {
        if let Some(state) = self.room_state(location) {
            state.behaviors.complete();
        }
    }
    pub fn update_ambient_script(&self, script: &Rc<AmbientScriptProperties>) {
        if let Some(state) = self.room_state(script.room.get()) {
            state.ambients.update(script);
        }
    }
    pub fn destroy_ambient_script(&self, location: RoomId, key: u32) {
        if let Some(state) = self.room_state(location) {
            state.ambients.destroy(key);
        }
    }
    pub fn complete_ambient_script_list(&self, location: RoomId) {
        if let Some(state) = self.room_state(location) {
            state.ambients.complete();
        }
    }
    pub async fn enter_base_at_start(&self, base_id: BaseId) {
        let Some(entry) = self.find_base(base_id) else {
            return;
        };
        self.enter_base(base_id).await;
        let mut start = self.require_base_state(base_id).start_room.get();
        if start == RoomId::none() {
            if ClientMain::has_server() {
                Log::warning("Failed to get start location");
            }
            start = entry.base_data.start_location.get();
        }
        self.play_room_sounds(start);
        self.go_to_location(start).await;
    }
    pub fn leave_base(&self, base_id: BaseId) {
        if self.current_room.get().is_valid() {
            self.leave_room(self.current_room.get());
        }
        if let Some(entry) = self.find_base(base_id) {
            entry.reference_count.set(entry.reference_count.get() - 1);
            if entry.reference_count.get() == 0 {
                self.release_base(base_id);
            }
        }
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().base_exit(base_id, Player::client_id());
        }
        self.current_base.set(BaseId::none());
        NavBar::close();
    }
    pub fn leave_current_base(&self) {
        if self.current_base.get().is_valid() {
            self.leave_base(self.current_base.get());
        }
    }
    pub async fn enter_base(&self, base_id: BaseId) {
        let Some(entry) = self.find_base(base_id) else {
            return;
        };
        self.current_base.set(base_id);
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().base_enter(base_id, Player::client_id());
        }
        if entry.reference_count.get() == 0 {
            self.acquire_base(base_id).await;
        }
        entry.reference_count.set(entry.reference_count.get() + 1);
    }
    pub fn get_current_base_data(&self) -> Option<Rc<BaseData>> {
        self.get_base_data(self.current_base.get())
    }
    pub fn location_base_id(&self, location: RoomId) -> BaseId {
        if location != RoomId::none()
            && let Some(entry) = self.find_location_base(location)
        {
            return entry.base_data.get_base_id();
        }
        BaseId::none()
    }
    pub async fn go_to_location(&self, location: RoomId) {
        let Some(entry) = self.find_room(location) else {
            return;
        };
        self.changing_location.set(true);
        let from_base = self.location_base_id(self.current_room.get());
        let to_base = self.location_base_id(location);
        if from_base != BaseId::none() && to_base != BaseId::none() && from_base != to_base {
            self.leave_base(from_base);
            self.enter_base(to_base).await;
            Player::set_base(to_base);
            Player::set_location(location);
            MissionBriefing::set_base(to_base);
        } else if self.current_room.get().is_valid() {
            self.leave_room(self.current_room.get());
        }

        self.current_room.set(location);
        self.find_location_base(location);
        *self.current_room_entry.borrow_mut() = Some(entry.clone());
        self.pending_elapsed.set(0.0);
        self.pending_delay.set(0.0);
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().location_enter(location, Player::client_id());
        }

        if entry.reference_count.get() == 0 {
            self.acquire_room(self.current_room.get()).await;
        }
        entry.reference_count.set(entry.reference_count.get() + 1);
        self.changing_location.set(false);
    }
    pub fn leave_room(&self, location: RoomId) {
        NeuroNetArrivalText::close_window();
        self.dereference_room(self.current_room.get());
        if !self.offline.get() && ClientMain::has_server() {
            ClientMain::server().location_exit(location, Player::client_id());
        }
        self.current_room.set(RoomId::none());
        *self.current_room_entry.borrow_mut() = None;
        self.refresh_inventory();
    }
    pub fn go_to_location_later(&self, location: RoomId, seconds: f32, play_sounds: bool) {
        self.pending_location.set(location);
        self.pending_sounds.set(play_sounds);
        self.pending_elapsed.set(0.0);
        self.pending_delay.set(seconds);
    }
    pub fn play_room_sounds(&self, location: RoomId) {
        let Some(room_data) = self.get_room_data(location) else {
            return;
        };
        let mut music = room_data.music.get();
        let mut ambience = room_data.ambient_sound.get();
        if !self.base_entered.get() {
            if !room_data.music_looped.get() {
                music.clear();
            }
            if !room_data.ambient_sound_looped.get() {
                ambience.clear();
            }
        }
        Sound::play_music(music, room_data.music_looped.get(), -1.0);
        Sound::play_ambience(ambience, room_data.ambient_sound_looped.get(), -1.0);
        self.base_entered.set(false);
        let fade = ScriptSequenceController::default_fade_time();
        ScriptSequenceController::instance().set_volume(Sound::SILENCE);
        ScriptSequenceController::instance().fade_volume(0.0, fade);
    }
    pub fn draw_current_room(&self) {
        let control = self
            .current_room_entry
            .borrow()
            .as_ref()
            .and_then(|entry| entry.control.borrow().clone());
        if let Some(control) = control {
            control.draw_room();
        }
    }
    pub fn get_base_name(&self) -> StringId {
        let Some(base_data) = self.get_current_base_data() else {
            return StringId::None;
        };
        Universe::get_base(base_data.get_base_id())
            .map_or(StringId::None, |universe_base| universe_base.get_name())
    }
    pub fn get_room() -> Option<Rc<RoomObject>> {
        Self::instance().get_current_room()
    }
    pub fn get_camera() -> Option<Rc<BaseCamera>> {
        Self::get_room().and_then(|room| room.camera.borrow().clone())
    }
    pub fn synchronization_failed() {
        if ListServer::location() == ServerLocation::Local {
            ClientMain::request_return_to_intro();
        } else {
            ClientMain::set_server_connection_lost(true);
        }
    }
    pub fn find_base_object(base_id: BaseId) -> ObjectId {
        if ClientMain::has_server() {
            let system = Universe::require_system(Player::system());
            let object = UniverseStarSystemSystemObject::new();
            let object_count = system.get_object_count();
            for object_index in 0..object_count {
                if system.get_object(object_index as i32, &object)
                    && object.base_id.get() == base_id
                {
                    return ObjectId::new(NicknameId::create(Some(&object.nickname.borrow())));
                }
            }
        }
        ObjectId::none()
    }
}
