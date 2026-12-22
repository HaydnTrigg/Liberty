use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey};

pub(crate) struct FxTurbulenceFieldProperties {
    node: FxNodePropertiesBase,
    pub approach: FxAnimatedSingleRamp,
    pub magnitude: FxAnimatedSingleRamp,
}

impl Deref for FxTurbulenceFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxTurbulenceFieldProperties {
    pub fn new() -> FxTurbulenceFieldProperties {
        FxTurbulenceFieldProperties {
            node: FxNodePropertiesBase::new(),
            approach: FxAnimatedSingleRamp::constant(1.0),
            magnitude: FxAnimatedSingleRamp::constant(10.0),
        }
    }
}

impl FxNodeProperties for FxTurbulenceFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::TurbulenceFieldApproach => Some(&self.approach),
            FxPropertyKey::TurbulenceFieldMagnitude => Some(&self.magnitude),
            _ => None,
        }
    }
}
