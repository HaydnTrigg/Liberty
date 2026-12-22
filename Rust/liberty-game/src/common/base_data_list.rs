use crate::common::BaseData;
use crate::common::BaseId;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::MarketGoodTerms;
use crate::common::RoomData;
use crate::common::RoomId;
use crate::common::TransactionType;
use crate::common::Universe;
use indexmap::IndexMap;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static BASE_DATA_LIST_BASES: RefCell<Option<Rc<BaseDataList>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct BaseDataList {
    pub this: Weak<Self>,
    pub bases: RefCell<Vec<Rc<BaseData>>>,
    pub base_map: RefCell<IndexMap<BaseId, Rc<BaseData>>>,
    pub room_map: RefCell<BTreeMap<RoomId, Rc<RoomData>>>,
}

impl BaseDataList {
    pub fn with_bases<R>(f: impl FnOnce(&RefCell<Option<Rc<BaseDataList>>>) -> R) -> R {
        BASE_DATA_LIST_BASES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bases: RefCell::new(Default::default()),
            base_map: RefCell::new(Default::default()),
            room_map: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let bases = self.bases.borrow().clone();
        for base in &bases {
            base.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn load(&self) {
        let mut universe_base = Universe::get_first_base();
        while let Some(current) = universe_base {
            let base = BaseData::new();
            self.bases.borrow_mut().push(base.clone());

            let file = current.get_file();
            if !file.is_empty() {
                base.read_from_ini(Some(&file), current.get_id());
            } else {
                Log::error(&format!("No ini file for base {}", current.get_id()));
            }
            universe_base = Universe::get_next_base();
        }

        let bases = self.bases.borrow().clone();
        for base in &bases {
            self.base_map
                .borrow_mut()
                .entry(base.base_id.get())
                .or_insert_with(|| base.clone());
            for room in base.room_data_list.borrow().iter() {
                self.room_map
                    .borrow_mut()
                    .entry(room.room_id.get())
                    .or_insert_with(|| room.clone());
            }
        }
    }
    pub fn load_market_data(&self, file: Option<&str>) {
        let path = DataFolder::path(file.unwrap_or(""));

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            Log::error(&format!("Cannot open market .ini file {path}"));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("BaseGood") {
                Log::warning(&format!(
                    "Unknown ini block [{}] in market .ini file {path} - ignoring",
                    ini.header()
                ));
                continue;
            }

            let mut base: Option<Rc<BaseData>> = None;
            while ini.read_value() {
                if ini.is_value("base") {
                    let name = ini.value();
                    let id = Universe::get_base_id(Some(&name));
                    if id == BaseId::none() {
                        Log::warning(&format!(
                            "base name {name} is unknown in market data file {path}"
                        ));
                    } else {
                        base = self.get_base_data(id);
                    }
                } else if ini.is_value("MarketGood") {
                    let good = GoodList::find_by_nickname(Some(&ini.get_string(0)));
                    let good_id = good
                        .map(|good| good.good_id.get())
                        .unwrap_or(GoodId::none());

                    let mut terms = MarketGoodTerms::default();
                    if !ini.is_empty(1) {
                        terms.required_level = ini.get_float(1);
                    }
                    if !ini.is_empty(2) {
                        terms.required_reputation = ini.get_float(2);
                    }
                    if !ini.is_empty(3) {
                        terms.minimum = ini.get_int(3);
                    }
                    if !ini.is_empty(4) {
                        terms.stock = ini.get_int(4);
                    }
                    if !ini.is_empty(5) {
                        terms.transaction_type = TransactionType::from(ini.get_int(5));
                    }
                    if !ini.is_empty(6) {
                        terms.price_scale = ini.get_float(6);
                    }

                    if let Some(base) = base.as_ref().filter(|_| good_id != GoodId::none()) {
                        base.set_market_good(good_id, terms);
                    }
                } else {
                    let value = ini.value();
                    let name = ini.name().to_string();
                    let header = ini.header().to_string();
                    Log::warning(&format!(
                        "Unknown ini data: [{header}]  {name} = {value} in market .ini file - ignoring"
                    ));
                }
            }
        }
        ini.close();
    }
    pub fn get_base_data(&self, base: BaseId) -> Option<Rc<BaseData>> {
        let data = self.base_map.borrow().get(&base).cloned();
        if data.is_none() {
            Log::error(&format!("Could not find base {base}"));
        }
        data
    }
    pub fn get_unloaded_room_data(&self, room: RoomId) -> Option<Rc<RoomData>> {
        let data = self.room_map.borrow().get(&room).cloned();
        if data.is_none() {
            Log::error(&format!("Could not find room {room}"));
        }
        data
    }
    pub fn load_bases() {
        let bases = BaseDataList::new();
        BASE_DATA_LIST_BASES.with(|list| *list.borrow_mut() = Some(bases.clone()));
        bases.load();
    }
    pub fn load_markets(file_name: Option<&str>) {
        Self::required().load_market_data(file_name);
    }
    pub fn destroy() {
        let bases = BASE_DATA_LIST_BASES.with(|list| list.borrow().clone());
        if let Some(bases) = bases {
            bases.delete();
        }
        BASE_DATA_LIST_BASES.with(|list| *list.borrow_mut() = None);
    }
    pub fn get() -> Option<Rc<BaseDataList>> {
        BASE_DATA_LIST_BASES.with(|list| list.borrow().clone())
    }
    pub fn required() -> Rc<BaseDataList> {
        Self::get().expect("The list of bases is not loaded.")
    }
}
