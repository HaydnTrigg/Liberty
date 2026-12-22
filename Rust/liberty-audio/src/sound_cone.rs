use crate::Vector3;

#[derive(Clone, Copy, Default, PartialEq, Debug)]
pub struct SoundCone {
    pub inside: u32,
    pub outside: u32,
    pub orientation: Vector3,
    pub outside_attenuation: f32,
}

impl SoundCone {
    pub const FULL_ANGLE: u32 = 360;

    pub const OPEN: SoundCone = SoundCone::new(
        SoundCone::FULL_ANGLE,
        SoundCone::FULL_ANGLE,
        Vector3::UNIT_Z,
        0.0,
    );

    pub const fn new(
        inside: u32,
        outside: u32,
        orientation: Vector3,
        outside_attenuation: f32,
    ) -> SoundCone {
        SoundCone {
            inside,
            outside,
            orientation,
            outside_attenuation,
        }
    }
}
