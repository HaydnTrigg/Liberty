use std::cell::{Cell, RefCell};
use std::ops::Deref;

use super::{
    FxAppearanceProperties, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey, FxRampSingleRamp,
};

pub(crate) struct FxParticleAppearanceProperties {
    appearance: FxAppearanceProperties,
    pub life_name: RefCell<Option<String>>,
    pub death_name: RefCell<Option<String>>,
    pub use_dynamic_rotation: Cell<bool>,
    pub smooth_rotation: Cell<bool>,
}

impl Deref for FxParticleAppearanceProperties {
    type Target = FxAppearanceProperties;

    fn deref(&self) -> &FxAppearanceProperties {
        &self.appearance
    }
}

impl FxParticleAppearanceProperties {
    pub fn new() -> FxParticleAppearanceProperties {
        FxParticleAppearanceProperties {
            appearance: FxAppearanceProperties::new(),
            life_name: RefCell::new(Some(String::new())),
            death_name: RefCell::new(Some(String::new())),
            use_dynamic_rotation: Cell::new(false),
            smooth_rotation: Cell::new(false),
        }
    }
}

impl FxNodeProperties for FxParticleAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::ParticleAppearanceUseDynamicRotation => {
                self.use_dynamic_rotation.set(value)
            }
            FxPropertyKey::ParticleAppearanceSmoothRotation => self.smooth_rotation.set(value),
            _ => {}
        }
    }

    fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        match key {
            FxPropertyKey::ParticleAppearanceLifeName => {
                *self.life_name.borrow_mut() = value.map(str::to_string);
                return true;
            }
            FxPropertyKey::ParticleAppearanceDeathName => {
                *self.death_name.borrow_mut() = value.map(str::to_string);
                return true;
            }
            _ => {}
        }
        self.appearance.set_string(key, value)
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        self.appearance.get_ramp_single_ramp(key)
    }
}
