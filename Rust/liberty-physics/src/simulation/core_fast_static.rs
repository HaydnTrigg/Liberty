use crate::simulation::*;

pub type CoreFastStatic = Core;

impl Core {
    pub fn mass(&self) -> f32 {
        self.rotation_inertia.get().w
    }

    pub fn inverse_mass(&self) -> f32 {
        self.inverse_rotation_inertia.get().w
    }
}
