#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct AnimationOptions {
    pub backwards: bool,

    pub r#loop: bool,

    pub oscillate: bool,

    pub translation_blend_x: bool,

    pub translation_blend_y: bool,

    pub translation_blend_z: bool,

    pub no_translation_offset: bool,

    pub overlay: bool,
}

impl AnimationOptions {
    pub fn from_event_flags(flags: u32) -> AnimationOptions {
        AnimationOptions {
            backwards: (flags & 0x01) != 0,
            r#loop: (flags & 0x02) != 0,
            oscillate: (flags & 0x04) != 0,
            translation_blend_x: (flags & 0x08) != 0,
            translation_blend_y: (flags & 0x10) != 0,
            translation_blend_z: (flags & 0x20) != 0,
            no_translation_offset: (flags & 0x40) != 0,
            overlay: (flags & 0x80) != 0,
        }
    }
}
