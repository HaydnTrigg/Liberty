use glam::{Affine3, Mat3, Vec3};
use liberty_engine::mathematics::MathConstants;

pub struct OrientationMatrices;

impl OrientationMatrices {
    pub const PITCH: u32 = 0;
    pub const YAW: u32 = 1;
    pub const ROLL: u32 = 2;
    pub fn look(direction: Vec3) -> Mat3 {
        let length = direction.length();
        let z_axis = if length as f64 > 0.0001 {
            direction * (-1.0 / length as f64) as f32
        } else {
            Vec3::new(1.0, 0.0, 0.0)
        };

        let side = if (z_axis.x as f64).abs() < 0.0001 && (z_axis.y as f64).abs() < 0.0001 {
            Vec3::new(1.0, 0.0, 0.0)
        } else {
            Vec3::new(z_axis.y, -z_axis.x, 0.0)
        };

        let mut y_axis = Vec3::cross(z_axis, side);
        y_axis = y_axis.normalize();
        let x_axis = Vec3::cross(y_axis, z_axis);
        Mat3::from_cols(
            Vec3::new(x_axis.x, x_axis.y, x_axis.z),
            Vec3::new(y_axis.x, y_axis.y, y_axis.z),
            Vec3::new(z_axis.x, z_axis.y, z_axis.z),
        )
    }
    pub fn look_y_up(direction: Vec3) -> Mat3 {
        let length_squared = direction.length_squared();
        let z_axis = if length_squared as f64 > 0.0001 {
            direction * (-1.0 / (length_squared as f64).sqrt()) as f32
        } else {
            Vec3::new(0.0, 0.0, -1.0)
        };

        let side = if (z_axis.x as f64).abs() < 0.0001 && (z_axis.z as f64).abs() < 0.0001 {
            Vec3::new(1.0, 0.0, 0.0)
        } else {
            Vec3::new(z_axis.z, 0.0, -z_axis.x)
        };

        let mut y_axis = Vec3::cross(z_axis, side);
        y_axis = y_axis.normalize();
        let x_axis = Vec3::cross(y_axis, z_axis);
        Mat3::from_cols(
            Vec3::new(x_axis.x, x_axis.y, x_axis.z),
            Vec3::new(y_axis.x, y_axis.y, y_axis.z),
            Vec3::new(z_axis.x, z_axis.y, z_axis.z),
        )
    }
    pub fn look_at(transform: Affine3, target: Vec3) -> Mat3 {
        let orientation = transform.matrix3;
        let mut z_axis = transform.translation - target;
        if z_axis.x == 0.0 && z_axis.y == 0.0 && z_axis.z == 0.0 {
            return orientation;
        }

        z_axis *= (1.0 / z_axis.length() as f64) as f32;

        let mut x_axis;
        let mut y_axis;
        if (Vec3::dot(orientation.y_axis, z_axis) as f64).abs() > 0.98 {
            y_axis = orientation.x_axis;
            x_axis = y_axis - z_axis * Vec3::dot(y_axis, z_axis);
            x_axis = x_axis.normalize();
            y_axis = Vec3::cross(z_axis, x_axis);
        } else {
            x_axis = orientation.y_axis;
            y_axis = x_axis - z_axis * Vec3::dot(x_axis, z_axis);
            y_axis = y_axis.normalize();
            x_axis = Vec3::cross(y_axis, z_axis);
        }
        Mat3::from_cols(
            Vec3::new(x_axis.x, x_axis.y, x_axis.z),
            Vec3::new(y_axis.x, y_axis.y, y_axis.z),
            Vec3::new(z_axis.x, z_axis.y, z_axis.z),
        )
    }
    pub fn from_yaw_pitch_roll(angles: Vec3) -> Mat3 {
        let mut orientation = Mat3::IDENTITY;
        if angles.y.abs() > 0.01 {
            orientation *= Mat3::from_rotation_y(angles.y.to_radians());
        }
        if angles.x.abs() > 0.01 {
            orientation *= Mat3::from_rotation_x(angles.x.to_radians());
        }
        if angles.z.abs() > 0.01 {
            orientation *= Mat3::from_rotation_z(angles.z.to_radians());
        }
        orientation
    }
    pub fn from_euler_angles(angles: Vec3) -> Mat3 {
        let radians = angles * (MathConstants::PI / 180.0);
        let sin_x = (radians.x as f64).sin();
        let cos_x = (radians.x as f64).cos();
        let sin_y = (radians.y as f64).sin();
        let cos_y = (radians.y as f64).cos();
        let sin_z = (radians.z as f64).sin();
        let cos_z = (radians.z as f64).cos();
        let sin_x_sin_y = (sin_x * sin_y) as f32;
        let cos_x_sin_z = (cos_x * sin_z) as f32;
        let cos_x_cos_z = (cos_x * cos_z) as f32;

        Mat3::from_cols(
            Vec3::new(
                (cos_y * cos_z) as f32,
                (cos_y * sin_z) as f32,
                (-sin_y) as f32,
            ),
            Vec3::new(
                (sin_x_sin_y as f64 * cos_z - cos_x_sin_z as f64) as f32,
                (sin_x_sin_y as f64 * sin_z + cos_x_cos_z as f64) as f32,
                (cos_y * sin_x) as f32,
            ),
            Vec3::new(
                (cos_x_cos_z as f64 * sin_y + sin_x * sin_z) as f32,
                (cos_x_sin_z as f64 * sin_y - sin_x * cos_z) as f32,
                (cos_y * cos_x) as f32,
            ),
        )
    }
}
