use glam::Vec3;

#[derive(Clone, Copy, Default, Debug)]
pub(crate) struct SoundListener {
    pub front: Vec3,
    pub top: Vec3,
    pub position: Vec3,
    pub velocity: Vec3,
    pub doppler_factor: f32,
    pub rolloff_factor: f32,
}
