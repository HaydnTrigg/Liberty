use std::cell::Cell;
use std::rc::Rc;

use liberty_graphics::numerics::Vector4;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

pub struct ColorizeMaterial {
    parent: StandardMaterial,
    alpha: Cell<f32>,
    uses_own_texture: Cell<bool>,
}

impl ColorizeMaterial {
    pub fn new() -> ColorizeMaterial {
        ColorizeMaterial {
            parent: StandardMaterial::new(),
            alpha: Cell::new(1.0),
            uses_own_texture: Cell::new(false),
        }
    }

    pub fn uses_own_texture(&self) -> bool {
        self.uses_own_texture.get()
    }

    pub fn set_uses_own_texture(&self, value: bool) {
        self.uses_own_texture.set(value);
    }

    pub fn set_color(&self, value: Vector4) {
        self.parent.base.with_material(|material| {
            material.ambient = Vector4::new(value.x, value.y, value.z, 1.0)
        });
        self.alpha.set(value.w);
    }
}

impl Default for ColorizeMaterial {
    fn default() -> Self {
        ColorizeMaterial::new()
    }
}

impl MaterialBase for ColorizeMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "ColorizeMaterial"
    }

    fn is_translucent(&self) -> bool {
        self.base().alpha_blend.get() || self.alpha.get() < 1.0
    }

    fn opacity(&self) -> f32 {
        self.parent.opacity()
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn verify_states(&self) -> bool {
        true
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        let base = self.base();
        let mut opacity = self.alpha.get();
        if !self.uses_own_texture.get() {
            let Some(group) = context.and_then(|context| context.material.as_ref()) else {
                return;
            };
            group.apply(context);
            opacity *= group.opacity();
        } else {
            self.parent.set_disabled_texture();
        }

        base.with_material(|material| material.diffuse.w = opacity);
        let material = base.material.get();
        let mut pipeline = base.pipeline().borrow_mut();
        pipeline.set_material(&material);
        MaterialStates::lit(pipeline.states(), material.diffuse.w < 1.0);
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if let Some(context) = context
            && context.material.is_some()
        {
            context.required_material().unapply(Some(context));
        }
    }

    fn load_ambient(&self, reader: &MaterialReader) {
        let mut color = Vector4::default();
        if reader.color4("Ac", &mut color) {
            self.set_color(color);
        }
    }

    fn load_values(&self, reader: &MaterialReader) {
        StandardMaterial::load_values(self, reader);
        let mut options = 0u32;
        if reader.uint("flcopt", &mut options) {
            self.set_uses_own_texture((options & 1) != 0);
        }
    }
}
