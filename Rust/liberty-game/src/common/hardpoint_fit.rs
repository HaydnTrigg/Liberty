use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeGun;
use crate::common::ArchetypeId;
use crate::common::ArchetypeShieldGenerator;
use crate::common::ArchetypeShip;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::HardpointType;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::rc::Rc;

pub struct HardpointFit;

impl HardpointFit {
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
    pub fn of_good(
        good: GoodId,
        gun: &mut Option<Rc<ArchetypeGun>>,
        shield: &mut Option<Rc<ArchetypeShieldGenerator>>,
    ) -> HardpointType {
        GoodList::find_by_id(good).map_or(HardpointType::None, |good_info| {
            Self::of_equipment(good_info.archetype_id.get(), gun, shield)
        })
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
    pub fn fits_type(archetype_id: ArchetypeId, allowed: HardpointType) -> bool {
        let (mut gun, mut shield) = (None, None);
        let r#type = Self::of_equipment(archetype_id, &mut gun, &mut shield);
        r#type >= HardpointType::Gun
            && (allowed == r#type
                || gun.is_some_and(|gun| Self::fits(&gun, allowed))
                || shield.is_some_and(|shield| Self::fits_shield_generator(&shield, allowed)))
    }
    pub fn fits_hardpoint(
        ship: &ArchetypeShip,
        archetype_id: ArchetypeId,
        hardpoint: &str,
    ) -> bool {
        ship.hardpoint_types.borrow().iter().any(|places| {
            Self::fits_type(archetype_id, places.r#type.get())
                && places
                    .hardpoints
                    .borrow()
                    .iter()
                    .any(|name| eq_ignore_case(&name.value(), hardpoint))
        })
    }
}
