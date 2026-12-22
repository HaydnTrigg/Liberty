use std::cell::{Cell, RefCell};
use std::ops::Deref;

use super::{
    FxAnimatedTransform, FxAppearanceProperties, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampSingleRamp,
};

pub(crate) struct FxMeshAppearanceProperties {
    appearance: FxAppearanceProperties,
    pub particle_transform: FxAnimatedTransform,
    pub mesh_name: RefCell<Option<String>>,
    pub use_particle_transform: Cell<bool>,
}

impl Deref for FxMeshAppearanceProperties {
    type Target = FxAppearanceProperties;

    fn deref(&self) -> &FxAppearanceProperties {
        &self.appearance
    }
}

impl FxMeshAppearanceProperties {
    pub fn new() -> FxMeshAppearanceProperties {
        FxMeshAppearanceProperties {
            appearance: FxAppearanceProperties::new(),
            particle_transform: FxAnimatedTransform::new(),
            mesh_name: RefCell::new(Some(String::new())),
            use_particle_transform: Cell::new(false),
        }
    }
}

impl FxNodeProperties for FxMeshAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        if key != FxPropertyKey::MeshAppearanceUseParticleTransform {
            return;
        }
        self.use_particle_transform.set(value);
    }

    fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        if key != FxPropertyKey::MeshAppearanceMeshName {
            return self.appearance.set_string(key, value);
        }
        *self.mesh_name.borrow_mut() = value.map(str::to_string);
        true
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        self.appearance.get_ramp_single_ramp(key)
    }

    fn get_transform(&self, key: FxPropertyKey) -> Option<&FxAnimatedTransform> {
        if key == FxPropertyKey::MeshAppearanceParticleTransform {
            Some(&self.particle_transform)
        } else {
            self.appearance.get_transform(key)
        }
    }
}
