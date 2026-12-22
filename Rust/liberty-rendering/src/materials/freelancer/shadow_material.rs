use std::cell::{Cell, RefCell};

use liberty_graphics::{
    CompareFunction, TextureAddress, TextureCoordinateGeneration, TextureTransformFlags,
};
use liberty_platform::PrimitiveType;

use crate::materials::appearance::ShadowTexture;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialStates,
};

pub struct ShadowMaterial {
    base: MaterialFields,
    shadow: RefCell<ShadowTexture>,
    pass_count: Cell<u32>,
}

impl ShadowMaterial {
    pub fn new() -> ShadowMaterial {
        ShadowMaterial {
            base: MaterialFields::new(Vec::new()),
            shadow: RefCell::new(ShadowTexture::new()),
            pass_count: Cell::new(0),
        }
    }
}

impl Default for ShadowMaterial {
    fn default() -> Self {
        ShadowMaterial::new()
    }
}

impl MaterialBase for ShadowMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "ShadowMaterial"
    }

    fn is_translucent(&self) -> bool {
        false
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.shadow
            .borrow_mut()
            .initialize(Some(self.base.services().textures()));
        if let Some(context) = context
            && let Some(material) = context.material.as_ref()
        {
            self.pass_count.set(material.pass_count());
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
        let old_z_function = self.base.pipeline().borrow_mut().states().z_function;
        let stage = if self.pass_count.get() <= 1 {
            1u32
        } else {
            0u32
        };
        let shadow_texture = self.shadow.borrow().texture().clone();
        {
            let mut pipeline = self.base.pipeline().borrow_mut();
            pipeline.set_texture(stage, &shadow_texture);
            if stage == 1 {
                MaterialStates::modulate_current(pipeline.stage(1));
            }
            pipeline.stage(stage).address_u = TextureAddress::Clamp;
            pipeline.stage(stage).address_v = TextureAddress::Clamp;
            pipeline.stage(stage).texture_coordinate_index =
                TextureCoordinateGeneration::CameraSpacePosition.0;
            pipeline.stage(stage).texture_transform_flags = TextureTransformFlags(
                TextureTransformFlags::Count3.0 | TextureTransformFlags::Projected.0,
            );
        }

        if let Some(material) = context.material.as_ref() {
            material.render(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
                options,
            );
        }
        if self.pass_count.get() > 1 {
            {
                let mut pipeline = self.base.pipeline().borrow_mut();
                pipeline.states().lighting = false;
                pipeline.states().z_function = CompareFunction::LessEqual;
            }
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

        let mut pipeline = self.base.pipeline().borrow_mut();
        pipeline.stage(stage).texture_coordinate_index = stage;
        pipeline.stage(stage).texture_transform_flags = TextureTransformFlags::Disable;
        pipeline.states().z_function = old_z_function;
        pipeline.states().lighting = true;
    }

    fn dispose(&self) {
        self.shadow.borrow_mut().release();
        self.base.dispose();
    }
}
