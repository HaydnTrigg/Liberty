use std::cell::Cell;
use std::rc::Rc;

use liberty_graphics::textures::TextureReference;
use liberty_graphics::{TextureArgument, TextureOperation};

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates, MaterialTexture,
};

const DIFFUSE: usize = 0;

const EMISSIVE: usize = 1;

pub struct DcDtEtMaterial {
    base: MaterialFields,
    use_emissive_texture: Cell<bool>,
}

impl DcDtEtMaterial {
    pub fn new() -> DcDtEtMaterial {
        DcDtEtMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new(), MaterialTexture::new()]),
            use_emissive_texture: Cell::new(true),
        }
    }

    fn update_use_emissive_texture(&self) {
        self.use_emissive_texture
            .set(self.base.services().library().emissive_texture());
    }
}

impl Default for DcDtEtMaterial {
    fn default() -> Self {
        DcDtEtMaterial::new()
    }
}

impl MaterialBase for DcDtEtMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "DcDtEt"
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(DIFFUSE).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        self.base.load_diffuse(reader);
        reader.texture("Dt", self.base.texture(DIFFUSE), true);
        reader.texture("Et", self.base.texture(EMISSIVE), true);
    }

    fn verify_states(&self) -> bool {
        self.update_use_emissive_texture();
        self.verify_textures();
        self.apply(None);
        let mut result = self.base.pipeline().borrow().verify_state();
        if !result || !self.use_emissive_texture.get() {
            self.base.disconnect_texture(self.base.texture(EMISSIVE));
            if self.use_emissive_texture.get() {
                self.apply(None);
                result = self.base.pipeline().borrow().verify_state();
            }
        }
        self.unapply(None);
        result
    }

    fn update(&self, seconds: f32) {
        self.base.update(seconds);
        self.update_use_emissive_texture();
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        self.base.apply(context);
        MaterialStates::lit(self.base.pipeline().borrow_mut().states(), false);
        self.base.set_stage_texture(0, self.base.texture(DIFFUSE));
        MaterialStates::modulate(self.base.pipeline().borrow_mut().stage(0));
        let mut next_stage = 1;
        if self.use_emissive_texture.get()
            && self.base.texture(EMISSIVE).reference() != TextureReference::none()
        {
            self.base
                .pipeline()
                .borrow_mut()
                .stage(1)
                .texture_coordinate_index = 0;
            self.base.set_stage_texture(1, self.base.texture(EMISSIVE));
            MaterialStates::combine(
                self.base.pipeline().borrow_mut().stage(1),
                TextureOperation::Add,
                TextureOperation::Modulate,
                TextureArgument::Current,
            );
            next_stage = 2;
        }
        MaterialStates::disable(self.base.pipeline().borrow_mut().stage(next_stage));
    }
}
