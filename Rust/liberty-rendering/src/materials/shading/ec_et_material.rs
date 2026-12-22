use liberty_graphics::BlendFactor;
use liberty_graphics::numerics::Vector4;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

pub struct EcEtMaterial {
    base: MaterialFields,
}

impl EcEtMaterial {
    pub fn new() -> EcEtMaterial {
        let material = EcEtMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new()]),
        };
        material
            .base
            .with_material(|values| values.emissive = Vector4::new(1.0, 1.0, 1.0, 0.0));
        material
    }
}

impl Default for EcEtMaterial {
    fn default() -> Self {
        EcEtMaterial::new()
    }
}

impl MaterialBase for EcEtMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "EcEt"
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.base
            .with_material(|values| reader.color("Ec", &mut values.emissive));
        reader.texture("Et", self.base.texture(0), true);
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        self.base.set_stage_texture(0, self.base.texture(0));
        let mut pipeline = self.base.pipeline().borrow_mut();
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        MaterialStates::blend(pipeline.states(), true, BlendFactor::One, BlendFactor::One);
    }
}
