use std::cell::RefCell;
use std::rc::Rc;

use liberty_graphics::numerics::Matrix4x4;
use liberty_graphics::{CompareFunction, ScopedState, TextureTransformFlags};
use liberty_platform::{DacomCrc, PrimitiveType};

use crate::materials::freelancer::StandardMaterial;
use crate::materials::{
    DrawOptions, MaterialAnimationInstance, MaterialBase, MaterialContext, MaterialFields,
    MaterialReader, MaterialStates, MaterialTexture, verify_states_base,
};

pub struct PlanetWaterMaterial {
    parent: StandardMaterial,
    animation: RefCell<Option<Rc<MaterialAnimationInstance>>>,
}

impl PlanetWaterMaterial {
    pub fn new() -> PlanetWaterMaterial {
        PlanetWaterMaterial {
            parent: StandardMaterial::new(),
            animation: RefCell::new(None),
        }
    }
}

impl Default for PlanetWaterMaterial {
    fn default() -> Self {
        PlanetWaterMaterial::new()
    }
}

impl MaterialBase for PlanetWaterMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "PlanetWaterMaterial"
    }

    fn is_translucent(&self) -> bool {
        false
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

    fn verify_states(&self) -> bool {
        if let Some(animations) = self.base().services().animations() {
            let old = self.animation.borrow().clone();
            if let Some(old) = old {
                old.dispose();
            }
            *self.animation.borrow_mut() =
                animations.create_instance(DacomCrc::compute_str(&self.base().name()));
        }
        verify_states_base(self)
    }

    fn apply(&self, context: Option<&MaterialContext>) {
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
        let base = self.base();
        let _z_write_enable =
            ScopedState::new(base.pipeline(), |states| &mut states.z_write_enable, false);
        let _z_function = ScopedState::new(
            base.pipeline(),
            |states| &mut states.z_function,
            CompareFunction::LessEqual,
        );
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

    fn dispose(&self) {
        let animation = self.animation.borrow_mut().take();
        if let Some(animation) = animation {
            animation.dispose();
        }
        self.base().dispose();
    }
}
