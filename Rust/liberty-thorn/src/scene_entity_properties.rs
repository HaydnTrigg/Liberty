use crate::{Axis, LightRgb, ThornFogProperties};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct SceneEntityProperties {
    pub ambient: LightRgb,
    pub up_axis: Axis,
    pub front_axis: Axis,
    pub fog: ThornFogProperties,
}
