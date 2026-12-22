use super::AnimationOptions;
use crate::mathematics::Transform;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ScriptStart {
    pub options: AnimationOptions,

    pub time: f32,

    pub scale: f32,

    pub transition_duration: f32,

    pub weight: f32,

    pub translation_scale: f32,

    pub transform: Option<Transform>,
}

impl ScriptStart {
    pub fn new(options: AnimationOptions, time: f32) -> ScriptStart {
        ScriptStart {
            options,
            time,
            scale: 1.0,
            transition_duration: 0.0,
            weight: 1.0,
            translation_scale: 1.0,
            transform: None,
        }
    }
}
