use glam::{Affine3, Quat};

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ThornSpatialProperties {
    pub transform: Affine3,
    pub orientation: Quat,
}

impl ThornSpatialProperties {
    pub fn new() -> ThornSpatialProperties {
        ThornSpatialProperties {
            transform: Affine3::IDENTITY,
            orientation: Quat::default(),
        }
    }
}

impl Default for ThornSpatialProperties {
    fn default() -> ThornSpatialProperties {
        ThornSpatialProperties::new()
    }
}
