use crate::ClientMain;
use crate::LoginManager;
use crate::WaitResult;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::MarketTest;
use crate::test::MultiplayerTradeRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::CharacterId;

pub struct SinglePlayerSaveRoute;

impl SinglePlayerSaveRoute {
    pub const ROUTE: TestRoute = TestRoute::new("sp-save", || Box::pin(Self::run()));
    pub const SETTLE_TIME: u64 = 500;
    pub const ANSWER_TIME: u64 = 10000;
    pub const SAVE_DESCRIPTION: &str = "LibertyRouteSave";
    pub async fn save_game(description: &str) -> Option<CharacterId> {
        let mut id = CharacterId::new();
        id.invalidate();
        ClientMain::server().save_game(id, Some(description), Player::client_id());
        let manager = LoginManager::instance();
        if manager.request_characters().await != WaitResult::Received {
            TestDriver::finish(false, Some("no save list after saving"));
            return None;
        }
        let saved = (0..manager.get_character_count())
            .filter_map(|index| manager.get_character(index))
            .find(|character| *character.description.borrow() == description);
        if saved.is_none() {
            TestDriver::finish(false, Some("the new save game is not in the save list"));
        }
        saved.map(|character| character.id.borrow().clone())
    }
    async fn run() {
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("save loaded");
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        let settle_start = Autopilot::game_now();
        let mut bought = None;
        RouteSteps::when(|| {
            if Autopilot::game_now().wrapping_sub(settle_start) > Self::SETTLE_TIME {
                bought = MarketTest::buy();
            }
            bought.is_some()
        })
        .await;
        let purchase = bought.expect("The purchase was not made.");
        let paid = purchase.cash_before - purchase.price;
        let loaded = purchase.cargo_before + 1;
        RouteSteps::until(
            || MultiplayerTradeRoute::holds(&purchase, paid, loaded),
            Self::ANSWER_TIME,
            "the purchase was not reported",
        )
        .await;
        let saved_cash = Player::cash();
        let saved_cargo = MarketTest::cargo_count(purchase.archetype_id);
        let saved_base = Player::get_base();
        let Some(saved_game) = Self::save_game(Self::SAVE_DESCRIPTION)
            .await
            .filter(CharacterId::is_valid)
        else {
            return;
        };
        TestDriver::report(&format!("saved: cash {saved_cash}, cargo {saved_cargo}"));
        RouteSteps::when(|| MarketTest::sell(&purchase)).await;
        RouteSteps::until(
            || MultiplayerTradeRoute::holds(&purchase, purchase.cash_before, purchase.cargo_before),
            Self::ANSWER_TIME,
            "the sale was not reported",
        )
        .await;
        TestDriver::report(&format!("sold: cash {}; loading the save", Player::cash()));
        ClientMain::set_character(saved_game, false);
        RouteSteps::until_why(
            || TestDriver::idle_in_base() && MultiplayerTradeRoute::holds(&purchase, saved_cash, saved_cargo) && Player::get_base() == saved_base,
            Self::ANSWER_TIME,
            || {
                format!(
                    "the save game did not load its state: cash {} (saved {saved_cash}), cargo {} ({saved_cargo}), base 0x{:08x} (0x{:08x})",
                    Player::cash(),
                    MarketTest::cargo_count(purchase.archetype_id),
                    Player::get_base().value,
                    saved_base.value
                )
            },
        )
        .await;
        TestDriver::report(&format!(
            "loaded: cash {saved_cash}, cargo {saved_cargo}, base 0x{:08x}",
            saved_base.value
        ));
        RouteSteps::when(TestDriver::launch_and_fly).await;
        TestDriver::finish(true, None);
    }
}
