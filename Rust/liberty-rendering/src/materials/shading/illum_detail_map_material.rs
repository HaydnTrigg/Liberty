use std::rc::Rc;

use liberty_graphics::{CompareFunction, ScopedState};
use liberty_platform::PrimitiveType;

use crate::materials::shading::TwoPassDetailMapMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct IllumDetailMapMaterial {
    parent: TwoPassDetailMapMaterial,
}

impl IllumDetailMapMaterial {
    pub fn new() -> IllumDetailMapMaterial {
        IllumDetailMapMaterial {
            parent: TwoPassDetailMapMaterial::new(),
        }
    }

    fn apply_pass(&self, pass: u32) {
        let parent = &self.parent;
        let base = &parent.base;
        match pass {
            0 => {
                let material = base.material.get();
                base.pipeline().borrow_mut().set_material(&material);
                base.set_stage_texture(0, base.texture(TwoPassDetailMapMaterial::DIFFUSE));
                MaterialStates::modulate(base.pipeline().borrow_mut().stage(0));
                let mut next_stage = 1;
                if parent.use_detail_stage.get() {
                    base.set_stage_texture(1, base.texture(TwoPassDetailMapMaterial::DETAIL0));
                    {
                        let mut pipeline = base.pipeline().borrow_mut();
                        MaterialStates::detail(pipeline.stage(1));
                        pipeline.stage(1).texture_coordinate_index = 0;
                    }
                    base.set_stage_tile_rate(1, parent.tile_rate0.get());
                    next_stage = 2;
                }
                let mut pipeline = base.pipeline().borrow_mut();
                MaterialStates::disable(pipeline.stage(next_stage));
                MaterialStates::lit(pipeline.states(), false);
            }
            1 => {
                {
                    let mut pipeline = base.pipeline().borrow_mut();
                    MaterialStates::select_texture(pipeline.stage(0));
                    MaterialStates::detail(pipeline.stage(1));
                    MaterialStates::disable(pipeline.stage(2));
                    MaterialStates::unlit(pipeline.states(), true);
                }
                base.set_stage_texture(1, base.texture(TwoPassDetailMapMaterial::DETAIL1));
                base.set_stage_tile_rate(1, parent.tile_rate1.get());
            }
            _ => {}
        }
    }
}

impl Default for IllumDetailMapMaterial {
    fn default() -> Self {
        IllumDetailMapMaterial::new()
    }
}

impl MaterialBase for IllumDetailMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "IllumDetailMapMaterial"
    }

    fn pass_count(&self) -> u32 {
        self.parent.pass_count()
    }

    fn is_translucent(&self) -> bool {
        self.parent.is_translucent()
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.parent.load_values(reader);
    }

    fn verify_states(&self) -> bool {
        let parent = &self.parent;
        let base = &parent.base;
        let mut result = true;
        parent.current_pass_count.set(2);
        parent.update_use_detail_maps();
        self.verify_textures();
        let mut pass0_verified = false;
        let mut pass1_verified = false;
        parent.use_detail_stage.set(true);
        if parent.use_detail_maps.get() {
            self.apply_pass(0);
            pass0_verified = base.pipeline().borrow().verify_state();
            self.apply_pass(1);
            pass1_verified = base.pipeline().borrow().verify_state();
        }
        parent
            .use_detail_stage
            .set(pass0_verified && pass1_verified);
        if !pass0_verified || !pass1_verified || !parent.use_detail_maps.get() {
            parent.current_pass_count.set(1);
            parent.use_detail_stage.set(pass0_verified);
            if !pass0_verified || !parent.use_detail_maps.get() {
                base.disconnect_texture(base.texture(TwoPassDetailMapMaterial::DETAIL0));
                parent.use_detail_stage.set(false);
                parent.use_detail_maps.set(false);
                self.apply_pass(0);
                result = base.pipeline().borrow().verify_state();
            }
        }
        self.unapply(None);
        result
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.parent.apply(context);
    }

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
        let base = &self.parent.base;
        let pipeline = base.pipeline();
        if self.parent.current_pass_count.get() == 1 {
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
        } else {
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
            pipeline.borrow_mut().states().alpha_test_enable = true;
            let _alpha_reference =
                ScopedState::new(pipeline, |states| &mut states.alpha_reference, 1);
            let _alpha_function = ScopedState::new(
                pipeline,
                |states| &mut states.alpha_function,
                CompareFunction::Greater,
            );
            let _z_function = ScopedState::new(
                pipeline,
                |states| &mut states.z_function,
                CompareFunction::LessEqual,
            );
            let _z_write = ScopedState::new(pipeline, |states| &mut states.z_write_enable, false);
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
