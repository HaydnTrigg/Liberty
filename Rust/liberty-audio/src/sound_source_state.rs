use crate::{AudioSourceRef, SoundArchetypeRef, SoundCone, Vector3};

#[derive(Clone)]
pub struct SoundSourceState {
    pub source: AudioSourceRef,
    pub archetype: Option<SoundArchetypeRef>,
    pub is_on: bool,
    pub is_3d: bool,
    pub is_looping: bool,
    pub start_time: u32,
    pub attenuation: f32,
    pub pitch: f32,
    pub pan: f32,
    pub position: Vector3,
    pub min_distance: f32,
    pub max_distance: f32,
    pub cone: SoundCone,
    pub velocity: Vector3,
}

impl SoundSourceState {
    pub fn new(source: AudioSourceRef) -> SoundSourceState {
        SoundSourceState {
            source,
            archetype: None,
            is_on: false,
            is_3d: false,
            is_looping: false,
            start_time: 0,
            attenuation: 0.0,
            pitch: 0.0,
            pan: 0.0,
            position: Vector3::ZERO,
            min_distance: 0.0,
            max_distance: 0.0,
            cone: SoundCone::default(),
            velocity: Vector3::ZERO,
        }
    }
}
