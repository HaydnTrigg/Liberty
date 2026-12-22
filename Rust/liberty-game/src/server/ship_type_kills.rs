use crate::common::ArchetypeId;

#[derive(Clone, Copy, Default)]
pub struct ShipTypeKills {
    pub ship_archetype: ArchetypeId,
    pub count: i32,
}

impl ShipTypeKills {
    pub fn new() -> Self {
        Self {
            ship_archetype: ArchetypeId::none(),
            count: 0,
        }
    }
}
