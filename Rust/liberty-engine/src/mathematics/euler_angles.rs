use super::Matrix3;

const FLOAT_EPSILON: f32 = 1.192_092_9e-7;

pub struct EulerAngles;

impl EulerAngles {
    pub fn from_matrix(rotation: Matrix3, negate: bool) -> (f32, f32, f32) {
        let i_axis = rotation.get_i();
        let j_axis = rotation.get_j();
        let k_axis = rotation.get_k();

        let x_angle: f32;
        let y_angle: f32;
        let z_angle: f32;
        let cosine_y = ((i_axis.x * i_axis.x + i_axis.y * i_axis.y) as f64).sqrt() as f32;
        let i_axis_not_along_z = cosine_y > 16.0 * FLOAT_EPSILON;
        if i_axis_not_along_z {
            if negate {
                x_angle = atan2(j_axis.z, -k_axis.z);
                y_angle = atan2(-i_axis.z, -cosine_y);
                z_angle = atan2(i_axis.y, -i_axis.x);
            } else {
                x_angle = atan2(j_axis.z, k_axis.z);
                y_angle = atan2(-i_axis.z, cosine_y);
                z_angle = atan2(i_axis.y, i_axis.x);
            }
        } else {
            if negate {
                x_angle = atan2(k_axis.y, -j_axis.y);
                y_angle = atan2(i_axis.z, -cosine_y);
            } else {
                x_angle = atan2(-k_axis.y, j_axis.y);
                y_angle = atan2(-i_axis.z, cosine_y);
            }
            z_angle = 0.0;
        }
        (x_angle, y_angle, z_angle)
    }
}

fn atan2(y: f32, x: f32) -> f32 {
    (y as f64).atan2(x as f64) as f32
}
