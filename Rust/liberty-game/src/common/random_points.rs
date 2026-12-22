use crate::GameRandom;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;

pub struct RandomPoints;

impl RandomPoints {
    pub fn on_unit_sphere() -> Vector {
        let height_fraction = GameRandom::next_single();
        let turn_fraction = GameRandom::next_single();
        let mut cos_phi = (height_fraction as f64 * 2.0 - 1.0) as f32;
        cos_phi = cos_phi.clamp(-1.0, 1.0);

        let phi = (cos_phi as f64).acos() as f32;
        let theta = turn_fraction * MathConstants::TWO_PI;

        Vector::new(
            ((theta as f64).sin() * (phi as f64).sin()) as f32,
            (phi as f64).cos() as f32,
            ((theta as f64).cos() * (phi as f64).sin()) as f32,
        )
    }
    pub fn inside_sphere(radius: f32) -> Vector {
        let center_distance =
            ((GameRandom::next_single() as f64).powf(1.0 / 3.0) * radius as f64) as f32;
        let cos_phi = (Self::random_up_to(2.0) - 1.0) as f32;
        let axis_distance = ((cos_phi as f64).acos().sin() * center_distance as f64) as f32;
        let theta = Self::random_up_to(MathConstants::TWO_PI as f64) as f32;

        Vector::new(
            ((theta as f64).sin() * axis_distance as f64) as f32,
            cos_phi * center_distance,
            ((theta as f64).cos() * axis_distance as f64) as f32,
        )
    }
    pub fn inside_cylinder(radius: f32, height: f32) -> Vector {
        let axis_distance = ((GameRandom::next_single() as f64).sqrt() * radius as f64) as f32;
        let bottom = -height;
        let height_fraction = GameRandom::next_single() as f64;
        let theta = Self::random_up_to(MathConstants::TWO_PI as f64) as f32;

        Vector::new(
            ((theta as f64).sin() * axis_distance as f64) as f32,
            (bottom as f64 + (height - bottom) as f64 * height_fraction) as f32,
            ((theta as f64).cos() * axis_distance as f64) as f32,
        )
    }
    pub fn inside_ring(outer_radius: f32, inner_radius: f32, height: f32) -> Vector {
        let axis_distance = (inner_radius as f64
            + (outer_radius - inner_radius) as f64 * (GameRandom::next_single() as f64).sqrt())
            as f32;
        let bottom = -height;
        let height_fraction = GameRandom::next_single() as f64;
        let theta = Self::random_up_to(MathConstants::TWO_PI as f64) as f32;

        Vector::new(
            ((theta as f64).sin() * axis_distance as f64) as f32,
            (bottom as f64 + (height - bottom) as f64 * height_fraction) as f32,
            ((theta as f64).cos() * axis_distance as f64) as f32,
        )
    }
    pub fn in_cone(direction: Vector, min_angle: f32, max_angle: f32) -> Vector {
        let elevation =
            (Self::random_up_to((max_angle - min_angle) as f64) + min_angle as f64) as f32;
        let mut point = Vector::new(
            (elevation as f64).sin() as f32,
            0.0,
            (elevation as f64).cos() as f32,
        );

        let spin_fraction = GameRandom::next_single() as f64;
        let mut spin = Matrix3::default();
        spin.set_z_rotation((spin_fraction * MathConstants::TWO_PI as f64) as f32);
        point = spin * point;

        let z_axis = Vector::new(0.0, 0.0, 1.0);
        let cos_angle = Vector::dot(direction, z_axis);
        if (cos_angle as f64) < 0.998 {
            let turn = Quaternion::from_axis_angle(
                Vector::cross(direction, z_axis),
                (cos_angle as f64).acos() as f32,
            );
            return Matrix3::transpose_multiply(Matrix3::from_quaternion(turn), point);
        }
        point
    }
    pub fn random_up_to(scale: f64) -> f64 {
        GameRandom::next_single() as f64 * scale
    }
    pub fn vector_of_length(length: f32) -> Vector {
        let mut direction = Vector::new(
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
            GameRandom::next_single_minimum_limit(-1.0, 1.0),
        );
        direction *= length / direction.magnitude();
        direction
    }
}
