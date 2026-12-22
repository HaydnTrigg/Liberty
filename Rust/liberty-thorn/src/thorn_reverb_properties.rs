use liberty_platform::EaxEnvironment;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ThornReverbProperties {
    pub environment: EaxEnvironment,
    pub volume: f32,
    pub decay: f32,
    pub damping: f32,
}
