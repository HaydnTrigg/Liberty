#[derive(Clone, Copy, Default, PartialEq)]
pub struct VoiceLineLength {
    pub voice: u32,
    pub line: u32,
    pub length: f32,
}

impl VoiceLineLength {
    pub fn new(voice: u32, line: u32, length: f32) -> Self {
        Self {
            voice,
            line,
            length,
        }
    }
    pub fn voice(&self) -> u32 {
        self.voice
    }
    pub fn line(&self) -> u32 {
        self.line
    }
    pub fn length(&self) -> f32 {
        self.length
    }
}
