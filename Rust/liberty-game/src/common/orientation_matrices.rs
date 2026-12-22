use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;

pub struct OrientationMatrices;

impl OrientationMatrices {
    pub const PITCH: u32 = 0;
    pub const YAW: u32 = 1;
    pub const ROLL: u32 = 2;
    pub fn look(direction: Vector) -> Matrix3 {
        let length = direction.magnitude();
        let z_axis = if length as f64 > 0.0001 {
            direction * (-1.0 / length as f64) as f32
        } else {
            Vector::new(1.0, 0.0, 0.0)
        };

        let side = if (z_axis.x as f64).abs() < 0.0001 && (z_axis.y as f64).abs() < 0.0001 {
            Vector::new(1.0, 0.0, 0.0)
        } else {
            Vector::new(z_axis.y, -z_axis.x, 0.0)
        };

        let mut y_axis = Vector::cross(z_axis, side);
        y_axis.normalize();
        let x_axis = Vector::cross(y_axis, z_axis);
        Matrix3::new(
            [x_axis.x, y_axis.x, z_axis.x],
            [x_axis.y, y_axis.y, z_axis.y],
            [x_axis.z, y_axis.z, z_axis.z],
        )
    }
    pub fn look_y_up(direction: Vector) -> Matrix3 {
        let length_squared = direction.magnitude_squared();
        let z_axis = if length_squared as f64 > 0.0001 {
            direction * (-1.0 / (length_squared as f64).sqrt()) as f32
        } else {
            Vector::new(0.0, 0.0, -1.0)
        };

        let side = if (z_axis.x as f64).abs() < 0.0001 && (z_axis.z as f64).abs() < 0.0001 {
            Vector::new(1.0, 0.0, 0.0)
        } else {
            Vector::new(z_axis.z, 0.0, -z_axis.x)
        };

        let mut y_axis = Vector::cross(z_axis, side);
        y_axis.normalize();
        let x_axis = Vector::cross(y_axis, z_axis);
        Matrix3::new(
            [x_axis.x, y_axis.x, z_axis.x],
            [x_axis.y, y_axis.y, z_axis.y],
            [x_axis.z, y_axis.z, z_axis.z],
        )
    }
    pub fn look_at(transform: Transform, target: Vector) -> Matrix3 {
        let orientation = transform.orientation;
        let mut z_axis = transform.translation - target;
        if z_axis.x == 0.0 && z_axis.y == 0.0 && z_axis.z == 0.0 {
            return orientation;
        }

        z_axis *= (1.0 / z_axis.magnitude() as f64) as f32;

        let mut x_axis;
        let mut y_axis;
        if (Vector::dot(orientation.get_j(), z_axis) as f64).abs() > 0.98 {
            y_axis = orientation.get_i();
            x_axis = y_axis - z_axis * Vector::dot(y_axis, z_axis);
            x_axis.normalize();
            y_axis = Vector::cross(z_axis, x_axis);
        } else {
            x_axis = orientation.get_j();
            y_axis = x_axis - z_axis * Vector::dot(x_axis, z_axis);
            y_axis.normalize();
            x_axis = Vector::cross(y_axis, z_axis);
        }
        Matrix3::new(
            [x_axis.x, y_axis.x, z_axis.x],
            [x_axis.y, y_axis.y, z_axis.y],
            [x_axis.z, y_axis.z, z_axis.z],
        )
    }
    pub fn from_yaw_pitch_roll(angles: Vector) -> Matrix3 {
        let mut orientation = Matrix3::identity();

        let mut rotation = Matrix3::default();
        if angles.y.abs() as f64 > 0.01 {
            rotation.compose_rotation(Self::YAW, angles.y);
            orientation = orientation * rotation;
        }
        if angles.x.abs() as f64 > 0.01 {
            rotation.compose_rotation(Self::PITCH, angles.x);
            orientation = orientation * rotation;
        }
        if angles.z.abs() as f64 > 0.01 {
            rotation.compose_rotation(Self::ROLL, angles.z);
            orientation = orientation * rotation;
        }
        orientation
    }
    pub fn from_euler_angles(angles: Vector) -> Matrix3 {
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

        Matrix3 {
            m00: (cos_y * cos_z) as f32,
            m01: (sin_x_sin_y as f64 * cos_z - cos_x_sin_z as f64) as f32,
            m02: (cos_x_cos_z as f64 * sin_y + sin_x * sin_z) as f32,
            m10: (cos_y * sin_z) as f32,
            m11: (sin_x_sin_y as f64 * sin_z + cos_x_cos_z as f64) as f32,
            m12: (cos_x_sin_z as f64 * sin_y - sin_x * cos_z) as f32,
            m20: (-sin_y) as f32,
            m21: (cos_y * sin_x) as f32,
            m22: (cos_y * cos_x) as f32,
        }
    }
}
