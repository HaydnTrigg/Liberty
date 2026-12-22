use crate::common::ArchetypeId;
use crate::common::StringId;

#[derive(Clone, Copy, Default)]
pub struct NpcNameInfo {
    pub rank: u32,
    pub first_name: StringId,
    pub last_name: u32,
    pub ship_count: i32,
    pub number: u32,
    pub level: i32,
    pub ship_archetype: ArchetypeId,
}

impl NpcNameInfo {
    pub fn new() -> Self {
        Self {
            rank: 0,
            first_name: StringId::None,
            last_name: 0,
            ship_count: 1,
            number: 0,
            level: 0,
            ship_archetype: ArchetypeId::none(),
        }
    }
    pub fn new_u32_i32_u32_string_id_u32(
        rank: u32,
        ship_count: i32,
        number: u32,
        first_name: StringId,
        last_name: u32,
    ) -> Self {
        Self {
            rank,
            first_name,
            last_name,
            ship_count,
            number,
            level: Default::default(),
            ship_archetype: Default::default(),
        }
    }
}
