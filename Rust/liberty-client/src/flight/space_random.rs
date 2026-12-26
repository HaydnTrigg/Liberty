pub struct SpaceRandom;

impl SpaceRandom {
    pub fn next_fraction() -> f64 {
        liberty_game::GameRandom::next_single() as f64
    }
    pub fn range(low: f32, high: f32) -> f32 {
        low + (high - low) * liberty_game::GameRandom::next_single()
    }
    pub fn next_below(limit: f32) -> f32 {
        liberty_game::GameRandom::next_single() * limit
    }
}
