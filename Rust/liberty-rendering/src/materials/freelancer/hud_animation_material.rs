use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_graphics::TextureTransformFlags;
use liberty_graphics::numerics::Matrix4x4;
use liberty_platform::{DacomCrc, PrimitiveType};

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    DrawOptions, MaterialAnimationInstance, MaterialBase, MaterialContext, MaterialFields,
    MaterialReader, MaterialStates, MaterialTexture,
};

pub struct HudAnimationMaterial {
    parent: StandardMaterial,
    animation: RefCell<Option<Rc<MaterialAnimationInstance>>>,
    animate: Cell<bool>,
}

impl HudAnimationMaterial {
    pub fn new() -> HudAnimationMaterial {
        HudAnimationMaterial {
            parent: StandardMaterial::new(),
            animation: RefCell::new(None),
            animate: Cell::new(false),
        }
    }

    fn refresh_animation(&self) {
        let base = self.base();
        self.animate.set(base.services().library().hud_animation());
        let Some(animations) = base.services().animations() else {
            return;
        };
        if !self.animate.get() {
            let animation = self.animation.borrow_mut().take();
            if let Some(animation) = animation {
                animation.dispose();
            }
        } else if self.animation.borrow().is_none() {
            let created = animations.create_instance(DacomCrc::compute_str(&base.name()));
            *self.animation.borrow_mut() = created;
        }
    }
}

impl Default for HudAnimationMaterial {
    fn default() -> Self {
        HudAnimationMaterial::new()
    }
}

impl MaterialBase for HudAnimationMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "HUDAnimMaterial"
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

    fn update(&self, seconds: f32) {
        self.base().update(seconds);
        self.refresh_animation();
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        if !self.animate.get() {
            return;
        }
        let base = self.base();
        base.apply(context);
        base.set_stage_texture(0, base.texture(0));
        {
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), base.alpha_blend.get());
        }
        let animation = self.animation.borrow().clone();
        if let Some(animation) = animation {
            let mut transform = Matrix4x4::IDENTITY;
            if animation.try_get_transform(&mut transform) {
                let mut pipeline = base.pipeline().borrow_mut();
                pipeline.stage(0).texture_transform_flags = TextureTransformFlags::Count2;
                pipeline.set_texture_transform(0, transform);
            }
        }
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if !self.animate.get() {
            return;
        }
        let base = self.base();
        if self.animation.borrow().is_some() {
            base.pipeline()
                .borrow_mut()
                .stage(0)
                .texture_transform_flags = TextureTransformFlags::Disable;
        }
        base.unapply(context);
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
        if !self.animate.get() || !options.prebound {
            return;
        }
        self.base().draw(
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
        self.base().dispose();
    }
}
