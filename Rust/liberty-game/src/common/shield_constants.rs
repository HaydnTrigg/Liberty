use std::cell::Cell;

thread_local! {
    static SHIELD_CONSTANTS_HULL_DAMAGE_FACTOR: Cell<f32> = const { Cell::new(1.0) };
}

pub struct ShieldConstants;

impl ShieldConstants {
    pub fn hull_damage_factor() -> f32 {
        SHIELD_CONSTANTS_HULL_DAMAGE_FACTOR.with(Cell::get)
    }
    pub fn set_hull_damage_factor(value: f32) {
        SHIELD_CONSTANTS_HULL_DAMAGE_FACTOR.with(|cell| cell.set(value));
    }
}
