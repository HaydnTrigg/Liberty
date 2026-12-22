use std::rc::Rc;

use liberty_graphics::Material;
use liberty_platform::PrimitiveType;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::freelancer::root_value::RootValue;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct CloakMaterial {
    parent: StandardMaterial,
}

impl CloakMaterial {
    pub fn new() -> CloakMaterial {
        CloakMaterial {
            parent: StandardMaterial::new(),
        }
    }
}

impl Default for CloakMaterial {
    fn default() -> Self {
        CloakMaterial::new()
    }
}

impl MaterialBase for CloakMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "CloakMaterial"
    }

    fn is_translucent(&self) -> bool {
        true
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

    fn load_ambient(&self, reader: &MaterialReader) {
        self.base()
            .with_material(|material| reader.color4("Ac", &mut material.ambient));
    }

    fn verify_states(&self) -> bool {
        true
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        let base = self.base();
        let mut alpha = 1.0f32;
        let mut value = 0.0f32;
        if let Some(context) = context
            && RootValue::try_get_float(base.services(), context.instance.as_ref(), &mut value)
        {
            alpha = value;
        }

        if let Some(context) = context
            && context.material.is_some()
        {
            context.required_material().apply(Some(context));
            let mut material = Material::default();
            base.pipeline().borrow().get_material(&mut material);
            base.material.set(material);
            alpha *= material.diffuse.w;
        } else {
            self.parent.set_disabled_texture();
        }

        base.with_material(|material| material.diffuse.w = alpha);
        let material = base.material.get();
        base.pipeline().borrow_mut().set_material(&material);

        base.alpha_blend.set(alpha < 1.0);
        MaterialStates::lit(
            base.pipeline().borrow_mut().states(),
            base.alpha_blend.get(),
        );
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if let Some(context) = context
            && context.material.is_some()
        {
            context.required_material().unapply(Some(context));
        }
    }

    fn render(
        &self,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        mut options: DrawOptions,
    ) {
        if context.material.is_none() {
            return;
        }
        if self.base().alpha_blend.get() {
            options = DrawOptions {
                no_alpha_test: true,
                ..options
            };
        }
        context.required_material().render(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
    }
}
