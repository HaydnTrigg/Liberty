pub struct Difficulty;

impl Difficulty {
    pub const MINIMUM: f32 = 0.0;
    pub const MAXIMUM: f32 = 100.0;
    pub fn clamp(difficulty: f32) -> f32 {
        if difficulty < Self::MINIMUM {
            return Self::MINIMUM;
        }
        if difficulty > Self::MAXIMUM {
            return Self::MAXIMUM;
        }
        difficulty
    }
}
