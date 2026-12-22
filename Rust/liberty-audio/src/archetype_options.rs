#[derive(Clone, Copy, Default, PartialEq, Eq, Hash, Debug)]
pub struct ArchetypeOptions {
    pub is_3d: bool,
    pub is_pan: bool,
    pub mutes_at_max_distance: bool,
    pub has_frequency_control: bool,
}

impl ArchetypeOptions {
    pub const fn new(
        is_3d: bool,
        is_pan: bool,
        mutes_at_max_distance: bool,
        has_frequency_control: bool,
    ) -> ArchetypeOptions {
        ArchetypeOptions {
            is_3d,
            is_pan,
            mutes_at_max_distance,
            has_frequency_control,
        }
    }
}
