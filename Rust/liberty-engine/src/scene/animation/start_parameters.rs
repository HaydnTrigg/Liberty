use super::AnimationOptions;
use crate::mathematics::Transform;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct StartParameters {
    pub start_time: f32,

    pub options: AnimationOptions,

    pub time_scale: f32,

    pub transition_duration: f32,

    pub weight: f32,

    pub translation_scale: f32,

    pub transform: Option<Transform>,
}

impl Default for StartParameters {
    fn default() -> Self {
        StartParameters {
            start_time: 0.0,
            options: AnimationOptions::default(),
            time_scale: 1.0,
            transition_duration: 0.0,
            weight: 1.0,
            translation_scale: 1.0,
            transform: None,
        }
    }
}
