#[derive(Clone, Debug, Default, PartialEq)]
pub struct TriangleMeshAnimation {
    pub lookup: Vec<u32>,

    pub frame_count: u32,

    pub frames: Option<Vec<f32>>,

    pub fps: f32,

    pub interpolate: bool,

    pub duration: f32,
}
