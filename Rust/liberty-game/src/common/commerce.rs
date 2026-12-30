use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CollisionGroupState;
use crate::common::GoodList;
use crate::common::HardpointFit;
use crate::common::HardpointType;
use crate::common::Reputation;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::Universe;
use crate::common::UniverseStarSystemSystemObject;
use crate::common::rdl_node::utf16_prefix;
use liberty_platform::FloatConversion;

pub struct Commerce;

impl Commerce {
    pub const MAX_PRICE: f32 = 9999999.0;
    pub const USED_PRICE_FACTOR: f32 = 0.3;
    pub const SHIP_RESALE_FACTOR: f32 = 0.8;
    pub const REPAIR_PRICE_SHARE: f32 = 0.3;
    pub fn listed_price(price: f32) -> f32 {
        let price = FloatConversion::float_to_int(price) as f32;
        if price > Self::MAX_PRICE {
            Self::MAX_PRICE
        } else if price < 0.0 {
            1.0
        } else {
            price
        }
    }
    pub fn used_price(price: i32) -> i32 {
        FloatConversion::float_to_int(price as f32 * Self::USED_PRICE_FACTOR + 0.49999)
    }
    pub fn used_value(price: f32, count: i32, status: f32) -> i32 {
        let price = FloatConversion::float_to_int(price * Self::USED_PRICE_FACTOR + 0.499999);
        FloatConversion::float_to_int(count as f32 * status * price as f32)
    }
    pub fn depreciates(archetype_id: ArchetypeId) -> bool {
        !matches!(
            HardpointFit::of_equipment(archetype_id, &mut None, &mut None),
            HardpointType::None | HardpointType::Cargo | HardpointType::CargoPod
        ) && !GoodList::is_combinable(archetype_id)
    }
    pub fn sell_price(
        price: f32,
        archetype_id: ArchetypeId,
        status: f32,
        count: i32,
        bought_this_visit: bool,
    ) -> i32 {
        if Self::depreciates(archetype_id) && !bought_this_visit {
            Self::used_price(FloatConversion::float_to_int(price * status)).wrapping_mul(count)
        } else {
            FloatConversion::float_to_int(price * count as f32)
        }
    }
    pub fn ship_value(price: i32, hull: f32, groups: &[CollisionGroupState]) -> i32 {
        let average_group_health = if groups.is_empty() {
            1.0
        } else {
            groups.iter().map(|group| group.health).sum::<f32>() / groups.len() as f32
        };
        let value = FloatConversion::float_to_int(price as f32 * average_group_health * hull);
        FloatConversion::float_to_int(value as f32 * Self::SHIP_RESALE_FACTOR)
    }
    pub fn hull_repair_price(hit_points: f32, hull: f32, repair_cost: f32) -> i32 {
        let price = FloatConversion::float_to_int((1.0 - hull) * hit_points * repair_cost);
        if hull != 1.0 && price == 0 { 1 } else { price }
    }
    pub fn group_repair_price(hit_points: i32, health: f32, repair_cost: f32) -> i32 {
        let price = FloatConversion::double_to_int(
            (1.0 - health) as f64 * hit_points as f64 * repair_cost as f64,
        );
        price.max(1)
    }
    pub fn equipment_repair_price(price: f32, status: f32, count: i32) -> i32 {
        let good_price = FloatConversion::float_to_int(price) as u32;
        let unit_cost =
            FloatConversion::float_to_int(good_price as f32 * Self::REPAIR_PRICE_SHARE) as u32;
        let cost = unit_cost as f32 * (1.0 - status) * count as f32;
        FloatConversion::float_to_int(cost).max(1)
    }
    pub fn base_faction(base: BaseId) -> ReputationGroupId {
        let Some(system) =
            Universe::get_base(base).and_then(|base| Universe::get_system(base.get_system()))
        else {
            return ReputationGroupId::none();
        };
        let object = UniverseStarSystemSystemObject::new();
        for index in 0..system.get_object_count() {
            if system.get_object(index as i32, &object) && object.dock_with.get() == base {
                return Reputation::get_id(&utf16_prefix(
                    &object.reputation.borrow(),
                    Reputation::NICKNAME_LENGTH,
                ));
            }
        }
        ReputationGroupId::none()
    }
    pub fn base_feeling(vibe: i32, base: BaseId) -> f32 {
        let faction = Self::base_faction(base);
        let mut feeling = 0.0;
        if faction != ReputationGroupId::none()
            && ReputationVibe::get_group_feelings_towards(vibe, faction, &mut feeling)
        {
            feeling
        } else {
            1.0
        }
    }
}
