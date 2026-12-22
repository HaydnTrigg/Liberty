use crate::common::IdString;
use crate::common::UniverseZone;
use crate::common::ZoneShape;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use liberty_platform::ListSort;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct Exclusion;

impl Exclusion {
    pub fn nearer(
        zone: &Rc<ExclusionAsteroidExclusionZone>,
        other: &Rc<ExclusionAsteroidExclusionZone>,
    ) -> bool {
        zone.distance.get() < other.distance.get()
    }
    pub fn nearer_zone_other(
        zone: &Rc<ExclusionNebulaExclusionZone>,
        other: &Rc<ExclusionNebulaExclusionZone>,
    ) -> bool {
        zone.distance.get() < other.distance.get()
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ExclusionExcludeObjectType {
    #[default]
    ClientAsteroids = 0,
    Asteroids = 1,
    Billboards = 2,
    DynamicAsteroids = 3,
    Nebula = 4,
}

pub struct ExclusionAsteroidExclusionZone {
    pub this: Weak<Self>,
    pub zone: Rc<dyn UniverseZone>,
    pub distance: Cell<f32>,
    pub exclude_billboards: Cell<bool>,
    pub exclude_dynamic_asteroids: Cell<bool>,
    pub empty_cube_frequency: Cell<f32>,
    pub billboard_count: Cell<f32>,
}

impl ExclusionAsteroidExclusionZone {
    pub fn new(zone: Rc<dyn UniverseZone>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            zone,
            distance: Cell::new(10000000.0),
            exclude_billboards: Cell::new(false),
            exclude_dynamic_asteroids: Cell::new(false),
            empty_cube_frequency: Cell::new(-1.0),
            billboard_count: Cell::new(-1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn update_distance(&self, position: Vector) {
        let mut offset = position - self.zone.get_position();
        let length;
        let edge;
        match self.zone.get_shape() {
            ZoneShape::Sphere => {
                length = offset.magnitude();
                edge = self.zone.get_radius();
            }
            ZoneShape::Ellipsoid => {
                length = offset.magnitude();
                offset /= length;
                edge = self.zone.get_edge_distance(offset);
            }
            _ => {
                self.distance.set(0.0);
                return;
            }
        }

        self.distance.set(length - edge);
        if self.distance.get() < 0.0 {
            self.distance.set(0.0);
        } else {
            self.distance.set(self.distance.get() * self.distance.get());
        }
    }
}

#[derive(Default)]
pub struct ExclusionExclusionZoneManagerBase;

impl ExclusionExclusionZoneManagerBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ExclusionExclusionZoneManager: Any {
    fn exclusion_exclusion_zone_manager_base(&self) -> &ExclusionExclusionZoneManagerBase;
    fn exclusion_exclusion_zone_manager_rc(&self) -> Rc<dyn ExclusionExclusionZoneManager>;
    fn push_back(&self, zone: &Rc<dyn UniverseZone>, field_zone: Option<&Rc<dyn UniverseZone>>);
    fn is_excluded_density(
        &self,
        position: Vector,
        r#type: ExclusionExcludeObjectType,
        density: &mut f32,
    ) -> bool;
    fn is_excluded(&self, position: Vector, r#type: ExclusionExcludeObjectType) -> bool {
        let mut density = 0.0;
        self.is_excluded_density(position, r#type, &mut density)
    }
    fn sort(&self, viewpoint: Vector);
}

#[derive(Default)]
pub struct ExclusionAsteroidExclusionZoneManager {
    pub this: Weak<Self>,
    pub base: ExclusionExclusionZoneManagerBase,
    pub zones: RefCell<Vec<Rc<ExclusionAsteroidExclusionZone>>>,
    pub max_client_asteroid_distance_squared: Cell<f32>,
    pub max_dynamic_asteroid_distance_squared: Cell<f32>,
}

impl ExclusionAsteroidExclusionZoneManager {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ExclusionExclusionZoneManagerBase::new(),
            zones: RefCell::new(Vec::new()),
            max_client_asteroid_distance_squared: Cell::new(4000000.0),
            max_dynamic_asteroid_distance_squared: Cell::new(250000.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_max_client_asteroid_exclusion_distance(&self, distance: f32) {
        self.max_client_asteroid_distance_squared
            .set(distance * distance);
    }
    pub fn set_max_dynamic_asteroid_exclusion_distance(&self, distance: f32) {
        self.max_dynamic_asteroid_distance_squared
            .set(distance * distance);
    }
    pub fn destruct(&self) {
        let zones = self.zones.borrow().clone();
        for zone in zones.iter() {
            zone.delete();
        }
        self.zones.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn back(&self) -> Rc<ExclusionAsteroidExclusionZone> {
        self.zones
            .borrow()
            .last()
            .expect("The manager has no zones.")
            .clone()
    }
    fn zone_list(&self) -> Vec<Rc<ExclusionAsteroidExclusionZone>> {
        self.zones.borrow().clone()
    }
    fn is_client_asteroid_excluded(&self, position: Vector, density: &mut f32) -> bool {
        *density = -1.0;

        let zones = self.zone_list();
        let mut excluded = false;
        let mut index = 0;
        while !excluded && index < zones.len() {
            let zone = &zones[index];
            if zone.distance.get() > self.max_client_asteroid_distance_squared.get() {
                break;
            }
            excluded = zone.zone.get_immersion(position) != 0.0;
            if excluded && zone.empty_cube_frequency.get() >= 0.0 {
                *density = zone.empty_cube_frequency.get();
                excluded = false;
            }
            index += 1;
        }
        excluded
    }
    fn is_common_asteroid_excluded(&self, position: Vector, density: &mut f32) -> bool {
        *density = -1.0;

        for zone in self.zone_list().iter() {
            if zone.zone.get_immersion(position) != 0.0 {
                if zone.empty_cube_frequency.get() < 0.0 {
                    return true;
                }
                *density = zone.empty_cube_frequency.get();
            }
        }
        false
    }
    fn is_billboard_excluded(&self, position: Vector, count: &mut f32) -> bool {
        let mut found = false;

        for zone in self.zone_list().iter() {
            if zone.exclude_billboards.get() {
                if zone.zone.get_immersion(position) != 0.0 {
                    return true;
                }
            } else {
                let billboards = zone.billboard_count.get();
                if !found && billboards > 0.0 && zone.zone.get_immersion(position) != 0.0 {
                    found = true;
                    *count = billboards;
                }
            }
        }
        false
    }
    fn is_dynamic_asteroid_excluded(&self, position: Vector) -> bool {
        let zones = self.zone_list();
        let mut excluded = false;

        let mut index = 0;
        while !excluded && index < zones.len() {
            let zone = &zones[index];
            if zone.distance.get() > self.max_dynamic_asteroid_distance_squared.get() {
                break;
            }
            if zone.exclude_dynamic_asteroids.get() {
                excluded = zone.zone.get_immersion(position) != 0.0;
            }
            index += 1;
        }
        excluded
    }
    pub fn get_max_billboard_count(&self) -> i32 {
        let mut largest_count = -1;

        for zone in self.zones.borrow().iter() {
            let count = FloatConversion::float_to_int(zone.billboard_count.get());
            if count as f32 > 0.0 && count > largest_count {
                largest_count = count;
            }
        }
        largest_count
    }
    pub fn normalize_billboard_density(&self, total: i32) {
        let scale = 1.0 / total as f32;

        for zone in self.zones.borrow().iter() {
            let count = FloatConversion::float_to_int(zone.billboard_count.get());
            if count as f32 > 0.0 {
                zone.billboard_count.set(count as f32 * scale);
            }
        }
    }
}

impl ExclusionExclusionZoneManager for ExclusionAsteroidExclusionZoneManager {
    fn exclusion_exclusion_zone_manager_base(&self) -> &ExclusionExclusionZoneManagerBase {
        &self.base
    }
    fn exclusion_exclusion_zone_manager_rc(&self) -> Rc<dyn ExclusionExclusionZoneManager> {
        self.rc()
    }
    fn push_back(&self, zone: &Rc<dyn UniverseZone>, _field_zone: Option<&Rc<dyn UniverseZone>>) {
        self.zones
            .borrow_mut()
            .push(ExclusionAsteroidExclusionZone::new(zone.clone()));
    }
    fn is_excluded_density(
        &self,
        position: Vector,
        r#type: ExclusionExcludeObjectType,
        density: &mut f32,
    ) -> bool {
        match r#type {
            ExclusionExcludeObjectType::ClientAsteroids => {
                self.is_client_asteroid_excluded(position, density)
            }
            ExclusionExcludeObjectType::Asteroids => {
                self.is_common_asteroid_excluded(position, density)
            }
            ExclusionExcludeObjectType::Billboards => self.is_billboard_excluded(position, density),
            ExclusionExcludeObjectType::DynamicAsteroids => {
                self.is_dynamic_asteroid_excluded(position)
            }
            _ => false,
        }
    }
    fn sort(&self, viewpoint: Vector) {
        for zone in self.zone_list().iter() {
            zone.update_distance(viewpoint);
        }
        ListSort::sort_as_visual_cpp(&mut self.zones.borrow_mut(), Exclusion::nearer);
    }
}

pub struct ExclusionNebulaExclusionZone {
    pub this: Weak<Self>,
    pub zone: Rc<dyn UniverseZone>,
    pub distance: Cell<f32>,
    pub fog_far: Cell<f32>,
    pub zone_shell_name: Cell<IdString>,
}

impl ExclusionNebulaExclusionZone {
    pub fn new(zone: Rc<dyn UniverseZone>) -> Rc<Self> {
        let mut zone_shell_name = IdString::new();
        zone_shell_name.clear();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            zone,
            distance: Cell::new(10000000.0),
            fog_far: Cell::new(-1.0),
            zone_shell_name: Cell::new(zone_shell_name),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn update_distance(&self, position: Vector) {
        self.distance
            .set((position - self.zone.get_position()).magnitude() - self.zone.get_radius());
        if self.distance.get() < 0.0 {
            self.distance.set(0.0);
        } else {
            self.distance.set(self.distance.get() * self.distance.get());
        }
    }
    pub fn check_inside(&self, nebula_zone: &Rc<dyn UniverseZone>) -> bool {
        if self.zone.get_shape() != ZoneShape::Sphere {
            Log::error(&format!(
                "DATA ERROR: nebula exclusion zones may only be SPHERE shaped\n {} is not a sphere zone",
                self.zone.get_id()
            ));
        }

        let immersion = nebula_zone.get_immersion(self.zone.get_position());
        if immersion.partial_cmp(&1.0).is_none_or(Ordering::is_lt) {
            Log::error(&format!(
                "DATA ERROR: nebula exclusion zone ({}) is not fully inside nebula zone ({})",
                self.zone.get_id(),
                nebula_zone.get_id()
            ));
        }
        immersion > 0.0
    }
    pub fn set_zone_shell_name(&self, name: Option<&str>) {
        self.zone_shell_name.set(IdString::new_name(name));
    }
}

#[derive(Default)]
pub struct ExclusionNebulaExclusionZoneManager {
    pub this: Weak<Self>,
    pub base: ExclusionExclusionZoneManagerBase,
    pub zones: RefCell<Vec<Rc<ExclusionNebulaExclusionZone>>>,
}

impl ExclusionNebulaExclusionZoneManager {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ExclusionExclusionZoneManagerBase::new(),
            zones: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let zones = self.zones.borrow().clone();
        for zone in zones.iter() {
            zone.delete();
        }
        self.zones.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn back(&self) -> Rc<ExclusionNebulaExclusionZone> {
        self.zones
            .borrow()
            .last()
            .expect("The manager has no zones.")
            .clone()
    }
    pub fn is_in_exclusion_zone(
        &self,
        position: Vector,
        found: &mut Option<Rc<ExclusionNebulaExclusionZone>>,
        immersion: &mut f32,
        check_distance: bool,
    ) -> bool {
        *found = None;
        *immersion = 0.0;
        let zones = self.zones.borrow().clone();
        for zone in zones.iter() {
            if check_distance && zone.distance.get() > 10.0 {
                break;
            }

            let value = zone.zone.get_immersion(position);
            if value > 1e-5 {
                *found = Some(zone.clone());
                *immersion = value;
                return true;
            }
        }
        false
    }
}

impl ExclusionExclusionZoneManager for ExclusionNebulaExclusionZoneManager {
    fn exclusion_exclusion_zone_manager_base(&self) -> &ExclusionExclusionZoneManagerBase {
        &self.base
    }
    fn exclusion_exclusion_zone_manager_rc(&self) -> Rc<dyn ExclusionExclusionZoneManager> {
        self.rc()
    }
    fn push_back(&self, zone: &Rc<dyn UniverseZone>, field_zone: Option<&Rc<dyn UniverseZone>>) {
        self.zones
            .borrow_mut()
            .push(ExclusionNebulaExclusionZone::new(zone.clone()));

        let inside = self
            .back()
            .check_inside(field_zone.expect("The nebula exclusion zone has no nebula zone."));
        if zone.get_edge_fraction() <= 0.0 {
            Log::error(&format!(
                "DATA ERROR: edge fraction must be added to exclusion zone {} inorder for transitions to work",
                zone.get_id()
            ));
        }
        if !inside {
            Log::error(&format!(
                "DATA ERROR: exclusion zone {} not inside nebula",
                zone.get_id()
            ));
        }
    }
    fn is_excluded_density(
        &self,
        position: Vector,
        r#type: ExclusionExcludeObjectType,
        _density: &mut f32,
    ) -> bool {
        if r#type != ExclusionExcludeObjectType::Nebula {
            return false;
        }

        let zones = self.zones.borrow().clone();
        for zone in zones.iter() {
            if zone.zone.get_immersion(position) != 0.0 {
                return true;
            }
        }
        false
    }
    fn sort(&self, viewpoint: Vector) {
        let zones = self.zones.borrow().clone();
        for zone in zones.iter() {
            zone.update_distance(viewpoint);
        }
        ListSort::sort_as_visual_cpp(&mut self.zones.borrow_mut(), Exclusion::nearer_zone_other);
    }
}
