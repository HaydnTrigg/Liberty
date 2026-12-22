use std::rc::Rc;

use liberty_graphics::Material;
use liberty_graphics::numerics::Vector4;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
    verify_states_base,
};

pub struct EngineGlowMaterial {
    parent: StandardMaterial,
}

impl EngineGlowMaterial {
    pub fn new() -> EngineGlowMaterial {
        EngineGlowMaterial {
            parent: StandardMaterial::new(),
        }
    }
}

impl Default for EngineGlowMaterial {
    fn default() -> Self {
        EngineGlowMaterial::new()
    }
}

impl MaterialBase for EngineGlowMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "EngineGlowMaterial"
    }

    fn opacity(&self) -> f32 {
        self.parent.opacity()
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        StandardMaterial::load_values(self, reader);
    }

    fn verify_states(&self) -> bool {
        self.base().material.set(Material {
            diffuse: Vector4::new(0.0, 0.0, 0.0, 1.0),
            emissive: Vector4::new(0.75, 0.7, 0.7, 1.0),
            ..Material::default()
        });
        verify_states_base(self)
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        let base = self.base();
        base.apply(context);
        let material = base.material.get();
        let mut pipeline = base.pipeline().borrow_mut();
        MaterialStates::disable(pipeline.stage(0));
        MaterialStates::lit(pipeline.states(), false);
        pipeline.set_material(&material);
    }
}
