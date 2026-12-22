use std::cell::Cell;
use std::rc::Rc;

use liberty_graphics::{CompareFunction, ScopedState, TextureTransformFlags};
use liberty_platform::PrimitiveType;

use crate::materials::shading::DetailMapMaterialBase;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct DetailMap2Dm1Msk2PassMaterial {
    parent: DetailMapMaterialBase,
    pass_count: Cell<u32>,
    detail_enabled: Cell<bool>,
    use_detail_stage: Cell<bool>,
}

impl DetailMap2Dm1Msk2PassMaterial {
    pub fn new() -> DetailMap2Dm1Msk2PassMaterial {
        DetailMap2Dm1Msk2PassMaterial {
            parent: DetailMapMaterialBase::new("Dm1"),
            pass_count: Cell::new(2),
            detail_enabled: Cell::new(true),
            use_detail_stage: Cell::new(true),
        }
    }

    fn apply_pass(&self, pass: u32) {
        let base = self.base();
        if self.pass_count.get() == 1 {
            let material = base.material.get();
            base.pipeline().borrow_mut().set_material(&material);
            base.set_stage_texture(0, base.texture(DetailMapMaterialBase::DIFFUSE));
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), false);
            return;
        }
        if pass == 0 {
            let material = base.material.get();
            base.pipeline().borrow_mut().set_material(&material);
            base.set_stage_texture(0, base.texture(DetailMapMaterialBase::DIFFUSE));
            MaterialStates::modulate(base.pipeline().borrow_mut().stage(0));
            let mut next_stage = 1;
            if self.use_detail_stage.get() {
                base.set_stage_texture(1, base.texture(DetailMapMaterialBase::DETAIL));
                {
                    let mut pipeline = base.pipeline().borrow_mut();
                    MaterialStates::detail(pipeline.stage(1));
                    pipeline.stage(1).texture_coordinate_index = 0;
                }
                base.set_stage_tile_rate(1, self.parent.tile_rate.get());
                next_stage = 2;
            }
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::disable(pipeline.stage(next_stage));
            MaterialStates::lit(pipeline.states(), false);
        } else if pass == 1 && self.use_detail_stage.get() {
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), true);
            pipeline.stage(1).texture_transform_flags = TextureTransformFlags::Disable;
        }
    }
}

impl Default for DetailMap2Dm1Msk2PassMaterial {
    fn default() -> Self {
        DetailMap2Dm1Msk2PassMaterial::new()
    }
}

impl MaterialBase for DetailMap2Dm1Msk2PassMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "DetailMap2Dm1Msk2PassMaterial"
    }

    fn pass_count(&self) -> u32 {
        self.pass_count.get()
    }

    fn is_translucent(&self) -> bool {
        false
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.parent.load_values(reader);
    }

    fn verify_states(&self) -> bool {
        let base = self.base();
        self.pass_count.set(2);
        self.detail_enabled
            .set(base.services().library().detail_texture());
        self.verify_textures();
        self.use_detail_stage.set(true);
        self.apply_pass(0);
        let first_pass_verified = base.pipeline().borrow().verify_state();
        self.apply_pass(1);
        let mut result = base.pipeline().borrow().verify_state();
        self.use_detail_stage.set(first_pass_verified && result);
        if !self.use_detail_stage.get() || !self.detail_enabled.get() {
            base.disconnect_texture(base.texture(DetailMapMaterialBase::DETAIL));
            self.use_detail_stage.set(false);
            self.detail_enabled.set(false);
            self.pass_count.set(1);
            self.apply_pass(0);
            result = base.pipeline().borrow().verify_state();
        }
        self.unapply(None);
        result
    }

    fn apply(&self, _context: Option<&MaterialContext>) {}

    fn unapply(&self, context: Option<&MaterialContext>) {
        self.parent.unapply(context);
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
        let pipeline = base.pipeline();
        if self.pass_count.get() == 1 {
            {
                let _alpha_test =
                    ScopedState::new(pipeline, |states| &mut states.alpha_test_enable, false);
                self.apply_pass(0);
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
            self.unapply(None);
            return;
        }

        {
            let _alpha_test =
                ScopedState::new(pipeline, |states| &mut states.alpha_test_enable, true);
            let _alpha_reference =
                ScopedState::new(pipeline, |states| &mut states.alpha_reference, 254);
            let _alpha_function = ScopedState::new(
                pipeline,
                |states| &mut states.alpha_function,
                CompareFunction::Less,
            );
            self.apply_pass(0);
            base.draw(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
                options,
            );

            {
                let mut borrowed = pipeline.borrow_mut();
                borrowed.states().alpha_reference = 1;
                borrowed.states().alpha_function = CompareFunction::Greater;
            }
            let _z_function = ScopedState::new(
                pipeline,
                |states| &mut states.z_function,
                CompareFunction::LessEqual,
            );
            self.apply_pass(1);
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
        self.unapply(None);
    }
}
