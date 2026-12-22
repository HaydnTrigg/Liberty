use crate::common::Archetype;
use crate::common::ArchetypeAsteroid;
use crate::common::ArchetypeRoot;
use crate::common::Asteroid;
use crate::common::AsteroidCreateParameters;
use crate::common::ClientId;
use crate::common::ExclusionAsteroidExclusionZoneManager;
use crate::common::ExclusionExcludeObjectType;
use crate::common::ExclusionExclusionZoneManager;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::IdString;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::SimpleObject;
use crate::common::SpaceObjectDatabase;
use crate::common::SpaceObjectDatabaseIterator;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::UniverseZone;
use crate::common::ZoneShape;
use indexmap::IndexMap;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::f32::consts::FRAC_PI_2;
use std::f32::consts::PI;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static COMMON_ASTEROIDS_ASTEROID_SYSTEMS: RefCell<IndexMap<SystemId, Rc<CommonAsteroidsAsteroidSystem>>> = RefCell::new(Default::default());
    static COMMON_ASTEROIDS_CUBE_RANDOM: RefCell<Rc<CommonAsteroidsCubeRandom>> = RefCell::new(CommonAsteroids::initial_cube_random());
    static COMMON_ASTEROIDS_ASTEROID_FIELD_EXPIRED: RefCell<Vec<u32>> = RefCell::new(Default::default());
}

pub struct CommonAsteroids;

impl CommonAsteroids {
    pub fn with_asteroid_systems<R>(
        f: impl FnOnce(&RefCell<IndexMap<SystemId, Rc<CommonAsteroidsAsteroidSystem>>>) -> R,
    ) -> R {
        COMMON_ASTEROIDS_ASTEROID_SYSTEMS.with(f)
    }
    fn initial_cube_random() -> Rc<CommonAsteroidsCubeRandom> {
        CommonAsteroidsCubeRandom::new()
    }
    pub fn with_cube_random<R>(f: impl FnOnce(&RefCell<Rc<CommonAsteroidsCubeRandom>>) -> R) -> R {
        COMMON_ASTEROIDS_CUBE_RANDOM.with(f)
    }
    pub const CUBE_EXPIRY_TIME: f32 = 3.0;
    pub const ASTEROID_EXCLUSION_TEST: ExclusionExcludeObjectType =
        ExclusionExcludeObjectType::Asteroids;
    pub fn closest_cube_coordinate(coordinate: i32, cube_size: i32, half_size: i32) -> i32 {
        if coordinate > 0 {
            return (coordinate / cube_size)
                .wrapping_mul(cube_size)
                .wrapping_add(half_size);
        }
        (coordinate / cube_size)
            .wrapping_mul(cube_size)
            .wrapping_sub(half_size)
    }
    fn system(system: SystemId) -> Option<Rc<CommonAsteroidsAsteroidSystem>> {
        Self::with_asteroid_systems(|systems| systems.borrow().get(&system).cloned())
    }
    pub fn load(system: SystemId) {
        if let Some(loaded) = Self::system(system) {
            loaded.add_reference();
            return;
        }
        let added = CommonAsteroidsAsteroidSystem::new();
        Self::with_asteroid_systems(|systems| systems.borrow_mut().insert(system, added.clone()));
        added.add_reference();
        added.set_system_id(system);
    }
    pub fn unload(system: SystemId) {
        let Some(loaded) = Self::system(system) else {
            return;
        };
        if loaded.release() == 0 {
            loaded.delete();
            Self::with_asteroid_systems(|systems| systems.borrow_mut().shift_remove(&system));
        }
    }
    pub fn update(database: &Rc<dyn SpaceObjectDatabase>, delta: f32) {
        if let Some(loaded) = Self::system(database.required_system().get_id()) {
            loaded.update(database, delta);
        }
    }
    pub fn create_asteroid_field(system: SystemId) -> Option<Rc<CommonAsteroidsAsteroidField>> {
        if let Some(loaded) = Self::system(system) {
            return loaded.create_field();
        }
        Self::load(system);
        None
    }
    pub fn find(system: SystemId) -> Option<Rc<CommonAsteroidsAsteroidSystem>> {
        Self::system(system)
    }
    pub fn compute_cube_orientation(
        cube_id: u32,
        orientation: &mut Matrix3,
        rotations: &Rc<CommonAsteroidsAxisRotations>,
        empty_frequency: f32,
    ) -> bool {
        let cube_random = Self::with_cube_random(|cell| cell.borrow().clone());
        cube_random.set_seed(cube_id);
        let mut skip = cube_random.next() >> 13;
        while skip > 0 {
            cube_random.next();
            skip -= 1;
        }
        if empty_frequency >= 0.0 && (cube_random.next() as f32 / 32768.0) < empty_frequency {
            return false;
        }

        let index_x = FloatConversion::float_to_int(cube_random.next() as f32 / 8192.0);
        let index_y = FloatConversion::float_to_int(cube_random.next() as f32 / 8192.0);
        let index_z = FloatConversion::float_to_int(cube_random.next() as f32 / 8192.0);

        let mut angle = rotations.x.borrow()[Self::clamp_rotation(index_x) as usize];
        let mut cosine = angle.cos();
        let mut sine = angle.sin();
        for column in 0..3 {
            let previous = orientation.get(1, column);
            orientation.set(
                1,
                column,
                cosine * previous - sine * orientation.get(2, column),
            );
            orientation.set(
                2,
                column,
                cosine * orientation.get(2, column) + previous * sine,
            );
        }

        angle = rotations.y.borrow()[Self::clamp_rotation(index_y) as usize];
        cosine = angle.cos();
        sine = angle.sin();
        for column in 0..3 {
            let previous = orientation.get(0, column);
            orientation.set(
                0,
                column,
                cosine * previous + sine * orientation.get(2, column),
            );
            orientation.set(
                2,
                column,
                cosine * orientation.get(2, column) - previous * sine,
            );
        }

        angle = rotations.z.borrow()[Self::clamp_rotation(index_z) as usize];
        cosine = angle.cos();
        sine = angle.sin();
        for column in 0..3 {
            let previous = orientation.get(0, column);
            orientation.set(
                0,
                column,
                cosine * previous - sine * orientation.get(1, column),
            );
            orientation.set(
                1,
                column,
                cosine * orientation.get(1, column) + previous * sine,
            );
        }
        true
    }
    pub fn compute_cube_id(position: Vector) -> u32 {
        let x = Self::round_coordinate(position.x);
        let y = Self::round_coordinate(position.y);
        let z = Self::round_coordinate(position.z);
        let mut cube_x = ((if x < 0 { x.wrapping_neg() } else { x }) >> 7) as u32;
        let mut cube_y = ((if y < 0 { y.wrapping_neg() } else { y }) >> 7) as u32;
        let mut cube_z = ((if z < 0 { z.wrapping_neg() } else { z }) >> 7) as u32;
        if cube_x > 0x3FF || cube_y > 0x1FF || cube_z > 0x3FF {
            return 0;
        }
        if x < 0 {
            cube_x |= 0x400;
        }
        if z < 0 {
            cube_z |= 0x400;
        }
        if y < 0 {
            cube_y |= 0x200;
        }
        (cube_x << 21) | (cube_z << 10) | cube_y
    }
    pub fn clamp_rotation(index: i32) -> i32 {
        if index < 0 {
            return 0;
        }
        if index > 3 {
            return 3;
        }
        index
    }
    pub fn round_coordinate(coordinate: f32) -> i32 {
        FloatConversion::float_to_int(if coordinate > 0.0 {
            coordinate + 0.1
        } else {
            coordinate - 0.1
        })
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CommonAsteroidsCubeState {
    #[default]
    Unvisited = 0,
    Created = 1,
    Alive = 2,
    Expired = 3,
}

#[derive(Default)]
pub struct CommonAsteroidsAxisRotations {
    pub this: Weak<Self>,
    pub x: RefCell<Vec<f32>>,
    pub y: RefCell<Vec<f32>>,
    pub z: RefCell<Vec<f32>>,
}

impl CommonAsteroidsAxisRotations {
    pub fn new() -> Rc<Self> {
        let angles = vec![0.0, FRAC_PI_2, PI, 4.712389];
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            x: RefCell::new(angles.clone()),
            y: RefCell::new(angles.clone()),
            z: RefCell::new(angles),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct CommonAsteroidsCubeAsteroid {
    pub this: Weak<Self>,
    pub asteroid_archetype: RefCell<Option<Rc<ArchetypeAsteroid>>>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub mine: Cell<bool>,
    pub instant_kill: Cell<bool>,
}

impl CommonAsteroidsCubeAsteroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            asteroid_archetype: RefCell::new(None),
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            orientation: Cell::new(Matrix3::identity()),
            mine: Cell::new(false),
            instant_kill: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let archetype = self.asteroid_archetype.borrow().clone();
        if let Some(archetype) = archetype {
            archetype.release();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn required_archetype(&self) -> Rc<ArchetypeAsteroid> {
        self.asteroid_archetype
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The asteroid has no archetype."))
    }
}

#[derive(Default)]
pub struct CommonAsteroidsCubeArrangement {
    pub this: Weak<Self>,
    pub asteroids: RefCell<Vec<Rc<CommonAsteroidsCubeAsteroid>>>,
    pub cube_size: Cell<i32>,
}

impl CommonAsteroidsCubeArrangement {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            asteroids: RefCell::new(Default::default()),
            cube_size: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let asteroids = self.asteroids.borrow().clone();
        for asteroid in asteroids.iter() {
            asteroid.delete();
        }
        self.asteroids.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn add_asteroid(&self) -> Rc<CommonAsteroidsCubeAsteroid> {
        let asteroid = CommonAsteroidsCubeAsteroid::new();
        self.asteroids.borrow_mut().push(asteroid.clone());
        asteroid
    }
}

#[derive(Default)]
pub struct CommonAsteroidsAsteroidMarker {
    pub this: Weak<Self>,
    pub cube_id: Cell<u32>,
    pub id: Cell<u32>,
    pub object_id: Cell<ObjectId>,
    pub active: Cell<bool>,
    pub mine: Cell<bool>,
    pub instant_kill: Cell<bool>,
    pub next: RefCell<Option<Rc<CommonAsteroidsAsteroidMarker>>>,
}

impl CommonAsteroidsAsteroidMarker {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cube_id: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            object_id: Cell::new(Default::default()),
            active: Cell::new(Default::default()),
            mine: Cell::new(Default::default()),
            instant_kill: Cell::new(Default::default()),
            next: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let next = self.next.borrow().clone();
        if let Some(next) = next {
            next.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
}

#[derive(Default)]
pub struct CommonAsteroidsLootableZone {
    pub this: Weak<Self>,
    pub dynamic_loot_container: Cell<IdString>,
    pub dynamic_loot_commodity: Cell<IdString>,
    pub dynamic_loot_count_min: Cell<i32>,
    pub dynamic_loot_count_max: Cell<i32>,
    pub dynamic_loot_difficulty: Cell<i32>,
}

impl CommonAsteroidsLootableZone {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            dynamic_loot_container: Cell::new(IdString::new()),
            dynamic_loot_commodity: Cell::new(IdString::new()),
            dynamic_loot_count_min: Cell::new(1),
            dynamic_loot_count_max: Cell::new(1),
            dynamic_loot_difficulty: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct CommonAsteroidsAsteroidCube {
    pub this: Weak<Self>,
    pub time: Cell<f32>,
    pub field: Option<Rc<CommonAsteroidsAsteroidField>>,
    pub id: Cell<u32>,
    pub orientation: Cell<Matrix3>,
    pub state: Cell<CommonAsteroidsCubeState>,
    pub asteroids: RefCell<Vec<Rc<Asteroid>>>,
    pub system: Cell<SystemId>,
    pub empty: Cell<bool>,
}

impl CommonAsteroidsAsteroidCube {
    pub fn new(owner: Option<Rc<CommonAsteroidsAsteroidField>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            field: owner,
            state: Cell::new(CommonAsteroidsCubeState::Unvisited),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_system(&self, cube_system: SystemId) {
        self.system.set(cube_system);
    }
    pub fn destruct(&self) {
        let asteroids = self.asteroids.borrow().clone();
        for asteroid in asteroids.iter() {
            asteroid.release();
        }
        self.asteroids.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize(
        &self,
        center: Vector,
        cube_id: u32,
        arrangement: &Rc<CommonAsteroidsCubeArrangement>,
        rotations: &Rc<CommonAsteroidsAxisRotations>,
        empty_frequency: f32,
    ) {
        self.id.set(cube_id);
        self.time.set(0.0);
        let mut orientation = Matrix3::identity();
        let filled = CommonAsteroids::compute_cube_orientation(
            self.id.get(),
            &mut orientation,
            rotations,
            empty_frequency,
        );
        self.orientation.set(orientation);
        self.empty.set(!filled);
        if self.empty.get() {
            return;
        }
        let cube_asteroids = arrangement.asteroids.borrow().clone();
        for cube_asteroid in cube_asteroids.iter() {
            let parameters = AsteroidCreateParameters::new();
            parameters.cube_id.set(self.id.get());
            let offset = self.orientation.get() * cube_asteroid.position.get();
            let mut asteroid_id = parameters.asteroid_id.get();
            if !self.compute_asteroid_id(offset, &mut asteroid_id) {
                continue;
            }
            parameters.asteroid_id.set(asteroid_id);
            let name = format!(
                "{}{}",
                parameters.cube_id.get() as i32,
                parameters.asteroid_id.get() as i32
            );
            parameters.base.id.set(ObjectId::from_nickname(Some(&name)));
            *parameters.base.object_database.borrow_mut() = None;
            parameters.base.owner_player.set(ClientId::none());
            parameters.base.position.set(center + offset);
            parameters
                .base
                .orientation
                .set(self.orientation.get() * cube_asteroid.orientation.get());
            parameters.base.velocity.set(Vector::new(0.0, 0.0, 0.0));
            parameters
                .base
                .angular_velocity
                .set(Vector::new(0.0, 0.0, 0.0));
            parameters.mine.set(cube_asteroid.mine.get());
            parameters
                .instant_kill
                .set(cube_asteroid.instant_kill.get());

            let asteroid = GameObjectBase::alloc(GameObjectClass::Asteroid)
                .downcast::<Asteroid>()
                .unwrap_or_else(|| panic!("Unable to cast the object to Asteroid."));
            asteroid.set_system(self.system.get());
            asteroid.open(cube_asteroid.required_archetype());
            let handler: Rc<dyn IInstanceHandler> = asteroid.clone();
            cube_asteroid
                .required_archetype()
                .create_instance(Some(&handler));
            asteroid.initialize_create_parameters(&parameters);
            self.asteroids.borrow_mut().push(asteroid);
        }
    }
    pub fn get_changes(&self) -> Option<Rc<CommonAsteroidsAsteroidMarker>> {
        let state = self.state.get();
        if self.empty.get()
            || (state != CommonAsteroidsCubeState::Created
                && state != CommonAsteroidsCubeState::Expired)
        {
            return None;
        }
        let mut first: Option<Rc<CommonAsteroidsAsteroidMarker>> = None;
        let mut last: Option<Rc<CommonAsteroidsAsteroidMarker>> = None;
        let asteroids = self.asteroids.borrow().clone();
        for asteroid in asteroids.iter() {
            let marker = CommonAsteroidsAsteroidMarker::new();
            marker.cube_id.set(self.id.get());
            marker.id.set(asteroid.get_asteroid_id());
            marker.object_id.set(asteroid.get_id());
            marker
                .active
                .set(self.state.get() == CommonAsteroidsCubeState::Created);
            marker.mine.set(asteroid.is_mine());
            marker.instant_kill.set(asteroid.is_instant_kill());
            match last.as_ref() {
                None => first = Some(marker.clone()),
                Some(last) => *last.next.borrow_mut() = Some(marker.clone()),
            }
            last = Some(marker);
        }
        first
    }
    pub fn get_state(&self) -> CommonAsteroidsCubeState {
        self.state.get()
    }
    pub fn set_state(&self, cube_state: CommonAsteroidsCubeState) {
        self.state.set(cube_state);
    }
    fn compute_asteroid_id(&self, position: Vector, asteroid_id: &mut u32) -> bool {
        let x = CommonAsteroids::round_coordinate(position.x);
        let y = CommonAsteroids::round_coordinate(position.y);
        let z = CommonAsteroids::round_coordinate(position.z);
        let mut packed_x = ((if x < 0 { x.wrapping_neg() } else { x }) >> 1) as u32;
        let mut packed_y = ((if y < 0 { y.wrapping_neg() } else { y }) >> 1) as u32;
        let mut packed_z = ((if z < 0 { z.wrapping_neg() } else { z }) >> 1) as u32;
        if packed_x > 0x1FF || packed_y > 0x1FF || packed_z > 0x1FF {
            return false;
        }
        if x < 0 {
            packed_x |= 0x200;
        }
        if y < 0 {
            packed_y |= 0x200;
        }
        if z < 0 {
            packed_z |= 0x200;
        }
        *asteroid_id = (packed_x << 20) | (packed_y << 10) | packed_z;
        true
    }
}

#[derive(Default)]
pub struct CommonAsteroidsCubeTable {
    slots: Vec<Option<(u32, Rc<CommonAsteroidsAsteroidCube>)>>,
    free: Vec<usize>,
    lookup: IndexMap<u32, usize>,
}

impl CommonAsteroidsCubeTable {
    pub fn get(&self, key: u32) -> Option<Rc<CommonAsteroidsAsteroidCube>> {
        self.lookup
            .get(&key)
            .and_then(|&slot| self.slots[slot].as_ref())
            .map(|(_, cube)| cube.clone())
    }
    pub fn add(&mut self, key: u32, cube: Rc<CommonAsteroidsAsteroidCube>) {
        if self.lookup.contains_key(&key) {
            panic!(
                "An item with the same key has already been added. Key: {}",
                key
            );
        }
        let slot = match self.free.pop() {
            Some(slot) => {
                self.slots[slot] = Some((key, cube));
                slot
            }
            None => {
                self.slots.push(Some((key, cube)));
                self.slots.len() - 1
            }
        };
        self.lookup.insert(key, slot);
    }
    pub fn remove(&mut self, key: u32) -> bool {
        match self.lookup.shift_remove(&key) {
            Some(slot) => {
                self.slots[slot] = None;
                self.free.push(slot);
                true
            }
            None => false,
        }
    }
    pub fn clear(&mut self) {
        self.slots.clear();
        self.free.clear();
        self.lookup.clear();
    }
    pub fn len(&self) -> usize {
        self.lookup.len()
    }
    pub fn is_empty(&self) -> bool {
        self.lookup.is_empty()
    }
    pub fn entries(&self) -> Vec<(u32, Rc<CommonAsteroidsAsteroidCube>)> {
        self.slots
            .iter()
            .flatten()
            .map(|(key, cube)| (*key, cube.clone()))
            .collect()
    }
    pub fn values(&self) -> Vec<Rc<CommonAsteroidsAsteroidCube>> {
        self.slots
            .iter()
            .flatten()
            .map(|(_, cube)| cube.clone())
            .collect()
    }
}

pub struct CommonAsteroidsAsteroidField {
    pub this: Weak<Self>,
    pub cube_arrangement: Rc<CommonAsteroidsCubeArrangement>,
    pub reference_count: Cell<i32>,
    pub cubes: RefCell<CommonAsteroidsCubeTable>,
    pub zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub changes: RefCell<Option<Rc<CommonAsteroidsAsteroidMarker>>>,
    pub exclusion_manager: RefCell<Option<Rc<ExclusionAsteroidExclusionZoneManager>>>,
    pub loot_zones: RefCell<Vec<Rc<dyn UniverseZone>>>,
    pub system: Cell<SystemId>,
    pub cube_size: Cell<i32>,
    pub fill_distance: Cell<i32>,
    pub empty_frequency: Cell<f32>,
    pub rotations: Rc<CommonAsteroidsAxisRotations>,
}

impl CommonAsteroidsAsteroidField {
    fn with_expired<R>(f: impl FnOnce(&RefCell<Vec<u32>>) -> R) -> R {
        COMMON_ASTEROIDS_ASTEROID_FIELD_EXPIRED.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cube_arrangement: CommonAsteroidsCubeArrangement::new(),
            reference_count: Cell::new(0),
            cubes: RefCell::new(CommonAsteroidsCubeTable::default()),
            zone: RefCell::new(None),
            changes: RefCell::new(None),
            exclusion_manager: RefCell::new(None),
            loot_zones: RefCell::new(Vec::new()),
            system: Cell::new(SystemId::default()),
            cube_size: Cell::new(250),
            fill_distance: Cell::new(1000),
            empty_frequency: Cell::new(0.0),
            rotations: CommonAsteroidsAxisRotations::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_axis_rotations(&self) -> Rc<CommonAsteroidsAxisRotations> {
        self.rotations.clone()
    }
    pub fn set_cube_size(&self, cube_size: i32) {
        self.cube_size.set(cube_size);
        self.cube_arrangement.cube_size.set(cube_size);
    }
    pub fn set_system(&self, field_system: SystemId) {
        self.system.set(field_system);
    }
    pub fn set_zone(&self, field_zone: Option<Rc<dyn UniverseZone>>) {
        *self.zone.borrow_mut() = field_zone;
    }
    fn zone(&self) -> Option<Rc<dyn UniverseZone>> {
        self.zone.borrow().clone()
    }
    pub fn destruct(&self) {
        let cubes = self.cubes.borrow().values();
        for cube in cubes.iter() {
            cube.delete();
        }
        self.cubes.borrow_mut().clear();
        self.loot_zones.borrow_mut().clear();
        self.flush_changes();
        let exclusion_manager = self.exclusion_manager.borrow().clone();
        if let Some(exclusion_manager) = exclusion_manager {
            exclusion_manager.delete();
        }
        self.cube_arrangement.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn add_reference(&self) {
        self.reference_count
            .set(self.reference_count.get().wrapping_add(1));
    }
    pub fn release(&self) {
        self.reference_count
            .set(self.reference_count.get().wrapping_sub(1));
        let count = self.reference_count.get() as u32;
        if count == 0 {
            self.delete();
        }
    }
    pub fn load(&self, ini: &mut IniReader, size: i32) {
        self.set_cube_size(size);
        while ini.read_header() {
            if ini.is_header("Cube") {
                while ini.read_value() {
                    if ini.is_value("xaxis_rotation") {
                        for angle_index in 0..4 {
                            self.rotations.x.borrow_mut()[angle_index] = ini
                                .get_float(angle_index as u32)
                                * MathConstants::DEGREES_TO_RADIANS;
                        }
                    } else if ini.is_value("yaxis_rotation") {
                        for angle_index in 0..4 {
                            self.rotations.y.borrow_mut()[angle_index] = ini
                                .get_float(angle_index as u32)
                                * MathConstants::DEGREES_TO_RADIANS;
                        }
                    } else if ini.is_value("zaxis_rotation") {
                        for angle_index in 0..4 {
                            self.rotations.z.borrow_mut()[angle_index] = ini
                                .get_float(angle_index as u32)
                                * MathConstants::DEGREES_TO_RADIANS;
                        }
                    } else if ini.is_value("asteroid") {
                        let name = ini.get_string(0);
                        let Some(asteroid_archetype) = Archetype::get_asteroid(
                            Archetype::get_solar_id(IdString::new_name(Some(&name))),
                        ) else {
                            continue;
                        };
                        asteroid_archetype.load();
                        let client_object = asteroid_archetype
                            .archetype_root_base()
                            .client_object
                            .borrow()
                            .clone();
                        if let Some(client_object) = client_object {
                            client_object.load();
                        }

                        let asteroid = self.cube_arrangement.add_asteroid();
                        *asteroid.asteroid_archetype.borrow_mut() = Some(asteroid_archetype);

                        let mut x = ini.get_number(1) as f32;
                        let mut y = ini.get_number(2) as f32;
                        let mut z = ini.get_number(3) as f32;
                        x = x.clamp(-1.0, 1.0);
                        y = y.clamp(-1.0, 1.0);
                        z = z.clamp(-1.0, 1.0);
                        asteroid.position.set(Vector::new(x, y, z));
                        asteroid.position.set(
                            asteroid.position.get()
                                * (self.cube_arrangement.cube_size.get() as f64 * 0.5) as f32,
                        );

                        let rotation = if ini.is_empty(4) || ini.is_empty(5) || ini.is_empty(6) {
                            Log::error("invalid rotation specified for an asteroid");
                            Vector::new(0.0, 0.0, 0.0)
                        } else {
                            let rotation_z = ini.get_number(6) as f32;
                            let rotation_y = ini.get_number(5) as f32;
                            let rotation_x = ini.get_number(4) as f32;
                            Vector::new(rotation_x, rotation_y, rotation_z)
                        };
                        let mut orientation = Matrix3::identity();
                        orientation.x_rotate_left(rotation.x * MathConstants::DEGREES_TO_RADIANS);
                        orientation.y_rotate_left(rotation.y * MathConstants::DEGREES_TO_RADIANS);
                        orientation.z_rotate_left(rotation.z * MathConstants::DEGREES_TO_RADIANS);
                        asteroid.orientation.set(orientation);

                        asteroid.mine.set(false);
                        asteroid.instant_kill.set(false);
                        if !ini.is_empty(7) {
                            let kind = ini.get_string(7);
                            if kind == "mine" {
                                asteroid.mine.set(true);
                            } else if kind == "instant_kill" {
                                asteroid.instant_kill.set(true);
                            }
                        }
                    }
                }
            } else if ini.is_header("Exclusion Zones") {
                if self.exclusion_manager.borrow().is_none() {
                    *self.exclusion_manager.borrow_mut() =
                        Some(ExclusionAsteroidExclusionZoneManager::new());
                }
                let exclusion_manager = self
                    .exclusion_manager
                    .borrow()
                    .clone()
                    .expect("The field has no exclusion manager.");
                while ini.read_value() {
                    if ini.is_value("exclusion") {
                        let name = ini.value();
                        match Universe::get_zone_nickname(Some(&name)) {
                            None => Log::error(&format!(
                                "AsteroidField linked to missing Exclusion Zone ({}) in file named ({})",
                                name,
                                ini.file_name()
                            )),
                            Some(excluded) => {
                                exclusion_manager.push_back(&excluded, self.zone().as_ref())
                            }
                        }
                    } else if exclusion_manager.zones.borrow().is_empty() {
                        continue;
                    } else if ini.is_value("exclude_billboards") {
                        if FloatConversion::float_to_int(ini.get_float(0)) > 0 {
                            exclusion_manager.back().exclude_billboards.set(true);
                        }
                    } else if ini.is_value("billboard_count") {
                        let count = FloatConversion::float_to_int(ini.get_float(0));
                        if count > 0 {
                            exclusion_manager.back().billboard_count.set(count as f32);
                        }
                    } else if ini.is_value("exclude_dynamic_asteroids") {
                        if FloatConversion::float_to_int(ini.get_float(0)) > 0 {
                            let exclusion = exclusion_manager.back();
                            let shape = exclusion.zone.get_shape();
                            if shape == ZoneShape::Sphere || shape == ZoneShape::Ellipsoid {
                                exclusion.exclude_dynamic_asteroids.set(true);
                            }
                        }
                    } else if ini.is_value("empty_cube_frequency") {
                        let frequency = ini.get_float(0);
                        if frequency >= 0.0 {
                            exclusion_manager.back().empty_cube_frequency.set(frequency);
                        }
                    }
                }
            } else if ini.is_header("LootableZone") {
                let loot = CommonAsteroidsLootableZone::new();
                let mut dynamic = false;
                let mut loot_zone: Option<Rc<dyn UniverseZone>> = None;
                while ini.read_value() {
                    if ini.is_value("dynamic_loot_container") {
                        let mut container = loot.dynamic_loot_container.get();
                        container.id = NicknameId::create(Some(&ini.value()));
                        loot.dynamic_loot_container.set(container);
                        dynamic = true;
                    } else if ini.is_value("dynamic_loot_commodity") {
                        let mut commodity = loot.dynamic_loot_commodity.get();
                        commodity.id = NicknameId::create(Some(&ini.value()));
                        loot.dynamic_loot_commodity.set(commodity);
                        dynamic = true;
                    } else if ini.is_value("zone") {
                        loot_zone = Universe::get_writable_zone(Some(&ini.value()));
                    } else if ini.is_value("dynamic_loot_count") {
                        let mut min_count = FloatConversion::float_to_int(ini.get_float(0));
                        let mut max_count = FloatConversion::float_to_int(ini.get_float(1));
                        if min_count < 1 {
                            min_count = 1;
                        }
                        if max_count < 1 {
                            max_count = 1;
                        }
                        if max_count < min_count {
                            min_count = max_count;
                        }
                        loot.dynamic_loot_count_min.set(min_count);
                        loot.dynamic_loot_count_max.set(max_count);
                    } else if ini.is_value("dynamic_loot_difficulty") {
                        let mut difficulty = FloatConversion::float_to_int(ini.get_float(0));
                        difficulty = difficulty.clamp(1, 100);
                        loot.dynamic_loot_difficulty.set(difficulty);
                    }
                }
                if !dynamic {
                } else if let Some(loot_zone) = loot_zone {
                    loot_zone.set_lootable(Some(loot));
                    self.loot_zones.borrow_mut().push(loot_zone);
                } else if let Some(zone) = self.zone() {
                    zone.set_lootable(Some(loot));
                } else {
                    Log::error(&format!(
                        "loot zone information attached to asteroid field ({}) that has no zone",
                        ini.file_name()
                    ));
                }
            }
        }
    }
    pub fn update(&self, delta: f32) {
        let cubes = self.cubes.borrow().values();
        for cube in cubes.iter() {
            if cube.get_state() == CommonAsteroidsCubeState::Unvisited {
                cube.time.set(cube.time.get() + delta);
                cube.set_state(if cube.time.get() > CommonAsteroids::CUBE_EXPIRY_TIME {
                    CommonAsteroidsCubeState::Expired
                } else {
                    CommonAsteroidsCubeState::Alive
                });
            }
        }
    }
    pub fn get_changes(&self) -> Option<Rc<CommonAsteroidsAsteroidMarker>> {
        let changes = self.changes.borrow().clone();
        if changes.is_some() {
            return changes;
        }
        let mut last: Option<Rc<CommonAsteroidsAsteroidMarker>> = None;
        let cubes = self.cubes.borrow().values();
        for cube in cubes.iter() {
            let Some(list) = cube.get_changes() else {
                continue;
            };
            match last.clone() {
                None => {
                    *self.changes.borrow_mut() = Some(list.clone());
                    last = Some(list);
                }
                Some(mut tail) => {
                    loop {
                        let next = tail.next.borrow().clone();
                        match next {
                            Some(next) => tail = next,
                            None => break,
                        }
                    }
                    *tail.next.borrow_mut() = Some(list);
                    last = Some(tail);
                }
            }
        }
        self.changes.borrow().clone()
    }
    pub fn get_immersion(&self, position: Vector) -> f32 {
        match self.zone() {
            None => 1.0,
            Some(zone) => zone.get_immersion(position),
        }
    }
    pub fn near_field(&self, position: Vector) -> bool {
        let Some(zone) = self.zone() else {
            return true;
        };
        let range = (self.cube_size.get().wrapping_add(self.fill_distance.get())) as f32 * 1.74;
        let mut offset = position - zone.get_position();
        let radius = zone.get_radius() + range;
        let distance_squared = offset.magnitude_squared();
        if distance_squared > radius * radius {
            return false;
        }
        let distance = (distance_squared as f64).sqrt() as f32;
        let mut edge = 0.0;
        if distance > 0.0001 {
            offset *= (1.0 / distance as f64) as f32;
            edge = distance - zone.get_edge_distance(offset);
        }
        edge <= range
    }
    pub fn near_field_fraction(&self, position: Vector, range: f32) -> f32 {
        let Some(zone) = self.zone() else {
            return 1.0;
        };
        let limit = if range > 0.0 {
            range
        } else {
            (self.cube_size.get().wrapping_add(self.fill_distance.get())) as f32 * 1.2
        };
        let mut offset = position - zone.get_position();
        let radius = zone.get_radius() + limit;
        let distance_squared = offset.magnitude_squared();
        if distance_squared > radius * radius {
            return 0.0;
        }
        let distance = (distance_squared as f64).sqrt() as f32;
        let mut edge = 0.0;
        if distance > 0.0001 {
            offset *= (1.0 / distance as f64) as f32;
            edge = distance - zone.get_edge_distance(offset);
        }
        if edge <= limit {
            return 1.0 - edge / limit;
        }
        0.0
    }
    pub fn flush_changes(&self) {
        let mut expired = Self::with_expired(|cell| std::mem::take(&mut *cell.borrow_mut()));
        let entries = self.cubes.borrow().entries();
        for (id, cube) in entries.iter() {
            if cube.get_state() == CommonAsteroidsCubeState::Expired {
                expired.push(*id);
            } else {
                cube.set_state(CommonAsteroidsCubeState::Unvisited);
            }
        }
        for id in expired.iter() {
            let cube = self.cubes.borrow().get(*id).unwrap_or_else(|| {
                panic!("The given key '{}' was not present in the dictionary.", id)
            });
            cube.delete();
            self.cubes.borrow_mut().remove(*id);
        }
        expired.clear();
        Self::with_expired(|cell| *cell.borrow_mut() = expired);
        let changes = self.changes.borrow().clone();
        if let Some(changes) = changes {
            changes.delete();
        }
        *self.changes.borrow_mut() = None;
    }
    pub fn populate_asteroids(&self, position: Vector, direction: Vector) {
        let cube = self.closest_cube_position(position);
        let cube_size = self.cube_size.get();
        let max_distance_squared = ((cube_size as f64 * 0.99) * (cube_size as f64 * 0.99)) as f32;
        let step_x = if position.x > cube.x {
            cube_size
        } else {
            cube_size.wrapping_neg()
        };
        let step_y = if position.y > cube.y {
            cube_size
        } else {
            cube_size.wrapping_neg()
        };
        let step_z = if position.z > cube.z {
            cube_size
        } else {
            cube_size.wrapping_neg()
        };
        for along_z in 0..2 {
            for along_y in 0..2 {
                for along_x in 0..2 {
                    let mut center = cube;
                    if along_x != 0 {
                        center.x += step_x as f32;
                    }
                    if along_y != 0 {
                        center.y += step_y as f32;
                    }
                    if along_z != 0 {
                        center.z += step_z as f32;
                    }
                    self.populate_asteroids_internal(position, center, max_distance_squared);
                }
            }
        }
        let ahead = position + direction * cube_size as f32 * 1.25;
        self.populate_asteroids_internal(position, self.closest_cube_position(ahead), 1000000.0);
    }
    pub fn populate_asteroids_internal(
        &self,
        position: Vector,
        cube_position: Vector,
        max_distance_squared: f32,
    ) {
        let mut populate = true;
        let mut frequency = self.empty_frequency.get();
        let exclusion_manager = self.exclusion_manager.borrow().clone();
        if let Some(exclusion_manager) = exclusion_manager {
            let mut density = -1.0;
            populate = !exclusion_manager.is_excluded_density(
                cube_position,
                CommonAsteroids::ASTEROID_EXCLUSION_TEST,
                &mut density,
            );
            if populate && density >= 0.0 {
                frequency = density;
            }
        }

        let cube_id = CommonAsteroids::compute_cube_id(cube_position);
        if cube_id == 0 || !populate {
            return;
        }
        let found = self.cubes.borrow().get(cube_id);
        if let Some(found) = found {
            let state = found.get_state();
            if state != CommonAsteroidsCubeState::Created
                && state != CommonAsteroidsCubeState::Alive
                && (position - cube_position).magnitude_squared() < max_distance_squared
            {
                found.set_state(CommonAsteroidsCubeState::Alive);
                found.time.set(0.0);
            }
        } else if (position - cube_position).magnitude_squared() < max_distance_squared
            && self.get_immersion(cube_position) != 0.0
        {
            let cube = CommonAsteroidsAsteroidCube::new(Some(self.rc()));
            self.cubes.borrow_mut().add(cube_id, cube.clone());
            cube.set_state(CommonAsteroidsCubeState::Created);
            cube.set_system(self.system.get());
            cube.initialize(
                cube_position,
                cube_id,
                &self.cube_arrangement,
                &self.rotations,
                frequency,
            );
        }
    }
    pub fn get_lootable_zone(&self, position: Vector) -> Option<Rc<dyn UniverseZone>> {
        let loot_zones = self.loot_zones.borrow().clone();
        for loot_zone in loot_zones.iter() {
            if loot_zone.get_immersion(position) != 0.0 {
                return Some(loot_zone.clone());
            }
        }
        if let Some(zone) = self.zone()
            && zone.get_lootable().is_some()
        {
            return Some(zone);
        }
        None
    }
    pub fn closest_cube_position(&self, position: Vector) -> Vector {
        let x = CommonAsteroids::round_coordinate(position.x);
        let y = CommonAsteroids::round_coordinate(position.y);
        let z = CommonAsteroids::round_coordinate(position.z);
        let cube_size = self.cube_size.get();
        let half = FloatConversion::float_to_int((cube_size as f32 + 1.0) * 0.5);

        Vector::new(
            CommonAsteroids::closest_cube_coordinate(x, cube_size, half) as f32,
            CommonAsteroids::closest_cube_coordinate(y, cube_size, half) as f32,
            CommonAsteroids::closest_cube_coordinate(z, cube_size, half) as f32,
        )
    }
    pub fn find_cube(&self, cube_id: u32) -> Option<Rc<CommonAsteroidsAsteroidCube>> {
        self.cubes.borrow().get(cube_id)
    }
}

#[derive(Default)]
pub struct CommonAsteroidsAsteroidSystem {
    pub this: Weak<Self>,
    pub reference_count: Cell<i32>,
    pub system: Cell<SystemId>,
    pub fields: RefCell<Vec<Rc<CommonAsteroidsAsteroidField>>>,
    pub find_index: Cell<i32>,
}

impl CommonAsteroidsAsteroidSystem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            reference_count: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            fields: RefCell::new(Default::default()),
            find_index: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_system_id(&self, id: SystemId) {
        self.system.set(id);
    }
    pub fn destruct(&self) {
        self.system.set(SystemId::none());
        let fields = self.fields.borrow().clone();
        for field in fields.iter() {
            field.release();
        }
        self.fields.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn create_field(&self) -> Option<Rc<CommonAsteroidsAsteroidField>> {
        let field = CommonAsteroidsAsteroidField::new();
        self.fields.borrow_mut().push(field.clone());
        field.add_reference();
        field.set_system(self.system.get());
        Some(field)
    }
    pub fn update(&self, database: &Rc<dyn SpaceObjectDatabase>, delta: f32) {
        let fields = self.fields.borrow().clone();
        for field in fields.iter() {
            field.flush_changes();
        }

        let objects = SpaceObjectDatabaseIterator::new();
        *objects.list.borrow_mut() = None;
        *objects.node.borrow_mut() = None;
        objects.types.set(ObjectTypeSet::ships());
        while let Some(object) = database.traverse(&objects) {
            let mut in_lane = false;
            object.is_using_tradelane(&mut in_lane);
            if in_lane {
                continue;
            }
            let position = object.get_position();
            let direction = -object.get_orientation().get_k();
            let mut count = 0;
            for field in fields.iter() {
                if field.near_field(position) {
                    count += 1;
                    field.populate_asteroids(position, direction);
                    if count >= 2 {
                        break;
                    }
                }
            }
        }

        for field in fields.iter() {
            field.update(delta);
        }
    }
    pub fn add_reference(&self) {
        self.reference_count
            .set(self.reference_count.get().wrapping_add(1));
    }
    pub fn release(&self) -> i32 {
        self.reference_count
            .set(self.reference_count.get().wrapping_sub(1));
        self.reference_count.get()
    }
    pub fn find_first(&self) -> Option<Rc<CommonAsteroidsAsteroidField>> {
        self.find_index.set(0);
        self.fields.borrow().first().cloned()
    }
    pub fn find_next(&self) -> Option<Rc<CommonAsteroidsAsteroidField>> {
        let fields = self.fields.borrow();
        if self.find_index.get() >= fields.len() as i32 {
            return None;
        }
        self.find_index.set(self.find_index.get() + 1);
        if self.find_index.get() < fields.len() as i32 {
            Some(fields[self.find_index.get() as usize].clone())
        } else {
            None
        }
    }
}

#[derive(Default)]
pub struct CommonAsteroidsCubeRandom {
    pub this: Weak<Self>,
    pub seed: Cell<u32>,
}

impl CommonAsteroidsCubeRandom {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            seed: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_seed(&self, new_seed: u32) {
        self.seed.set(new_seed);
    }
    pub fn next(&self) -> i32 {
        self.seed
            .set(self.seed.get().wrapping_mul(214013).wrapping_add(2531011));
        ((self.seed.get() >> 16) & 0x7FFF) as i32
    }
}
