use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::GoodList;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::SubObjectIdsEquipmentIdMaker;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOADOUT_LOADOUTS: RefCell<BTreeMap<u32, Rc<LoadoutMap>>> = RefCell::new(Default::default());
}

pub struct Loadout;

impl Loadout {
    pub fn with_loadouts<R>(f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<LoadoutMap>>>) -> R) -> R {
        LOADOUT_LOADOUTS.with(f)
    }
    pub fn get(id: u32) -> Option<Rc<LoadoutMap>> {
        LOADOUT_LOADOUTS.with(|loadouts| loadouts.borrow().get(&id).cloned())
    }
    pub fn get_id(nickname: Option<&str>) -> u32 {
        NicknameId::create(nickname)
    }
    pub fn load(file: &str) -> i32 {
        let count = LOADOUT_LOADOUTS.with(|loadouts| loadouts.borrow().len()) as i32;

        let mut ini = IniReader::new();
        if ini.open(file) {
            while ini.read_header() {
                if !ini.is_header("Loadout") {
                    continue;
                }

                let mut loadout: Option<Rc<LoadoutMap>> = None;
                while ini.read_value() {
                    if loadout.is_none() && (ini.is_value("equip") || ini.is_value("cargo")) {
                        Log::warning(&format!(
                            "{file}: [Loadout] {} line before the nickname ignored",
                            ini.name()
                        ));
                    } else if ini.is_value("nickname") {
                        if loadout.is_none() {
                            let id = IdString::new_name(Some(&ini.value())).id;
                            let existing = LOADOUT_LOADOUTS
                                .with(|loadouts| loadouts.borrow().get(&id).cloned());
                            let map = match existing {
                                None => {
                                    let map = LoadoutMap::new();
                                    LOADOUT_LOADOUTS.with(|loadouts| {
                                        loadouts.borrow_mut().insert(id, map.clone())
                                    });
                                    map
                                }
                                Some(map) => {
                                    map.equipment.equip.borrow_mut().clear();
                                    map.maker.reset();
                                    map
                                }
                            };
                            let mut nickname = map.nickname.get();
                            nickname.id = id;
                            map.nickname.set(nickname);
                            loadout = Some(map);
                        }
                    } else if let Some(map) = loadout.as_ref().filter(|_| ini.is_value("equip")) {
                        let item = EquipmentItem::new();
                        map.equipment.equip.borrow_mut().push(item.clone());
                        Loadout::read_equip_line(&mut ini, &item);
                        item.id.set(map.maker.create_equipment_id());
                    } else if let Some(map) = loadout.as_ref().filter(|_| ini.is_value("cargo")) {
                        let cargo = EquipmentItem::new();
                        Loadout::read_cargo_line(&mut ini, &cargo);

                        let combine = GoodList::is_combinable(cargo.archetype_id.get())
                            && cargo.is_internal();
                        if !map.equipment.add_equipment_item(&cargo, combine) {
                            let last = map.equipment.equip.borrow().last().cloned();
                            if let Some(last) = last {
                                last.id.set(map.maker.create_equipment_id());
                            }
                        }
                    }
                }
            }
        } else {
            Log::error(&format!("unable to open Loadout file {file}"));
        }

        LOADOUT_LOADOUTS.with(|loadouts| loadouts.borrow().len()) as i32 - count
    }
    pub fn free() {
        LOADOUT_LOADOUTS.with(|loadouts| loadouts.borrow_mut().clear());
    }
    pub fn read_equip_line(ini: &mut IniReader, item: &Rc<EquipmentItem>) {
        item.equipped.set(true);
        item.set_count(1);
        item.archetype_id.set(Loadout::read_archetype(ini));

        if !ini.is_empty(1) {
            item.set_hardpoint(&CacheString::new_text(Some(&ini.get_string(1))));
        } else {
            item.make_internal();
        }

        if !ini.is_empty(2) {
            item.status.set(ini.get_float(2));
        }
    }
    pub fn read_cargo_line(ini: &mut IniReader, item: &Rc<EquipmentItem>) {
        item.equipped.set(false);
        item.archetype_id.set(Loadout::read_archetype(ini));

        if !ini.is_empty(1) {
            item.set_count(ini.get_int(1));
        }

        if !ini.is_empty(2) {
            if Numbers::parse_double(&ini.get_string(2)) != 0.0 {
                return;
            }
            item.set_hardpoint(&CacheString::new_text(Some(&ini.get_string(2))));
        } else {
            item.make_internal();
        }

        if !ini.is_empty(3) {
            item.status.set(ini.get_float(3));
        }
        if !ini.is_empty(4) {
            item.temporary.set(ini.get_bool(4));
        }
    }
    pub fn read_archetype(ini: &mut IniReader) -> ArchetypeId {
        let id = ArchetypeId::new(Numbers::parse_int(&ini.get_string(0)) as u32);
        if id != ArchetypeId::none() {
            return id;
        }
        Archetype::get_equipment_id(IdString::new_name(Some(&ini.get_string(0))))
    }
    pub fn census_loadouts() -> BTreeMap<u32, Rc<LoadoutMap>> {
        LOADOUT_LOADOUTS.with(|loadouts| loadouts.borrow().clone())
    }
}

pub struct LoadoutMap {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub equipment: Rc<EquipmentItemVector>,
    pub maker: Rc<SubObjectIdsEquipmentIdMaker>,
}

impl LoadoutMap {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new()),
            equipment: EquipmentItemVector::new(),
            maker: SubObjectIdsEquipmentIdMaker::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
