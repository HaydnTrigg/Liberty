use std::rc::Rc;

use liberty_graphics::{CompareFunction, ScopedState};
use liberty_platform::PrimitiveType;

use crate::materials::shading::TwoPassDetailMapMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};

pub struct Masked2DetailMapMaterial {
    parent: TwoPassDetailMapMaterial,
}

impl Masked2DetailMapMaterial {
    pub fn new() -> Masked2DetailMapMaterial {
        Masked2DetailMapMaterial {
            parent: TwoPassDetailMapMaterial::new(),
        }
    }

    fn apply_pass(&self, pass: u32) {
        let parent = &self.parent;
        let base = &parent.base;
        if parent.current_pass_count.get() == 1 {
            let material = base.material.get();
            base.pipeline().borrow_mut().set_material(&material);
            base.set_stage_texture(0, base.texture(TwoPassDetailMapMaterial::DIFFUSE));
            let mut pipeline = base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), false);
            return;
        }
        match pass {
            0 => {
                let material = base.material.get();
                base.pipeline().borrow_mut().set_material(&material);
                base.set_stage_texture(0, base.texture(TwoPassDetailMapMaterial::DIFFUSE));
                base.set_stage_texture(1, base.texture(TwoPassDetailMapMaterial::DETAIL0));
                {
                    let mut pipeline = base.pipeline().borrow_mut();
                    MaterialStates::modulate(pipeline.stage(0));
                    MaterialStates::detail(pipeline.stage(1));
                    MaterialStates::disable(pipeline.stage(2));
                    MaterialStates::lit(pipeline.states(), false);
                    pipeline.stage(1).texture_coordinate_index = 0;
                }
                base.set_stage_tile_rate(1, parent.tile_rate0.get());
            }
            1 => {
                {
                    let mut pipeline = base.pipeline().borrow_mut();
                    MaterialStates::detail(pipeline.stage(1));
                    MaterialStates::disable(pipeline.stage(2));
                    MaterialStates::lit(pipeline.states(), true);
                }
                base.set_stage_texture(1, base.texture(TwoPassDetailMapMaterial::DETAIL1));
                base.pipeline()
                    .borrow_mut()
                    .stage(1)
                    .texture_coordinate_index = 0;
                base.set_stage_tile_rate(1, parent.tile_rate1.get());
            }
            _ => {}
        }
    }
}

impl Default for Masked2DetailMapMaterial {
    fn default() -> Self {
        Masked2DetailMapMaterial::new()
    }
}

impl MaterialBase for Masked2DetailMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "Masked2DetailMapMaterial"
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
        parent.current_pass_count.set(2);
        parent.update_use_detail_maps();
        self.verify_textures();
        parent.use_detail_stage.set(true);
        self.apply_pass(0);
        let pass0_verified = base.pipeline().borrow().verify_state();
        self.apply_pass(1);
        let mut result = base.pipeline().borrow().verify_state();
        let pass1_verified = result;
        parent
            .use_detail_stage
            .set(pass0_verified && pass1_verified);
        if !pass0_verified || !pass1_verified || !parent.use_detail_maps.get() {
            base.disconnect_texture(base.texture(TwoPassDetailMapMaterial::DETAIL0));
            parent.use_detail_stage.set(false);
            parent.use_detail_maps.set(false);
            parent.current_pass_count.set(1);
            self.apply_pass(0);
            result = base.pipeline().borrow().verify_state();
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
