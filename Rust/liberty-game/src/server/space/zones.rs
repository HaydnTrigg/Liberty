use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::Universe;
use crate::common::WeightedVector;
use crate::common::ZoneProperties;
use crate::common::ZoneShape;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;

pub struct Zones;

impl Zones {
    pub fn get_system(zone: u32) -> SystemId {
        match Universe::get_zone(zone) {
            Some(found) => found.get_system(),
            None => SystemId::none(),
        }
    }
    pub fn get_population(
        zone: u32,
        population: &mut Option<Rc<WeightedVector<ReputationGroupId>>>,
    ) {
        let Some(found) = Universe::get_zone(zone) else {
            *population = None;
            return;
        };
        *population = found.get_population();
    }
    pub fn get_position(zone: u32) -> Vector {
        match Universe::get_zone(zone) {
            Some(found) => found.get_position(),
            None => Vector::new(0.0, 0.0, 0.0),
        }
    }
    pub fn get_orientation(zone: u32, orientation: &mut Matrix3) {
        let Some(found) = Universe::get_zone(zone) else {
            return;
        };
        *orientation = found.get_orientation();
    }
    pub fn get_radius(zone: u32) -> f32 {
        match Universe::get_zone(zone) {
            Some(found) => found.get_radius(),
            None => 0.0,
        }
    }
    pub fn get_size(zone: u32, size: &mut Vector) {
        let Some(found) = Universe::get_zone(zone) else {
            return;
        };
        *size = found.get_size();
    }
    pub fn get_shape(zone: u32, shape: &mut ZoneShape) {
        let Some(found) = Universe::get_zone(zone) else {
            *shape = ZoneShape::None;
            return;
        };
        *shape = found.get_shape();
    }
    pub fn classify_point(zone: u32, position: Vector) -> f32 {
        match Universe::get_zone(zone) {
            Some(found) => found.classify_point(position),
            None => 1.0,
        }
    }
    pub fn get_distance(zone: u32, position: Vector) -> f32 {
        match Universe::get_zone(zone) {
            Some(found) => found.get_distance(position),
            None => 0.0,
        }
    }
    pub fn get_properties(zone: u32, properties: &mut ZoneProperties) {
        let Some(found) = Universe::get_zone(zone) else {
            return;
        };
        *properties = found.get_properties();
    }
    pub fn get_name(zone: u32, name: &mut StringId) -> bool {
        let Some(found) = Universe::get_zone(zone) else {
            return false;
        };
        *name = found.get_name();
        true
    }
}
