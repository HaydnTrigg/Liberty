#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ToughnessPoint {
    pub worth: u32,
    pub rank: i32,
}

impl ToughnessPoint {
    pub fn new(worth: u32, rank: i32) -> Self {
        Self { worth, rank }
    }
    pub fn worth(&self) -> u32 {
        self.worth
    }
    pub fn rank(&self) -> i32 {
        self.rank
    }
}
