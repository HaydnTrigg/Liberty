use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct UVBone {
    pub plane_distance: f32,
    pub x_to_u_scale: f32,
    pub y_to_v_scale: f32,
    pub minimum_u_offset: f32,
    pub maximum_u_offset: f32,
    pub minimum_v_offset: f32,
    pub maximum_v_offset: f32,
}

impl UVBone {
    pub fn get_uv_offset(&self, look: Vector, u_offset: &mut f32, v_offset: &mut f32) -> bool {
        let mut u = self.x_to_u_scale * look.x * self.plane_distance;
        let mut v = look.y * self.y_to_v_scale * self.plane_distance;
        *u_offset = 0.0;
        *v_offset = 0.0;
        let result = (u.abs() as f64) > 1e-4 || (v.abs() as f64) > 1e-4;
        if result {
            if u < self.minimum_u_offset {
                u = self.minimum_u_offset;
            } else if u > self.maximum_u_offset {
                u = self.maximum_u_offset;
            }
            if v < self.minimum_v_offset {
                v = self.minimum_v_offset;
            } else if v > self.maximum_v_offset {
                v = self.maximum_v_offset;
            }
            *u_offset = u;
            *v_offset = v;
        }
        result
    }
}
