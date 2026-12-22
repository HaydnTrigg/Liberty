use crate::bases::LocationController;
use crate::screens::Player;
use crate::test::MarketTestPurchase;
use crate::test::TestDriver;
use liberty_game::common::ArchetypeId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::MarketGoodInfo;
use liberty_platform::FloatConversion;

pub struct MarketTest;

impl MarketTest {
    pub fn sell(purchase: &MarketTestPurchase) -> bool {
        let cargo = Player::equipment().find_matching_cargo(purchase.archetype_id, 0, 1.0);
        let market = LocationController::instance().get_market(purchase.base);
        let (Some(cargo), Some(market)) = (cargo, market) else {
            TestDriver::finish(false, Some("the bought commodity is not in the hold"));
            return false;
        };

        if let Some(entry) = market.find_good(purchase.good) {
            entry.count.set(entry.count.get() + 1);
        }
        Player::request_add_cash(purchase.price);
        Player::request_remove_item(cargo.get_id(), 1);
        TestDriver::report("sold it back");
        true
    }
    pub fn cargo_count(archetype_id: ArchetypeId) -> i32 {
        Player::equipment()
            .find_matching_cargo(archetype_id, 0, 1.0)
            .map_or(0, |cargo| cargo.count.get())
    }
    pub fn buy() -> Option<MarketTestPurchase> {
        let base = Player::get_base();
        let Some(market) = LocationController::instance().get_market(base) else {
            TestDriver::finish(false, Some("the base has no market"));
            return None;
        };
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Commodity);
        for entry in goods {
            let good = entry.entry.good_id.get();
            let price = FloatConversion::float_to_int(market.get_price(good));
            let Some(info) = GoodList::find_by_id(good) else {
                continue;
            };
            if !MarketGoodInfo::is_sold_by_base(&entry.entry)
                || !MarketGoodInfo::is_bought_by_base(&entry.entry)
                || price <= 0
                || price > Player::cash()
            {
                continue;
            }
            let archetype_id = info.archetype_id.get();
            let purchase = MarketTestPurchase {
                base,
                good,
                archetype_id,
                price,
                cash_before: Player::cash(),
                cargo_before: Self::cargo_count(archetype_id),
            };

            entry.count.set(entry.count.get() - 1);
            Player::request_add_cargo(archetype_id, 1, 1.0);
            Player::request_remove_cash(price);
            TestDriver::report(&format!(
                "bought a 0x{:08x} for {price} credits (had {})",
                good.value, purchase.cash_before
            ));
            return Some(purchase);
        }
        TestDriver::finish(
            false,
            Some("the base sells no commodity the player can pay for"),
        );
        None
    }
}
