use crate::common::BaseId;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::MarketGoodInfo;
use crate::common::NicknameId;
use crate::common::RoomData;
use crate::common::RoomId;
use crate::common::TransactionType;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct MarketGoodTerms {
    pub minimum: i32,
    pub stock: i32,
    pub transaction_type: TransactionType,
    pub price_scale: f32,
    pub required_level: f32,
    pub required_reputation: f32,
}

impl Default for MarketGoodTerms {
    fn default() -> Self {
        Self {
            minimum: 0,
            stock: 0,
            transaction_type: TransactionType::BuysAndSells,
            price_scale: 1.0,
            required_level: 0.0,
            required_reputation: -1.0,
        }
    }
}

#[derive(Default)]
pub struct BaseData {
    pub this: Weak<Self>,
    pub base_id: Cell<BaseId>,
    pub start_location: Cell<RoomId>,
    pub price_variance: Cell<f32>,
    pub ship_repair_cost: Cell<f32>,
    pub market: RefCell<BTreeMap<GoodId, Rc<MarketGoodInfo>>>,
    pub room_data_list: RefCell<Vec<Rc<RoomData>>>,
}

impl BaseData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship_repair_cost: Cell::new(0.33),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_base_id(&self) -> BaseId {
        self.base_id.get()
    }
    pub fn get_const_room_data_list(&self) -> Vec<Rc<RoomData>> {
        self.room_data_list.borrow().clone()
    }
    pub fn get_market(&self) -> BTreeMap<GoodId, Rc<MarketGoodInfo>> {
        self.market.borrow().clone()
    }
    pub fn destruct(&self) {
        let rooms = self.room_data_list.borrow().clone();
        for room in &rooms {
            room.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn set_market_good(&self, good_id: GoodId, terms: MarketGoodTerms) {
        if terms.minimum == 0
            && terms.stock == 0
            && terms.transaction_type == TransactionType::BuysAndSells
            && terms.price_scale == 1.0
            && terms.required_level == 0.0
            && terms.required_reputation == -1.0
        {
            return;
        }

        let market_good = MarketGoodInfo::new();
        market_good.good_id.set(good_id);
        market_good.price.set(FloatConversion::float_to_int(
            GoodList::require(good_id).price.get() * terms.price_scale,
        ) as f32);
        market_good.minimum.set(terms.minimum);
        market_good.stock.set(terms.stock);
        market_good.transaction.set(terms.transaction_type);
        market_good.required_level.set(terms.required_level);
        market_good
            .required_reputation
            .set(terms.required_reputation);
        let entry = self.market.borrow().get(&good_id).cloned();
        match entry {
            Some(entry) => entry.copy_from(&market_good),
            None => {
                self.market.borrow_mut().insert(good_id, market_good);
            }
        }
    }
    fn read_base_block(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("nickname") {
            } else if ini.is_value("start_room") {
                self.start_location.set(Self::make_location_id(
                    self.base_id.get(),
                    Some(&ini.value()),
                ));
            } else if ini.is_value("price_variance") {
                self.price_variance.set(ini.get_float(0));
            } else if ini.is_value("ship_repair_cost") {
                self.ship_repair_cost.set(ini.get_float(0));
            } else {
                Log::error(&format!("Invalid ini data in file {}", ini.file_name()));
            }
        }

        if self.start_location.get() == RoomId::none() {
            Log::error(&format!(
                "No start room in base ini file {}",
                ini.file_name()
            ));
        }
    }
    fn read_room_block(&self, ini: &mut IniReader) {
        let room = RoomData::new();
        self.room_data_list.borrow_mut().push(room.clone());

        let mut nickname = String::new();
        let mut file = String::new();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = ini.value();
            } else if ini.is_value("file") {
                file = ini.value();
            } else {
                Log::error(&format!("Invalid ini data in file {}", ini.file_name()));
            }
        }

        if !nickname.is_empty() && !file.is_empty() {
            let room_id = Self::make_location_id(self.get_base_id(), Some(&nickname));
            room.initialize(self.get_base_id(), room_id, Some(nickname), Some(file));
        } else {
            Log::error(&format!(
                "Invalid [Room] entry in ini file {}, nickname or file is missing",
                ini.file_name()
            ));
        }
    }
    pub fn read_from_ini(&self, file: Option<&str>, id: BaseId) {
        self.base_id.set(id);

        let path = DataFolder::path(file.unwrap_or(""));

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            Log::error(&format!("Cannot open base .ini file {path}"));
            return;
        }

        while ini.read_header() {
            if ini.is_header("Base") || ini.is_header("BaseInfo") {
                self.read_base_block(&mut ini);
            } else if ini.is_header("Room") {
                self.read_room_block(&mut ini);
            } else {
                Log::error(&format!("Invalid ini block in file {}", ini.file_name()));
            }
        }
        ini.close();
    }
    pub fn make_location_id(base: BaseId, name: Option<&str>) -> RoomId {
        RoomId::new(NicknameId::create(Some(&format!(
            "{:X}_{}",
            base.value,
            name.unwrap_or("(null)")
        ))))
    }
}
