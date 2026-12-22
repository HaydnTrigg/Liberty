use crate::common::GameConstants;

pub struct Collision;

impl Collision {
    pub fn compute_damage(impact: f32, mass: f32, other_mass: f32) -> f32 {
        let damage = GameConstants::collision_damage_factor() * impact;
        (damage as f64
            * if mass > other_mass {
                (other_mass / mass) as f64
            } else {
                1.0
            }) as f32
    }
}
