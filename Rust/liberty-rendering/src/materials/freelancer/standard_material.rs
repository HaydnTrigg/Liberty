use std::rc::Rc;

use crate::materials::{
    MaterialBase, MaterialFields, MaterialReader, MaterialStates, MaterialTexture, load_lighting,
};

pub struct StandardMaterial {
    pub(super) base: MaterialFields,
}

impl StandardMaterial {
    pub(super) fn new() -> StandardMaterial {
        StandardMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new()]),
        }
    }

    pub(super) fn opacity(&self) -> f32 {
        self.base.material.get().diffuse.w
    }

    pub(super) fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(0).clone())
    }

    pub(super) fn load_values<M: MaterialBase + ?Sized>(material: &M, reader: &MaterialReader) {
        load_lighting(material, reader);
        reader.texture("Dt", material.base().texture(0), true);
    }

    pub(super) fn set_disabled_texture(&self) {
        self.base.set_stage_texture(0, self.base.texture(0));
        let mut pipeline = self.base.pipeline().borrow_mut();
        MaterialStates::disable(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
    }
}
