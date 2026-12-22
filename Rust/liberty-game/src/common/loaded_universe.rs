use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::GateKind;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::LoadedBase;
use crate::common::LoadedStarSystem;
use crate::common::LoadedZone;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::Reputation;
use crate::common::SolarReputations;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::UniverseBase;
use crate::common::UniverseStarSystem;
use crate::common::UniverseStarSystemConnection;
use crate::common::UniverseStarSystemZoneEntry;
use crate::common::UniverseZone;
use crate::common::VisitState;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniPosition;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOADED_UNIVERSE_READ_SYSTEM_SILENT_SYSTEMS: RefCell<Vec<Option<String>>> = RefCell::new(LoadedUniverse::initial_read_system_silent_systems());
    static LOADED_UNIVERSE_SYSTEM_FIELDS: Rc<IniFields<Rc<LoadedStarSystem>>> = LoadedUniverse::initial_system_fields();
    static LOADED_UNIVERSE_READ_BASE_ID_VALUES: RefCell<Vec<Rc<LoadedUniverseReadBaseIdValue>>> = RefCell::new(LoadedUniverse::initial_read_base_id_values());
    static LOADED_UNIVERSE_BASE_FIELDS: Rc<IniFields<Rc<LoadedBase>>> = LoadedUniverse::initial_base_fields();
}

#[derive(Default)]
pub struct LoadedUniverse {
    pub this: Weak<Self>,
    pub systems: RefCell<BTreeMap<SystemId, Rc<LoadedStarSystem>>>,
    pub bases: RefCell<BTreeMap<BaseId, Rc<LoadedBase>>>,
    pub zones: RefCell<BTreeMap<u32, Rc<LoadedZone>>>,
    pub gates: RefCell<IndexMap<ObjectId, SystemId>>,
}

impl LoadedUniverse {
    fn initial_read_system_silent_systems() -> Vec<Option<String>> {
        [
            "St01",
            "St02",
            "St03",
            "St02b",
            "St02c",
            "St03b",
            "Tut",
            "Ew05",
            "FP7_system",
            "Ew06",
        ]
        .iter()
        .map(|name| Some(name.to_string()))
        .collect()
    }
    fn with_read_system_silent_systems<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        LOADED_UNIVERSE_READ_SYSTEM_SILENT_SYSTEMS.with(f)
    }
    fn initial_system_fields() -> Rc<IniFields<Rc<LoadedStarSystem>>> {
        type System = Rc<LoadedStarSystem>;
        IniFields::new()
            .with("nickname", |system: &System, ini| {
                let name = ini.value();
                system.id.set(IdString::new_name(Some(&name)));
                *system.nickname.borrow_mut() = CacheString::new_text(Some(&name));
            })
            .with("strid_name", |system: &System, ini| {
                system.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ids_info", |system: &System, ini| {
                system.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("visit", |system: &System, ini| {
                system.visit.set(VisitState(ini.get_int(0) as u8))
            })
            .with("NavMapScale", |system: &System, ini| {
                system.nav_map_scale.set(ini.get_number(0) as f32)
            })
            .with("pos", |system: &System, ini| {
                let mut position = system.position.get();
                position.x = ini.get_number(0) as f32;
                position.y = ini.get_number(1) as f32;
                position.z = (if ini.is_empty(2) {
                    0.0
                } else {
                    ini.get_number(2)
                }) as f32;
                system.position.set(position);
            })
            .with("real_pos", |system: &System, ini| {
                let mut position = system.position.get();
                position.x = ini.get_number(0) as f32;
                position.y = ini.get_number(1) as f32;
                position.z = ini.get_number(2) as f32;
                system.position.set(position);
            })
    }
    fn system_fields() -> Rc<IniFields<Rc<LoadedStarSystem>>> {
        LOADED_UNIVERSE_SYSTEM_FIELDS.with(Clone::clone)
    }
    fn initial_read_base_id_values() -> Vec<Rc<LoadedUniverseReadBaseIdValue>> {
        fn value(
            name: &str,
            member: LoadedUniverseReadBaseMember,
        ) -> Rc<LoadedUniverseReadBaseIdValue> {
            Rc::new_cyclic(|this| LoadedUniverseReadBaseIdValue {
                this: this.clone(),
                name: Some(name.to_string()),
                member,
            })
        }
        vec![
            value(
                "ship_sml_01",
                Rc::new(|base: &Rc<LoadedBase>| &base.small_ship1),
            ),
            value(
                "ship_sml_02",
                Rc::new(|base: &Rc<LoadedBase>| &base.small_ship2),
            ),
            value(
                "ship_sml_03",
                Rc::new(|base: &Rc<LoadedBase>| &base.small_ship3),
            ),
            value(
                "ship_mdm_01",
                Rc::new(|base: &Rc<LoadedBase>| &base.medium_ship1),
            ),
            value(
                "ship_mdm_02",
                Rc::new(|base: &Rc<LoadedBase>| &base.medium_ship2),
            ),
            value(
                "ship_mdm_03",
                Rc::new(|base: &Rc<LoadedBase>| &base.medium_ship3),
            ),
            value(
                "ship_lrg_01",
                Rc::new(|base: &Rc<LoadedBase>| &base.large_ship1),
            ),
            value(
                "ship_lrg_02",
                Rc::new(|base: &Rc<LoadedBase>| &base.large_ship2),
            ),
            value(
                "ship_lrg_03",
                Rc::new(|base: &Rc<LoadedBase>| &base.large_ship3),
            ),
            value(
                "terrain_tiny",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_tiny),
            ),
            value(
                "terrain_sml",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_small),
            ),
            value(
                "terrain_mdm",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_medium),
            ),
            value(
                "terrain_lrg",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_large),
            ),
            value(
                "terrain_dyna_01",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_dynamic1),
            ),
            value(
                "terrain_dyna_02",
                Rc::new(|base: &Rc<LoadedBase>| &base.terrain_dynamic2),
            ),
        ]
    }
    fn with_read_base_id_values<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<LoadedUniverseReadBaseIdValue>>>) -> R,
    ) -> R {
        LOADED_UNIVERSE_READ_BASE_ID_VALUES.with(f)
    }
    fn initial_base_fields() -> Rc<IniFields<Rc<LoadedBase>>> {
        type Base = Rc<LoadedBase>;
        IniFields::new()
            .with("nickname", |base: &Base, ini| {
                let name = ini.value();
                base.id.set(IdString::new_name(Some(&name)));
                *base.nickname.borrow_mut() = CacheString::new_text(Some(&name));
            })
            .with("strid_name", |base: &Base, ini| {
                base.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("file", |base: &Base, ini| {
                *base.file.borrow_mut() = CacheString::new_text(Some(&ini.value()))
            })
            .with("system", |base: &Base, ini| {
                base.system.set(IdString::new_name(Some(&ini.value())))
            })
            .with("BGCS_base_run_by", |base: &Base, ini| {
                *base.base_run_by.borrow_mut() = ini.value()
            })
            .with("autosave_forbidden", |base: &Base, ini| {
                base.autosave_forbidden.set(ini.get_bool(0))
            })
    }
    fn base_fields() -> Rc<IniFields<Rc<LoadedBase>>> {
        LOADED_UNIVERSE_BASE_FIELDS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            systems: RefCell::new(Default::default()),
            bases: RefCell::new(Default::default()),
            zones: RefCell::new(Default::default()),
            gates: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        let systems: Vec<Rc<LoadedStarSystem>> = self.systems.borrow().values().cloned().collect();
        for system in &systems {
            system.delete();
        }
        self.systems.borrow_mut().clear();
        self.bases.borrow_mut().clear();
        let zones: Vec<Rc<LoadedZone>> = self.zones.borrow().values().cloned().collect();
        for zone in &zones {
            zone.delete();
        }
        self.zones.borrow_mut().clear();
        self.gates.borrow_mut().clear();
        LoadedStarSystem::with_system_file_owner(|owner| *owner.borrow_mut() = None);
        SolarReputations::clear();
    }
    pub fn get_connection_type(archetype: IdString) -> GateKind {
        let Some(solar) = Archetype::get_solar_by_name(archetype) else {
            return GateKind::None;
        };
        let r#type = solar.base.base.r#type.get();
        if r#type == ObjectType::JumpGate {
            return GateKind::JumpGate;
        }
        if r#type == ObjectType::JumpHole {
            return GateKind::JumpHole;
        }
        if r#type == ObjectType::AirlockGate {
            return GateKind::AirlockGate;
        }
        GateKind::None
    }
    pub fn create(&self, file: &str) -> i32 {
        self.clear();

        let mut ini = IniReader::new();
        if ini.open(file) {
            Reputation::begin_static_vibes();
            while ini.read_header() {
                if ini.is_header("System") {
                    self.read_system(&mut ini);
                } else if ini.is_header("Base") {
                    self.read_base(&mut ini);
                }
            }
            Reputation::end_static_vibes();
        }
        self.systems.borrow().len() as i32
    }
    pub fn read_system(&self, ini: &mut IniReader) {
        let system = LoadedStarSystem::new();
        let fields = Self::system_fields();
        while ini.read_value() {
            if ICommReferrable::read_comm_ini_data(system.as_ref(), ini) {
            } else if ini.is_value("file") {
                *system.file.borrow_mut() = CacheString::new_text(Some(&ini.value()));

                let mut path = String::new();
                let file = system.file.borrow().value();
                Universe::get_filename(&mut path, &file);
                self.read_system_file(&system, &path);
            } else {
                fields.read(ini, &system);
            }
        }

        let id = UniverseStarSystem::get_id(system.as_ref());
        if id.is_valid() {
            let inserted = {
                let mut systems = self.systems.borrow_mut();
                if let std::collections::btree_map::Entry::Vacant(e) = systems.entry(id) {
                    e.insert(system.clone());
                    true
                } else {
                    false
                }
            };
            if !inserted {
                Log::error("Failed to insert new system into system DB due to ID collision.");
            }
        } else {
            Log::error(&format!(
                "Failed to insert system \"{}\" into system DB due to invalid ID.",
                system.nickname.borrow().get_string()
            ));
        }

        let nickname = system.nickname.borrow().get_string();
        let silent = Self::with_read_system_silent_systems(|names| {
            names
                .borrow()
                .iter()
                .any(|name| name.as_deref() == Some(nickname.as_str()))
        });
        if UniverseStarSystem::get_message_id_prefix(system.as_ref()).is_empty() && !silent {
            Log::error(&format!(
                "System \"{nickname}\" has no msg_id_prefix information, which it will need to be referred to by space GCS"
            ));
        }
    }
    pub fn read_system_file(&self, system: &Rc<LoadedStarSystem>, path: &str) {
        let mut ini = IniReader::new();
        if !ini.open(path) {
            return;
        }

        SolarReputations::load(&mut ini);
        ini.reset();
        while ini.read_header() {
            if ini.is_header("Zone") {
                let entry_state: IniPosition = ini.position();

                let zone = LoadedZone::new();
                zone.system.set(system.id.get());
                zone.read(&mut ini);
                let mut kept = false;
                let zone_id = zone.id.get();
                if !zone_id.is_empty() {
                    let inserted = {
                        let mut zones = self.zones.borrow_mut();
                        if let std::collections::btree_map::Entry::Vacant(e) =
                            zones.entry(zone_id.id)
                        {
                            e.insert(zone.clone());
                            true
                        } else {
                            false
                        }
                    };
                    if inserted {
                        kept = true;
                        system
                            .zones
                            .borrow_mut()
                            .push(UniverseStarSystemZoneEntry::new_zone(
                                entry_state,
                                zone.clone() as Rc<dyn UniverseZone>,
                            ));
                    }
                }
                if !kept {
                    zone.delete();
                }
            } else if ini.is_header("Music") {
                while ini.read_value() {
                    if ini.is_value("space") {
                        system
                            .space_music
                            .set(NicknameId::create(Some(&ini.value())));
                    }
                }
            } else if ini.is_header("Object") {
                let mut position = Vector::new(-0.1, -0.1, -0.1);
                let mut visit = VisitState::default();
                let mut gate = false;
                let mut archetype = IdString::new();
                let mut object = ObjectId::none();
                let mut destination = SystemId::none();
                let mut base = BaseId::none();
                let mut ids_name = StringId::None;
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        object = ObjectId::from_nickname(Some(&ini.get_string(0)));
                    } else if ini.is_value("base") {
                        base = Universe::get_base_id(Some(&ini.value()));
                    } else if ini.is_value("ids_name") {
                        ids_name = StringId::from(ini.get_int(0) as u32);
                    } else if ini.is_value("archetype") {
                        archetype.id = NicknameId::create(Some(&ini.get_string(0)));
                    } else if ini.is_value("pos") {
                        let z = ini.get_float(2);
                        let y = ini.get_float(1);
                        let x = ini.get_float(0);
                        position = Vector::new(x, y, z);
                    } else if ini.is_value("visit") {
                        visit = VisitState(ini.get_int(0) as u8);
                    } else if ini.is_value("goto") {
                        destination = SystemId::from_nickname(Some(&ini.get_string(0)));
                        gate = true;
                        self.gates.borrow_mut().entry(object).or_insert(destination);
                    }
                }

                if gate {
                    let connection = UniverseStarSystemConnection::new();
                    connection.r#type.set(Self::get_connection_type(archetype));
                    connection.destination_system.set(destination);
                    let mut gate_nickname = connection.gate_nickname.get();
                    gate_nickname.id = object.value;
                    connection.gate_nickname.set(gate_nickname);
                    connection.gate.set(object);
                    connection.position.set(position);
                    connection.visit.set(visit);
                    system.connections.borrow_mut().push(connection);
                }

                if base != BaseId::none()
                    && let Some(universe_base) = self.get_base(base)
                    && ids_name == universe_base.get_name()
                {
                    universe_base.set_space_object(object);
                    universe_base.set_visit(visit);
                }
            }
        }
    }
    pub fn read_base(&self, ini: &mut IniReader) {
        let base = LoadedBase::new();
        let fields = Self::base_fields();
        let values = Self::with_read_base_id_values(|values| values.borrow().clone());
        while ini.read_value() {
            if !fields.read(ini, &base) {
                for value in &values {
                    if ini.is_value(value.name.as_deref().unwrap_or("")) {
                        (value.member)(&base).set(ArchetypeId::from_nickname(Some(&ini.value())));
                        break;
                    }
                }
            }
        }

        let id = UniverseBase::get_id(base.as_ref());
        if id.is_valid() {
            let inserted = {
                let mut bases = self.bases.borrow_mut();
                if let std::collections::btree_map::Entry::Vacant(e) = bases.entry(id) {
                    e.insert(base.clone());
                    true
                } else {
                    false
                }
            };
            if !inserted {
                Log::error("Failed to insert new base into system DB due to ID collision.");
            }
        } else {
            Log::error(&format!(
                "Failed to insert base \"{}\" into system DB due to invalid ID.",
                base.nickname.borrow().get_string()
            ));
        }
    }
    pub fn get_system(&self, id: SystemId) -> Option<Rc<dyn UniverseStarSystem>> {
        if !id.is_valid() {
            return None;
        }
        let system = self.systems.borrow().get(&id).cloned();
        if system.is_none() {
            Log::warning(&format!("GetSystem(0X{:X}) failed.", id.value));
        }
        system.map(|system| system as Rc<dyn UniverseStarSystem>)
    }
    pub fn get_system_id(&self, name: Option<&str>) -> SystemId {
        let id = SystemId::from_nickname(name);
        if !self.systems.borrow().contains_key(&id) {
            Log::warning(&format!("GetSystemId({}) failed.", name.unwrap_or("")));
            return SystemId::none();
        }
        id
    }
    pub fn get_base(&self, id: BaseId) -> Option<Rc<dyn UniverseBase>> {
        if !id.is_valid() {
            return None;
        }
        let base = self.bases.borrow().get(&id).cloned();
        if base.is_none() {
            Log::warning(&format!("GetBase(0X{:X}) failed.", id.value));
        }
        base.map(|base| base as Rc<dyn UniverseBase>)
    }
    pub fn get_base_id(&self, name: Option<&str>) -> BaseId {
        let id = BaseId::from_nickname(name);
        if !self.bases.borrow().contains_key(&id) {
            Log::warning(&format!("GetBaseId({}) failed.", name.unwrap_or("")));
            return BaseId::none();
        }
        id
    }
}

pub struct LoadedUniverseReadBaseIdValue {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub member: LoadedUniverseReadBaseMember,
}

impl LoadedUniverseReadBaseIdValue {
    pub fn new() -> Rc<Self> {
        panic!("A base id value needs its member.")
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub type LoadedUniverseReadBaseMember = Rc<dyn Fn(&Rc<LoadedBase>) -> &Cell<ArchetypeId>>;
