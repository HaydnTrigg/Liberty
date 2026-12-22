use liberty_engine::mathematics::Vector;
pub struct SpaceMath;

impl SpaceMath {
    pub fn unit_vector(vector: Vector) -> Vector {
        let inverse_length = (1.0
            / f64::from(vector.x * vector.x + vector.y * vector.y + vector.z * vector.z).sqrt())
            as f32;
        Vector::new(
            vector.x * inverse_length,
            vector.y * inverse_length,
            vector.z * inverse_length,
        )
    }
    pub fn heading_angle(x: f32, y: f32) -> f32 {
        let absolute_x = x.abs();
        let absolute_y = y.abs();
        if x == 0.0 && y == 0.0 {
            return 0.0;
        }
        if absolute_x > absolute_y {
            let angle = (y / absolute_x).atan();
            if x > 0.0 {
                return angle - liberty_engine::mathematics::MathConstants::HALF_PI;
            }
            return liberty_engine::mathematics::MathConstants::HALF_PI - angle;
        }
        let heading = (-(x / absolute_y)).atan();
        if y < 0.0 {
            if heading > 0.0 {
                return liberty_engine::mathematics::MathConstants::PI - heading;
            }
            return -liberty_engine::mathematics::MathConstants::PI - heading;
        }
        heading
    }
}
