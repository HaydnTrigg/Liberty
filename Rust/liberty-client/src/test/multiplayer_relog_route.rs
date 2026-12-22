use crate::ClientConfig;
use crate::ListServer;
use crate::LoginManager;
use crate::WaitResult;
use crate::remote_server::RemoteServerModule;
use crate::screens::Player;
use crate::test::MarketTest;
use crate::test::MultiplayerTradeRoute;
use crate::test::RouteSteps;
use crate::test::SessionLeaks;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MultiplayerRelogRoute;

impl MultiplayerRelogRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-relog", || Box::pin(Self::run()));
    pub const SETTLE_TIME: u64 = 2000;
    pub const ANSWER_TIME: u64 = 10000;
    pub async fn answered(mut done: impl FnMut() -> bool, why: impl Fn() -> String) {
        let start = TestDriver::milliseconds();
        RouteSteps::when(|| {
            if done() {
                return true;
            }
            if TestDriver::milliseconds() - start > Self::ANSWER_TIME {
                TestDriver::finish(false, Some(&why()));
            }
            false
        })
        .await;
    }
    async fn log_in_again() -> bool {
        ListServer::disconnect();
        TestDriver::report("logged out");
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if !ListServer::connect(&ini_file) {
            TestDriver::finish(false, Some("RemoteServer.dll did not start again"));
            return false;
        }
        let manager = LoginManager::instance();
        if manager.join_server(true).await != WaitResult::Received {
            TestDriver::finish(false, Some("the server was not joined again"));
            return false;
        }
        TestDriver::report("joined again");
        manager.new_player.set(false);
        if manager.login().await != WaitResult::Received {
            TestDriver::finish(false, Some("the second login was refused"));
            return false;
        }
        true
    }
    async fn run() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        let settle_start = TestDriver::milliseconds();
        let mut bought = None;
        RouteSteps::when(|| {
            if TestDriver::milliseconds() - settle_start > Self::SETTLE_TIME {
                bought = MarketTest::buy();
            }
            bought.is_some()
        })
        .await;
        let purchase = bought.expect("The purchase was not made.");
        let paid = purchase.cash_before - purchase.price;
        Self::answered(
            || MultiplayerTradeRoute::holds(&purchase, paid, purchase.cargo_before + 1),
            || "the purchase was not reported".to_string(),
        )
        .await;
        TestDriver::report("the server reports the purchase");

        let had_cash = Player::cash();
        let had_base = Player::get_base();
        let had_cargo = MarketTest::cargo_count(purchase.archetype_id);
        Self::hold_transport();
        if !Self::log_in_again().await {
            return;
        }
        let relogged = TestDriver::milliseconds();
        let manager = LoginManager::instance();
        let name = TestDriver::character_name(&TestDriver::role());
        let character = loop {
            RouteSteps::next().await;
            if manager.request_characters().await != WaitResult::Received {
                TestDriver::finish(false, Some("no character list after the second login"));
                return;
            }
            let Some(character) = manager.find_character_name(Some(&name)) else {
                TestDriver::finish(
                    false,
                    Some("the character is not in the list after the second login"),
                );
                return;
            };
            if !character.in_use.get() {
                break character;
            }
            if TestDriver::milliseconds() - relogged > Self::ANSWER_TIME {
                TestDriver::finish(
                    false,
                    Some("the character is still in use after the second login"),
                );
            }
        };
        let listed_cash = character.money.get() as i32;
        let listed_base = character.base_2.get();
        let listed_cargo = character
            .equipment
            .find_matching_cargo(purchase.archetype_id, 0, 1.0)
            .map_or(0, |cargo| cargo.count.get());
        TestDriver::report(&format!(
            "listed again: cash {listed_cash}, base 0x{:08x}, cargo {listed_cargo}",
            listed_base.value
        ));
        if listed_cash != had_cash || listed_base != had_base || listed_cargo != had_cargo {
            let why = format!(
                "the character did not keep its state: cash {listed_cash} (had {had_cash}), base 0x{:08x} (0x{:08x}), cargo {listed_cargo} ({had_cargo})",
                listed_base.value, had_base.value
            );
            TestDriver::finish(false, Some(&why));
            return;
        }
        match SessionLeaks::check() {
            Ok(count) => {
                TestDriver::report(&format!(
                    "the {count} objects of the first transport were collected"
                ));
                TestDriver::finish(true, None);
            }
            Err(alive) => TestDriver::finish(
                false,
                Some(&format!(
                    "{} objects of the first transport are alive: {}",
                    alive.len(),
                    SessionLeaks::shown(&alive)
                )),
            ),
        }
    }
    fn hold_transport() {
        let module = RemoteServerModule::current();
        SessionLeaks::hold("RemoteServerModule", [&module]);
        SessionLeaks::hold("RemoteServerModule.server", [&module.server]);
        SessionLeaks::hold(
            "RemoteServerModule.packet_factory",
            module.packet_factory.borrow().iter(),
        );
    }
}
