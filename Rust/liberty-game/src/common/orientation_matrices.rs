use glam::{Affine3, Mat3, Vec3};

pub struct OrientationMatrices;

impl OrientationMatrices {
    pub const PITCH: u32 = 0;
    pub const YAW: u32 = 1;
    pub const ROLL: u32 = 2;
    pub fn look(direction: Vec3) -> Mat3 {
        let length = direction.length();
        let z_axis = if length > 0.0001 {
            direction / -length
        } else {
            Vec3::X
        };

        let side = if z_axis.x.abs() < 0.0001 && z_axis.y.abs() < 0.0001 {
            Vec3::X
        } else {
            Vec3::new(z_axis.y, -z_axis.x, 0.0)
        };

        let y_axis = z_axis.cross(side).normalize();
        let x_axis = y_axis.cross(z_axis);
        Mat3::from_cols(x_axis, y_axis, z_axis)
    }
    pub fn look_y_up(direction: Vec3) -> Mat3 {
        let length_squared = direction.length_squared();
        let z_axis = if length_squared > 0.0001 {
            direction / -length_squared.sqrt()
        } else {
            Vec3::NEG_Z
        };

        let side = if z_axis.x.abs() < 0.0001 && z_axis.z.abs() < 0.0001 {
            Vec3::X
        } else {
            Vec3::new(z_axis.z, 0.0, -z_axis.x)
        };

        let y_axis = z_axis.cross(side).normalize();
        let x_axis = y_axis.cross(z_axis);
        Mat3::from_cols(x_axis, y_axis, z_axis)
    }
    pub fn look_at(transform: Affine3, target: Vec3) -> Mat3 {
        let orientation = transform.matrix3;
        let offset = transform.translation - target;
        if offset == Vec3::ZERO {
            return orientation;
        }

        let z_axis = offset.normalize();

        let x_axis;
        let y_axis;
        if orientation.y_axis.dot(z_axis).abs() > 0.98 {
            let seed = orientation.x_axis;
            x_axis = (seed - z_axis * seed.dot(z_axis)).normalize();
            y_axis = z_axis.cross(x_axis);
        } else {
            let seed = orientation.y_axis;
            y_axis = (seed - z_axis * seed.dot(z_axis)).normalize();
            x_axis = y_axis.cross(z_axis);
        }
        Mat3::from_cols(x_axis, y_axis, z_axis)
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
        Mat3::from_rotation_z(angles.z.to_radians())
            * Mat3::from_rotation_y(angles.y.to_radians())
            * Mat3::from_rotation_x(angles.x.to_radians())
    }
}
