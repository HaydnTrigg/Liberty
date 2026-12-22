use std::cell::Cell;
use std::rc::Rc;

use crate::materials::shading::DetailMapMaterialBase;
use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

pub struct DetailMapMaterial {
    parent: DetailMapMaterialBase,
    detail_enabled: Cell<bool>,
    use_detail_stage: Cell<bool>,
}

impl DetailMapMaterial {
    pub fn new() -> DetailMapMaterial {
        DetailMapMaterial {
            parent: DetailMapMaterialBase::new("Dm"),
            detail_enabled: Cell::new(true),
            use_detail_stage: Cell::new(true),
        }
    }
}

impl Default for DetailMapMaterial {
    fn default() -> Self {
        DetailMapMaterial::new()
    }
}

impl MaterialBase for DetailMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "DetailMapMaterial"
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        self.parent.diffuse_texture()
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.parent.load_values(reader);
    }

    fn verify_states(&self) -> bool {
        let base = self.base();
        self.detail_enabled
            .set(base.services().library().detail_texture());
        self.verify_textures();
        self.use_detail_stage.set(true);
        self.apply(None);
        let mut result = base.pipeline().borrow().verify_state();
        self.use_detail_stage.set(result);
        if !self.use_detail_stage.get() || !self.detail_enabled.get() {
            base.disconnect_texture(base.texture(DetailMapMaterialBase::DETAIL));
            self.apply(None);
            self.use_detail_stage.set(false);
            self.detail_enabled.set(false);
            result = base.pipeline().borrow().verify_state();
        }
        self.unapply(None);
        result
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        let base = self.base();
        base.apply(context);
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
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        self.parent.unapply(context);
    }
}
