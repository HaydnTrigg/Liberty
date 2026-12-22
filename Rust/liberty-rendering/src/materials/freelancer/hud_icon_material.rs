use std::rc::Rc;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

pub struct HudIconMaterial {
    parent: StandardMaterial,
}

impl HudIconMaterial {
    pub fn new() -> HudIconMaterial {
        HudIconMaterial {
            parent: StandardMaterial::new(),
        }
    }
}

impl Default for HudIconMaterial {
    fn default() -> Self {
        HudIconMaterial::new()
    }
}

impl MaterialBase for HudIconMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "HUDIconMaterial"
    }

    fn applies_per_primitive(&self) -> bool {
        true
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

    fn apply(&self, context: Option<&MaterialContext>) {
        let base = self.base();
        base.set_stage_texture(0, base.texture(0));
        {
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
        }
        if let Some(context) = context
            && let Some(color) = base
                .services()
                .instances()
                .and_then(|instances| instances.try_get_appearance_color(context.instance.as_ref()))
        {
            base.with_material(|material| {
                material.ambient = color.color;
                material.diffuse.w = color.opacity;
            });
        }
        let material = base.material.get();
        let mut pipeline = base.pipeline().borrow_mut();
        pipeline.set_material(&material);
        MaterialStates::lit(
            pipeline.states(),
            material.diffuse.w < 1.0 || base.alpha_blend.get(),
        );
    }
}
