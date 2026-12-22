#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ThornAudioProperties {
    pub attenuation: f32,
    pub pan: f32,
    pub minimum_distance: f32,
    pub maximum_distance: f32,
    pub inside_cone_angle: u32,
    pub outside_cone_angle: u32,
    pub outside_cone_attenuation: f32,
    pub reverb_mix: f32,
}
