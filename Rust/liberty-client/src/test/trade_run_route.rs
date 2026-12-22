use crate::bases::LocationController;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::Destination;
use crate::test::MarketTest;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ArchetypeId;
use liberty_game::common::EngineConstants;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::MarketGoodInfo;
use liberty_game::common::SystemId;
use liberty_game::common::Timing;
use liberty_game::common::Universe;
use liberty_platform::DotNetRandom;
use liberty_platform::FloatConversion;

struct TradePurchase {
    good: GoodId,
    archetype_id: ArchetypeId,
    count: i32,
}

struct TradeFlight {
    destination: Destination,
    last_status: u64,
    system: SystemId,
    system_entered: f64,
    system_limit: f64,
}

pub struct TradeRunRoute;

impl TradeRunRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("trade-run", || Box::pin(Self::run()))
    };
    const SETTLE_TIME: u64 = 500;
    const ANSWER_TIME: u64 = 15000;
    async fn run() {
        let Some(destination) = Destination::try_read() else {
            TestDriver::finish(false, Some("the destination is not set"));
            return;
        };
        let seed = TestDriver::variable("LIBERTY_TEST_SEED")
            .and_then(|seed| seed.parse().ok())
            .unwrap_or(0);

        Self::settle().await;
        let Some((bought, paid)) = Self::buy(seed) else {
            return;
        };
        RouteSteps::until(
            || {
                bought.iter().all(|purchase| {
                    MarketTest::cargo_count(purchase.archetype_id) == purchase.count
                })
            },
            Self::ANSWER_TIME,
            "the purchases were not reported",
        )
        .await;
        TestDriver::report("the server reports the purchases");
        RouteSteps::when(TestDriver::launch_and_fly).await;

        let mut flight = TradeFlight {
            destination,
            last_status: 0,
            system: SystemId::none(),
            system_entered: 0.0,
            system_limit: 0.0,
        };
        RouteSteps::when(|| flight.fly()).await;
        TestDriver::report("docked at the destination");

        Self::settle().await;
        let Some(earned) = Self::sell(&bought) else {
            return;
        };
        RouteSteps::until(
            || {
                bought
                    .iter()
                    .all(|purchase| MarketTest::cargo_count(purchase.archetype_id) == 0)
            },
            Self::ANSWER_TIME,
            "the sales were not reported",
        )
        .await;
        TestDriver::report(&format!("sold for {earned} credits what cost {paid}"));
        TestDriver::finish(true, None);
    }
    async fn settle() {
        let mut start = Autopilot::game_now();
        RouteSteps::when(|| {
            if !TestDriver::idle_in_base() {
                start = Autopilot::game_now();
            }
            Autopilot::game_now().wrapping_sub(start) > Self::SETTLE_TIME
        })
        .await;
    }
    fn buy(seed: i32) -> Option<(Vec<TradePurchase>, i32)> {
        let Some(market) = LocationController::instance().get_market(Player::get_base()) else {
            TestDriver::finish(false, Some("the base has no market"));
            return None;
        };
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Commodity);
        let mut random = DotNetRandom::new(seed);
        let mut space = Player::get_cargo_capacity() - Player::get_cargo_space_occupied();
        let mut bought = Vec::new();
        let mut paid = 0;
        for entry in goods {
            let good = entry.entry.good_id.get();
            let price = FloatConversion::float_to_int(market.get_price(good));
            let Some(info) = GoodList::find_by_id(good)
                .filter(|_| MarketGoodInfo::is_sold_by_base(&entry.entry) && price > 0)
            else {
                continue;
            };
            let volume = NeuroNetInventoryBase::get_good_volume(good);
            let mut count = random.next_range(1, 11);
            if volume > 0.0 {
                count = count.min((space / volume) as i32);
            }
            if count <= 0 || i64::from(price) * i64::from(count) > i64::from(Player::cash() - paid)
            {
                TestDriver::report(&format!("no room or money for good 0x{:08x}", good.value));
                continue;
            }
            space -= count as f32 * volume;
            paid += price * count;
            entry.count.set(entry.count.get() - count);
            let archetype_id = info.archetype_id.get();
            Player::request_add_cargo(archetype_id, count, 1.0);
            Player::request_remove_cash(price * count);
            bought.push(TradePurchase {
                good,
                archetype_id,
                count,
            });
            TestDriver::report(&format!(
                "buying {count} of good 0x{:08x} at {price}",
                good.value
            ));
        }
        if bought.is_empty() {
            TestDriver::finish(false, Some("nothing could be bought"));
            return None;
        }
        Some((bought, paid))
    }
    fn sell(bought: &[TradePurchase]) -> Option<i32> {
        let Some(market) = LocationController::instance().get_market(Player::get_base()) else {
            TestDriver::finish(false, Some("the destination has no market"));
            return None;
        };
        let mut earned = 0;
        for purchase in bought {
            let (Some(item), Some(entry)) = (
                Player::find_cargo(purchase.archetype_id),
                market.find_good(purchase.good),
            ) else {
                TestDriver::report(&format!(
                    "none of good 0x{:08x} left to sell",
                    purchase.good.value
                ));
                continue;
            };
            let count = item.count.get();
            let paid =
                FloatConversion::float_to_int(market.get_price(purchase.good) * count as f32);
            entry.count.set(entry.count.get() + count);
            earned += paid;
            Player::request_add_cash(paid);
            Player::request_remove_item(item.get_id(), count);
            TestDriver::report(&format!(
                "selling {count} of good 0x{:08x} for {paid}",
                purchase.good.value
            ));
        }
        Some(earned)
    }
}

impl TradeFlight {
    const STATUS_INTERVAL: u64 = 10000;
    const DOCKING_TIME: f64 = 120.0;
    fn fly(&mut self) -> bool {
        if self.out_of_system_time() {
            return false;
        }
        if TestDriver::idle_in_base() {
            return true;
        }
        if !TestDriver::in_control_in_space() {
            return false;
        }
        Autopilot::protect();
        Autopilot::give_cargo_when_asked();
        if Autopilot::stuck() {
            TestDriver::finish(false, Some("the ship has stopped moving"));
            return false;
        }
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            match Autopilot::system_waypoint(0) {
                None => TestDriver::report("flying; no waypoint"),
                Some(next) => {
                    let distance = (next.position.get()
                        - Autopilot::player_object().get_position())
                    .magnitude();
                    TestDriver::report(&format!(
                        "flying; {} waypoint(s), the next {distance:.0} m away",
                        Player::waypoint_count()
                    ));
                }
            }
        }
        let Destination {
            dock,
            system,
            position,
        } = self.destination;
        if Autopilot::fly_to(dock, position, system) {
            Autopilot::dock_at(
                dock,
                ObjectDatabase::find_by_id(dock, ObjectKind::Solar).as_ref(),
            );
        }
        false
    }
    fn out_of_system_time(&mut self) -> bool {
        let now = Timing::get_global_time();
        if Player::system() != self.system {
            self.system = Player::system();
            self.system_entered = now;
            self.system_limit = 0.0;
        }
        let name = Universe::get_system(self.system)
            .and_then(|system| system.get_nickname())
            .unwrap_or_default();
        if self.system_limit == 0.0
            && TestDriver::in_control_in_space()
            && Autopilot::system_waypoint(0).is_some()
        {
            let mut from = Autopilot::player_object().get_position();
            let mut length = 0.0;
            for waypoint in (0..).map_while(Autopilot::system_waypoint) {
                let position = waypoint.position.get();
                length += (position - from).magnitude();
                from = position;
            }
            self.system_limit =
                f64::from(length / EngineConstants::cruising_speed()) + Self::DOCKING_TIME;
            TestDriver::report(&format!(
                "{name}: {length:.0} m to fly, {:.0} seconds to do it in",
                self.system_limit
            ));
        }
        if self.system_limit == 0.0 || now - self.system_entered <= self.system_limit {
            return false;
        }
        TestDriver::finish(
            false,
            Some(&format!(
                "over the {:.0} seconds to get through {name}",
                self.system_limit
            )),
        );
        true
    }
}
