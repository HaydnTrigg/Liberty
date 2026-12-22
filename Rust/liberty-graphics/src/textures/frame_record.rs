#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub(crate) struct FrameRecord {
    pub texture_index: u32,
    pub u0: f32,
    pub v0: f32,
    pub u1: f32,
    pub v1: f32,
}

impl FrameRecord {
    pub fn default_record() -> FrameRecord {
        FrameRecord {
            u1: 1.0,
            v1: 1.0,
            ..FrameRecord::default()
        }
    }
}
