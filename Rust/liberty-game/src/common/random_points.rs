use crate::GameRandom;
use glam::{Mat3, Quat, Vec3};
use std::f32::consts::TAU;

pub struct RandomPoints;

impl RandomPoints {
    pub fn on_unit_sphere() -> Vec3 {
        let height_fraction = GameRandom::next_single();
        let turn_fraction = GameRandom::next_single();
        let cos_phi = (height_fraction * 2.0 - 1.0).clamp(-1.0, 1.0);
        let sin_phi = (1.0 - cos_phi * cos_phi).sqrt();
        let (sin_theta, cos_theta) = (turn_fraction * TAU).sin_cos();

        Vec3::new(sin_theta * sin_phi, cos_phi, cos_theta * sin_phi)
    }
    pub fn inside_sphere(radius: f32) -> Vec3 {
        let center_distance = GameRandom::next_single().cbrt() * radius;
        let cos_phi = GameRandom::next_single() * 2.0 - 1.0;
        let axis_distance = (1.0 - cos_phi * cos_phi).max(0.0).sqrt() * center_distance;
        let (sin_theta, cos_theta) = (GameRandom::next_single() * TAU).sin_cos();

        Vec3::new(
            sin_theta * axis_distance,
            cos_phi * center_distance,
            cos_theta * axis_distance,
        )
    }
    pub fn inside_cylinder(radius: f32, height: f32) -> Vec3 {
        let axis_distance = GameRandom::next_single().sqrt() * radius;
        let height_fraction = GameRandom::next_single();
        let (sin_theta, cos_theta) = (GameRandom::next_single() * TAU).sin_cos();

        Vec3::new(
            sin_theta * axis_distance,
            height * (height_fraction * 2.0 - 1.0),
            cos_theta * axis_distance,
        )
    }
    pub fn inside_ring(outer_radius: f32, inner_radius: f32, height: f32) -> Vec3 {
        let axis_distance =
            inner_radius + (outer_radius - inner_radius) * GameRandom::next_single().sqrt();
        let height_fraction = GameRandom::next_single();
        let (sin_theta, cos_theta) = (GameRandom::next_single() * TAU).sin_cos();

        Vec3::new(
            sin_theta * axis_distance,
            height * (height_fraction * 2.0 - 1.0),
            cos_theta * axis_distance,
        )
    }
    pub fn in_cone(direction: Vec3, min_angle: f32, max_angle: f32) -> Vec3 {
        let elevation = GameRandom::next_single() * (max_angle - min_angle) + min_angle;
        let (sin_elevation, cos_elevation) = elevation.sin_cos();
        let spin = Mat3::from_rotation_z(GameRandom::next_single() * TAU);
        let point = spin * Vec3::new(sin_elevation, 0.0, cos_elevation);

        let cos_angle = direction.z;
        if cos_angle < 0.998 {
            let turn =
                Quat::from_axis_angle(direction.cross(Vec3::Z).normalize(), cos_angle.acos());
            return turn.inverse() * point;
        }
        point
    }
    pub fn random_up_to(scale: f64) -> f64 {
        GameRandom::next_single() as f64 * scale
    }
    pub fn vector_of_length(length: f32) -> Vec3 {
        Vec3::new(
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
        )
        .normalize()
            * length
    }
}
