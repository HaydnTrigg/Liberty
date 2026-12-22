use crate::common::ObjectId;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;

pub struct SpaceGeometry;

impl SpaceGeometry {
    pub fn get_distance_squared(first_object: ObjectId, second_object: ObjectId) -> f32 {
        let mut first_position = Vector::default();
        let mut second_position = Vector::default();
        let mut orientation = Matrix3::default();
        if !SpaceObjects::get_location_orientation(
            first_object,
            &mut first_position,
            &mut orientation,
        ) {
            return -1.0;
        }
        if !SpaceObjects::get_location_orientation(
            second_object,
            &mut second_position,
            &mut orientation,
        ) {
            return -1.0;
        }
        (first_position - second_position).magnitude_squared()
    }
    pub fn get_distance_squared_object_position(object: ObjectId, position: Vector) -> f32 {
        let mut location = Vector::default();
        let mut orientation = Matrix3::default();
        if !SpaceObjects::get_location_orientation(object, &mut location, &mut orientation) {
            return -1.0;
        }
        (location - position).magnitude_squared()
    }
    pub fn get_random_placement(
        origin: Transform,
        angle: f32,
        distance: f32,
        placement: &mut Transform,
    ) {
        let offset = Vector::new(
            ((angle as f64).cos() * distance as f64) as f32,
            0.0,
            (-((angle as f64).sin() * distance as f64)) as f32,
        );
        placement.translation = origin.rotate_translate(offset);
        let mut forward = placement.translation - origin.translation;
        forward.normalize();
        let mut right = Vector::cross(Vector::new(0.0, 1.0, 0.0), forward);
        right.normalize();
        let upward = -Vector::cross(right, forward);
        placement.orientation = Matrix3::new(
            [right.x, upward.x, forward.x],
            [right.y, upward.y, forward.y],
            [right.z, upward.z, forward.z],
        );
    }
}
