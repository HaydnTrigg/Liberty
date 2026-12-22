use std::cell::Cell;
use std::rc::Rc;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
    load_lighting,
};

const DIFFUSE: usize = 0;

const DETAIL: usize = 1;

pub struct BtDetailMapMaterial {
    base: MaterialFields,
    detail_enabled: Cell<bool>,
    detail_stage: Cell<bool>,
}

impl BtDetailMapMaterial {
    pub fn new() -> BtDetailMapMaterial {
        BtDetailMapMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new(), MaterialTexture::new()]),
            detail_enabled: Cell::new(true),
            detail_stage: Cell::new(true),
        }
    }
}

impl Default for BtDetailMapMaterial {
    fn default() -> Self {
        BtDetailMapMaterial::new()
    }
}

impl MaterialBase for BtDetailMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "BtDetailMapMaterial"
    }

    fn opacity(&self) -> f32 {
        self.base.material.get().diffuse.w
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(DIFFUSE).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        load_lighting(self, reader);
        reader.texture("Dt", self.base.texture(DIFFUSE), true);
        reader.texture("Bt", self.base.texture(DETAIL), false);
    }

    fn verify_states(&self) -> bool {
        self.detail_enabled
            .set(self.base.services().library().detail_texture());
        self.verify_textures();
        self.detail_stage.set(true);
        self.apply(None);
        let mut result = self.base.pipeline().borrow().verify_state();
        self.detail_stage.set(result);
        if !self.detail_stage.get() || !self.detail_enabled.get() {
            self.base.disconnect_texture(self.base.texture(DETAIL));
            self.apply(None);
            self.detail_stage.set(false);
            self.detail_enabled.set(false);
            result = self.base.pipeline().borrow().verify_state();
        }
        self.unapply(None);
        result
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        MaterialStates::lit(self.base.pipeline().borrow_mut().states(), false);
        self.base.set_stage_texture(0, self.base.texture(DIFFUSE));
        MaterialStates::modulate(self.base.pipeline().borrow_mut().stage(0));
        let mut next_stage = 1;
        if self.detail_stage.get() {
            self.base.set_stage_texture(1, self.base.texture(DETAIL));
            MaterialStates::detail(self.base.pipeline().borrow_mut().stage(1));
            next_stage = 2;
        }
        MaterialStates::disable(self.base.pipeline().borrow_mut().stage(next_stage));
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        MaterialStates::disable(self.base.pipeline().borrow_mut().stage(1));
        self.base.unapply(context);
    }
}
