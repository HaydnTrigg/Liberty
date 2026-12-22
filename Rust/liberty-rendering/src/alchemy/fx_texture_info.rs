use std::cell::{Cell, RefCell};

use liberty_graphics::PipelineTexture;
use liberty_graphics::textures::{
    TextureFrame, TextureLibraryRef, TexturePlayMode, TextureReference,
};
use liberty_platform::Log;

use super::{FxAnimatedSingleRamp, FxMath};

pub(crate) struct FxTextureInfo {
    textures: TextureLibraryRef,
    name_crc: Cell<u32>,
    texture: RefCell<TextureReference>,
    frame: RefCell<TextureFrame>,
    frame_count: Cell<u32>,
}

impl FxTextureInfo {
    pub fn new(textures: TextureLibraryRef) -> FxTextureInfo {
        FxTextureInfo {
            textures,
            name_crc: Cell::new(0),
            texture: RefCell::new(TextureReference::none()),
            frame: RefCell::new(TextureFrame::default()),
            frame_count: Cell::new(0),
        }
    }

    pub fn texture(&self) -> TextureReference {
        self.texture.borrow().clone()
    }

    pub fn frame(&self) -> TextureFrame {
        self.frame.borrow().clone()
    }

    pub fn frame_count(&self) -> u32 {
        self.frame_count.get()
    }

    pub fn release(&self) {
        let texture = self.texture();
        texture.dispose();
        *self.texture.borrow_mut() = TextureReference::none();
        self.name_crc.set(0);
    }

    pub fn set_name(&self, crc: u32) {
        if self.name_crc.get() != crc {
            self.release();
            self.name_crc.set(crc);
        }
    }

    pub fn create(&self) {
        if self.texture() != TextureReference::none() || self.name_crc.get() == 0 {
            return;
        }
        let reference = self
            .textures
            .borrow_mut()
            .create_reference_crc(self.name_crc.get());
        if reference == TextureReference::none() {
            Log::warning("couldnt get effect texture ???");
            return;
        }
        self.frame_count.set(reference.frame_count());
        *self.texture.borrow_mut() = reference.clone();
        self.frame.borrow_mut().set_texture(PipelineTexture::none());
        reference.set_play_mode(TexturePlayMode::OneTime);
        *self.frame.borrow_mut() = reference.current_frame();
    }

    pub fn update(&self, seconds: f32) {
        let texture = self.texture();
        if texture == TextureReference::none() {
            return;
        }
        texture.update(seconds);
        *self.frame.borrow_mut() = texture.current_frame();
    }

    pub fn get_frame(&self, frame_number: u32, frame: &mut TextureFrame) {
        let texture = self.texture();
        if texture != TextureReference::none() {
            *frame = texture.frame(frame_number);
        }
    }

    pub fn update_frame(
        &self,
        name_crc: u32,
        use_common_frame: bool,
        common_frame: &FxAnimatedSingleRamp,
        parameter: f32,
        age: f32,
        seconds: f32,
    ) {
        self.set_name(name_crc);
        if self.texture() == TextureReference::none() {
            self.create();
        }
        if use_common_frame {
            let position = common_frame.sample(parameter, age);
            if self.frame_count.get() != 1 && self.texture() != TextureReference::none() {
                let mut frame = self.frame();
                self.get_frame(
                    FxMath::frame_number(self.frame_count.get(), position) as u32,
                    &mut frame,
                );
                *self.frame.borrow_mut() = frame;
            }
        } else if self.frame_count.get() != 1 {
            self.update(seconds);
        }
    }
}
