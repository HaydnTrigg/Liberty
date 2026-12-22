use std::rc::Rc;

use liberty_platform::PrimitiveType;

use crate::materials::shading::SinglePassMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialTexture,
};

pub struct SinglePassTwoMaterial {
    parent: SinglePassMaterial,
}

impl SinglePassTwoMaterial {
    pub fn new() -> SinglePassTwoMaterial {
        SinglePassTwoMaterial {
            parent: SinglePassMaterial::new(),
        }
    }
}

impl Default for SinglePassTwoMaterial {
    fn default() -> Self {
        SinglePassTwoMaterial::new()
    }
}

impl MaterialBase for SinglePassTwoMaterial {
    fn base(&self) -> &MaterialFields {
        self.parent.base()
    }

    fn type_name(&self) -> &str {
        "SinglePassTwoMaterial"
    }

    fn draws_opacity_pass(&self) -> bool {
        false
    }

    fn is_two_sided(&self) -> bool {
        true
    }

    fn opacity(&self) -> f32 {
        self.parent.opacity()
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.parent.load_values(reader);
    }

    fn verify_states(&self) -> bool {
        self.parent.verify_states()
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.parent.apply(context);
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        self.parent.unapply(context);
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
        if base.draw_alpha_tested(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        ) && context.vertices.is_some()
        {
            base.draw_back_faces(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
            );
        }
    }

    fn dispose(&self) {
        self.parent.dispose();
    }
}
