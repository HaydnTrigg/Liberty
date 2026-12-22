use crate::common::BaseId;
use crate::common::Geometry;
use crate::common::GeometryFrustum;
use crate::common::GeometrySphere;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::SpatialPartitionQueryResult;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::UniverseStarSystemConnection;
use crate::common::UniverseStarSystemSystemObject;
use crate::common::UniverseZone;
use crate::common::ZoneProperties;
use crate::server::ConnectionType;
use crate::server::space::ServerSpace;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct StarSystems;

impl StarSystems {
    const MAXIMUM_NICKNAME_LENGTH: i32 = 31;
    pub fn scan_objects(
        system: SystemId,
        objects: &mut [ObjectId],
        max_objects: u32,
        position: Vector,
        radius: f32,
        types: ObjectTypeSet,
        count: &mut u32,
    ) {
        *count = 0;
        let Some(star_system) = ServerSpace::find_star_system(system) else {
            return;
        };
        *count = star_system.find_objects(objects, max_objects, position, radius, types);
    }
    pub fn enumerate_zones(system: SystemId, enumerator: &Rc<dyn StarSystemsZoneEnumerator>) {
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };

        let mut file = String::new();
        Universe::get_filename(&mut file, &universe_system.get_file());
        let mut ini = IniReader::new();
        if !ini.open(&file) {
            return;
        }

        for zone in universe_system.get_zones() {
            ini.set_position(zone.state);
            enumerator.zone(zone.zone.get_id(), &mut ini);
        }
    }
    pub fn enumerate_connections(
        system: SystemId,
        enumerator: &Rc<StarSystemsConnectionEnumerator>,
        r#type: ConnectionType,
    ) -> bool {
        let Some(universe_system) = Universe::get_system(system) else {
            return false;
        };

        let count = universe_system.get_connection_count();
        for connection_index in 0..count {
            let connection = UniverseStarSystemConnection::new();
            universe_system.get_connection(connection_index, &connection);
            if r#type != ConnectionType::Any
                && (r#type > ConnectionType::JumpHole || connection.r#type.get() as i32 != r#type.0)
            {
                continue;
            }
            if enumerator.count.get() >= enumerator.gates.borrow().len() as u32 {
                break;
            }

            let index = enumerator.count.get() as usize;
            enumerator.destination_systems.borrow_mut()[index] =
                connection.destination_system.get();
            enumerator.gates.borrow_mut()[index] = connection.gate.get();
            enumerator.position.borrow_mut()[index] = connection.position.get();
            enumerator.count.set(enumerator.count.get() + 1);
        }
        true
    }
    pub fn enumerate_objects(
        system: SystemId,
        enumerator: &Rc<dyn StarSystemsSystemObjectEnumerator>,
    ) -> bool {
        let Some(universe_system) = Universe::get_system(system) else {
            return false;
        };

        let count = universe_system.get_object_count() as i32;
        for object_index in 0..count {
            let system_object = UniverseStarSystemSystemObject::new();
            universe_system.get_object(object_index, &system_object);

            let enumerated = StarSystemsSystemObject::new();
            let nickname = system_object.nickname.borrow().clone();
            let units: Vec<u16> = nickname.encode_utf16().collect();
            *enumerated.nickname.borrow_mut() =
                if units.len() > Self::MAXIMUM_NICKNAME_LENGTH as usize {
                    String::from_utf16_lossy(&units[..Self::MAXIMUM_NICKNAME_LENGTH as usize])
                } else {
                    nickname
                };
            enumerated.position.set(system_object.position.get());
            enumerated.dock_with.set(system_object.dock_with.get());
            if !enumerator.invoke(&enumerated) {
                break;
            }
        }
        true
    }
    pub fn in_zones(
        system: SystemId,
        position: Vector,
        radius: f32,
        zones: &mut [u32],
        max_zones: u32,
        count: &mut u32,
    ) {
        *count = 0;
        if radius < 0.0 {
            return;
        }

        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };

        let sphere = GeometrySphere::new_sphere_center_sphere_radius(position, radius);
        let found: Rc<SpatialPartitionQueryResult<dyn UniverseZone>> =
            SpatialPartitionQueryResult::new();
        universe_system.get_zone_tree().query(sphere, &found);
        let mut zone_index = 0;
        while zone_index < found.count.get() && *count < max_zones {
            let zone = found.require(zone_index);
            if !Geometry::sphere_cull(sphere, Some(&zone)) {
                zones[*count as usize] = zone.get_id();
                *count += 1;
            }
            zone_index += 1;
        }
    }
    pub fn in_zones_frustum(
        system: SystemId,
        frustum: &Rc<GeometryFrustum>,
        zones: &mut [u32],
        max_zones: u32,
        count: &mut u32,
    ) {
        *count = 0;
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };

        let found: Rc<SpatialPartitionQueryResult<dyn UniverseZone>> =
            SpatialPartitionQueryResult::new();
        universe_system
            .get_zone_tree()
            .query_frustum(frustum, &found);
        let mut zone_index = 0;
        while zone_index < found.count.get() && *count < max_zones {
            let zone = found.require(zone_index);
            if !Geometry::frustum_cull(frustum, Some(&zone)) {
                zones[*count as usize] = zone.get_id();
                *count += 1;
            }
            zone_index += 1;
        }
    }
    pub fn get_nested_properties(
        system: SystemId,
        position: Vector,
        properties: &mut ZoneProperties,
    ) {
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };
        *properties = universe_system.get_nested_properties(
            GeometrySphere::new_sphere_center_sphere_radius(position, 0.0),
        );
    }
    pub fn get_name(system: SystemId, name: &mut StringId) {
        *name = StringId::None;
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };
        *name = universe_system.get_name();
    }
}

#[derive(Default)]
pub struct StarSystemsSystemObject {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub position: Cell<Vector>,
    pub dock_with: Cell<BaseId>,
}

impl StarSystemsSystemObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            position: Cell::new(Default::default()),
            dock_with: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct StarSystemsSystemObjectEnumeratorBase;

impl StarSystemsSystemObjectEnumeratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait StarSystemsSystemObjectEnumerator: Any {
    fn star_systems_system_object_enumerator_base(&self) -> &StarSystemsSystemObjectEnumeratorBase;
    fn star_systems_system_object_enumerator_rc(&self)
    -> Rc<dyn StarSystemsSystemObjectEnumerator>;
    fn invoke(&self, object: &Rc<StarSystemsSystemObject>) -> bool;
}

#[derive(Default)]
pub struct StarSystemsZoneEnumeratorBase;

impl StarSystemsZoneEnumeratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait StarSystemsZoneEnumerator: Any {
    fn star_systems_zone_enumerator_base(&self) -> &StarSystemsZoneEnumeratorBase;
    fn star_systems_zone_enumerator_rc(&self) -> Rc<dyn StarSystemsZoneEnumerator>;
    fn zone(&self, id: u32, ini: &mut IniReader);
}

#[derive(Default)]
pub struct StarSystemsConnectionEnumerator {
    pub this: Weak<Self>,
    pub destination_systems: RefCell<Vec<SystemId>>,
    pub gates: RefCell<Vec<ObjectId>>,
    pub position: RefCell<Vec<Vector>>,
    pub count: Cell<u32>,
}

impl StarSystemsConnectionEnumerator {
    pub const CAPACITY: i32 = 10;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            destination_systems: RefCell::new(vec![SystemId::default(); Self::CAPACITY as usize]),
            gates: RefCell::new(vec![ObjectId::default(); Self::CAPACITY as usize]),
            position: RefCell::new(vec![Vector::default(); Self::CAPACITY as usize]),
            count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
