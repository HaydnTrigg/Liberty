use liberty_platform::DacomCrc;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct QuadGroup {
    crc: u32,
}

impl QuadGroup {
    pub fn new(crc: u32) -> Self {
        Self { crc }
    }
    pub fn new_name(name: &str) -> Self {
        Self {
            crc: DacomCrc::compute_str(name),
        }
    }
}

impl PartialEq for QuadGroup {
    fn eq(&self, other: &Self) -> bool {
        self.crc == other.crc
    }
}

impl Eq for QuadGroup {}

impl Hash for QuadGroup {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (self.crc as i32).hash(state);
    }
}
