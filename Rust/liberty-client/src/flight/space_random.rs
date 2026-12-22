pub struct SpaceRandom;

impl SpaceRandom {
    pub fn next_fraction() -> f64 {
        liberty_game::GameRandom::next_single() as f64
    }
    pub fn range(low: f32, high: f32) -> f32 {
        (low as f64 + (high - low) as f64 * SpaceRandom::next_fraction()) as f32
    }
    pub fn next_below(limit: f32) -> f32 {
        liberty_game::GameRandom::next_single() * limit
    }
}
