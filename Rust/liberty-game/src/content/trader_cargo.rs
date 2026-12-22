use crate::GameRandom;
use crate::common::ArchetypeId;
use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::WeightedVector;
use crate::content::GoodCount;
use crate::content::NpcShipInfo;
use crate::content::bases::BaseInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::random_missions::FactionProperties;
use crate::server::GameApi;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::rc::Rc;

pub struct TraderCargo;

impl TraderCargo {
    pub fn round_price(price: u32) -> u32 {
        if price <= 100 {
            return price;
        }
        let mut digits = [0u32; 16];
        let mut count = 0usize;
        let mut scale: u32 = 1;
        let mut rest = price;
        while rest > 0 {
            digits[count] = rest % 10;
            count += 1;
            scale = scale.wrapping_mul(10);
            rest /= 10;
        }
        let keeps_third_digit = digits[count - 1] < 5;
        let mut result: u32 = 0;
        scale /= 10;
        count -= 1;
        result = result.wrapping_add(digits[count].wrapping_mul(scale));
        scale /= 10;
        count -= 1;
        result = result.wrapping_add(digits[count].wrapping_mul(scale));
        scale /= 10;
        if keeps_third_digit {
            count -= 1;
            result = result.wrapping_add((if digits[count] < 5 { 0 } else { 5 }) * scale);
        }
        result
    }
    pub fn fit_cargo(ship_archetype: ArchetypeId, cargo: &Rc<WeightedVector<GoodCount>>) {
        let mut space: u32 = 0;
        GameApi::get_cargo_hold_size(ship_archetype, &mut space);
        space = FloatConversion::double_to_long(space as f64 * 0.8) as u32;
        let mut total_weight: u32 = 0;
        let entries = cargo.base.borrow().clone();
        for (good, weight) in entries {
            total_weight = FloatConversion::float_to_long(total_weight as f32 + weight) as u32;
            if good.count > 0 {
                let mut volume = 0.0f32;
                GameApi::get_good_properties(good.id, &mut volume);
                let used_volume = FloatConversion::float_to_long(good.count as f32 * volume) as u32;
                space = space.saturating_sub(used_volume);
            }
        }
        let mut index = 0;
        while index < cargo.base.borrow().len() {
            let (mut good, weight) = cargo.base.borrow()[index];
            if weight > 0.0 && total_weight > 0 {
                let share = weight / total_weight as f32 * space as f32;
                let mut volume = 0.0f32;
                GameApi::get_good_properties(good.id, &mut volume);
                good.count = if volume > 0.0 && volume <= share {
                    FloatConversion::float_to_long(share / volume) as u32
                } else {
                    0
                };
                cargo.base.borrow_mut()[index] = (good, weight);
            }
            if good.count == 0 {
                cargo.base.borrow_mut().remove(index);
            } else {
                index += 1;
            }
        }
    }
    pub fn add_market_goods(
        goods: &[GoodId],
        market: &[GoodCount],
        weighted: &Rc<WeightedVector<GoodCount>>,
    ) {
        for &good in goods {
            for entry in market {
                if entry.id == good {
                    weighted.base.borrow_mut().push((
                        *entry,
                        if entry.count != 0 {
                            entry.count as f32
                        } else {
                            1.0
                        },
                    ));
                }
            }
        }
    }
    fn is_empty(goods: &Rc<WeightedVector<GoodCount>>) -> bool {
        goods.base.borrow().is_empty()
    }
    pub fn pick_cargo(info: &Rc<NpcShipInfo>, cargo: &Rc<WeightedVector<GoodCount>>) {
        cargo.base.borrow_mut().clear();
        let mut home_base: Option<Rc<BaseInfo>> = None;
        let mut destination_base: Option<Rc<BaseInfo>> = None;
        let parameters = (info.required_behavior() as Rc<dyn Any>)
            .downcast::<MetaBehaviorParameters>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        let mut home = ObjectId::none();
        let mut destination = ObjectId::none();
        parameters.get_route(
            &mut home,
            &mut destination,
            &mut home_base,
            &mut destination_base,
        );
        let Some(properties) =
            FactionProperties::find(info.base.base.reputation.required().get_affiliation())
        else {
            return;
        };
        let property_goods = properties.goods.borrow().clone();
        let mut good_found = false;
        let mut good = GoodId::none();
        let mut wanted_good = GoodId::none();
        if let Some(home_base) = &home_base {
            let mut home_sales = Vec::new();
            home_base.get_commodities_for_sale(&mut home_sales);
            let home_goods = WeightedVector::<GoodCount>::new();
            Self::add_market_goods(&property_goods, &home_sales, &home_goods);
            let mut destination_demand = Vec::new();
            if let Some(destination_base) = &destination_base {
                destination_base.get_commodities_in_demand(&mut destination_demand);
            }
            let trade_goods = WeightedVector::<GoodCount>::new();
            Self::filter_market_goods(&destination_demand, &home_goods, &trade_goods);
            if !Self::is_empty(&trade_goods) {
                good_found = true;
                good = Self::pick_good(&trade_goods);
            } else {
                let mut home_demand = Vec::new();
                home_base.get_commodities_in_demand(&mut home_demand);
                let home_wanted = WeightedVector::<GoodCount>::new();
                Self::add_market_goods(&property_goods, &home_demand, &home_wanted);
                let both_wanted = WeightedVector::<GoodCount>::new();
                Self::filter_market_goods(&destination_demand, &home_wanted, &both_wanted);
                if !Self::is_empty(&both_wanted) {
                    good_found = true;
                    good = Self::pick_good(&both_wanted);
                } else {
                    if let Some(destination_base) = &destination_base {
                        let mut destination_sales = Vec::new();
                        destination_base.get_commodities_for_sale(&mut destination_sales);
                        let destination_goods = WeightedVector::<GoodCount>::new();
                        Self::add_market_goods(
                            &property_goods,
                            &destination_sales,
                            &destination_goods,
                        );
                        if !Self::is_empty(&destination_goods) {
                            good_found = true;
                            wanted_good = Self::pick_good(&destination_goods);
                        }
                    }
                    if !good_found {
                        if !Self::is_empty(&home_goods) {
                            good_found = true;
                            good = Self::pick_good(&home_goods);
                        } else if !Self::is_empty(&home_wanted) {
                            good_found = true;
                            good = Self::pick_good(&home_wanted);
                        }
                    }
                }
            }
        } else if let Some(destination_base) = &destination_base {
            let mut destination_sales = Vec::new();
            destination_base.get_commodities_for_sale(&mut destination_sales);
            let destination_goods = WeightedVector::<GoodCount>::new();
            Self::add_market_goods(&property_goods, &destination_sales, &destination_goods);
            if !Self::is_empty(&destination_goods) {
                good_found = true;
                wanted_good = Self::pick_good(&destination_goods);
            } else {
                let mut destination_demand = Vec::new();
                destination_base.get_commodities_in_demand(&mut destination_demand);
                let destination_wanted = WeightedVector::<GoodCount>::new();
                Self::add_market_goods(&property_goods, &destination_demand, &destination_wanted);
                if !Self::is_empty(&destination_wanted) {
                    good_found = true;
                    good = Self::pick_good(&destination_wanted);
                }
            }
        }
        if !good_found {
            if property_goods.is_empty() {
                return;
            }
            good = property_goods[GameRandom::index(property_goods.len() as i32) as usize];
        }
        parameters.good.set(good);
        parameters.wanted_good.set(wanted_good);
        if good != GoodId::none() {
            cargo.base.borrow_mut().push((GoodCount::new(good, 1), 1.0));
            Self::fit_cargo(info.base.ship_archetype.get(), cargo);
            let entries = cargo.base.borrow().clone();
            for (entry, _) in entries {
                info.cargo.borrow_mut().push(entry);
            }
        }
    }
    fn filter_market_goods(
        wanted: &[GoodCount],
        goods: &Rc<WeightedVector<GoodCount>>,
        result: &Rc<WeightedVector<GoodCount>>,
    ) {
        let entries = goods.base.borrow().clone();
        for want in wanted {
            for good in &entries {
                if want.id == good.0.id {
                    result.base.borrow_mut().push(*good);
                }
            }
        }
    }
    fn pick_good(goods: &Rc<WeightedVector<GoodCount>>) -> GoodId {
        let pick = goods.pick();
        goods.base.borrow()[pick as usize].0.id
    }
}
