use crate::common::BaseId;
use crate::common::BehaviorOfferKind;
use crate::common::CharacterBehaviorDescription;
use crate::common::ClientId;
use crate::common::CommReferrableState;
use crate::common::GoodId;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::OfferResponseType;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::SystemId;
use crate::common::WeightedVector;
use crate::content::BaseFaction;
use crate::content::CharacterInfo;
use crate::content::CharacterScripts;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::Fixture;
use crate::content::GoodCount;
use crate::content::MissionBaseRoom;
use crate::content::NpcMission;
use crate::content::OfferCount;
use crate::content::SceneActor;
use crate::content::SceneInfo;
use crate::content::SceneStringId;
use crate::content::bases::Character;
use crate::content::bases::DockObjectFinder;
use crate::content::bases::NpcRecord;
use crate::content::bases::Offer;
use crate::content::bases::RoomInfo;
use crate::content::bases::Scene;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::bases::Gameflow;
use crate::server::bases::Markets;
use crate::server::space::StarSystems;
use crate::server::space::StarSystemsSystemObjectEnumerator;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct BaseInfo {
    pub this: Weak<Self>,
    pub base_2: BaseId,
    pub load_count: Cell<i32>,
    pub local_faction: Cell<ReputationGroupId>,
    pub factions: Rc<WeightedVector<Rc<BaseFaction>>>,
    pub offers: Cell<OfferCount>,
    pub rooms: RefCell<BTreeMap<RoomId, Rc<RoomInfo>>>,
    pub npcs: RefCell<IndexMap<u32, Rc<NpcRecord>>>,
    pub running_scenes: RefCell<Vec<Rc<Scene>>>,
    pub mission_rooms: RefCell<Vec<Rc<MissionBaseRoom>>>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl BaseInfo {
    pub const DEFAULT_FACTION_WEIGHT: f32 = -1.0;
    pub const DEFAULT_MISSION_WEIGHT: f32 = 1.0;
    pub fn new(base: BaseId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: base,
            load_count: Cell::new(0),
            local_faction: Cell::new(ReputationGroupId::none()),
            factions: WeightedVector::new(),
            offers: Cell::new(OfferCount::new()),
            rooms: RefCell::new(BTreeMap::new()),
            npcs: RefCell::new(IndexMap::new()),
            running_scenes: RefCell::new(Vec::new()),
            mission_rooms: RefCell::new(Vec::new()),
            comm_referrable_state: CommReferrableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_vendor(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("num_offers") {
                let mut offers = self.offers.get();
                offers.min_offers = ini.get_int(0);
                offers.max_offers = ini.get_int(1);
                self.offers.set(offers);
            }
        }
    }
    pub fn room_at(&self, location: RoomId) -> Rc<RoomInfo> {
        self.rooms.borrow_mut().entry(location).or_default().clone()
    }
    pub fn place_character(&self, character: &Rc<Character>, location: RoomId) -> Rc<Character> {
        let placed = Character::duplicate(character);
        self.room_at(location)
            .characters
            .borrow_mut()
            .insert(0, placed.clone());
        placed
    }
    pub fn destruct(&self) {
        let mission_rooms = self.mission_rooms.borrow().clone();
        for mission_room in &mission_rooms {
            mission_room.fixtures.borrow_mut().clear();
        }
        let rooms: Vec<Rc<RoomInfo>> = self.rooms.borrow().values().cloned().collect();
        for room in &rooms {
            let characters = room.characters.borrow().clone();
            for character in &characters {
                character.delete();
            }
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn get_system(&self) -> Rc<SystemInfo> {
        let mut system = SystemId::none();
        if GameApi::get_system(&mut system, self.base_2) {
            return SystemInfo::require(system);
        }
        panic!("The base {} is in no system.", self.base_2.value);
    }
    pub fn read_mission_base(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("local_faction") {
                let mut local_faction = self.local_faction.get();
                Reputations::get_reputation_group(&mut local_faction, Some(&ini.value()));
                self.local_faction.set(local_faction);
            } else if ini.is_value("diff") {
            } else {
                self.read_comm_ini_data(ini);
            }
        }

        while ini.read_header() {
            if ini.is_header("BaseFaction") {
                let faction = BaseFaction::new();
                let mut weight = BaseInfo::DEFAULT_FACTION_WEIGHT;

                while ini.read_value() {
                    if ini.is_value("faction") {
                        let mut group = faction.faction.get();
                        Reputations::get_reputation_group(&mut group, Some(&ini.value()));
                        faction.faction.set(group);
                    } else if ini.is_value("weight") {
                        weight = ini.get_float(0);
                    } else if ini.is_value("mission_type") {
                        let mission = NpcMission::new();
                        mission.set_type(Some("DestroyMission"));
                        mission.min_difficulty.set(ini.get_float(1));
                        mission.max_difficulty.set(ini.get_float(2));

                        let mission_weight = if !ini.is_empty(3) {
                            ini.get_float(3)
                        } else {
                            BaseInfo::DEFAULT_MISSION_WEIGHT
                        };
                        faction
                            .missions
                            .base
                            .borrow_mut()
                            .push((mission, mission_weight));
                    } else if ini.is_value("npc") {
                        faction
                            .npcs
                            .add_unique(&NicknameId::create(Some(&ini.value())));
                    }
                }

                self.factions.base.borrow_mut().push((faction, weight));
            } else if ini.is_header("mBase") {
                break;
            }
        }
    }
    pub fn load(&self, ini: Option<&mut IniReader>) {
        let load_count = self.load_count.get();
        self.load_count.set(load_count.wrapping_add(1));
        if load_count != 0 {
            return;
        }

        let mut reader = IniReader::new();
        let ini = match ini {
            Some(ini) => ini,
            None => {
                BaseInfo::find_base_section(&mut reader, self.base_2);
                &mut reader
            }
        };

        while ini.read_header() {
            if ini.is_header("MVendor") {
                self.read_vendor(ini);
            } else if ini.is_header("GF_NPC") {
                let npc = NpcRecord::new();
                let mut nickname = IdString::new();
                NpcRecord::read_npc(&mut nickname, &npc, ini, self.base_2);
                self.npcs.borrow_mut().entry(nickname.id).or_insert(npc);
            } else if ini.is_header("mRoom") {
                let mission_room = MissionBaseRoom::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        mission_room
                            .room
                            .set(Gameflow::find_location(self.base_2, Some(&ini.value())));
                    } else if ini.is_value("character_density") {
                        mission_room.character_density.set(ini.get_int(0));
                    } else if ini.is_value("fixture") {
                        let fixture = Fixture::new();
                        let record = self
                            .npcs
                            .borrow()
                            .get(&NicknameId::create(Some(&ini.get_string(0))))
                            .cloned();
                        if let Some(record) = record {
                            *fixture.npc.borrow_mut() = Some(record);
                            let mut placement = fixture.placement.get();
                            let found = Gameflow::get_character_placement_by_name(
                                mission_room.room.get(),
                                Some(&ini.get_string(1)),
                                &mut placement,
                            );
                            fixture.placement.set(placement);
                            if found {
                                fixture.set_name(ini.get_string(2));
                                fixture.set_type(ini.get_string(3));
                                mission_room.fixtures.borrow_mut().push(fixture);
                            }
                        }
                    }
                }

                if mission_room.room.get().is_valid() {
                    self.mission_rooms.borrow_mut().push(mission_room);
                } else {
                    mission_room.fixtures.borrow_mut().clear();
                }
            } else if ini.is_header("mBase") {
                break;
            }
        }

        let factions = self.factions.base.borrow().clone();
        for (faction, _) in &factions {
            let npcs = faction.npcs.base.borrow().clone();
            for npc in &npcs {
                let record = self.npcs.borrow().get(npc).cloned();
                if let Some(record) = record {
                    record.base.affiliation.set(faction.faction.get());
                }
            }
        }
    }
    pub fn unload(&self) {
        self.load_count.set(self.load_count.get().wrapping_sub(1));
        if self.load_count.get() == 0 {
            let rooms: Vec<Rc<RoomInfo>> = self.rooms.borrow().values().cloned().collect();
            for room in &rooms {
                let characters = room.characters.borrow().clone();
                for character in &characters {
                    character.delete();
                }
            }
            self.rooms.borrow_mut().clear();
            let mission_rooms = self.mission_rooms.borrow().clone();
            for mission_room in &mission_rooms {
                mission_room.fixtures.borrow_mut().clear();
            }
            self.mission_rooms.borrow_mut().clear();
            self.npcs.borrow_mut().clear();
        }
    }
    pub fn get_commodities_for_sale(&self, goods: &mut Vec<GoodCount>) {
        let mut count = 0;
        Markets::get_commodities_for_sale_count(self.base_2, &mut count);
        if count == 0 {
            goods.clear();
            return;
        }

        let mut ids = vec![GoodId::default(); count as usize];
        Markets::get_commodities_for_sale(self.base_2, &mut ids, &mut count);
        for &id in &ids[..count as usize] {
            goods.push(GoodCount::new(id, 1));
        }
    }
    pub fn get_commodities_in_demand(&self, goods: &mut Vec<GoodCount>) {
        let mut count = 0;
        Markets::get_commodities_in_demand_count(self.base_2, &mut count);
        if count == 0 {
            goods.clear();
            return;
        }

        let mut ids = vec![GoodId::default(); count as usize];
        Markets::get_commodities_in_demand(self.base_2, &mut ids, &mut count);
        for &id in &ids[..count as usize] {
            let mut min_inventory = 0;
            Markets::get_min_inventory(self.base_2, id, &mut min_inventory);
            goods.push(GoodCount::new(id, min_inventory as u32));
        }
    }
    pub fn find_faction(&self, faction: ReputationGroupId) -> Option<Rc<BaseFaction>> {
        for (entry, _) in self.factions.base.borrow().iter() {
            if entry.faction.get() == faction {
                return Some(entry.clone());
            }
        }
        None
    }
    pub fn find_room(&self, location: RoomId) -> Option<Rc<RoomInfo>> {
        self.rooms.borrow().get(&location).cloned()
    }
    pub fn require_room(&self, location: RoomId) -> Rc<RoomInfo> {
        self.find_room(location)
            .unwrap_or_else(|| panic!("No character stands in the room {}.", location))
    }
    pub fn get_room_density(&self, room: RoomId) -> i32 {
        for mission_room in self.mission_rooms.borrow().iter() {
            if mission_room.room.get() == room {
                return mission_room.character_density.get();
            }
        }
        0
    }
    pub fn find_dock_object(&self, position: &mut Vector) -> ObjectId {
        let finder = DockObjectFinder::new(self.base_2, position);
        StarSystems::enumerate_objects(
            self.get_system().get_id(),
            &(finder.clone() as Rc<dyn StarSystemsSystemObjectEnumerator>),
        );
        *position = finder.position.get();
        finder.dock_object.get()
    }
    pub fn clear_all() {
        let module = ContentModule::current();
        let infos: Vec<Rc<BaseInfo>> = module.base_infos.borrow().values().cloned().collect();
        for info in &infos {
            info.delete();
        }
        module.base_infos.borrow_mut().clear();
    }
    pub fn load_all() {
        BaseInfo::clear_all();
        BaseInfo::create_all();
    }
    pub fn find(base: BaseId) -> Option<Rc<BaseInfo>> {
        ContentModule::current()
            .base_infos
            .borrow()
            .get(&base)
            .cloned()
    }
    pub fn require(base: BaseId) -> Rc<BaseInfo> {
        BaseInfo::find(base).unwrap_or_else(|| panic!("The base {} is not known.", base.value))
    }
    pub fn find_base_section(ini: &mut IniReader, base: BaseId) {
        if !ContentData::open_ini(Some("missions\\mBases.ini"), ini) {
            return;
        }

        let mut nickname = String::new();
        GameApi::get_base_nickname(&mut nickname, 64, base);
        while ini.read_header() {
            if !ini.is_header("MBase") {
                continue;
            }

            while ini.read_value() {
                if ini.is_value("nickname") && eq_ignore_case(&nickname, &ini.value()) {
                    return;
                }
            }
        }
    }
    pub fn create_all() {
        let module = ContentModule::current();
        let mut base = BaseId::none();
        while GameApi::next_base_id(&mut base) {
            let info = BaseInfo::new(base);
            module.base_infos.borrow_mut().entry(base).or_insert(info);
        }

        let mut ini = IniReader::new();
        if ContentData::open_ini(Some("missions\\mBases.ini"), &mut ini) {
            ini.read_header();
        }

        while !ini.is_end() && ini.is_header("mBase") {
            ini.read_value();
            if GameApi::get_base_id(&mut base, Some(&ini.value())) {
                let info = module.base_infos.borrow().get(&base).cloned();
                if let Some(info) = info {
                    info.read_mission_base(&mut ini);
                    continue;
                }
            }
            while ini.read_header() && !ini.is_header("mBase") {}
        }
    }
    pub fn add_character(&self, info: &Rc<CharacterInfo>) -> Rc<Character> {
        let character = Character::new();
        character.create(info);
        let result = self.place_character(&character, info.location.get());
        character.delete();
        result
    }
    pub fn release_character(
        &self,
        character: &Rc<Character>,
        kept_actors: Option<&[Rc<SceneActor>]>,
    ) {
        character
            .references
            .set(character.references.get().wrapping_sub(1));
        if character.references.get() != 0 {
            return;
        }

        if let Some(kept_actors) = kept_actors {
            for actor in kept_actors {
                if actor.fixture() == character.fixture() {
                    return;
                }
            }
        }

        let room = self
            .rooms
            .borrow()
            .get(&character.location.get())
            .cloned()
            .expect("The given key was not present in the dictionary.");
        if character.offer.content.borrow().is_some() {
            character.set_behavior(Character::NO_BEHAVIOR);
        }

        let mut handle = character.handle.get();
        Gameflow::character_destroy(&mut handle);
        character.delete();
        let mut characters = room.characters.borrow_mut();
        if let Some(index) = characters
            .iter()
            .position(|candidate| Rc::ptr_eq(candidate, character))
        {
            characters.remove(index);
        }
    }
    pub fn find_character(&self, character: &mut Option<Rc<Character>>, handle: u32) -> bool {
        for room in self.rooms.borrow().values() {
            for candidate in room.characters.borrow().iter() {
                if candidate.handle.get() == handle {
                    *character = Some(candidate.clone());
                    return true;
                }
            }
        }
        false
    }
    pub fn add_client(&self, client: ClientId) {
        let mission_rooms = self.mission_rooms.borrow().clone();
        for mission_room in &mission_rooms {
            let fixtures = mission_room.fixtures.borrow().clone();
            for fixture in &fixtures {
                let room = self.find_room(mission_room.room.get());
                if let Some(room) = room {
                    if room.has_user(client, fixture.placement.get() as u32) {
                        continue;
                    }

                    let mut character: Option<Rc<Character>> = None;
                    if room.find_character(&fixture.r#type(), client, &mut character) {
                        let character = character.expect("character");
                        character
                            .references
                            .set(character.references.get().wrapping_add(1));
                        room.client_characters.borrow_mut().push(character);
                        continue;
                    }
                }

                let info = CharacterInfo::new();
                let npc = fixture
                    .npc
                    .borrow()
                    .clone()
                    .expect("No NPC stands at the fixture.");
                info.individual_name.set(npc.base.individual_name.get());
                info.affiliation.set(npc.base.affiliation.get());
                info.client.set(client);
                info.location.set(mission_room.room.get());
                info.placement.set(fixture.placement.get());
                info.set_fixture(fixture.r#type());
                info.set_posture(fixture.name());
                *info.costume.borrow_mut() = npc.base.costume.borrow().clone();
                info.nickname.set(npc.base.nickname.get());
                info.voice.set(npc.base.voice.get());

                let client_character = self.add_character(&info);
                self.require_room(mission_room.room.get())
                    .client_characters
                    .borrow_mut()
                    .push(client_character.clone());

                let offer = Offer::new();
                npc.make_offer(&offer, &ContentPlayer::require(client));
                client_character.set_offer(&offer);
                CharacterScripts::start_character_script(&client_character);
                offer.delete();
            }
        }
    }
    pub fn remove_client(&self, client: ClientId) {
        let rooms: Vec<Rc<RoomInfo>> = self.rooms.borrow().values().cloned().collect();
        for room in &rooms {
            let mut index = 0;
            while index < room.client_characters.borrow().len() {
                let character = room.client_characters.borrow()[index].clone();
                if character.client.get() == client {
                    self.release_character(&character, None);
                    room.client_characters.borrow_mut().remove(index);
                } else {
                    index += 1;
                }
            }
        }
    }
    pub fn start_scene(&self, info: &Rc<SceneInfo>, client: ClientId, user: u32) -> i32 {
        let module = ContentModule::current();
        let id = module.next_scene_id.get();
        module.next_scene_id.set(id.wrapping_add(1));

        let scene = Scene::new(self.rc());
        scene.id.set(id);
        scene.client.set(client);
        scene.location.set(info.location.get());

        let behavior = CharacterBehaviorDescription::new();
        behavior.location.set(info.location.get());
        behavior.rtc.set(info.rtc.get());
        behavior.autoplay.set(info.autoplay.get());
        behavior.skippable.set(false);
        behavior.bind_character.set(false);
        behavior.place_entities.set(true);
        let scene_lines = Scene::with_scene_lines(|lines| lines.borrow().clone());
        for line in &scene_lines {
            CharacterScripts::add_script_string(
                &behavior,
                info.get_string(line.id).as_deref(),
                line.r#type,
            );
        }
        behavior.character_count.set(0);
        behavior.relocate_location.set(info.relocate_location.get());
        behavior.start_room.set(info.start_room.get());
        behavior.offer_text.begin_mad_lib(info.text.get());
        behavior
            .offer_kind
            .set(if info.get_string(SceneStringId::Offer).is_some() {
                BehaviorOfferKind::Mission
            } else {
                BehaviorOfferKind::Story
            });
        behavior.user.set(user);
        behavior.client.set(client);
        behavior.response_type.set(OfferResponseType::None);

        let room = self.room_at(info.location.get());
        let reserved_placements = info.reserved_placements.borrow().clone();
        scene.users.borrow_mut().reserve(reserved_placements.len());
        for spot in &reserved_placements {
            room.add_user(client, *spot as u32);
            scene.users.borrow_mut().push(*spot);
        }

        let actors = info.actors.borrow().clone();
        for actor_index in (0..actors.len()).rev() {
            let actor = &actors[actor_index];
            let mut character: Option<Rc<Character>> = None;

            let character = if actor.fixture.borrow().is_empty()
                || !room.find_character(&actor.fixture(), client, &mut character)
            {
                let character_info = CharacterInfo::new();
                character_info.client.set(client);
                let npc = actor
                    .npc
                    .borrow()
                    .clone()
                    .expect("The actor is no known NPC.");
                let npc_base = npc.npc_character_base();
                character_info
                    .individual_name
                    .set(npc_base.individual_name.get());
                character_info.affiliation.set(npc_base.affiliation.get());
                *character_info.costume.borrow_mut() = npc_base.costume.borrow().clone();
                character_info.voice.set(npc_base.voice.get());
                character_info.location.set(info.location.get());
                character_info.placement.set(actor.placement.get());
                character_info.set_fixture(actor.fixture());
                character_info.set_posture(actor.posture.borrow().clone());

                let new_character = Character::new();
                new_character.create(&character_info);
                behavior.fixtures.borrow_mut()[actor_index] = Some(actor.fixture());
                behavior.characters.borrow_mut()[actor_index] = new_character.handle.get();
                let character = self.place_character(&new_character, info.location.get());
                new_character.delete();
                character
            } else {
                let character = character.expect("character");
                character
                    .references
                    .set(character.references.get().wrapping_add(1));
                behavior.fixtures.borrow_mut()[actor_index] = Some(character.fixture());
                behavior.characters.borrow_mut()[actor_index] = character.handle.get();
                character
            };

            behavior
                .character_count
                .set(behavior.character_count.get().wrapping_add(1));
            if actor_index == 0 {
                let behavior_id = Gameflow::character_behavior_create(&behavior);
                character.set_offer(&Offer::new());
                character.set_behavior(behavior_id);
            } else if character.offer.content.borrow().is_none() {
                character.set_behavior(Character::NO_BEHAVIOR);
            }

            scene.characters.borrow_mut().insert(0, character);
        }

        self.running_scenes.borrow_mut().push(scene);
        id
    }
    pub fn end_scene(&self, id: i32, kept_actors: Option<&[Rc<SceneActor>]>) {
        let scenes = self.running_scenes.borrow().clone();
        for scene in &scenes {
            if scene.id.get() == id {
                scene.end(kept_actors);
                let mut running_scenes = self.running_scenes.borrow_mut();
                if let Some(index) = running_scenes
                    .iter()
                    .position(|candidate| Rc::ptr_eq(candidate, scene))
                {
                    running_scenes.remove(index);
                }
                break;
            }
        }
    }
}

impl ICommReferrable for BaseInfo {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}
