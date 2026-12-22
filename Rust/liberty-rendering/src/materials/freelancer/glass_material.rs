use std::rc::Rc;

use liberty_graphics::CullMode;
use liberty_platform::PrimitiveType;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct GlassMaterial {
    parent: StandardMaterial,
}

impl GlassMaterial {
    pub const TYPE: &'static str = "GlassMaterial";

    pub const MINIMUM_OPACITY: f32 = 0.8;

    pub fn new() -> GlassMaterial {
        GlassMaterial {
            parent: StandardMaterial::new(),
        }
    }
}

impl Default for GlassMaterial {
    fn default() -> Self {
        GlassMaterial::new()
    }
}

impl MaterialBase for GlassMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        Self::TYPE
    }

    fn is_translucent(&self) -> bool {
        false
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
        base.with_material(|material| {
            if material.diffuse.w < Self::MINIMUM_OPACITY {
                material.diffuse.w = Self::MINIMUM_OPACITY;
                material.ambient.w = Self::MINIMUM_OPACITY;
            }
        });
        base.apply(context);
        base.set_stage_texture(0, base.texture(0));
        let mut pipeline = base.pipeline().borrow_mut();
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        MaterialStates::lit(pipeline.states(), false);
    }

    fn render(
        &self,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) {
        let base = self.base();
        base.pipeline().borrow_mut().states().cull_mode = CullMode::CounterClockwise;
        let drawn = base.draw(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
        base.pipeline().borrow_mut().states().cull_mode = CullMode::Clockwise;
        if drawn {
            MaterialStates::lit(base.pipeline().borrow_mut().states(), true);
            base.draw(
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
}
