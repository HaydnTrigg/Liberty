use std::cell::Cell;

use crate::thorn_utilities::ThornUtilities;
use crate::{ThornEntity, ThornEntityBase, ThornLightProperties};

pub struct ThornLightEntity {
    base: ThornEntityBase,
    pub properties: Cell<ThornLightProperties>,
    pub(crate) current: Cell<ThornLightProperties>,
}

impl ThornLightEntity {
    pub fn new() -> ThornLightEntity {
        ThornLightEntity {
            base: ThornEntityBase::new(),
            properties: Cell::new(ThornUtilities::initial_light()),
            current: Cell::new(ThornLightProperties::default()),
        }
    }

    pub(crate) fn get_properties(&self) -> ThornLightProperties {
        if let Some(control) = self.base.control() {
            let mut current = self.current.get();
            current.d3d_light = control.get_light(current.d3d_light);
            self.current.set(current);
            let mut current = self.current.get();
            current.is_on = control.get_on(current.is_on);
            self.current.set(current);
            let mut current = self.current.get();
            current.direction = control.get_direction(current.direction);
            self.current.set(current);
        }
        self.current.get()
    }

    pub(crate) fn set_properties(&self, properties: ThornLightProperties) {
        self.current.set(properties);
        if let Some(control) = self.base.control() {
            control.set_on(self.current.get().is_on);
            control.set_direction(self.current.get().direction);
            control.set_light(self.current.get().d3d_light);
        }
    }

    #[cfg(feature = "testing")]
    pub fn current_for_testing(&self) -> ThornLightProperties {
        self.current.get()
    }
}

impl Default for ThornLightEntity {
    fn default() -> ThornLightEntity {
        ThornLightEntity::new()
    }
}

impl ThornEntity for ThornLightEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        self.current.set(self.properties.get());
    }
}
