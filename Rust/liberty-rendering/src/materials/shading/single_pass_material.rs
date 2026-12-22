use std::cell::RefCell;
use std::rc::Rc;

use liberty_graphics::TextureTransformFlags;
use liberty_graphics::numerics::Matrix4x4;
use liberty_platform::{DacomCrc, PrimitiveType};

use crate::materials::{
    DrawOptions, MaterialAnimationInstance, MaterialBase, MaterialContext, MaterialFields,
    MaterialReader, MaterialStates, MaterialTexture, load_lighting, verify_states_base,
};

pub struct SinglePassMaterial {
    base: MaterialFields,
    animation: RefCell<Option<Rc<MaterialAnimationInstance>>>,
}

impl SinglePassMaterial {
    pub fn new() -> SinglePassMaterial {
        SinglePassMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new()]),
            animation: RefCell::new(None),
        }
    }
}

impl Default for SinglePassMaterial {
    fn default() -> Self {
        SinglePassMaterial::new()
    }
}

impl MaterialBase for SinglePassMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "SinglePassMaterial"
    }

    fn opacity(&self) -> f32 {
        self.base.material.get().diffuse.w
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(0).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        load_lighting(self, reader);
        reader.texture("Dt", self.base.texture(0), true);
    }

    fn verify_states(&self) -> bool {
        if let Some(animations) = self.base.services().animations() {
            let old = self.animation.borrow().clone();
            if let Some(old) = old {
                old.dispose();
            }
            *self.animation.borrow_mut() =
                animations.create_instance(DacomCrc::compute_str(&self.base.name()));
        }
        verify_states_base(self)
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        self.base.set_stage_texture(0, self.base.texture(0));
        {
            let mut pipeline = self.base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), self.base.alpha_blend.get());
        }
        let animation = self.animation.borrow().clone();
        if let Some(animation) = animation {
            let mut transform = Matrix4x4::IDENTITY;
            if animation.try_get_transform(&mut transform) {
                let mut pipeline = self.base.pipeline().borrow_mut();
                pipeline.stage(0).texture_transform_flags = TextureTransformFlags::Count2;
                pipeline.set_texture_transform(0, transform);
            }
        }
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if self.animation.borrow().is_some() {
            self.base
                .pipeline()
                .borrow_mut()
                .stage(0)
                .texture_transform_flags = TextureTransformFlags::Disable;
        }
        self.base.unapply(context);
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
        self.base.draw_alpha_tested(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
    }

    fn dispose(&self) {
        let animation = self.animation.borrow_mut().take();
        if let Some(animation) = animation {
            animation.dispose();
        }
        self.base.dispose();
    }
}
