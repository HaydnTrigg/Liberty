#[derive(Clone, Debug, Default, PartialEq)]
pub struct PhysicsWorldParameters {
    pub simulation_rate: f32,
    pub max_spawned_min_distances: i32,
    pub max_velocity: f32,
    pub max_angular_velocity_per_psi: f32,
    pub friction: f64,
    pub elasticity: f64,
    pub min_time_between_collisions: f64,
    pub look_ahead_world: [f32; 5],
    pub look_ahead_intra: [f32; 5],
}
