use std::cell::Cell;
use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FxRectAppearanceProperties {
    textured: FxTexturedProperties,
    pub center_on_position: Cell<bool>,
    pub motion_blur: Cell<bool>,
    pub viewing_angle_fade: Cell<bool>,
    pub scale: FxRampSingleRamp,
    pub length: FxRampSingleRamp,
    pub width: FxRampSingleRamp,
}

impl Deref for FxRectAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FxRectAppearanceProperties {
    pub fn new() -> FxRectAppearanceProperties {
        FxRectAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant_color(FxTexturedProperties::DEFAULT_COLOR),
                FxTexturedProperties::alpha_blend(),
            ),
            center_on_position: Cell::new(false),
            motion_blur: Cell::new(false),
            viewing_angle_fade: Cell::new(false),
            scale: FxRampSingleRamp::constant(1.0),
            length: FxRampSingleRamp::constant(1.0),
            width: FxRampSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FxRectAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::RectAppearanceCenterOnPosition => self.center_on_position.set(value),
            FxPropertyKey::BasicAppearanceMotionBlur => self.motion_blur.set(value),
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
            FxPropertyKey::RectAppearanceLength => Some(&self.length),
            FxPropertyKey::RectAppearanceWidth => Some(&self.width),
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
        self.textured.get_transform(key)
    }
}
