use std::cell::{Cell, Ref, RefCell};

use liberty_graphics::TextureAddress;
use liberty_graphics::textures::{TextureFrame, TextureReference};

use crate::materials::MaterialBase;

pub struct MaterialTexture {
    name: RefCell<Option<String>>,
    reference: RefCell<TextureReference>,
    frame: RefCell<TextureFrame>,
    pub wrap_mode: Cell<u32>,
    pub address_u: Cell<TextureAddress>,
    pub address_v: Cell<TextureAddress>,
    pub static_frame: Cell<bool>,
}

impl MaterialTexture {
    pub fn new() -> MaterialTexture {
        MaterialTexture {
            name: RefCell::new(Some(<dyn MaterialBase>::TEXTURE_NONE.to_string())),
            reference: RefCell::new(TextureReference::none()),
            frame: RefCell::new(TextureFrame::default()),
            wrap_mode: Cell::new(<dyn MaterialBase>::WRAP_MODE_DEFAULT),
            address_u: Cell::new(TextureAddress::Wrap),
            address_v: Cell::new(TextureAddress::Wrap),
            static_frame: Cell::new(false),
        }
    }

    pub fn clamped() -> MaterialTexture {
        let texture = MaterialTexture::new();
        texture.address_u.set(TextureAddress::Clamp);
        texture.address_v.set(TextureAddress::Clamp);
        texture
    }

    pub fn name(&self) -> Option<String> {
        self.name.borrow().clone()
    }

    pub fn set_name(&self, value: Option<String>) {
        *self.name.borrow_mut() = value;
    }

    pub fn reference(&self) -> TextureReference {
        self.reference.borrow().clone()
    }

    pub fn set_reference(&self, value: TextureReference) {
        *self.reference.borrow_mut() = value;
    }

    pub fn frame(&self) -> Ref<'_, TextureFrame> {
        self.frame.borrow()
    }

    pub fn set_frame(&self, value: TextureFrame) {
        *self.frame.borrow_mut() = value;
    }

    pub fn set_frame_texture(&self, value: liberty_graphics::PipelineTexture) {
        self.frame.borrow_mut().set_texture(value);
    }
}

impl Default for MaterialTexture {
    fn default() -> Self {
        MaterialTexture::new()
    }
}
