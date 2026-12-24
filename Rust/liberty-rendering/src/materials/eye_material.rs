use std::rc::Rc;

use liberty_graphics::TextureTransformFlags;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
    UVBone, UVBoneContext, load_lighting,
};
use glam::{Mat4, Vec4};

pub struct EyeMaterial {
    base: MaterialFields,
}

impl EyeMaterial {
    pub const TYPE: &'static str = "EyeMaterial";

    pub fn new() -> EyeMaterial {
        EyeMaterial {
            base: MaterialFields::new(vec![MaterialTexture::clamped()]),
        }
    }

    fn get_uv_offset(
        bone_context: &UVBoneContext,
        bone: &UVBone,
        u_offset: &mut f32,
        v_offset: &mut f32,
    ) -> bool {
        let mut look = bone_context.bone_transform.get().matrix3.z_axis;
        if let Some(parent) = bone_context
            .bone_instance
            .borrow()
            .as_ref()
            .and_then(|instance| instance.parent())
        {
            look = parent.transform().matrix3.transpose() * look;
        }
        bone.get_uv_offset(look, u_offset, v_offset)
    }
}

impl Default for EyeMaterial {
    fn default() -> Self {
        EyeMaterial::new()
    }
}

impl MaterialBase for EyeMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        Self::TYPE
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

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        self.base.set_stage_texture(0, self.base.texture(0));
        {
            let mut pipeline = self.base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), self.base.alpha_blend.get());
        }
        let Some(bone_context) = context
            .and_then(|context| context.component_context.as_ref())
            .and_then(|component| component.downcast_ref::<UVBoneContext>())
        else {
            return;
        };
        let Some(uv_bone) = bone_context.uv_bone.get() else {
            return;
        };
        let mut u_offset = 0.0;
        let mut v_offset = 0.0;
        if Self::get_uv_offset(bone_context, &uv_bone, &mut u_offset, &mut v_offset) {
            let mut pipeline = self.base.pipeline().borrow_mut();
            pipeline.stage(0).texture_transform_flags = TextureTransformFlags::Count2;
            pipeline.set_texture_transform(
                0,
                Mat4::from_cols(
                    Vec4::X,
                    Vec4::Y,
                    Vec4::new(u_offset, v_offset, 1.0, 0.0),
                    Vec4::W,
                ),
            );
        }
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if context.is_some() {
            self.base
                .pipeline()
                .borrow_mut()
                .stage(0)
                .texture_transform_flags = TextureTransformFlags::Disable;
            self.base.set_color_vertex(context, false);
        }
    }
}
