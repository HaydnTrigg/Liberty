use liberty_engine::mathematics::Vector;

pub struct ColorMath;

impl ColorMath {
    pub fn modulate(color: Vector, modulator: Vector) -> Vector {
        Vector::new(
            color.x * modulator.x,
            color.y * modulator.y,
            color.z * modulator.z,
        )
    }
    pub fn saturate(color: &mut Vector) {
        color.x = if color.x < 1.0 { color.x } else { 1.0 };
        color.y = if color.y < 1.0 { color.y } else { 1.0 };
        color.z = if color.z < 1.0 { color.z } else { 1.0 };
    }
}
