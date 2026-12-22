use crate::common::ArchetypeId;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::ContentModule;
use crate::content::VectorSet;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static SHIP_CLASSES_FIGHTERS: Cell<u32> = Cell::new(NicknameId::create(Some("fighters")));
    static SHIP_CLASSES_LARGE_SHIPS: Cell<u32> = Cell::new(NicknameId::create(Some("large_ships")));
    static SHIP_CLASSES_FIGHTER: Cell<u32> = Cell::new(NicknameId::create(Some("fighter")));
    static SHIP_CLASSES_FREIGHTER: Cell<u32> = Cell::new(NicknameId::create(Some("freighter")));
    static SHIP_CLASSES_CLASS_FIGHTER: Cell<u32> = Cell::new(NicknameId::create(Some("class_fighter")));
    static SHIP_CLASSES_CAN_USE_BERTHS: Cell<u32> = Cell::new(NicknameId::create(Some("can_use_berths")));
    static SHIP_CLASSES_CAN_USE_SMALL_MOORS: Cell<u32> = Cell::new(NicknameId::create(Some("can_use_small_moors")));
    static SHIP_CLASSES_CAN_USE_MEDIUM_MOORS: Cell<u32> = Cell::new(NicknameId::create(Some("can_use_medium_moors")));
    static SHIP_CLASSES_CAN_USE_LARGE_MOORS: Cell<u32> = Cell::new(NicknameId::create(Some("can_use_large_moors")));
}

pub struct ShipClasses;

impl ShipClasses {
    pub fn fighters() -> u32 {
        SHIP_CLASSES_FIGHTERS.with(Cell::get)
    }
    pub fn set_fighters(value: u32) {
        SHIP_CLASSES_FIGHTERS.with(|cell| cell.set(value));
    }
    pub fn large_ships() -> u32 {
        SHIP_CLASSES_LARGE_SHIPS.with(Cell::get)
    }
    pub fn set_large_ships(value: u32) {
        SHIP_CLASSES_LARGE_SHIPS.with(|cell| cell.set(value));
    }
    pub fn fighter() -> u32 {
        SHIP_CLASSES_FIGHTER.with(Cell::get)
    }
    pub fn set_fighter(value: u32) {
        SHIP_CLASSES_FIGHTER.with(|cell| cell.set(value));
    }
    pub fn freighter() -> u32 {
        SHIP_CLASSES_FREIGHTER.with(Cell::get)
    }
    pub fn set_freighter(value: u32) {
        SHIP_CLASSES_FREIGHTER.with(|cell| cell.set(value));
    }
    pub fn class_fighter() -> u32 {
        SHIP_CLASSES_CLASS_FIGHTER.with(Cell::get)
    }
    pub fn set_class_fighter(value: u32) {
        SHIP_CLASSES_CLASS_FIGHTER.with(|cell| cell.set(value));
    }
    pub fn can_use_berths() -> u32 {
        SHIP_CLASSES_CAN_USE_BERTHS.with(Cell::get)
    }
    pub fn set_can_use_berths(value: u32) {
        SHIP_CLASSES_CAN_USE_BERTHS.with(|cell| cell.set(value));
    }
    pub fn can_use_small_moors() -> u32 {
        SHIP_CLASSES_CAN_USE_SMALL_MOORS.with(Cell::get)
    }
    pub fn set_can_use_small_moors(value: u32) {
        SHIP_CLASSES_CAN_USE_SMALL_MOORS.with(|cell| cell.set(value));
    }
    pub fn can_use_medium_moors() -> u32 {
        SHIP_CLASSES_CAN_USE_MEDIUM_MOORS.with(Cell::get)
    }
    pub fn set_can_use_medium_moors(value: u32) {
        SHIP_CLASSES_CAN_USE_MEDIUM_MOORS.with(|cell| cell.set(value));
    }
    pub fn can_use_large_moors() -> u32 {
        SHIP_CLASSES_CAN_USE_LARGE_MOORS.with(Cell::get)
    }
    pub fn set_can_use_large_moors(value: u32) {
        SHIP_CLASSES_CAN_USE_LARGE_MOORS.with(|cell| cell.set(value));
    }
    pub fn clear() {
        ContentModule::current().ship_classes.borrow_mut().clear();
    }
    pub fn find(ship_class: u32) -> Option<Rc<VectorSet<u32>>> {
        ContentModule::current()
            .ship_classes
            .borrow()
            .get(&ship_class)
            .cloned()
    }
    pub fn pick(ship_class: &mut IdString, archetypes: &[u32]) {
        for (&id, members) in ContentModule::current().ship_classes.borrow().iter() {
            if members.base.borrow().as_slice() == archetypes {
                ship_class.id = id;
                return;
            }
        }
    }
    pub fn load(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("ShipClass") {
                continue;
            }
            let members = VectorSet::<u32>::new();
            let mut nickname = IdString::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname.id = NicknameId::create(Some(&ini.value()));
                } else if ini.is_value("member") {
                    let member = NicknameId::create(Some(&ini.value()));
                    match Self::find(member) {
                        Some(member_class) => {
                            let values = member_class.base.borrow().clone();
                            members.add_unique_values(&values);
                        }
                        None => members.add_unique(&member),
                    }
                }
            }
            ContentModule::current()
                .ship_classes
                .borrow_mut()
                .entry(nickname.id)
                .or_insert(members);
        }
    }
    pub fn load_properties(ini: &mut IniReader) {
        let module = ContentModule::current();
        if module.ship_properties_read.get() {
            return;
        }
        while ini.read_header() {
            if !ini.is_header("Ship") {
                continue;
            }
            let classes = VectorSet::<u32>::new();
            let mut archetype = ArchetypeId::none();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    GameApi::get_ship_id(&mut archetype, Some(&ini.value()));
                } else if ini.is_value("mission_property") {
                    let property = ini.value();
                    if eq_ignore_case(&property, "can_use_berths") {
                        classes.add_unique(&Self::can_use_berths());
                    } else if eq_ignore_case(&property, "can_use_med_moors") {
                        classes.add_unique(&Self::can_use_medium_moors());
                    } else if eq_ignore_case(&property, "can_use_large_moors") {
                        classes.add_unique(&Self::can_use_large_moors());
                    }
                }
            }
            let values = classes.base.borrow().clone();
            module
                .ship_properties
                .borrow_mut()
                .entry(archetype)
                .or_insert(values);
        }
        module.ship_properties_read.set(true);
    }
    pub fn get(ship_archetype: ArchetypeId, classes: &Rc<VectorSet<u32>>) -> bool {
        let Some(properties) = ContentModule::current()
            .ship_properties
            .borrow()
            .get(&ship_archetype)
            .cloned()
        else {
            return false;
        };
        classes.add_unique_values(&properties);
        true
    }
    pub fn census() -> BTreeMap<u32, Rc<VectorSet<u32>>> {
        ContentModule::current().ship_classes.borrow().clone()
    }
    pub fn census_properties() -> BTreeMap<ArchetypeId, Vec<u32>> {
        ContentModule::current().ship_properties.borrow().clone()
    }
}
