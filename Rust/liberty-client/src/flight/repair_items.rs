use liberty_game::common::ArchetypeId;

thread_local! {
    static REPAIR_ITEMS_NANOBOTS_ID: ArchetypeId = ArchetypeId::from_nickname(Some("ge_s_repair_01"));
    static REPAIR_ITEMS_BATTERIES_ID: ArchetypeId = ArchetypeId::from_nickname(Some("ge_s_battery_01"));
}

pub struct RepairItems;

impl RepairItems {
    pub fn nanobots_id() -> ArchetypeId {
        REPAIR_ITEMS_NANOBOTS_ID.with(|id| *id)
    }
    pub fn batteries_id() -> ArchetypeId {
        REPAIR_ITEMS_BATTERIES_ID.with(|id| *id)
    }
}
