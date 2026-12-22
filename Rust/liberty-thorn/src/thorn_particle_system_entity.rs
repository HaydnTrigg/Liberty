use std::cell::Cell;

use crate::{ThornEntity, ThornEntityBase};

#[derive(Default)]
pub struct ThornParticleSystemEntity {
    base: ThornEntityBase,
    pub parameter: Cell<f32>,
    pub(crate) current_parameter: Cell<f32>,
}

impl ThornParticleSystemEntity {
    pub fn new() -> ThornParticleSystemEntity {
        ThornParticleSystemEntity::default()
    }

    pub(crate) fn set_parameter(&self, value: f32) {
        self.current_parameter.set(value);
        if let Some(control) = self.base.control() {
            control.set_particle_system_parameter(self.current_parameter.get());
        }
    }

    #[cfg(feature = "testing")]
    pub fn current_parameter_for_testing(&self) -> f32 {
        self.current_parameter.get()
    }
}

impl ThornEntity for ThornParticleSystemEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }
}
