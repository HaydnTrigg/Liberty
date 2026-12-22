use crate::screens::Player;
use crate::test::MarketTest;
use crate::test::MarketTestPurchase;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MultiplayerTradeRoute;

impl MultiplayerTradeRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-trade", || Box::pin(Self::run()));
    pub const SETTLE_TIME: u64 = 2000;
    pub const ANSWER_TIME: u64 = 10000;
    async fn run() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        let settle_start = TestDriver::milliseconds();
        let mut bought = None;
        RouteSteps::when(|| {
            if TestDriver::milliseconds().wrapping_sub(settle_start) > Self::SETTLE_TIME {
                bought = MarketTest::buy();
            }
            bought.is_some()
        })
        .await;
        let purchase = bought.expect("The purchase was not made.");
        let paid = purchase.cash_before - purchase.price;
        let loaded = purchase.cargo_before + 1;
        RouteSteps::until_why(
            || Self::holds(&purchase, paid, loaded),
            Self::ANSWER_TIME,
            || Self::why("the purchase was not reported", &purchase),
        )
        .await;
        TestDriver::report("the server reports the purchase");
        RouteSteps::when(|| MarketTest::sell(&purchase)).await;
        RouteSteps::until_why(
            || Self::holds(&purchase, purchase.cash_before, purchase.cargo_before),
            Self::ANSWER_TIME,
            || Self::why("the sale was not reported", &purchase),
        )
        .await;
        TestDriver::report("the server reports the sale");
        TestDriver::finish(true, None);
    }
    pub fn holds(purchase: &MarketTestPurchase, cash: i32, cargo: i32) -> bool {
        Player::cash() == cash && MarketTest::cargo_count(purchase.archetype_id) == cargo
    }
    fn why(what: &str, purchase: &MarketTestPurchase) -> String {
        let cargo = MarketTest::cargo_count(purchase.archetype_id);
        format!(
            "{what}: the cash is {} and the cargo {cargo} (before: {} and {}, price {})",
            Player::cash(),
            purchase.cash_before,
            purchase.cargo_before,
            purchase.price
        )
    }
}
