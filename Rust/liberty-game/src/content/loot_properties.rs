use crate::common::GoodId;
use crate::content::ContentModule;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOOT_PROPERTIES_DEFAULT_COMMODITY_ID: Cell<GoodId> = Cell::new(GoodId::from_nickname(Some("default_commodity")));
    static LOOT_PROPERTIES_DEFAULT_EQUIPMENT_ID: Cell<GoodId> = Cell::new(GoodId::from_nickname(Some("default_equipment")));
}

#[derive(Default)]
pub struct LootProperties {
    pub this: Weak<Self>,
    pub nickname: Cell<GoodId>,
    pub drop_chance: Cell<f32>,
    pub min_worth: Cell<i32>,
    pub worth_multiplier: Cell<i32>,
    pub min_drop: Cell<i32>,
    pub max_drop: Cell<i32>,
    pub max_drop_large: Cell<i32>,
}

impl LootProperties {
    fn default_commodity_id() -> GoodId {
        LOOT_PROPERTIES_DEFAULT_COMMODITY_ID.with(Cell::get)
    }
    fn default_equipment_id() -> GoodId {
        LOOT_PROPERTIES_DEFAULT_EQUIPMENT_ID.with(Cell::get)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(Default::default()),
            drop_chance: Cell::new(Default::default()),
            min_worth: Cell::new(Default::default()),
            worth_multiplier: Cell::new(Default::default()),
            min_drop: Cell::new(Default::default()),
            max_drop: Cell::new(Default::default()),
            max_drop_large: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_all(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("mLootProps") {
                continue;
            }
            let properties = LootProperties::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    properties
                        .nickname
                        .set(GoodId::from_nickname(Some(&ini.value())));
                } else if ini.is_value("drop_properties") {
                    properties.drop_chance.set(ini.get_float(0) * 0.01);
                    properties.min_worth.set(ini.get_int(1));
                    properties.worth_multiplier.set(ini.get_int(2));
                    properties.min_drop.set(ini.get_int(3));
                    properties.max_drop.set(ini.get_int(4));
                    properties.max_drop_large.set(ini.get_int(5));
                }
            }
            ContentModule::current()
                .loot_properties
                .borrow_mut()
                .push(properties);
        }
    }
    pub fn find_default_commodity_loot() -> Rc<LootProperties> {
        Self::find_of(Self::default_commodity_id())
            .expect("There are no default commodity loot properties.")
    }
    pub fn find_default_equipment_loot() -> Rc<LootProperties> {
        Self::find_of(Self::default_equipment_id())
            .expect("There are no default equipment loot properties.")
    }
    pub fn find(good: GoodId) -> Option<Rc<LootProperties>> {
        Self::find_of(good)
    }
    fn find_of(nickname: GoodId) -> Option<Rc<LootProperties>> {
        ContentModule::current()
            .loot_properties
            .borrow()
            .iter()
            .find(|properties| properties.nickname.get() == nickname)
            .cloned()
    }
}
