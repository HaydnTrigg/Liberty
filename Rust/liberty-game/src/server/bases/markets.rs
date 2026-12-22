use crate::common::BaseId;
use crate::common::GoodId;
use crate::server::bases::Gameflow;

pub struct Markets;

impl Markets {
    pub fn get_min_inventory(base: BaseId, good: GoodId, minimum: &mut i32) {
        let base_info = if good.is_valid() {
            Gameflow::find_market(base)
        } else {
            None
        };
        let Some(base_info) = base_info else {
            return;
        };
        *minimum = base_info.get_min_inventory(good);
    }
    pub fn get_commodities_for_sale_count(base: BaseId, count: &mut i32) {
        *count = 0;
        let Some(base_info) = Gameflow::find_market(base) else {
            return;
        };
        *count = base_info.get_for_sale_count();
    }
    pub fn get_commodities_for_sale(base: BaseId, goods: &mut [GoodId], count: &mut i32) {
        let Some(base_info) = Gameflow::find_market(base) else {
            return;
        };
        base_info.get_for_sale(goods, count);
    }
    pub fn get_commodities_in_demand_count(base: BaseId, count: &mut i32) {
        *count = 0;
        let Some(base_info) = Gameflow::find_market(base) else {
            return;
        };
        *count = base_info.get_in_demand_count();
    }
    pub fn get_commodities_in_demand(base: BaseId, goods: &mut [GoodId], count: &mut i32) {
        let Some(base_info) = Gameflow::find_market(base) else {
            return;
        };
        base_info.get_in_demand(goods, count);
    }
}
