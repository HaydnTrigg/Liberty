use std::cell::{Ref, RefCell, RefMut};
use std::hash::{Hash, Hasher};
use std::rc::Rc;

use crate::textures::{FrameRecord, TextureFrame};
use crate::{PipelineTexture, PixelFormat};

pub(crate) struct TextureObjectData {
    pub loaded: bool,
    pub name: String,
    pub reference_count: i32,
    pub pipeline_texture: PipelineTexture,
    pub frames_per_second: f32,
    pub frames: Vec<FrameRecord>,
    pub frame_textures: Vec<Option<TextureObject>>,
}

#[derive(Clone)]
pub struct TextureObject(Rc<RefCell<TextureObjectData>>);

thread_local! {
    static NONE: TextureObject = TextureObject::new("");
}

impl TextureObject {
    pub fn none() -> TextureObject {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(name: &str) -> TextureObject {
        TextureObject(Rc::new(RefCell::new(TextureObjectData {
            loaded: false,
            name: name.to_string(),
            reference_count: 0,
            pipeline_texture: PipelineTexture::none(),
            frames_per_second: 0.0,
            frames: Vec::new(),
            frame_textures: Vec::new(),
        })))
    }

    pub(crate) fn data(&self) -> Ref<'_, TextureObjectData> {
        self.0.borrow()
    }

    pub(crate) fn data_mut(&self) -> RefMut<'_, TextureObjectData> {
        self.0.borrow_mut()
    }

    pub(crate) fn loaded(&self) -> bool {
        self.0.borrow().loaded
    }

    pub(crate) fn set_loaded(&self, value: bool) {
        self.0.borrow_mut().loaded = value;
    }

    pub(crate) fn name(&self) -> String {
        self.0.borrow().name.clone()
    }

    pub(crate) fn reference_count(&self) -> i32 {
        self.0.borrow().reference_count
    }

    pub(crate) fn pipeline_texture(&self) -> PipelineTexture {
        self.0.borrow().pipeline_texture.clone()
    }

    pub(crate) fn frames_per_second(&self) -> f32 {
        self.0.borrow().frames_per_second
    }

    pub(crate) fn frames_count(&self) -> usize {
        self.0.borrow().frames.len()
    }

    pub(crate) fn add_reference(&self) {
        let frame_textures = {
            let mut data = self.0.borrow_mut();
            data.reference_count += 1;
            if data.frames.len() > 1 {
                data.frame_textures.clone()
            } else {
                Vec::new()
            }
        };
        for texture in frame_textures.iter().flatten() {
            texture.add_reference();
        }
    }

    fn grow(data: &mut TextureObjectData, frame: usize) {
        while data.frames.len() <= frame {
            data.frames.push(FrameRecord::default_record());
        }
    }

    pub(crate) fn set_frame_index(&self, frame: usize, texture_index: u32) {
        let mut data = self.0.borrow_mut();
        Self::grow(&mut data, frame);
        data.frames[frame].texture_index = texture_index;
    }

    pub(crate) fn set_frame_rectangle(&self, frame: usize, u0: f32, v0: f32, u1: f32, v1: f32) {
        let mut data = self.0.borrow_mut();
        Self::grow(&mut data, frame);
        let texture_index = data.frames[frame].texture_index;
        data.frames[frame] = FrameRecord {
            texture_index,
            u0,
            v0,
            u1,
            v1,
        };
    }

    pub(crate) fn set_frame_texture(&self, index: usize, texture: &TextureObject) {
        let mut data = self.0.borrow_mut();
        while data.frame_textures.len() <= index {
            data.frame_textures.push(None);
        }
        data.frame_textures[index] = Some(texture.clone());
    }

    pub fn frame_count(&self) -> u32 {
        let data = self.0.borrow();
        if data.loaded {
            data.frames.len() as u32
        } else {
            0
        }
    }

    pub fn format(&self) -> PixelFormat {
        if self.frame_count() == 0 {
            return PixelFormat::Unknown;
        }
        let data = self.0.borrow();
        match data.frame_textures.first() {
            Some(Some(texture)) => texture.pipeline_texture().format(),
            _ => PixelFormat::Unknown,
        }
    }

    pub fn frame(&self, frame: u32) -> TextureFrame {
        if frame >= self.frame_count() {
            return TextureFrame::none();
        }
        let data = self.0.borrow();
        let record = data.frames[frame as usize];
        let texture = if (record.texture_index as usize) < data.frame_textures.len() {
            match &data.frame_textures[record.texture_index as usize] {
                Some(texture) => texture.pipeline_texture(),
                None => PipelineTexture::none(),
            }
        } else {
            PipelineTexture::none()
        };
        TextureFrame::new(texture, record.u0, record.v0, record.u1, record.v1)
    }
}

impl PartialEq for TextureObject {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for TextureObject {}

impl Hash for TextureObject {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Rc::as_ptr(&self.0) as usize).hash(state);
    }
}
