use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FxParticleMotion {
    pub position: Vector,
    pub velocity: Vector,
}
