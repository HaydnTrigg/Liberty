use crate::common::BaseId;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::StringId;
use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEW_CHARACTER_OPTIONS_THE_DATABASE: RefCell<Rc<dyn NewCharacterOptionsIDatabase>> = RefCell::new(NewCharacterOptions::initial_the_database());
    static NEW_CHARACTER_OPTIONS_DATABASE_INSTANCE: RefCell<Rc<NewCharacterOptionsDatabase>> = RefCell::new(NewCharacterOptionsDatabase::initial_instance());
}

pub struct NewCharacterOptions;

impl NewCharacterOptions {
    fn initial_the_database() -> Rc<dyn NewCharacterOptionsIDatabase> {
        NewCharacterOptionsDatabase::with_instance(|instance| instance.borrow().clone())
    }
    pub fn with_the_database<R>(
        f: impl FnOnce(&RefCell<Rc<dyn NewCharacterOptionsIDatabase>>) -> R,
    ) -> R {
        NEW_CHARACTER_OPTIONS_THE_DATABASE.with(f)
    }
}

#[derive(Default)]
pub struct NewCharacterOptionsFaction {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub reputation_group: RefCell<String>,
    pub bases: RefCell<BTreeSet<BaseId>>,
    pub packages: RefCell<BTreeSet<u32>>,
    pub pilots: RefCell<BTreeSet<u32>>,
}

impl NewCharacterOptionsFaction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            reputation_group: RefCell::new("".to_string()),
            bases: RefCell::new(Default::default()),
            packages: RefCell::new(Default::default()),
            pilots: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NewCharacterOptionsPackage {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub description_string_id: Cell<StringId>,
    pub ship: RefCell<String>,
    pub loadout: RefCell<String>,
    pub money: Cell<i32>,
}

impl NewCharacterOptionsPackage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            description_string_id: Cell::new(Default::default()),
            ship: RefCell::new("".to_string()),
            loadout: RefCell::new("".to_string()),
            money: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NewCharacterOptionsPilot {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub base_costume: RefCell<String>,
    pub body_anims: RefCell<Vec<String>>,
    pub comm_costume: RefCell<String>,
    pub comm_anims: RefCell<Vec<String>>,
    pub voice: RefCell<String>,
}

impl NewCharacterOptionsPilot {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            base_costume: RefCell::new("".to_string()),
            body_anims: RefCell::new(Default::default()),
            comm_costume: RefCell::new("".to_string()),
            comm_anims: RefCell::new(Default::default()),
            voice: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NewCharacterOptionsBase {
    pub this: Weak<Self>,
    pub id: Cell<BaseId>,
    pub nickname: RefCell<String>,
}

impl NewCharacterOptionsBase {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            nickname: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait NewCharacterOptionsIDatabase: Any {
    fn find_faction(&self, id: u32) -> Option<Rc<NewCharacterOptionsFaction>>;
    fn find_package(&self, id: u32) -> Option<Rc<NewCharacterOptionsPackage>>;
    fn find_pilot(&self, id: u32) -> Option<Rc<NewCharacterOptionsPilot>>;
    fn find_base(&self, id: BaseId) -> Option<Rc<NewCharacterOptionsBase>>;
    fn factions(&self) -> Vec<Rc<NewCharacterOptionsFaction>>;
    fn clear(&self);
    fn add_faction(&self, faction: &Rc<NewCharacterOptionsFaction>);
    fn add_package(&self, package: &Rc<NewCharacterOptionsPackage>);
    fn add_pilot(&self, pilot: &Rc<NewCharacterOptionsPilot>);
    fn add_base(&self, base: &Rc<NewCharacterOptionsBase>);
    fn load(&self, file: &str);
}

#[derive(Default)]
pub struct NewCharacterOptionsDatabase {
    pub this: Weak<Self>,
    factions: RefCell<BTreeMap<u32, Rc<NewCharacterOptionsFaction>>>,
    packages: RefCell<IndexMap<u32, Rc<NewCharacterOptionsPackage>>>,
    pilots: RefCell<IndexMap<u32, Rc<NewCharacterOptionsPilot>>>,
    bases: RefCell<IndexMap<BaseId, Rc<NewCharacterOptionsBase>>>,
}

impl NewCharacterOptionsDatabase {
    fn initial_instance() -> Rc<NewCharacterOptionsDatabase> {
        NewCharacterOptionsDatabase::new()
    }
    pub fn with_instance<R>(f: impl FnOnce(&RefCell<Rc<NewCharacterOptionsDatabase>>) -> R) -> R {
        NEW_CHARACTER_OPTIONS_DATABASE_INSTANCE.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            factions: RefCell::new(Default::default()),
            packages: RefCell::new(Default::default()),
            pilots: RefCell::new(Default::default()),
            bases: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_list(ini: &mut IniReader, list: &mut Vec<String>) {
        list.clear();
        let mut value_index = 0;
        while !ini.is_empty(value_index) {
            list.push(ini.get_string(value_index));
            value_index += 1;
        }
    }
}

impl NewCharacterOptionsIDatabase for NewCharacterOptionsDatabase {
    fn find_faction(&self, id: u32) -> Option<Rc<NewCharacterOptionsFaction>> {
        self.factions.borrow().get(&id).cloned()
    }
    fn find_package(&self, id: u32) -> Option<Rc<NewCharacterOptionsPackage>> {
        self.packages.borrow().get(&id).cloned()
    }
    fn find_pilot(&self, id: u32) -> Option<Rc<NewCharacterOptionsPilot>> {
        self.pilots.borrow().get(&id).cloned()
    }
    fn find_base(&self, id: BaseId) -> Option<Rc<NewCharacterOptionsBase>> {
        self.bases.borrow().get(&id).cloned()
    }
    fn factions(&self) -> Vec<Rc<NewCharacterOptionsFaction>> {
        self.factions.borrow().values().cloned().collect()
    }
    fn clear(&self) {
        self.factions.borrow_mut().clear();
        self.packages.borrow_mut().clear();
        self.pilots.borrow_mut().clear();
        self.bases.borrow_mut().clear();
    }
    fn add_faction(&self, faction: &Rc<NewCharacterOptionsFaction>) {
        self.factions
            .borrow_mut()
            .entry(faction.id.get())
            .or_insert_with(|| faction.clone());
    }
    fn add_package(&self, package: &Rc<NewCharacterOptionsPackage>) {
        self.packages
            .borrow_mut()
            .entry(package.id.get())
            .or_insert_with(|| package.clone());
    }
    fn add_pilot(&self, pilot: &Rc<NewCharacterOptionsPilot>) {
        self.pilots
            .borrow_mut()
            .entry(pilot.id.get())
            .or_insert_with(|| pilot.clone());
    }
    fn add_base(&self, base: &Rc<NewCharacterOptionsBase>) {
        self.bases
            .borrow_mut()
            .entry(base.id.get())
            .or_insert_with(|| base.clone());
    }
    fn load(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::error(&format!("failed to open configuration file ({file})"));
            return;
        }

        while ini.read_header() {
            if ini.is_header("Faction") {
                let faction = NewCharacterOptionsFaction::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        faction.id.set(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("rep_group") {
                        *faction.reputation_group.borrow_mut() = ini.value();
                    } else if ini.is_value("base") {
                        let base = NewCharacterOptionsBase::new();
                        base.id.set(BaseId::from_nickname(Some(&ini.value())));
                        *base.nickname.borrow_mut() = ini.value();
                        self.add_base(&base);
                        faction.bases.borrow_mut().insert(base.id.get());
                    } else if ini.is_value("package") {
                        faction
                            .packages
                            .borrow_mut()
                            .insert(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("pilot") {
                        faction
                            .pilots
                            .borrow_mut()
                            .insert(NicknameId::create(Some(&ini.value())));
                    }
                }
                self.add_faction(&faction);
            } else if ini.is_header("Package") {
                let package = NewCharacterOptionsPackage::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        package.id.set(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("strid_name") {
                    } else if ini.is_value("strid_desc") {
                        package.description_string_id.set(StringId(
                            FloatConversion::double_to_int(ini.get_number(0)) as u32,
                        ));
                    } else if ini.is_value("ship") {
                        *package.ship.borrow_mut() = ini.value();
                    } else if ini.is_value("loadout") {
                        *package.loadout.borrow_mut() = ini.value();
                    } else if ini.is_value("money") {
                        package
                            .money
                            .set(FloatConversion::double_to_int(ini.get_number(0)));
                    }
                }
                self.add_package(&package);
            } else if ini.is_header("Pilot") {
                let pilot = NewCharacterOptionsPilot::new();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        pilot.id.set(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("body") {
                        *pilot.base_costume.borrow_mut() = ini.value();
                    } else if ini.is_value("body.anim") {
                        NewCharacterOptionsDatabase::read_list(
                            &mut ini,
                            &mut pilot.body_anims.borrow_mut(),
                        );
                    } else if ini.is_value("comm") {
                        *pilot.comm_costume.borrow_mut() = ini.value();
                    } else if ini.is_value("comm.anim") {
                        NewCharacterOptionsDatabase::read_list(
                            &mut ini,
                            &mut pilot.comm_anims.borrow_mut(),
                        );
                    } else if ini.is_value("voice") {
                        *pilot.voice.borrow_mut() = ini.value();
                    }
                }
                self.add_pilot(&pilot);
            }
        }
    }
}
