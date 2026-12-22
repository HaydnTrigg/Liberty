use std::rc::Rc;

use liberty_graphics::ScopedState;
use liberty_graphics::numerics::Vector4;
use liberty_platform::PrimitiveType;

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct ExclusionZoneMaterial {
    parent: StandardMaterial,
}

impl ExclusionZoneMaterial {
    pub fn new() -> ExclusionZoneMaterial {
        ExclusionZoneMaterial {
            parent: StandardMaterial::new(),
        }
    }
}

impl Default for ExclusionZoneMaterial {
    fn default() -> Self {
        ExclusionZoneMaterial::new()
    }
}

impl MaterialBase for ExclusionZoneMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "ExclusionZoneMaterial"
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

    fn apply(&self, _context: Option<&MaterialContext>) {
        let base = self.base();
        base.set_stage_texture(0, base.texture(0));
        let mut pipeline = base.pipeline().borrow_mut();
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        MaterialStates::lit(pipeline.states(), true);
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
        let _ambient = ScopedState::new(base.pipeline(), |states| &mut states.ambient, 0xFFFFFFFF);
        if let Some(color) = base
            .services()
            .instances()
            .and_then(|instances| instances.try_get_appearance_color(context.instance.as_ref()))
        {
            base.with_material(|material| {
                material.diffuse.w = color.opacity;
                material.ambient = Vector4::new(
                    color.color.x,
                    color.color.y,
                    color.color.z,
                    material.ambient.w,
                );
            });
        }
        let material = base.material.get();
        base.pipeline().borrow_mut().set_material(&material);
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
