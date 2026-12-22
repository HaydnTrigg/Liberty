use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey};

pub(crate) struct FLDustFieldProperties {
    node: FxNodePropertiesBase,
    pub radius: FxAnimatedSingleRamp,
}

impl Deref for FLDustFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FLDustFieldProperties {
    pub fn new() -> FLDustFieldProperties {
        FLDustFieldProperties {
            node: FxNodePropertiesBase::new(),
            radius: FxAnimatedSingleRamp::constant(60.1),
        }
    }
}

impl FxNodeProperties for FLDustFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::SphereEmitterMaxRadius => Some(&self.radius),
            _ => None,
        }
    }
}
