use crate::common::ObjectId;
use crate::server::space::SpaceObjects;
use glam::{Affine3, Mat3, Vec3};

pub struct SpaceGeometry;

impl SpaceGeometry {
    pub fn get_distance_squared(first_object: ObjectId, second_object: ObjectId) -> f32 {
        let mut first_position = Vec3::default();
        let mut second_position = Vec3::default();
        let mut orientation = Mat3::default();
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
        (first_position - second_position).length_squared()
    }
    pub fn get_distance_squared_object_position(object: ObjectId, position: Vec3) -> f32 {
        let mut location = Vec3::default();
        let mut orientation = Mat3::default();
        if !SpaceObjects::get_location_orientation(object, &mut location, &mut orientation) {
            return -1.0;
        }
        (location - position).length_squared()
    }
    pub fn get_random_placement(
        origin: Affine3,
        angle: f32,
        distance: f32,
        placement: &mut Affine3,
    ) {
        let offset = Vec3::new(
            ((angle as f64).cos() * distance as f64) as f32,
            0.0,
            (-((angle as f64).sin() * distance as f64)) as f32,
        );
        placement.translation = origin.transform_point3(offset);
        let mut forward = placement.translation - origin.translation;
        forward = forward.normalize();
        let mut right = Vec3::cross(Vec3::new(0.0, 1.0, 0.0), forward);
        right = right.normalize();
        let upward = -Vec3::cross(right, forward);
        placement.matrix3 = Mat3::from_cols(
            Vec3::new(right.x, right.y, right.z),
            Vec3::new(upward.x, upward.y, upward.z),
            Vec3::new(forward.x, forward.y, forward.z),
        );
    }
}
