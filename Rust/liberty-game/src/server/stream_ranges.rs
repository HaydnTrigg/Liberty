#[derive(Clone, Copy, PartialEq, Debug)]
pub struct StreamRanges {
    pub object: f32,
    pub player: f32,
    pub group: f32,
    pub margin: f32,
}

impl Default for StreamRanges {
    fn default() -> Self {
        Self {
            object: 7500.0,
            player: 10000.0,
            group: 50000.0,
            margin: 0.1,
        }
    }
}
