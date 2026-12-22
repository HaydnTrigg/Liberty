use liberty_graphics::{CompareFunction, ScopedState};
use liberty_platform::PrimitiveType;

use crate::materials::{DrawOptions, MaterialBase, MaterialContext, MaterialFields};

pub struct BackdropMaterial {
    base: MaterialFields,
    backdrop: bool,
}

impl BackdropMaterial {
    pub fn new(backdrop: bool) -> BackdropMaterial {
        BackdropMaterial {
            base: MaterialFields::new(Vec::new()),
            backdrop,
        }
    }
}

impl MaterialBase for BackdropMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        if self.backdrop {
            "BackdropMaterial"
        } else {
            "StarsphereMaterial"
        }
    }

    fn is_translucent(&self) -> bool {
        false
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        if let Some(context) = context
            && context.material.is_some()
        {
            context.required_material().apply(Some(context));
        }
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
        options: DrawOptions,
    ) {
        if context.material.is_none() {
            return;
        }
        let pipeline = self.base.pipeline();
        let _z_enable = ScopedState::new(pipeline, |states| &mut states.z_enable, false);
        let _z_write_enable =
            ScopedState::new(pipeline, |states| &mut states.z_write_enable, false);
        let _z_function = ScopedState::new(
            pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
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
