use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsGolemParameters {
    pub force_factor: f32,
    pub damp_factor: f32,
    pub torque_factor: f32,
    pub angular_damp_factor: f32,
    pub max_force: Vector,
    pub max_torque: f32,
    pub max_delta_position: f32,
    pub max_delta_orientation: f32,
    pub remote: bool,
}
