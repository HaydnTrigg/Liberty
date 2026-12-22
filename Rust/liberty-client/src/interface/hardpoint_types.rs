use crate::interface::HardpointKind;
use crate::interface::HardpointTypeName;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeGun;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeShieldGenerator;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointType;
use liberty_game::common::StringId;
use std::any::Any;
use std::rc::Rc;

const NAMES: [HardpointTypeName; 60] = [
    HardpointTypeName {
        r#type: HardpointType::GunSpecial1,
        ids: StringId(1525),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial2,
        ids: StringId(1526),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial3,
        ids: StringId(1527),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial4,
        ids: StringId(1528),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial5,
        ids: StringId(1529),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial6,
        ids: StringId(1530),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial7,
        ids: StringId(1531),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial8,
        ids: StringId(1532),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial9,
        ids: StringId(1533),
    },
    HardpointTypeName {
        r#type: HardpointType::GunSpecial10,
        ids: StringId(1534),
    },
    HardpointTypeName {
        r#type: HardpointType::Turret,
        ids: StringId(1524),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial1,
        ids: StringId(1731),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial2,
        ids: StringId(1732),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial3,
        ids: StringId(1733),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial4,
        ids: StringId(1734),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial5,
        ids: StringId(1735),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial6,
        ids: StringId(1736),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial7,
        ids: StringId(1737),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial8,
        ids: StringId(1738),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial9,
        ids: StringId(1739),
    },
    HardpointTypeName {
        r#type: HardpointType::TurretSpecial10,
        ids: StringId(1740),
    },
    HardpointTypeName {
        r#type: HardpointType::Torpedo,
        ids: StringId(1521),
    },
    HardpointTypeName {
        r#type: HardpointType::TorpedoSpecial1,
        ids: StringId(1741),
    },
    HardpointTypeName {
        r#type: HardpointType::TorpedoSpecial2,
        ids: StringId(1742),
    },
    HardpointTypeName {
        r#type: HardpointType::MineDropper,
        ids: StringId(1522),
    },
    HardpointTypeName {
        r#type: HardpointType::CountermeasureDropper,
        ids: StringId(1523),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial1,
        ids: StringId(1700),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial2,
        ids: StringId(1701),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial3,
        ids: StringId(1702),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial4,
        ids: StringId(1704),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial5,
        ids: StringId(1705),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial6,
        ids: StringId(1706),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial7,
        ids: StringId(1707),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial8,
        ids: StringId(1708),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial9,
        ids: StringId(1709),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldSpecial10,
        ids: StringId(1710),
    },
    HardpointTypeName {
        r#type: HardpointType::FighterShieldGenerator,
        ids: StringId(1517),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial1,
        ids: StringId(1711),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial2,
        ids: StringId(1712),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial3,
        ids: StringId(1713),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial4,
        ids: StringId(1714),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial5,
        ids: StringId(1715),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial6,
        ids: StringId(1716),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial7,
        ids: StringId(1717),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial8,
        ids: StringId(1718),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial9,
        ids: StringId(1719),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldSpecial10,
        ids: StringId(1720),
    },
    HardpointTypeName {
        r#type: HardpointType::EliteShieldGenerator,
        ids: StringId(1518),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial1,
        ids: StringId(1721),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial2,
        ids: StringId(1722),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial3,
        ids: StringId(1723),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial4,
        ids: StringId(1724),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial5,
        ids: StringId(1725),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial6,
        ids: StringId(1726),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial7,
        ids: StringId(1727),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial8,
        ids: StringId(1728),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial9,
        ids: StringId(1729),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldSpecial10,
        ids: StringId(1730),
    },
    HardpointTypeName {
        r#type: HardpointType::FreighterShieldGenerator,
        ids: StringId(1519),
    },
    HardpointTypeName {
        r#type: HardpointType::Thruster,
        ids: StringId(1520),
    },
];

pub struct HardpointTypes;

impl HardpointTypes {
    pub fn of_equipment(
        archetype_id: ArchetypeId,
        gun: &mut Option<Rc<ArchetypeGun>>,
        shield: &mut Option<Rc<ArchetypeShieldGenerator>>,
    ) -> HardpointType {
        *gun = None;
        *shield = None;

        let Some(equipment) = Archetype::get_equipment(archetype_id) else {
            return HardpointType::None;
        };

        let mut hardpoint_type = equipment.get_hardpoint_type();
        if hardpoint_type == HardpointType::None {
            return HardpointType::Cargo;
        }
        if matches!(
            hardpoint_type,
            HardpointType::Gun | HardpointType::Turret | HardpointType::Torpedo
        ) {
            hardpoint_type = HardpointType::Gun;
        }
        let class_type = equipment.get_class_type();
        let equipment: Rc<dyn Any> = equipment;
        if hardpoint_type == HardpointType::Gun {
            *gun = Some(
                equipment
                    .downcast::<ArchetypeGun>()
                    .unwrap_or_else(|_| panic!("Unable to cast the equipment to Archetype.Gun.")),
            );
        } else if Self::is_shield_generator(hardpoint_type)
            && class_type == ArchetypeClassType::ShieldGenerator
        {
            *shield = Some(
                equipment
                    .downcast::<ArchetypeShieldGenerator>()
                    .unwrap_or_else(|_| {
                        panic!("Unable to cast the equipment to Archetype.ShieldGenerator.")
                    }),
            );
        }
        hardpoint_type
    }
    pub fn names() -> &'static [HardpointTypeName] {
        &NAMES
    }
    pub fn get_count() -> i32 {
        NAMES.len() as i32
    }
    pub fn get(index: i32) -> HardpointType {
        NAMES
            .get(index as usize)
            .map_or(HardpointType::None, |name| name.r#type)
    }
    pub fn get_group(r#type: HardpointType) -> i32 {
        match r#type {
            HardpointType::Torpedo | HardpointType::TorpedoSpecial1 => 1,
            HardpointType::TorpedoSpecial2 => 2,
            HardpointType::MineDropper => 3,
            HardpointType::Turret
            | HardpointType::TurretSpecial1
            | HardpointType::TurretSpecial2
            | HardpointType::TurretSpecial3
            | HardpointType::TurretSpecial4
            | HardpointType::TurretSpecial5
            | HardpointType::TurretSpecial6
            | HardpointType::TurretSpecial7
            | HardpointType::TurretSpecial8
            | HardpointType::TurretSpecial9
            | HardpointType::TurretSpecial10 => 4,
            HardpointType::CountermeasureDropper => 5,
            HardpointType::ShieldGenerator
            | HardpointType::FighterShieldGenerator
            | HardpointType::FighterShieldSpecial1
            | HardpointType::FighterShieldSpecial2
            | HardpointType::FighterShieldSpecial3
            | HardpointType::FighterShieldSpecial4
            | HardpointType::FighterShieldSpecial5
            | HardpointType::FighterShieldSpecial6
            | HardpointType::FighterShieldSpecial7
            | HardpointType::FighterShieldSpecial8
            | HardpointType::FighterShieldSpecial9
            | HardpointType::FighterShieldSpecial10 => 6,
            HardpointType::EliteShieldGenerator
            | HardpointType::EliteShieldSpecial1
            | HardpointType::EliteShieldSpecial2
            | HardpointType::EliteShieldSpecial3
            | HardpointType::EliteShieldSpecial4
            | HardpointType::EliteShieldSpecial5
            | HardpointType::EliteShieldSpecial6
            | HardpointType::EliteShieldSpecial7
            | HardpointType::EliteShieldSpecial8
            | HardpointType::EliteShieldSpecial9
            | HardpointType::EliteShieldSpecial10 => 7,
            HardpointType::FreighterShieldGenerator
            | HardpointType::FreighterShieldSpecial1
            | HardpointType::FreighterShieldSpecial2
            | HardpointType::FreighterShieldSpecial3
            | HardpointType::FreighterShieldSpecial4
            | HardpointType::FreighterShieldSpecial5
            | HardpointType::FreighterShieldSpecial6
            | HardpointType::FreighterShieldSpecial7
            | HardpointType::FreighterShieldSpecial8
            | HardpointType::FreighterShieldSpecial9
            | HardpointType::FreighterShieldSpecial10 => 8,
            HardpointType::Thruster => 9,
            _ => 0,
        }
    }
    pub fn fits(gun: &Rc<ArchetypeGun>, r#type: HardpointType) -> bool {
        (0..gun.get_hardpoint_type_count())
            .any(|type_index| r#type == gun.get_hardpoint_type_by_index(type_index))
    }
    pub fn fits_shield_generator(
        shield_generator: &Rc<ArchetypeShieldGenerator>,
        r#type: HardpointType,
    ) -> bool {
        (0..shield_generator.get_hardpoint_type_count())
            .any(|type_index| r#type == shield_generator.get_hardpoint_type_by_index(type_index))
    }
    pub fn is_shield_generator(r#type: HardpointType) -> bool {
        matches!(
            r#type,
            HardpointType::ShieldGenerator
                | HardpointType::FighterShieldGenerator
                | HardpointType::EliteShieldGenerator
                | HardpointType::FreighterShieldGenerator
        )
    }
    pub fn of_good(
        good: GoodId,
        gun: &mut Option<Rc<ArchetypeGun>>,
        shield: &mut Option<Rc<ArchetypeShieldGenerator>>,
    ) -> HardpointType {
        GoodList::find_by_id(good).map_or(HardpointType::None, |good_info| {
            Self::of_equipment(good_info.archetype_id.get(), gun, shield)
        })
    }
    pub fn get_kind(r#type: HardpointType) -> HardpointKind {
        match r#type {
            HardpointType::Gun
            | HardpointType::Torpedo
            | HardpointType::MineDropper
            | HardpointType::CountermeasureDropper
            | HardpointType::Turret
            | HardpointType::GunSpecial1
            | HardpointType::GunSpecial2
            | HardpointType::GunSpecial3
            | HardpointType::GunSpecial4
            | HardpointType::GunSpecial5
            | HardpointType::GunSpecial6
            | HardpointType::GunSpecial7
            | HardpointType::GunSpecial8
            | HardpointType::GunSpecial9
            | HardpointType::GunSpecial10
            | HardpointType::TurretSpecial1
            | HardpointType::TurretSpecial2
            | HardpointType::TurretSpecial3
            | HardpointType::TurretSpecial4
            | HardpointType::TurretSpecial5
            | HardpointType::TurretSpecial6
            | HardpointType::TurretSpecial7
            | HardpointType::TurretSpecial8
            | HardpointType::TurretSpecial9
            | HardpointType::TurretSpecial10
            | HardpointType::TorpedoSpecial2
            | HardpointType::TorpedoSpecial1 => HardpointKind::Weapon,
            HardpointType::ShieldGenerator
            | HardpointType::FighterShieldGenerator
            | HardpointType::EliteShieldGenerator
            | HardpointType::FreighterShieldGenerator
            | HardpointType::Thruster
            | HardpointType::FighterShieldSpecial1
            | HardpointType::FighterShieldSpecial2
            | HardpointType::FighterShieldSpecial3
            | HardpointType::FighterShieldSpecial4
            | HardpointType::FighterShieldSpecial5
            | HardpointType::FighterShieldSpecial6
            | HardpointType::FighterShieldSpecial7
            | HardpointType::FighterShieldSpecial8
            | HardpointType::FighterShieldSpecial9
            | HardpointType::FighterShieldSpecial10
            | HardpointType::EliteShieldSpecial1
            | HardpointType::EliteShieldSpecial2
            | HardpointType::EliteShieldSpecial3
            | HardpointType::EliteShieldSpecial4
            | HardpointType::EliteShieldSpecial5
            | HardpointType::EliteShieldSpecial6
            | HardpointType::EliteShieldSpecial7
            | HardpointType::EliteShieldSpecial8
            | HardpointType::EliteShieldSpecial9
            | HardpointType::EliteShieldSpecial10
            | HardpointType::FreighterShieldSpecial1
            | HardpointType::FreighterShieldSpecial2
            | HardpointType::FreighterShieldSpecial3
            | HardpointType::FreighterShieldSpecial4
            | HardpointType::FreighterShieldSpecial5
            | HardpointType::FreighterShieldSpecial6
            | HardpointType::FreighterShieldSpecial7
            | HardpointType::FreighterShieldSpecial8
            | HardpointType::FreighterShieldSpecial9
            | HardpointType::FreighterShieldSpecial10 => HardpointKind::Equipment,
            _ => HardpointKind::Other,
        }
    }
}
