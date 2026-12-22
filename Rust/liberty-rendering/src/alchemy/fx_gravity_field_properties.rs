use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey};

pub(crate) struct FxGravityFieldProperties {
    node: FxNodePropertiesBase,
    pub gravity: FxAnimatedSingleRamp,
}

impl Deref for FxGravityFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxGravityFieldProperties {
    pub fn new() -> FxGravityFieldProperties {
        FxGravityFieldProperties {
            node: FxNodePropertiesBase::new(),
            gravity: FxAnimatedSingleRamp::constant(9.8),
        }
    }
}

impl FxNodeProperties for FxGravityFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::GravityFieldGravity => Some(&self.gravity),
            _ => None,
        }
    }
}
