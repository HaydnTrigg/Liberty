use liberty_engine::mathematics::{Quaternion, Transform};

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ThornSpatialProperties {
    pub transform: Transform,
    pub orientation: Quaternion,
}

impl ThornSpatialProperties {
    pub fn new() -> ThornSpatialProperties {
        ThornSpatialProperties {
            transform: Transform::identity(),
            orientation: Quaternion::default(),
        }
    }
}

impl Default for ThornSpatialProperties {
    fn default() -> ThornSpatialProperties {
        ThornSpatialProperties::new()
    }
}
