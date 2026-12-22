use crate::common::ObjectType;
use crate::common::ObjectTypeSet;

pub struct ObjectTypeExtensions;

impl ObjectType {
    pub fn is_ship(self) -> bool {
        ObjectTypeSet::ships().contains(self)
    }
    pub fn is_solar(self) -> bool {
        ObjectTypeSet::solars().contains(self)
    }
    pub fn is_gate(self) -> bool {
        ObjectTypeSet::gates().contains(self)
    }
    pub fn is_planetary(self) -> bool {
        self == ObjectType::Moon || self == ObjectType::Planet || self == ObjectType::Sun
    }
    pub fn is_fighter_or_freighter(self) -> bool {
        self == ObjectType::Fighter || self == ObjectType::Freighter
    }
    pub fn is_dockable(self) -> bool {
        ObjectTypeSet::dockable().contains(self)
    }
}
