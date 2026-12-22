use crate::simulation::*;

pub type CoreFastStatic = Core;

impl Core {
    pub fn mass(&self) -> f32 {
        self.rotation_inertia.get().hesse_value
    }

    pub fn inverse_mass(&self) -> f32 {
        self.inverse_rotation_inertia.get().hesse_value
    }
}
