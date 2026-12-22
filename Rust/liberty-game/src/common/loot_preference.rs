#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct LootPreference {
    pub commodities: bool,
    pub equipment: bool,
    pub potions: bool,
}

impl LootPreference {
    pub fn new(commodities: bool, equipment: bool, potions: bool) -> Self {
        Self {
            commodities,
            equipment,
            potions,
        }
    }
    pub fn commodities(&self) -> bool {
        self.commodities
    }
    pub fn equipment(&self) -> bool {
        self.equipment
    }
    pub fn potions(&self) -> bool {
        self.potions
    }
    pub fn all() -> LootPreference {
        LootPreference::new(true, true, true)
    }
    pub fn none() -> LootPreference {
        LootPreference::default()
    }
}
