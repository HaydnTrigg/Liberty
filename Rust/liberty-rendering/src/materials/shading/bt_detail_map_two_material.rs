use std::rc::Rc;

use liberty_platform::PrimitiveType;

use crate::materials::shading::BtDetailMapMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialTexture,
};

pub struct BtDetailMapTwoMaterial {
    parent: BtDetailMapMaterial,
}

impl BtDetailMapTwoMaterial {
    pub fn new() -> BtDetailMapTwoMaterial {
        BtDetailMapTwoMaterial {
            parent: BtDetailMapMaterial::new(),
        }
    }
}

impl Default for BtDetailMapTwoMaterial {
    fn default() -> Self {
        BtDetailMapTwoMaterial::new()
    }
}

impl MaterialBase for BtDetailMapTwoMaterial {
    fn base(&self) -> &MaterialFields {
        self.parent.base()
    }

    fn type_name(&self) -> &str {
        "BtDetailMapTwoMaterial"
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
