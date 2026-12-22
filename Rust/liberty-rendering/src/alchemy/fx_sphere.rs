use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FxSphere {
    pub center: Vector,
    pub radius: f32,
}

impl FxSphere {
    pub fn new(center: Vector, radius: f32) -> FxSphere {
        FxSphere { center, radius }
    }
}
