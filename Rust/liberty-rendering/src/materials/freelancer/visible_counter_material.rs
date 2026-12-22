use liberty_platform::PrimitiveType;

use crate::materials::{DrawOptions, MaterialBase, MaterialContext, MaterialFields};

pub struct VisibleCounterMaterial {
    base: MaterialFields,
}

impl VisibleCounterMaterial {
    pub fn new() -> VisibleCounterMaterial {
        VisibleCounterMaterial {
            base: MaterialFields::new(Vec::new()),
        }
    }
}

impl Default for VisibleCounterMaterial {
    fn default() -> Self {
        VisibleCounterMaterial::new()
    }
}

impl MaterialBase for VisibleCounterMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "VisibleCounterMaterial"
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
