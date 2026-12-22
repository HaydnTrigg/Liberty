use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey};

pub(crate) struct FxCollideFieldProperties {
    node: FxNodePropertiesBase,
    pub reflectivity: FxAnimatedSingleRamp,
    pub width: FxAnimatedSingleRamp,
    pub height: FxAnimatedSingleRamp,
}

impl Deref for FxCollideFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxCollideFieldProperties {
    pub fn new() -> FxCollideFieldProperties {
        FxCollideFieldProperties {
            node: FxNodePropertiesBase::new(),
            reflectivity: FxAnimatedSingleRamp::constant(0.7),
            width: FxAnimatedSingleRamp::constant(10.0),
            height: FxAnimatedSingleRamp::constant(10.0),
        }
    }
}

impl FxNodeProperties for FxCollideFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::CollideFieldReflectivity
            | FxPropertyKey::CollideFieldReflectivityAlias => Some(&self.reflectivity),
            FxPropertyKey::CollideFieldWidth | FxPropertyKey::CollideFieldWidthAlias => {
                Some(&self.width)
            }
            FxPropertyKey::CollideFieldHeight | FxPropertyKey::CollideFieldHeightAlias => {
                Some(&self.height)
            }
            _ => None,
        }
    }
}
