use crate::common::AmbientScriptProperties;
use crate::common::BaseData;
use crate::common::BaseDataList;
use crate::common::BaseId;
use crate::common::CharacterProperties;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::MarketGoodInfo;
use crate::common::MissionVendorProperties;
use crate::common::NewsBroadcastProperties;
use crate::common::RoomId;
use crate::common::ScriptBehavior;
use crate::server::ServerModule;
use crate::server::bases::BaseRoom;
use crate::server::bases::ServerBaseInfo;
use indexmap::IndexMap;
use liberty_platform::Log;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BaseDatabase {
    pub this: Weak<Self>,
    pub bases: RefCell<Vec<Rc<ServerBaseInfo>>>,
    pub base_map: RefCell<BTreeMap<BaseId, Rc<ServerBaseInfo>>>,
    pub room_map: RefCell<BTreeMap<RoomId, Rc<BaseRoom>>>,
    pub character_rooms: RefCell<IndexMap<u32, Rc<BaseRoom>>>,
    pub behavior_rooms: RefCell<IndexMap<u32, Rc<BaseRoom>>>,
    pub mission_bases: RefCell<IndexMap<u32, Rc<ServerBaseInfo>>>,
    pub news_bases: RefCell<IndexMap<u32, Rc<ServerBaseInfo>>>,
    pub ambient_rooms: RefCell<IndexMap<u32, Rc<BaseRoom>>>,
}

impl BaseDatabase {
    pub const PLAYER_FIDGET_SCRIPT: &str = "scripts\\extras\\player_fidget.thn";
    pub const COMMODITY_TYPE: i32 = 0;
    pub const CHARACTER_KIND: &str = "npc character";
    pub const BEHAVIOR_KIND: &str = "behavior";
    pub const MISSION_KIND: &str = "mission vendor offer";
    pub const NEWS_KIND: &str = "news broadcast";
    pub const AMBIENT_KIND: &str = "ambient script";
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bases: RefCell::new(Default::default()),
            base_map: RefCell::new(Default::default()),
            room_map: RefCell::new(Default::default()),
            character_rooms: RefCell::new(Default::default()),
            behavior_rooms: RefCell::new(Default::default()),
            mission_bases: RefCell::new(Default::default()),
            news_bases: RefCell::new(Default::default()),
            ambient_rooms: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get() -> Rc<BaseDatabase> {
        ServerModule::current().base_database.clone()
    }
    pub fn load(&self) {
        let list = BaseDataList::required();
        let datas = list.bases.borrow().clone();
        let mut bases = Vec::with_capacity(datas.len());
        for data in datas {
            bases.push(ServerBaseInfo::new(data));
        }
        *self.bases.borrow_mut() = bases;
        let bases = self.bases.borrow().clone();
        for base in bases {
            self.base_map
                .borrow_mut()
                .entry(base.get_id())
                .or_insert_with(|| base.clone());
            for room in base.get_rooms() {
                self.room_map
                    .borrow_mut()
                    .entry(room.get_id())
                    .or_insert_with(|| room.clone());
            }
        }
    }
    pub fn shutdown(&self) {
        self.base_map.borrow_mut().clear();
        self.room_map.borrow_mut().clear();
        self.character_rooms.borrow_mut().clear();
        self.behavior_rooms.borrow_mut().clear();
        self.mission_bases.borrow_mut().clear();
        self.news_bases.borrow_mut().clear();
        self.ambient_rooms.borrow_mut().clear();
        self.bases.borrow_mut().clear();
    }
    pub fn update(&self) {
        let bases = self.bases.borrow().clone();
        for base in bases {
            if base.has_clients() {
                base.update();
            }
        }
    }
    pub fn get_base(&self, base: BaseId) -> Option<Rc<ServerBaseInfo>> {
        let base_info = self.base_map.borrow().get(&base).cloned();
        if base_info.is_none() {
            Log::error(&format!("Base {} is invalid", base));
        }
        base_info
    }
    pub fn get_room(&self, room: RoomId) -> Option<Rc<BaseRoom>> {
        let location = self.room_map.borrow().get(&room).cloned();
        if location.is_none() {
            Log::error(&format!("Location {} is invalid", room));
        }
        location
    }
    pub fn enter_base(&self, base: BaseId) {
        let base_info = self.get_base(base);
        if let Some(base_info) = base_info {
            for room in base_info.get_rooms() {
                room.get_data().load();
            }
        }
    }
    pub fn exit_base(&self, base: BaseId) {
        self.get_base(base);
    }
    pub fn enter_location(&self, client: ClientId, room: RoomId) {
        let location = self.get_room(room);
        if let Some(location) = location {
            location.add_player(client);
        }
    }
    pub fn exit_location(&self, client: ClientId, room: RoomId) {
        let location = self.get_room(room);
        if let Some(location) = location {
            location.remove_player(client);
        }
    }
    pub fn base_info_request(&self, client: ClientId, base: BaseId, enter: bool) {
        let Some(base_info) = self.get_base(base) else {
            return;
        };
        if enter {
            base_info.add_client(client);
        } else {
            base_info.remove_client(client);
        }
    }
    pub fn location_info_request(&self, client: ClientId, room: RoomId, enter: bool) {
        let Some(location) = self.get_room(room) else {
            return;
        };
        if enter {
            location.add_client(client);
        } else {
            location.remove_client(client);
        }
    }
    pub fn add_character(&self, properties: &Rc<CharacterProperties>, client: ClientId) -> u32 {
        let Some(room) = self.get_room(properties.room.get()) else {
            return 0;
        };
        let character = room.add_character(properties, client);
        self.character_rooms
            .borrow_mut()
            .entry(character)
            .or_insert(room);
        character
    }
    pub fn remove_character(&self, character: u32) {
        let room = Self::find_place(
            &self.character_rooms.borrow(),
            character,
            Some(Self::CHARACTER_KIND),
        );
        if let Some(room) = room {
            room.remove_character(character);
        }
        Self::forget_place(
            &mut self.character_rooms.borrow_mut(),
            character,
            Some(Self::CHARACTER_KIND),
        );
    }
    pub fn set_character_behavior(&self, character: u32, behavior: u32) {
        let Some(room) = Self::find_place(
            &self.character_rooms.borrow(),
            character,
            Some(Self::CHARACTER_KIND),
        ) else {
            return;
        };
        let record = room.find_character(character);
        if let Some(record) = record {
            record.properties.behavior.set(behavior as i32);
            record.base.changed.set(true);
        }
    }
    pub fn add_behavior(&self, behavior: &Rc<ScriptBehavior>, client: ClientId) -> u32 {
        let Some(room) = self.get_room(behavior.room.get()) else {
            return u32::MAX;
        };
        let added = room.add_behavior(behavior, client);
        self.behavior_rooms
            .borrow_mut()
            .entry(added)
            .or_insert(room);
        added
    }
    pub fn remove_behavior(&self, behavior: u32) {
        let room = Self::find_place(
            &self.behavior_rooms.borrow(),
            behavior,
            Some(Self::BEHAVIOR_KIND),
        );
        if let Some(room) = room {
            room.remove_behavior(behavior);
        }
        Self::forget_place(
            &mut self.behavior_rooms.borrow_mut(),
            behavior,
            Some(Self::BEHAVIOR_KIND),
        );
    }
    pub fn add_mission(&self, properties: &Rc<MissionVendorProperties>, client: ClientId) -> u32 {
        let Some(base) = self.get_base(properties.base_2.get()) else {
            return u32::MAX;
        };
        let added = base.add_mission(properties, client);
        self.mission_bases.borrow_mut().entry(added).or_insert(base);
        added
    }
    pub fn remove_mission(&self, mission: u32) {
        let base = Self::find_place(
            &self.mission_bases.borrow(),
            mission,
            Some(Self::MISSION_KIND),
        );
        if let Some(base) = base {
            base.remove_mission(mission);
        }
        Self::forget_place(
            &mut self.mission_bases.borrow_mut(),
            mission,
            Some(Self::MISSION_KIND),
        );
    }
    pub fn mission_acceptance(
        &self,
        mission: u32,
        accepted: bool,
        text: &Rc<FormattedText>,
        client: ClientId,
    ) {
        let base = Self::find_place(
            &self.mission_bases.borrow(),
            mission,
            Some(Self::MISSION_KIND),
        );
        if let Some(base) = base {
            base.send_mission_acceptance(mission, accepted, text, client);
        }
    }
    pub fn add_news(&self, properties: &Rc<NewsBroadcastProperties>, client: ClientId) -> u32 {
        let Some(base) = self.get_base(properties.base_2.get()) else {
            return u32::MAX;
        };
        let added = base.add_news(properties, client);
        self.news_bases.borrow_mut().entry(added).or_insert(base);
        added
    }
    pub fn remove_news(&self, item: u32) {
        let base = Self::find_place(&self.news_bases.borrow(), item, Some(Self::NEWS_KIND));
        if let Some(base) = base {
            base.remove_news(item);
        }
        Self::forget_place(
            &mut self.news_bases.borrow_mut(),
            item,
            Some(Self::NEWS_KIND),
        );
    }
    pub fn add_ambient(&self, properties: &Rc<AmbientScriptProperties>, client: ClientId) -> u32 {
        let Some(room) = self.get_room(properties.room.get()) else {
            return u32::MAX;
        };
        let added = room.add_ambient(properties, client);
        self.ambient_rooms.borrow_mut().entry(added).or_insert(room);
        added
    }
    pub fn remove_ambient(&self, ambient: u32) {
        let room = Self::find_place(
            &self.ambient_rooms.borrow(),
            ambient,
            Some(Self::AMBIENT_KIND),
        );
        if let Some(room) = room {
            room.remove_ambient(ambient);
        }
        Self::forget_place(
            &mut self.ambient_rooms.borrow_mut(),
            ambient,
            Some(Self::AMBIENT_KIND),
        );
    }
    pub fn startup_bases() {
        BaseDatabase::get().load();
    }
    pub fn update_bases() {
        BaseDatabase::get().update();
    }
    pub fn shutdown_bases() {
        BaseDatabase::get().shutdown();
    }
    pub fn remove_client_from_base(client: ClientId) {
        let player = ServerModule::current().players.get(client);
        let location = player.location.get();
        let base = player.base_2.get();
        if base.is_valid() {
            if location.is_valid() {
                BaseDatabase::get().exit_location(client, location);
            }
            BaseDatabase::get().exit_base(base);
        }
        player.base_2.set(BaseId::none());
        player.location.set(RoomId::none());
    }
    pub fn add_client_id(clients: &mut Vec<ClientId>, client: ClientId) -> bool {
        if clients.contains(&client) {
            return false;
        }
        clients.push(client);
        true
    }
    pub fn remove_client_id(clients: &mut Vec<ClientId>, client: ClientId) {
        if let Some(index) = clients.iter().position(|&candidate| candidate == client) {
            clients.remove(index);
        }
    }
    pub fn allocate_character_id() -> u32 {
        let index = ServerModule::current().character_ids.allocate();
        if index < 0 {
            u32::MAX
        } else {
            (index as u32).wrapping_add(1)
        }
    }
    pub fn free_character_id(id: u32) {
        ServerModule::current()
            .character_ids
            .free(id.wrapping_sub(1));
    }
    pub fn count_commodities(
        data: &Rc<BaseData>,
        traded: &mut dyn FnMut(&Rc<MarketGoodInfo>) -> bool,
    ) -> i32 {
        let mut count = 0;
        let market: Vec<Rc<MarketGoodInfo>> = data.market.borrow().values().cloned().collect();
        for market_good in market {
            let good = GoodList::find_by_id(market_good.good_id.get());
            if let Some(good) = good
                && good.r#type.get() as i32 == Self::COMMODITY_TYPE
                && traded(&market_good)
            {
                count += 1;
            }
        }
        count
    }
    pub fn list_commodities(
        data: &Rc<BaseData>,
        traded: &mut dyn FnMut(&Rc<MarketGoodInfo>) -> bool,
        goods: &mut [GoodId],
        count: &mut i32,
    ) {
        let capacity = *count;
        let mut listed = 0;
        let market: Vec<Rc<MarketGoodInfo>> = data.market.borrow().values().cloned().collect();
        for market_good in market {
            let good = GoodList::find_by_id(market_good.good_id.get());
            if let Some(good) = good
                && good.r#type.get() as i32 == Self::COMMODITY_TYPE
                && traded(&market_good)
                && listed < capacity
            {
                goods[listed as usize] = market_good.good_id.get();
                listed += 1;
            }
        }
        *count = listed;
    }
    pub fn find_place<T: ?Sized + 'static>(
        places: &IndexMap<u32, Rc<T>>,
        id: u32,
        kind: Option<&str>,
    ) -> Option<Rc<T>> {
        let place = places.get(&id).cloned();
        if place.is_none() {
            Log::error(&format!("Could not find {} {}", kind.unwrap_or(""), id));
        }
        place
    }
    pub fn forget_place<T: 'static>(places: &mut IndexMap<u32, T>, id: u32, kind: Option<&str>) {
        if places.shift_remove(&id).is_none() {
            Log::error(&format!("Could not find {} {}", kind.unwrap_or(""), id));
        }
    }
}
