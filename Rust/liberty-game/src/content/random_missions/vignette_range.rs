use liberty_files::ini::IniReader;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct VignetteRange {
    pub low: f32,
    pub high: f32,
}

impl VignetteRange {
    pub fn new() -> Self {
        Self {
            low: 0.0,
            high: 0.0,
        }
    }
    pub fn new_low_high(low: f32, high: f32) -> Self {
        Self { low, high }
    }
    pub fn contains(&self, value: f32) -> bool {
        self.low <= value && value <= self.high
    }
    pub fn add_assign(&mut self, other: VignetteRange) {
        self.low += other.low;
        self.high += other.high;
    }
    pub fn overlaps(&self, other: VignetteRange) -> bool {
        self.contains(other.low) || self.contains(other.high) || other.contains(self.low)
    }
    pub fn read(&mut self, ini: &mut IniReader) {
        self.low = ini.get_float(0);
        self.high = ini.get_float(1);
    }
}

impl PartialEq for VignetteRange {
    fn eq(&self, other: &Self) -> bool {
        other.low == self.low && other.high == self.high
    }
}

impl Eq for VignetteRange {}

impl Hash for VignetteRange {
    fn hash<H: Hasher>(&self, state: &mut H) {
        self.low.to_bits().hash(state);
        self.high.to_bits().hash(state);
    }
}
