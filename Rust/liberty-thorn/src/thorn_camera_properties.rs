#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ThornCameraProperties {
    pub horizontal_fov: f32,
    pub near_plane: f32,
    pub far_plane: f32,
    pub aspect_ratio: f32,
}
