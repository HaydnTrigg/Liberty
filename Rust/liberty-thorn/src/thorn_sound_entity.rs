use std::cell::Cell;

use crate::{AudioPropertyIndex, PropertySet, ThornAudioProperties, ThornEntity, ThornEntityBase};

pub struct ThornSoundEntity {
    base: ThornEntityBase,
    pub properties: Cell<ThornAudioProperties>,
    pub(crate) current: Cell<ThornAudioProperties>,
}

impl ThornSoundEntity {
    pub fn new() -> ThornSoundEntity {
        ThornSoundEntity {
            base: ThornEntityBase::new(),
            properties: Cell::new(ThornAudioProperties {
                minimum_distance: 1.0,
                maximum_distance: 1.0e9,
                inside_cone_angle: 360,
                outside_cone_angle: 360,
                ..ThornAudioProperties::default()
            }),
            current: Cell::new(ThornAudioProperties::default()),
        }
    }

    pub(crate) fn set_properties(&self, properties: ThornAudioProperties) {
        self.current.set(properties);
        if let Some(control) = self.base.control() {
            control.set_properties(self.current.get(), PropertySet::<AudioPropertyIndex>::all());
        }
    }

    pub(crate) fn get_properties(&self) -> ThornAudioProperties {
        if let Some(control) = self.base.control() {
            self.current.set(
                control
                    .get_properties(self.current.get(), PropertySet::<AudioPropertyIndex>::all()),
            );
        }
        self.current.get()
    }

    #[cfg(feature = "testing")]
    pub fn current_for_testing(&self) -> ThornAudioProperties {
        self.current.get()
    }
}

impl Default for ThornSoundEntity {
    fn default() -> ThornSoundEntity {
        ThornSoundEntity::new()
    }
}

impl ThornEntity for ThornSoundEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        self.current.set(self.properties.get());
    }
}
