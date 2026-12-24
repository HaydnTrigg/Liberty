use glam::Mat3;

pub struct EulerAngles;

impl EulerAngles {
    pub fn from_matrix(rotation: Mat3, negate: bool) -> (f32, f32, f32) {
        let i_axis = rotation.x_axis;
        let j_axis = rotation.y_axis;
        let k_axis = rotation.z_axis;
        let cosine_y = i_axis.truncate().length();
        if cosine_y > 16.0 * f32::EPSILON {
            if negate {
                (
                    j_axis.z.atan2(-k_axis.z),
                    (-i_axis.z).atan2(-cosine_y),
                    i_axis.y.atan2(-i_axis.x),
                )
            } else {
                (
                    j_axis.z.atan2(k_axis.z),
                    (-i_axis.z).atan2(cosine_y),
                    i_axis.y.atan2(i_axis.x),
                )
            }
        } else if negate {
            (k_axis.y.atan2(-j_axis.y), i_axis.z.atan2(-cosine_y), 0.0)
        } else {
            (
                (-k_axis.y).atan2(j_axis.y),
                (-i_axis.z).atan2(cosine_y),
                0.0,
            )
        }
    }
}
