use crate::common::ObjectType;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ObjectTypeSet {
    bits: u32,
}

impl ObjectTypeSet {
    fn new(bits: u32) -> Self {
        Self { bits }
    }
    pub fn ships() -> ObjectTypeSet {
        ObjectTypeSet::new(
            ObjectType::Fighter.0
                | ObjectType::Freighter.0
                | ObjectType::Gunboat.0
                | ObjectType::Cruiser.0
                | ObjectType::Transport.0
                | ObjectType::Capital.0
                | ObjectType::Mining.0,
        )
    }
    pub fn solars() -> ObjectTypeSet {
        ObjectTypeSet::new(
            ObjectType::Moon.0
                | ObjectType::Planet.0
                | ObjectType::Sun.0
                | ObjectType::BlackHole.0
                | ObjectType::Satellite.0
                | ObjectType::DockingRing.0
                | ObjectType::JumpGate.0
                | ObjectType::TradelaneRing.0
                | ObjectType::Station.0
                | ObjectType::AirlockGate.0
                | ObjectType::JumpHole.0
                | ObjectType::WeaponsPlatform.0
                | ObjectType::DestroyableDepot.0
                | ObjectType::NonTargetable.0
                | ObjectType::MissionSatellite.0,
        )
    }
    pub fn asteroids() -> ObjectTypeSet {
        ObjectTypeSet::new(ObjectType::Asteroid.0 | ObjectType::DynamicAsteroid.0)
    }
    pub fn gates() -> ObjectTypeSet {
        ObjectTypeSet::new(
            ObjectType::JumpGate.0 | ObjectType::AirlockGate.0 | ObjectType::JumpHole.0,
        )
    }
    pub fn dockable() -> ObjectTypeSet {
        ObjectTypeSet::new(
            ObjectType::DockingRing.0
                | ObjectType::JumpGate.0
                | ObjectType::TradelaneRing.0
                | ObjectType::Station.0
                | ObjectType::AirlockGate.0
                | ObjectType::JumpHole.0
                | ObjectType::Capital.0
                | ObjectType::Mining.0,
        )
    }
    pub fn all() -> ObjectTypeSet {
        ObjectTypeSet::new(u32::MAX)
    }
    pub fn is_empty(&self) -> bool {
        self.bits == 0
    }
    pub fn contains(&self, r#type: ObjectType) -> bool {
        (self.bits & r#type.0) != 0
    }
    pub fn overlaps(&self, other: ObjectTypeSet) -> bool {
        (self.bits & other.bits) != 0
    }
    pub fn is_superset_of(&self, other: ObjectTypeSet) -> bool {
        (other.bits & !self.bits) == 0
    }
    pub fn union(&self, other: ObjectTypeSet) -> ObjectTypeSet {
        ObjectTypeSet::new(self.bits | other.bits)
    }
    pub fn intersect(&self, other: ObjectTypeSet) -> ObjectTypeSet {
        ObjectTypeSet::new(self.bits & other.bits)
    }
    pub fn except(&self, other: ObjectTypeSet) -> ObjectTypeSet {
        ObjectTypeSet::new(self.bits & !other.bits)
    }
    pub fn create(types: &[ObjectType]) -> ObjectTypeSet {
        let mut bits = 0u32;
        for r#type in types {
            bits |= r#type.0;
        }
        ObjectTypeSet::new(bits)
    }
    pub fn get_enumerator(&self) -> Box<dyn Iterator<Item = ObjectType>> {
        let bits = self.bits;
        Box::new(
            (0..32)
                .map(|shift| 1u32 << shift)
                .filter(move |bit| (bits & bit) != 0)
                .map(ObjectType),
        )
    }
}
