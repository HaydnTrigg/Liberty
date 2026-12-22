use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CommonAsteroidsLootableZone;
use crate::common::GateKind;
use crate::common::GeometrySphere;
use crate::common::IdString;
use crate::common::LoadedBase;
use crate::common::LoadedStarSystem;
use crate::common::LoadedUniverse;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::SpatialPartition;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::common::WeightedVector;
use crate::common::ZoneProperties;
use crate::common::ZoneShape;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniPosition;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UNIVERSE_THE_UNIVERSE: RefCell<Rc<LoadedUniverse>> = RefCell::new(Universe::initial_the_universe());
    static UNIVERSE_SYSTEM_ITERATOR: RefCell<Option<Box<dyn Iterator<Item = Rc<LoadedStarSystem>>>>> = RefCell::new(Default::default());
    static UNIVERSE_BASE_ITERATOR: RefCell<Option<Box<dyn Iterator<Item = Rc<LoadedBase>>>>> = RefCell::new(Default::default());
    static UNIVERSE_UNIVERSE_FOLDER: RefCell<Option<String>> = RefCell::new(Default::default());
    static UNIVERSE_STARTUP_COUNT: Cell<i32> = const { Cell::new(0) };
}

pub struct Universe;

impl Universe {
    fn initial_the_universe() -> Rc<LoadedUniverse> {
        LoadedUniverse::new()
    }
    pub fn with_the_universe<R>(f: impl FnOnce(&RefCell<Rc<LoadedUniverse>>) -> R) -> R {
        UNIVERSE_THE_UNIVERSE.with(f)
    }
    pub fn with_system_iterator<R>(
        f: impl FnOnce(&RefCell<Option<Box<dyn Iterator<Item = Rc<LoadedStarSystem>>>>>) -> R,
    ) -> R {
        UNIVERSE_SYSTEM_ITERATOR.with(f)
    }
    pub fn with_base_iterator<R>(
        f: impl FnOnce(&RefCell<Option<Box<dyn Iterator<Item = Rc<LoadedBase>>>>>) -> R,
    ) -> R {
        UNIVERSE_BASE_ITERATOR.with(f)
    }
    pub fn with_universe_folder<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        UNIVERSE_UNIVERSE_FOLDER.with(f)
    }
    pub fn startup_count() -> i32 {
        UNIVERSE_STARTUP_COUNT.with(Cell::get)
    }
    pub fn set_startup_count(value: i32) {
        UNIVERSE_STARTUP_COUNT.with(|cell| cell.set(value));
    }
    fn the_universe() -> Rc<LoadedUniverse> {
        UNIVERSE_THE_UNIVERSE.with(|universe| universe.borrow().clone())
    }
    pub fn startup(file_name: Option<&str>) {
        if Self::startup_count() == 0 {
            Self::the_universe().clear();
            let path = DataFolder::path(file_name.unwrap_or(""));
            let end = path.rfind(['\\', '/']).map(|index| index + 1).unwrap_or(0);
            let directory = path[..end].to_string();
            let folder = if FileSystem::directory_exists(&directory) {
                Some(directory)
            } else {
                None
            };
            UNIVERSE_UNIVERSE_FOLDER.with(|cell| *cell.borrow_mut() = folder);

            if Self::the_universe().create(&path) == 0 {
                Log::error(&format!("could not create universe '{path}'"));
            }
        }
        Self::set_startup_count(Self::startup_count() + 1);
    }
    pub fn shutdown() {
        Self::set_startup_count(Self::startup_count() - 1);
        if Self::startup_count() == 0 {
            Self::the_universe().clear();
            UNIVERSE_UNIVERSE_FOLDER.with(|cell| *cell.borrow_mut() = None);
        }
    }
    pub fn get_filename(path: &mut String, file_name: &str) {
        let folder = UNIVERSE_UNIVERSE_FOLDER.with(|cell| cell.borrow().clone());
        *path = match folder {
            Some(folder) => FileSystem::join(&folder, file_name),
            None => file_name.to_string(),
        };
    }
    pub fn get_system_count() -> u32 {
        Self::the_universe().systems.borrow().len() as u32
    }
    pub fn get_system(id: SystemId) -> Option<Rc<dyn UniverseStarSystem>> {
        Self::the_universe().get_system(id)
    }
    pub fn require_system(id: SystemId) -> Rc<dyn UniverseStarSystem> {
        Self::get_system(id).expect("The universe has no such star system.")
    }
    pub fn get_system_id(nickname: Option<&str>) -> SystemId {
        Self::the_universe().get_system_id(nickname)
    }
    pub fn get_first_system() -> Option<Rc<dyn UniverseStarSystem>> {
        let systems: Vec<Rc<LoadedStarSystem>> = Self::the_universe()
            .systems
            .borrow()
            .values()
            .cloned()
            .collect();
        UNIVERSE_SYSTEM_ITERATOR
            .with(|iterator| *iterator.borrow_mut() = Some(Box::new(systems.into_iter())));
        Self::get_next_system()
    }
    pub fn get_next_system() -> Option<Rc<dyn UniverseStarSystem>> {
        UNIVERSE_SYSTEM_ITERATOR
            .with(|iterator| {
                iterator
                    .borrow_mut()
                    .as_mut()
                    .and_then(|iterator| iterator.next())
            })
            .map(|system| system as Rc<dyn UniverseStarSystem>)
    }
    pub fn get_base_count() -> u32 {
        Self::the_universe().bases.borrow().len() as u32
    }
    pub fn get_base(id: BaseId) -> Option<Rc<dyn UniverseBase>> {
        Self::the_universe().get_base(id)
    }
    pub fn get_base_id(nickname: Option<&str>) -> BaseId {
        Self::the_universe().get_base_id(nickname)
    }
    pub fn get_first_base() -> Option<Rc<dyn UniverseBase>> {
        let bases: Vec<Rc<LoadedBase>> = Self::the_universe()
            .bases
            .borrow()
            .values()
            .cloned()
            .collect();
        UNIVERSE_BASE_ITERATOR
            .with(|iterator| *iterator.borrow_mut() = Some(Box::new(bases.into_iter())));
        Self::get_next_base()
    }
    pub fn get_next_base() -> Option<Rc<dyn UniverseBase>> {
        UNIVERSE_BASE_ITERATOR
            .with(|iterator| {
                iterator
                    .borrow_mut()
                    .as_mut()
                    .and_then(|iterator| iterator.next())
            })
            .map(|base| base as Rc<dyn UniverseBase>)
    }
    pub fn get_zone(id: u32) -> Option<Rc<dyn UniverseZone>> {
        let zone = Self::the_universe().zones.borrow().get(&id).cloned();
        if zone.is_none() {
            Log::warning(&format!("GetZone({id}) failed"));
        }
        zone.map(|zone| zone as Rc<dyn UniverseZone>)
    }
    pub fn get_zone_nickname(nickname: Option<&str>) -> Option<Rc<dyn UniverseZone>> {
        let zone = Self::the_universe()
            .zones
            .borrow()
            .get(&NicknameId::create(nickname))
            .cloned();
        if zone.is_none() {
            Log::warning(&format!("GetZone({}) failed", nickname.unwrap_or("")));
        }
        zone.map(|zone| zone as Rc<dyn UniverseZone>)
    }
    pub fn get_writable_zone(nickname: Option<&str>) -> Option<Rc<dyn UniverseZone>> {
        let zone = Self::the_universe()
            .zones
            .borrow()
            .get(&NicknameId::create(nickname))
            .cloned();
        if zone.is_none() {
            Log::warning(&format!(
                "GetWritableZone({}) failed",
                nickname.unwrap_or("")
            ));
        }
        zone.map(|zone| zone as Rc<dyn UniverseZone>)
    }
}

#[derive(Default)]
pub struct UniverseBaseBase;

impl UniverseBaseBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait UniverseBase: Any {
    fn universe_base_base(&self) -> &UniverseBaseBase;
    fn universe_base_rc(&self) -> Rc<dyn UniverseBase>;
    fn get_id(&self) -> BaseId;
    fn get_nickname(&self) -> Option<String>;
    fn get_name(&self) -> StringId;
    fn get_file(&self) -> String;
    fn get_system(&self) -> SystemId;
    fn get_base_run_by(&self) -> String;
    fn get_small_ship1(&self) -> ArchetypeId;
    fn get_small_ship2(&self) -> ArchetypeId;
    fn get_small_ship3(&self) -> ArchetypeId;
    fn get_medium_ship1(&self) -> ArchetypeId;
    fn get_medium_ship2(&self) -> ArchetypeId;
    fn get_medium_ship3(&self) -> ArchetypeId;
    fn get_large_ship1(&self) -> ArchetypeId;
    fn get_large_ship2(&self) -> ArchetypeId;
    fn get_large_ship3(&self) -> ArchetypeId;
    fn get_terrain_tiny(&self) -> ArchetypeId;
    fn get_terrain_small(&self) -> ArchetypeId;
    fn get_terrain_medium(&self) -> ArchetypeId;
    fn get_terrain_large(&self) -> ArchetypeId;
    fn get_terrain_dynamic1(&self) -> ArchetypeId;
    fn get_terrain_dynamic2(&self) -> ArchetypeId;
    fn is_autosave_forbidden(&self) -> bool;
    fn set_system(&self, system: SystemId);
    fn get_space_object(&self) -> ObjectId;
    fn get_visit(&self) -> VisitState;
    fn set_space_object(&self, object: ObjectId);
    fn set_visit(&self, visit: VisitState);
}

#[derive(Default)]
pub struct UniverseStarSystemBase;

impl UniverseStarSystemBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait UniverseStarSystem: Any {
    fn universe_star_system_base(&self) -> &UniverseStarSystemBase;
    fn universe_star_system_rc(&self) -> Rc<dyn UniverseStarSystem>;
    fn get_id(&self) -> SystemId;
    fn get_message_id_prefix(&self) -> String;
    fn get_nickname(&self) -> Option<String>;
    fn get_name(&self) -> StringId;
    fn get_ids_info(&self) -> StringId;
    fn get_file(&self) -> String;
    fn get_zones(&self) -> Vec<Rc<UniverseStarSystemZoneEntry>>;
    fn get_zone_tree(&self) -> Rc<dyn SpatialPartition<dyn UniverseZone>>;
    fn get_zone_properties(&self, sphere: GeometrySphere) -> ZoneProperties;
    fn get_nested_properties(&self, sphere: GeometrySphere) -> ZoneProperties;
    fn find_flight_zone(&self, position: Vector) -> Option<Rc<dyn UniverseZone>>;
    fn find_zone_with_properties(
        &self,
        position: Vector,
        properties: ZoneProperties,
    ) -> Option<Rc<dyn UniverseZone>>;
    fn get_connection_count(&self) -> i32;
    fn get_connection(&self, index: i32, connection: &Rc<UniverseStarSystemConnection>);
    fn get_object_count(&self) -> u32;
    fn get_object(&self, index: i32, object: &Rc<UniverseStarSystemSystemObject>) -> bool;
    fn get_position(&self) -> Vector;
    fn get_visit(&self) -> VisitState;
    fn get_nav_map_scale(&self) -> f32;
    fn get_music(&self) -> u32;
}

pub struct UniverseStarSystemZoneEntry {
    pub this: Weak<Self>,
    pub state: IniPosition,
    pub zone: Rc<dyn UniverseZone>,
}

impl UniverseStarSystemZoneEntry {
    pub fn new() -> Rc<Self> {
        panic!("A zone entry needs its zone.")
    }
    pub fn new_zone(state: IniPosition, zone: Rc<dyn UniverseZone>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            state,
            zone,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct UniverseStarSystemSystemObject {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub position: Cell<Vector>,
    pub archetype_id: Cell<ArchetypeId>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
    pub reputation: RefCell<String>,
    pub dock_with: Cell<BaseId>,
    pub goto_system: Cell<SystemId>,
    pub base_id: Cell<BaseId>,
    pub next_ring: RefCell<String>,
    pub previous_ring: RefCell<String>,
    pub visit: Cell<VisitState>,
}

impl UniverseStarSystemSystemObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            position: Cell::new(Default::default()),
            archetype_id: Cell::new(Default::default()),
            ids_name: Cell::new(Default::default()),
            ids_info: Cell::new(Default::default()),
            reputation: RefCell::new("".to_string()),
            dock_with: Cell::new(Default::default()),
            goto_system: Cell::new(Default::default()),
            base_id: Cell::new(Default::default()),
            next_ring: RefCell::new("".to_string()),
            previous_ring: RefCell::new("".to_string()),
            visit: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<UniverseStarSystemSystemObject>) {
        *self.nickname.borrow_mut() = other.nickname.borrow().clone();
        self.position.set(other.position.get());
        self.archetype_id.set(other.archetype_id.get());
        self.ids_name.set(other.ids_name.get());
        self.ids_info.set(other.ids_info.get());
        *self.reputation.borrow_mut() = other.reputation.borrow().clone();
        self.dock_with.set(other.dock_with.get());
        self.goto_system.set(other.goto_system.get());
        self.base_id.set(other.base_id.get());
        *self.next_ring.borrow_mut() = other.next_ring.borrow().clone();
        *self.previous_ring.borrow_mut() = other.previous_ring.borrow().clone();
        self.visit.set(other.visit.get());
    }
    pub fn zero(&self) {
        *self.nickname.borrow_mut() = String::new();
        self.position.set(Vector::default());
        self.archetype_id.set(ArchetypeId::none());
        self.ids_name.set(StringId::None);
        self.ids_info.set(StringId::None);
        *self.reputation.borrow_mut() = String::new();
        self.dock_with.set(BaseId::none());
        self.goto_system.set(SystemId::none());
        self.base_id.set(BaseId::none());
        *self.next_ring.borrow_mut() = String::new();
        *self.previous_ring.borrow_mut() = String::new();
        self.visit.set(VisitState::default());
    }
}

#[derive(Default)]
pub struct UniverseStarSystemConnection {
    pub this: Weak<Self>,
    pub destination_system: Cell<SystemId>,
    pub gate_nickname: Cell<IdString>,
    pub gate: Cell<ObjectId>,
    pub position: Cell<Vector>,
    pub visit: Cell<VisitState>,
    pub r#type: Cell<GateKind>,
}

impl UniverseStarSystemConnection {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            destination_system: Cell::new(Default::default()),
            gate_nickname: Cell::new(Default::default()),
            gate: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            visit: Cell::new(Default::default()),
            r#type: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<UniverseStarSystemConnection>) {
        self.destination_system.set(other.destination_system.get());
        self.gate_nickname.set(other.gate_nickname.get());
        self.gate.set(other.gate.get());
        self.position.set(other.position.get());
        self.visit.set(other.visit.get());
        self.r#type.set(other.r#type.get());
    }
    pub fn zero(&self) {
        self.destination_system.set(SystemId::none());
        self.gate_nickname.set(IdString::default());
        self.gate.set(ObjectId::none());
        self.position.set(Vector::default());
        self.visit.set(VisitState::default());
        self.r#type.set(GateKind::None);
    }
}

#[derive(Default)]
pub struct UniverseZoneImmersionBase;

impl UniverseZoneImmersionBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait UniverseZoneImmersion: Any {
    fn universe_zone_immersion_base(&self) -> &UniverseZoneImmersionBase;
    fn universe_zone_immersion_rc(&self) -> Rc<dyn UniverseZoneImmersion>;
    fn get_immersion(&self, position: Vector) -> f32;
}

#[derive(Default)]
pub struct UniverseZoneBase {
    pub base: UniverseZoneImmersionBase,
}

impl UniverseZoneBase {
    pub fn new() -> Self {
        Self {
            base: UniverseZoneImmersionBase::new(),
        }
    }
}

pub trait UniverseZone: UniverseZoneImmersion {
    fn universe_zone_base(&self) -> &UniverseZoneBase;
    fn universe_zone_rc(&self) -> Rc<dyn UniverseZone>;
    fn get_id(&self) -> u32;
    fn get_system(&self) -> SystemId;
    fn get_transform(&self) -> Transform;
    fn get_position(&self) -> Vector;
    fn get_orientation(&self) -> Matrix3;
    fn get_shape(&self) -> ZoneShape;
    fn get_properties(&self) -> ZoneProperties;
    fn has_fog(&self) -> bool;
    fn get_fog_color(&self) -> Vector;
    fn get_size(&self) -> Vector;
    fn get_radius(&self) -> f32;
    fn in_zone(&self, position: Vector, radius: f32) -> bool;
    fn in_zone_xz(&self, position: Vector, radius: f32) -> bool;
    fn get_distance(&self, position: Vector) -> f32;
    fn get_edge_distance(&self, direction: Vector) -> f32;
    fn get_edge_point(&self, position: Vector) -> Vector;
    fn classify_point(&self, position: Vector) -> f32;
    fn intersect(&self, start: Vector, end: Vector, intersection: &mut Vector) -> bool;
    fn get_edge_fraction(&self) -> f32;
    fn changes_flight(&self) -> bool;
    fn get_drag_modifier(&self) -> f32;
    fn get_damage(&self) -> f32;
    fn get_interference(&self) -> f32;
    fn get_faction_count(&self) -> u32;
    fn get_faction(&self, index: i32, faction: &mut ReputationGroupId, weight: &mut f32) -> bool;
    fn get_population(&self) -> Option<Rc<WeightedVector<ReputationGroupId>>>;
    fn has_path_label(&self) -> bool;
    fn get_music(&self) -> IdString;
    fn get_spacedust(&self, spacedust: &mut CacheString, max_particles: &mut i32) -> bool;
    fn get_lootable(&self) -> Option<Rc<CommonAsteroidsLootableZone>>;
    fn get_visit(&self) -> VisitState;
    fn get_name(&self) -> StringId;
    fn get_ids_info(&self) -> StringId;
    fn set_lootable(&self, loot: Option<Rc<CommonAsteroidsLootableZone>>);
    fn set_visit(&self, visit: VisitState);
}
