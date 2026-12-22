#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct PaceZone {
    pub within_clearance: bool,
    pub near: bool,
    pub far: bool,
}

impl PaceZone {
    pub fn new(within_clearance: bool, near: bool, far: bool) -> Self {
        Self {
            within_clearance,
            near,
            far,
        }
    }
    pub fn within_clearance(&self) -> bool {
        self.within_clearance
    }
    pub fn near(&self) -> bool {
        self.near
    }
    pub fn far(&self) -> bool {
        self.far
    }
    pub fn union(&self, other: PaceZone) -> PaceZone {
        PaceZone::new(
            self.within_clearance || other.within_clearance,
            self.near || other.near,
            self.far || other.far,
        )
    }
}
