use crate::Vector3;

#[derive(Clone, Copy, Default, Debug)]
pub(crate) struct SoundListener {
    pub front: Vector3,
    pub top: Vector3,
    pub position: Vector3,
    pub velocity: Vector3,
    pub doppler_factor: f32,
    pub rolloff_factor: f32,
}
