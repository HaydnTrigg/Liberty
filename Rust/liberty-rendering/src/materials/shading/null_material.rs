use liberty_platform::PrimitiveType;

use crate::materials::{DrawOptions, MaterialBase, MaterialContext, MaterialFields};

pub struct NullMaterial {
    base: MaterialFields,
}

impl NullMaterial {
    pub fn new() -> NullMaterial {
        NullMaterial {
            base: MaterialFields::new(Vec::new()),
        }
    }
}

impl Default for NullMaterial {
    fn default() -> Self {
        NullMaterial::new()
    }
}

impl MaterialBase for NullMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "NullMaterial"
    }

    fn is_translucent(&self) -> bool {
        false
    }

    fn verify_states(&self) -> bool {
        true
    }

    fn apply(&self, _context: Option<&MaterialContext>) {}

    fn unapply(&self, _context: Option<&MaterialContext>) {}

    fn render(
        &self,
        _context: &MaterialContext,
        _primitive_type: PrimitiveType,
        _start_vertex: i32,
        _vertex_count: i32,
        _start_index: i32,
        _index_count: i32,
        _options: DrawOptions,
    ) {
    }
}
