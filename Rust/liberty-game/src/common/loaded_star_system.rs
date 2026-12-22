use crate::common::Archetype;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CommReferrableState;
use crate::common::Geometry;
use crate::common::GeometrySphere;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::SpatialPartition;
use crate::common::SpatialPartitionBase;
use crate::common::SpatialPartitionQueryResult;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::UniverseStarSystem;
use crate::common::UniverseStarSystemBase;
use crate::common::UniverseStarSystemConnection;
use crate::common::UniverseStarSystemSystemObject;
use crate::common::UniverseStarSystemZoneEntry;
use crate::common::UniverseZone;
use crate::common::VisitState;
use crate::common::ZoneProperties;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS: RefCell<Vec<Rc<UniverseStarSystemSystemObject>>> = RefCell::new(Default::default());
    static LOADED_STAR_SYSTEM_SYSTEM_FILE_OWNER: RefCell<Option<Rc<LoadedStarSystem>>> = RefCell::new(Default::default());
    static LOADED_STAR_SYSTEM_OBJECT_FIELDS: Rc<IniFields<Rc<UniverseStarSystemSystemObject>>> = LoadedStarSystem::initial_object_fields();
}

pub struct LoadedStarSystem {
    pub this: Weak<Self>,
    pub base: UniverseStarSystemBase,
    zone_query: Rc<SpatialPartitionQueryResult<dyn UniverseZone>>,
    pub id: Cell<IdString>,
    pub nickname: RefCell<CacheString>,
    pub connections: RefCell<Vec<Rc<UniverseStarSystemConnection>>>,
    pub visit: Cell<VisitState>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
    pub file: RefCell<CacheString>,
    pub position: Cell<Vector>,
    pub zones: RefCell<Vec<Rc<UniverseStarSystemZoneEntry>>>,
    pub zone_tree: RefCell<Option<Rc<dyn SpatialPartition<dyn UniverseZone>>>>,
    pub nav_map_scale: Cell<f32>,
    pub space_music: Cell<u32>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl LoadedStarSystem {
    pub fn with_system_file_objects<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<UniverseStarSystemSystemObject>>>) -> R,
    ) -> R {
        LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS.with(f)
    }
    pub fn with_system_file_owner<R>(
        f: impl FnOnce(&RefCell<Option<Rc<LoadedStarSystem>>>) -> R,
    ) -> R {
        LOADED_STAR_SYSTEM_SYSTEM_FILE_OWNER.with(f)
    }
    fn initial_object_fields() -> Rc<IniFields<Rc<UniverseStarSystemSystemObject>>> {
        type Object = Rc<UniverseStarSystemSystemObject>;
        IniFields::new()
            .with("nickname", |object: &Object, ini| {
                *object.nickname.borrow_mut() = ini.value()
            })
            .with("next_ring", |object: &Object, ini| {
                *object.next_ring.borrow_mut() = ini.value()
            })
            .with("prev_ring", |object: &Object, ini| {
                *object.previous_ring.borrow_mut() = ini.value()
            })
            .with("pos", |object: &Object, ini| {
                let z = ini.get_number(2) as f32;
                let y = ini.get_number(1) as f32;
                let x = ini.get_number(0) as f32;
                object.position.set(Vector::new(x, y, z));
            })
            .with("archetype", |object: &Object, ini| {
                object
                    .archetype_id
                    .set(Archetype::get_solar_id(IdString::new_name(Some(
                        &ini.value(),
                    ))))
            })
            .with("ids_name", |object: &Object, ini| {
                object.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ids_info", |object: &Object, ini| {
                object.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ids_info_card", |object: &Object, ini| {
                object.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("infocard_ids", |object: &Object, ini| {
                object.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("goto", |object: &Object, ini| {
                object
                    .goto_system
                    .set(SystemId::from_nickname(Some(&ini.get_string(0))))
            })
            .with("dock_with", |object: &Object, ini| {
                object
                    .dock_with
                    .set(BaseId::from_nickname(Some(&ini.get_string(0))))
            })
            .with("reputation", |object: &Object, ini| {
                *object.reputation.borrow_mut() = ini.get_string(0)
            })
            .with("visit", |object: &Object, ini| {
                object.visit.set(VisitState(ini.get_int(0) as u8))
            })
            .with("base", |object: &Object, ini| {
                object
                    .base_id
                    .set(Universe::get_base_id(Some(&ini.value())))
            })
    }
    fn object_fields() -> Rc<IniFields<Rc<UniverseStarSystemSystemObject>>> {
        LOADED_STAR_SYSTEM_OBJECT_FIELDS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        let zone_query = SpatialPartitionQueryResult::new();
        let comm_referrable_state = CommReferrableState::new();
        let system = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UniverseStarSystemBase::new(),
            zone_query,
            id: Cell::new(IdString::default()),
            nickname: RefCell::new(CacheString::default()),
            connections: RefCell::new(Vec::new()),
            visit: Cell::new(VisitState::default()),
            ids_name: Cell::new(StringId::None),
            ids_info: Cell::new(StringId::None),
            file: RefCell::new(CacheString::default()),
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            zones: RefCell::new(Vec::new()),
            zone_tree: RefCell::new(None),
            nav_map_scale: Cell::new(1.0),
            space_music: Cell::new(0),
            comm_referrable_state,
        });
        let mut id = system.id.get();
        id.id = 0;
        system.id.set(id);
        system
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let tree = self.zone_tree.borrow().clone();
        if let Some(tree) = tree {
            SpatialPartitionBase::<dyn UniverseZone>::free(Some(&tree));
            *self.zone_tree.borrow_mut() = None;
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn read_system_object(object: &Rc<UniverseStarSystemSystemObject>, ini: &mut IniReader) {
        object.zero();

        let fields = Self::object_fields();
        let mut star = false;
        while ini.read_value() {
            if ini.is_value("star") {
                star = true;
            } else {
                fields.read(ini, object);
            }
        }
        if star {
            object.visit.set(VisitState::Seen);
        }
    }
    pub fn load_system_objects(file: &str) {
        LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS.with(|objects| objects.borrow_mut().clear());

        let mut path = String::new();
        Universe::get_filename(&mut path, file);

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }
        LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS.with(|objects| objects.borrow_mut().reserve(300));
        while ini.read_header() {
            if ini.is_header("Object") {
                let object = UniverseStarSystemSystemObject::new();
                LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS
                    .with(|objects| objects.borrow_mut().push(object.clone()));
                Self::read_system_object(&object, &mut ini);
            }
        }
    }
    pub fn make_zone_tree(&self) -> Rc<dyn SpatialPartition<dyn UniverseZone>> {
        let existing = self.zone_tree.borrow().clone();
        if let Some(tree) = existing {
            return tree;
        }
        let tree = SpatialPartitionBase::<dyn UniverseZone>::create_tree();
        *self.zone_tree.borrow_mut() = Some(tree.clone());
        let zones = self.zones.borrow().clone();
        for entry in &zones {
            let position = entry.zone.get_position();
            let radius = entry.zone.get_radius();
            tree.add_object_position_radius(Some(&entry.zone), position, radius);
        }
        tree
    }
    pub fn smallest_zone(
        &self,
        position: Vector,
        reach: f32,
        accept: &mut dyn FnMut(&Rc<dyn UniverseZone>) -> bool,
    ) -> Option<Rc<dyn UniverseZone>> {
        let tree = self.make_zone_tree();

        let found = self.zone_query.clone();
        found.clear();
        if tree.query(
            GeometrySphere::new_sphere_center_sphere_radius(position, reach),
            &found,
        ) == 0
        {
            return None;
        }

        let mut best: Option<Rc<dyn UniverseZone>> = None;
        let mut best_radius: f32 = 1e20;
        let mut found_index: u32 = 0;
        while found_index < found.count.get() {
            let zone = found.require(found_index);
            if accept(&zone) && zone.get_radius() < best_radius && zone.in_zone(position, 0.0) {
                best_radius = zone.get_radius();
                best = Some(zone);
            }
            found_index += 1;
        }
        best
    }
}

impl UniverseStarSystem for LoadedStarSystem {
    fn universe_star_system_base(&self) -> &UniverseStarSystemBase {
        &self.base
    }
    fn universe_star_system_rc(&self) -> Rc<dyn UniverseStarSystem> {
        self.rc()
    }
    fn get_id(&self) -> SystemId {
        SystemId::new(self.id.get().id)
    }
    fn get_message_id_prefix(&self) -> String {
        self.comm_referrable_state
            .message_id_prefix
            .borrow()
            .clone()
    }
    fn get_nickname(&self) -> Option<String> {
        Some(self.nickname.borrow().value())
    }
    fn get_name(&self) -> StringId {
        self.ids_name.get()
    }
    fn get_ids_info(&self) -> StringId {
        self.ids_info.get()
    }
    fn get_file(&self) -> String {
        self.file.borrow().value()
    }
    fn get_zones(&self) -> Vec<Rc<UniverseStarSystemZoneEntry>> {
        self.zones.borrow().clone()
    }
    fn get_zone_tree(&self) -> Rc<dyn SpatialPartition<dyn UniverseZone>> {
        self.make_zone_tree()
    }
    fn get_zone_properties(&self, sphere: GeometrySphere) -> ZoneProperties {
        let tree = self.make_zone_tree();
        let found = SpatialPartitionQueryResult::new();
        tree.query(sphere, &found);

        let mut best = ZoneProperties::None;
        let mut best_radius = 0.0;
        let mut others = ZoneProperties::None;
        let mut found_index: u32 = 0;
        while found_index < found.count.get() {
            let zone = found.require(found_index);
            found_index += 1;
            if Geometry::sphere_cull(sphere, Some(&zone)) {
                continue;
            }
            let zone_properties = zone.get_properties();
            if (zone_properties & ZoneProperties::Density) == ZoneProperties::None {
                others |= zone_properties;
            } else if best == ZoneProperties::None || zone.get_radius() < best_radius {
                best = zone_properties;
                best_radius = zone.get_radius();
            }
        }
        best | others
    }
    fn get_nested_properties(&self, sphere: GeometrySphere) -> ZoneProperties {
        let found = SpatialPartitionQueryResult::new();
        self.make_zone_tree().query(sphere, &found);

        let mut zone_properties = ZoneProperties::None;
        let mut found_index: u32 = 0;
        while found_index < found.count.get() {
            let zone = found.require(found_index);
            if !Geometry::sphere_cull(sphere, Some(&zone)) {
                zone_properties |= zone.get_properties();
            }
            found_index += 1;
        }
        zone_properties
    }
    fn find_flight_zone(&self, position: Vector) -> Option<Rc<dyn UniverseZone>> {
        self.smallest_zone(position, 0.1, &mut |zone| zone.changes_flight())
    }
    fn find_zone_with_properties(
        &self,
        position: Vector,
        properties: ZoneProperties,
    ) -> Option<Rc<dyn UniverseZone>> {
        self.smallest_zone(position, 1.0, &mut |zone| {
            (zone.get_properties() & properties) != ZoneProperties::None
        })
    }
    fn get_connection_count(&self) -> i32 {
        self.connections.borrow().len() as i32
    }
    fn get_connection(&self, index: i32, connection: &Rc<UniverseStarSystemConnection>) {
        let connections = self.connections.borrow();
        if (index as u32) < connections.len() as u32 {
            connection.copy_from(&connections[index as usize]);
        }
    }
    fn get_object_count(&self) -> u32 {
        let owner = LOADED_STAR_SYSTEM_SYSTEM_FILE_OWNER.with(|owner| owner.borrow().clone());
        if !owner.is_some_and(|owner| std::ptr::eq(Rc::as_ptr(&owner), self)) {
            let file = self.file.borrow().value();
            Self::load_system_objects(&file);
            LOADED_STAR_SYSTEM_SYSTEM_FILE_OWNER
                .with(|owner| *owner.borrow_mut() = Some(self.rc()));
        }
        LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS.with(|objects| objects.borrow().len() as u32)
    }
    fn get_object(&self, index: i32, object: &Rc<UniverseStarSystemSystemObject>) -> bool {
        if index as u32 >= self.get_object_count()
            || index as u32
                >= LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS
                    .with(|objects| objects.borrow().len() as u32)
        {
            return false;
        }
        let source = LOADED_STAR_SYSTEM_SYSTEM_FILE_OBJECTS
            .with(|objects| objects.borrow()[index as usize].clone());
        object.copy_from(&source);
        true
    }
    fn get_position(&self) -> Vector {
        self.position.get()
    }
    fn get_visit(&self) -> VisitState {
        self.visit.get()
    }
    fn get_nav_map_scale(&self) -> f32 {
        self.nav_map_scale.get()
    }
    fn get_music(&self) -> u32 {
        self.space_music.get()
    }
}

impl ICommReferrable for LoadedStarSystem {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
    fn get_message_id_prefix(&self) -> String {
        self.comm_referrable_state
            .message_id_prefix
            .borrow()
            .clone()
    }
}
