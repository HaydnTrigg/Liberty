use crate::screens::InfocardMapEntry;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static INFOCARD_MAP_MAP: RefCell<Option<BTreeMap<StringId, Rc<InfocardMapEntry>>>> = RefCell::new(Default::default());
}

pub struct InfocardMap;

impl InfocardMap {
    pub fn with_map<R>(
        f: impl FnOnce(&RefCell<Option<BTreeMap<StringId, Rc<InfocardMapEntry>>>>) -> R,
    ) -> R {
        INFOCARD_MAP_MAP.with(f)
    }
    pub fn create() {
        if Self::with_map(|map| map.borrow().is_none()) {
            let mut entries = BTreeMap::new();
            Self::load(&mut entries);
            Self::with_map(|map| *map.borrow_mut() = Some(entries));
        }
    }
    pub fn destroy() {
        Self::with_map(|map| *map.borrow_mut() = None);
    }
    pub fn find(ids: StringId, entry: &mut Option<Rc<InfocardMapEntry>>) -> bool {
        let found =
            Self::with_map(|map| map.borrow().as_ref().and_then(|map| map.get(&ids).cloned()));
        if found.is_none() {
            return false;
        }

        *entry = found;
        true
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let created_for_census = Self::with_map(|map| map.borrow().is_none());
        Self::create();
        census.section(Some("client.infocard_map"));
        let entries = Self::with_map(|map| map.borrow().clone()).unwrap_or_default();
        for (ids, entry) in &entries {
            let _scope = CensusScope::new(census.clone(), &format!("infocard_map {}", ids.0));
            census.integer_value(Some("infocard"), entry.infocard.get());
            census.integer(Some("flag1"), entry.trades_equipment.get() as i64);
            census.integer(Some("flag2"), entry.trades_goods.get() as i64);
            census.integer(Some("flag3"), entry.trades_ships.get() as i64);
        }
        census.integer(Some("infocard_map.count"), entries.len() as i64);
        if created_for_census {
            Self::destroy();
        }
    }
    pub fn load(entries: &mut BTreeMap<StringId, Rc<InfocardMapEntry>>) {
        let path = DataFolder::path("interface\\InfocardMap.ini");

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("InfocardMapTable") {
                continue;
            }
            while ini.read_value() {
                if !ini.is_value("map") {
                    continue;
                }

                let ids = StringId(FloatConversion::float_to_int(ini.get_float(0)) as u32);
                let entry = InfocardMapEntry::new();
                entry.infocard.set(StringId(
                    FloatConversion::float_to_int(ini.get_float(1)) as u32
                ));
                entry.trades_equipment.set(1);
                entry.trades_goods.set(1);
                entry.trades_ships.set(1);
                if !ini.is_empty(2) {
                    entry
                        .trades_equipment
                        .set(FloatConversion::float_to_int(ini.get_float(2)));
                }
                if !ini.is_empty(3) {
                    entry
                        .trades_goods
                        .set(FloatConversion::float_to_int(ini.get_float(3)));
                }
                if !ini.is_empty(4) {
                    entry
                        .trades_ships
                        .set(FloatConversion::float_to_int(ini.get_float(4)));
                }
                entries.entry(ids).or_insert(entry);
            }
        }
    }
}
