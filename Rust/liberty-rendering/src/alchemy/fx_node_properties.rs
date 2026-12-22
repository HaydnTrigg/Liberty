use std::any::Any;
use std::cell::{Cell, RefCell};

use liberty_platform::Log;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxEmitterProperties, FxPropertyKey,
    FxRampColorRamp, FxRampSingleRamp,
};

pub(crate) struct FxNodePropertiesBase {
    pub class_name: RefCell<Option<String>>,
    pub transform: FxAnimatedTransform,
    pub life_span: Cell<f32>,
    name: RefCell<Option<String>>,
}

impl FxNodePropertiesBase {
    pub fn new() -> FxNodePropertiesBase {
        FxNodePropertiesBase {
            class_name: RefCell::new(None),
            transform: FxAnimatedTransform::new(),
            life_span: Cell::new(3.0),
            name: RefCell::new(None),
        }
    }

    pub fn name(&self) -> Option<String> {
        self.name.borrow().clone()
    }

    pub fn set_name(&self, name: Option<&str>) {
        *self.name.borrow_mut() = name.map(str::to_string);
    }

    pub fn set_float(&self, key: FxPropertyKey, value: f32) {
        if key != FxPropertyKey::NodeLifeSpan {
            return;
        }
        self.life_span.set(value);
    }

    pub fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        if key == FxPropertyKey::NodeName {
            self.set_name(value);
            return true;
        }
        if key == FxPropertyKey::NodeClassName {
            Log::warning("You can't set class name!!\n");
        }
        false
    }

    pub fn get_transform(&self, key: FxPropertyKey) -> Option<&FxAnimatedTransform> {
        if key == FxPropertyKey::NodeTransform {
            Some(&self.transform)
        } else {
            None
        }
    }
}

pub(crate) trait FxNodeProperties: Any {
    fn node(&self) -> &FxNodePropertiesBase;

    fn set_bool(&self, _key: FxPropertyKey, _value: bool) {}

    fn set_int(&self, _key: FxPropertyKey, _value: i32) {}

    fn set_float(&self, key: FxPropertyKey, value: f32) {
        self.node().set_float(key, value);
    }

    fn set_blend(&self, _key: FxPropertyKey, _value: FxBlendPair) {}

    fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        self.node().set_string(key, value)
    }

    fn get_ramp_single_ramp(&self, _key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        None
    }

    fn get_ramp_color_ramp(&self, _key: FxPropertyKey) -> Option<&FxRampColorRamp> {
        None
    }

    fn get_animated_single_ramp(&self, _key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        None
    }

    fn get_transform(&self, key: FxPropertyKey) -> Option<&FxAnimatedTransform> {
        self.node().get_transform(key)
    }

    fn as_emitter(&self) -> Option<&FxEmitterProperties> {
        None
    }
}

impl FxNodeProperties for FxNodePropertiesBase {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }
}
