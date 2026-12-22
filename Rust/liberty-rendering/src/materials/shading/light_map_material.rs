use std::rc::Rc;

use liberty_graphics::{BlendFactor, CompareFunction, ScopedState};
use liberty_platform::PrimitiveType;

use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct LightMapMaterial {
    base: MaterialFields,
}

impl LightMapMaterial {
    pub fn new() -> LightMapMaterial {
        LightMapMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new()]),
        }
    }
}

impl Default for LightMapMaterial {
    fn default() -> Self {
        LightMapMaterial::new()
    }
}

impl MaterialBase for LightMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "LightMap"
    }

    fn is_translucent(&self) -> bool {
        true
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(0).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        reader.texture("Dt", self.base.texture(0), true);
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        self.base.pipeline().borrow_mut().states().color_vertex = false;
        self.base.set_stage_texture(0, self.base.texture(0));
        let mut pipeline = self.base.pipeline().borrow_mut();
        MaterialStates::select_texture(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
        MaterialStates::blend(
            pipeline.states(),
            false,
            BlendFactor::DestinationColor,
            BlendFactor::Zero,
        );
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
        let _z_function = ScopedState::new(
            self.base.pipeline(),
            |states| &mut states.z_function,
            CompareFunction::LessEqual,
        );
        self.base.draw(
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
