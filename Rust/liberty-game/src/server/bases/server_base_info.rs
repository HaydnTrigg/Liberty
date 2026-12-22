use crate::common::BaseData;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::MarketGoodInfo;
use crate::common::MissionVendorAcceptance;
use crate::common::MissionVendorProperties;
use crate::common::NewsBroadcastProperties;
use crate::common::RoomId;
use crate::server::ServerModule;
use crate::server::bases::BaseDatabase;
use crate::server::bases::BaseRoom;
use crate::server::bases::MissionComputerRecord;
use crate::server::bases::NewsBroadcastRecord;
use crate::server::bases::RecordList;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerBaseInfo {
    pub this: Weak<Self>,
    pub data: Rc<BaseData>,
    pub id: BaseId,
    pub rooms: Vec<Rc<BaseRoom>>,
    pub missions: Rc<RecordList<MissionComputerRecord>>,
    pub news: Rc<RecordList<NewsBroadcastRecord>>,
    pub clients: RefCell<Vec<ClientId>>,
}

impl ServerBaseInfo {
    pub fn new(data: Rc<BaseData>) -> Rc<Self> {
        let id = data.base_id.get();
        let room_data_list = data.room_data_list.borrow().clone();
        let mut rooms = Vec::with_capacity(room_data_list.len());
        for room in room_data_list {
            rooms.push(BaseRoom::new(room.room_id.get(), room.clone()));
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            data,
            id,
            rooms,
            missions: RecordList::new(),
            news: RecordList::new(),
            clients: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_id(&self) -> BaseId {
        self.id
    }
    pub fn get_rooms(&self) -> Vec<Rc<BaseRoom>> {
        self.rooms.clone()
    }
    pub fn has_clients(&self) -> bool {
        !self.clients.borrow().is_empty()
    }
    pub fn send_start_room(&self, client: ClientId) {
        let mut room = self.data.start_location.get();
        if room == RoomId::none() {
            Log::error(&format!(
                "No start room in base {}",
                self.data.base_id.get()
            ));
        }
        for candidate in &self.rooms {
            let start = candidate.get_start_room();
            if start != RoomId::none() {
                room = start;
                break;
            }
        }
        ServerModule::current()
            .client()
            .send_set_start_room(client, self.id, room);
    }
    pub fn get_market_good(&self, good: GoodId) -> Option<Rc<MarketGoodInfo>> {
        self.data.market.borrow().get(&good).cloned()
    }
    pub fn get_min_inventory(&self, good: GoodId) -> i32 {
        let market_good = self.get_market_good(good);
        match market_good {
            Some(market_good) => market_good.minimum.get(),
            None => 0,
        }
    }
    pub fn get_price(&self, good: GoodId) -> f32 {
        let market_good = self.get_market_good(good);
        if let Some(market_good) = market_good {
            return market_good.price.get();
        }
        let nominal = GoodList::find_by_id(good);
        match nominal {
            Some(nominal) => nominal.price.get(),
            None => 0.0,
        }
    }
    pub fn get_for_sale_count(&self) -> i32 {
        BaseDatabase::count_commodities(&self.data, &mut |good| {
            MarketGoodInfo::is_sold_by_base(good)
        })
    }
    pub fn get_in_demand_count(&self) -> i32 {
        BaseDatabase::count_commodities(&self.data, &mut |good| {
            MarketGoodInfo::is_bought_by_base(good)
        })
    }
    pub fn get_for_sale(&self, goods: &mut [GoodId], count: &mut i32) {
        BaseDatabase::list_commodities(
            &self.data,
            &mut |good| MarketGoodInfo::is_sold_by_base(good),
            goods,
            count,
        );
    }
    pub fn get_in_demand(&self, goods: &mut [GoodId], count: &mut i32) {
        BaseDatabase::list_commodities(
            &self.data,
            &mut |good| MarketGoodInfo::is_bought_by_base(good),
            goods,
            count,
        );
    }
    pub fn add_mission(&self, properties: &Rc<MissionVendorProperties>, client: ClientId) -> u32 {
        let record = MissionComputerRecord::new();
        record.properties.copy_from(properties);
        let added = ServerModule::current().mission_ids.allocate() as u32;
        record.properties.id.set(added);
        let clients = self.clients.borrow().clone();
        self.missions.add(&record, client, &clients);
        added
    }
    pub fn remove_mission(&self, mission: u32) {
        let clients = self.clients.borrow().clone();
        self.missions.remove(mission, &clients);
        ServerModule::current().mission_ids.free(mission);
    }
    pub fn send_mission_acceptance(
        &self,
        mission: u32,
        accepted: bool,
        text: &Rc<FormattedText>,
        client: ClientId,
    ) {
        let acceptance = MissionVendorAcceptance::new();
        acceptance.mission.set(mission);
        acceptance.base_2.set(self.id);
        acceptance.accepted.set(accepted);
        acceptance.text.copy_from(text);
        ServerModule::current()
            .client()
            .send_mission_vendor_acceptance(client, &acceptance);
    }
    pub fn add_news(&self, properties: &Rc<NewsBroadcastProperties>, client: ClientId) -> u32 {
        let record = NewsBroadcastRecord::new();
        record.properties.copy_from(properties);
        let added = ServerModule::current().news_ids.allocate() as u32;
        record.properties.id.set(added);
        let clients = self.clients.borrow().clone();
        self.news.add(&record, client, &clients);
        added
    }
    pub fn remove_news(&self, item: u32) {
        let clients = self.clients.borrow().clone();
        self.news.remove(item, &clients);
        ServerModule::current().news_ids.free(item);
    }
    pub fn add_client(&self, client: ClientId) {
        let added = BaseDatabase::add_client_id(&mut self.clients.borrow_mut(), client);
        if added {
            self.send_start_room(client);
            self.missions.send_all(client);
            ServerModule::current()
                .client()
                .send_complete_mission_computer_list(client, self.id);
            self.news.send_all(client);
            ServerModule::current()
                .client()
                .send_complete_news_broadcast_list(client, self.id);
        }
    }
    pub fn remove_client(&self, client: ClientId) {
        BaseDatabase::remove_client_id(&mut self.clients.borrow_mut(), client);
    }
    pub fn update(&self) {
        for room in &self.rooms {
            if room.has_clients() {
                room.update();
            }
        }
        let clients = self.clients.borrow().clone();
        self.missions.update(&clients);
        self.news.update(&clients);
    }
}
