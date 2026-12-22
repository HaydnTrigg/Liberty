use liberty_platform::PrimitiveType;

use crate::materials::shading::EcEtMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader,
};

pub struct EcEtTwoMaterial {
    parent: EcEtMaterial,
}

impl EcEtTwoMaterial {
    pub fn new() -> EcEtTwoMaterial {
        EcEtTwoMaterial {
            parent: EcEtMaterial::new(),
        }
    }
}

impl Default for EcEtTwoMaterial {
    fn default() -> Self {
        EcEtTwoMaterial::new()
    }
}

impl MaterialBase for EcEtTwoMaterial {
    fn base(&self) -> &MaterialFields {
        self.parent.base()
    }

    fn type_name(&self) -> &str {
        "EcEtTwo"
    }

    fn draws_opacity_pass(&self) -> bool {
        false
    }

    fn is_two_sided(&self) -> bool {
        true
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
