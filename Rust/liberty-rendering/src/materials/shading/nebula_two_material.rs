use std::rc::Rc;

use liberty_platform::PrimitiveType;

use crate::materials::shading::NebulaMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialTexture,
};

pub struct NebulaTwoMaterial {
    parent: NebulaMaterial,
}

impl NebulaTwoMaterial {
    pub fn new() -> NebulaTwoMaterial {
        NebulaTwoMaterial {
            parent: NebulaMaterial::new(),
        }
    }
}

impl Default for NebulaTwoMaterial {
    fn default() -> Self {
        NebulaTwoMaterial::new()
    }
}

impl MaterialBase for NebulaTwoMaterial {
    fn base(&self) -> &MaterialFields {
        self.parent.base()
    }

    fn type_name(&self) -> &str {
        "NebulaTwo"
    }

    fn is_translucent(&self) -> bool {
        self.parent.is_translucent()
    }

    fn draws_opacity_pass(&self) -> bool {
        false
    }

    fn is_two_sided(&self) -> bool {
        true
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.parent.load_values(reader);
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.parent.apply(context);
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
        self.base().draw_two_sided(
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
