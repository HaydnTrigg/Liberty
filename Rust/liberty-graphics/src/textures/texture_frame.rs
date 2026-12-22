use crate::PipelineTexture;

#[derive(Clone, Debug, PartialEq)]
pub struct TextureFrame {
    texture: Option<PipelineTexture>,
    pub u0: f32,
    pub v0: f32,
    pub u1: f32,
    pub v1: f32,
}

impl Default for TextureFrame {
    fn default() -> Self {
        Self {
            texture: None,
            u0: 0.0,
            v0: 0.0,
            u1: 0.0,
            v1: 0.0,
        }
    }
}

impl TextureFrame {
    pub fn new(texture: PipelineTexture, u0: f32, v0: f32, u1: f32, v1: f32) -> TextureFrame {
        TextureFrame {
            texture: Some(texture),
            u0,
            v0,
            u1,
            v1,
        }
    }

    pub fn texture(&self) -> PipelineTexture {
        self.texture.clone().unwrap_or_else(PipelineTexture::none)
    }

    pub fn set_texture(&mut self, value: PipelineTexture) {
        self.texture = Some(value);
    }

    pub fn none() -> TextureFrame {
        TextureFrame {
            u1: 1.0,
            v1: 1.0,
            ..TextureFrame::default()
        }
    }
}
