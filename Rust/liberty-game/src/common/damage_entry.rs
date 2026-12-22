use crate::common::SubObjectIds;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct DamageEntry {
    pub sub_object_id: u16,
    pub health: f32,
    pub fate: DamageEntrySubObjectFate,
}

impl DamageEntry {
    pub fn new() -> Self {
        Self {
            sub_object_id: SubObjectIds::NONE,
            health: -1.0,
            fate: DamageEntrySubObjectFate::Alive,
        }
    }
    pub fn new_sub_object_id_health_fate(
        sub_object_id: u16,
        health: f32,
        fate: DamageEntrySubObjectFate,
    ) -> Self {
        Self {
            sub_object_id,
            health,
            fate,
        }
    }
}

impl PartialEq for DamageEntry {
    fn eq(&self, other: &Self) -> bool {
        other.sub_object_id == self.sub_object_id
            && other.health == self.health
            && other.fate == self.fate
    }
}

impl Eq for DamageEntry {}

impl Hash for DamageEntry {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (self.sub_object_id as i32).hash(state);
    }
}

liberty_platform::open_enum! {
    pub struct DamageEntrySubObjectFate(i32) {
        Alive = 0,
        Destroyed = 1,
        Debris = 2,
        Disappear = 3,
        Loot = 4,
        LootSilent = 5,
    }
}
