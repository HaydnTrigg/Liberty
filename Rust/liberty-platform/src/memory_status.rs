#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct MemoryStatus {
    pub total_physical: u64,
    pub available_virtual: u64,
}

impl MemoryStatus {
    pub fn new(total_physical: u64, available_virtual: u64) -> Self {
        Self {
            total_physical,
            available_virtual,
        }
    }
}
