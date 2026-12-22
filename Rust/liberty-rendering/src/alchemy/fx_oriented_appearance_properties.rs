use std::cell::Cell;
use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FxOrientedAppearanceProperties {
    textured: FxTexturedProperties,
    pub viewing_angle_fade: Cell<bool>,
    pub scale: FxRampSingleRamp,
    pub height: FxRampSingleRamp,
    pub width: FxRampSingleRamp,
    pub particle_transform: FxAnimatedTransform,
}

impl Deref for FxOrientedAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FxOrientedAppearanceProperties {
    pub fn new() -> FxOrientedAppearanceProperties {
        FxOrientedAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant_color(FxTexturedProperties::DEFAULT_COLOR),
                FxTexturedProperties::alpha_blend(),
            ),
            viewing_angle_fade: Cell::new(false),
            scale: FxRampSingleRamp::constant(1.0),
            height: FxRampSingleRamp::constant(1.0),
            width: FxRampSingleRamp::constant(1.0),
            particle_transform: FxAnimatedTransform::new(),
        }
    }
}

impl FxNodeProperties for FxOrientedAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::RectAppearanceViewingAngleFade => self.viewing_angle_fade.set(value),
            _ => self.textured.set_bool(key, value),
        }
    }

    fn set_blend(&self, key: FxPropertyKey, value: FxBlendPair) {
        self.textured.set_blend(key, value);
    }

    fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        self.textured.set_string(key, value)
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        match key {
            FxPropertyKey::RectAppearanceScale => Some(&self.scale),
            FxPropertyKey::OrientedAppearanceHeight => Some(&self.height),
            FxPropertyKey::OrientedAppearanceWidth => Some(&self.width),
            _ => self.textured.get_ramp_single_ramp(key),
        }
    }

    fn get_ramp_color_ramp(&self, key: FxPropertyKey) -> Option<&FxRampColorRamp> {
        self.textured.get_ramp_color_ramp(key)
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        self.textured.get_animated_single_ramp(key)
    }

    fn get_transform(&self, key: FxPropertyKey) -> Option<&FxAnimatedTransform> {
        if key == FxPropertyKey::MeshAppearanceParticleTransform {
            Some(&self.particle_transform)
        } else {
            self.textured.get_transform(key)
        }
    }
}
