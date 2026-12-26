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
        first_position.distance_squared(second_position)
    }
    pub fn get_distance_squared_object_position(object: ObjectId, position: Vec3) -> f32 {
        let mut location = Vec3::default();
        let mut orientation = Mat3::default();
        if !SpaceObjects::get_location_orientation(object, &mut location, &mut orientation) {
            return -1.0;
        }
        location.distance_squared(position)
    }
    pub fn get_random_placement(
        origin: Affine3,
        angle: f32,
        distance: f32,
        placement: &mut Affine3,
    ) {
        let (sine, cosine) = angle.sin_cos();
        let offset = Vec3::new(cosine * distance, 0.0, -sine * distance);
        placement.translation = origin.transform_point3(offset);
        let forward = (placement.translation - origin.translation).normalize();
        let right = Vec3::Y.cross(forward).normalize();
        let upward = -right.cross(forward);
        placement.matrix3 = Mat3::from_cols(right, upward, forward);
    }
}
