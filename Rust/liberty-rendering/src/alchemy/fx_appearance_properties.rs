use std::ops::Deref;

use super::{FxNodePropertiesBase, FxPropertyKey, FxRampSingleRamp};

pub(crate) struct FxAppearanceProperties {
    node: FxNodePropertiesBase,
    pub lod_curve: FxRampSingleRamp,
}

impl Deref for FxAppearanceProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxAppearanceProperties {
    pub fn new() -> FxAppearanceProperties {
        FxAppearanceProperties {
            node: FxNodePropertiesBase::new(),
            lod_curve: FxRampSingleRamp::constant(1.0),
        }
    }

    pub fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        if key == FxPropertyKey::BasicAppearanceLodCurve {
            Some(&self.lod_curve)
        } else {
            None
        }
    }
}
