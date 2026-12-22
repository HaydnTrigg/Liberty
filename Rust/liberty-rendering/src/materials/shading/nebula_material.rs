use std::rc::Rc;

use liberty_graphics::BlendFactor;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

pub struct NebulaMaterial {
    base: MaterialFields,
}

impl NebulaMaterial {
    pub fn new() -> NebulaMaterial {
        NebulaMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new()]),
        }
    }
}

impl Default for NebulaMaterial {
    fn default() -> Self {
        NebulaMaterial::new()
    }
}

impl MaterialBase for NebulaMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "Nebula"
    }

    fn is_translucent(&self) -> bool {
        true
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(0).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        reader.texture("Dt", self.base.texture(0), true);
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        self.base.set_stage_texture(0, self.base.texture(0));
        let mut pipeline = self.base.pipeline().borrow_mut();
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        MaterialStates::blend(
            pipeline.states(),
            false,
            BlendFactor::SourceAlpha,
            BlendFactor::One,
        );
    }
}
