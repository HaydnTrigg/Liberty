use crate::ClientMain;
use crate::LoginManager;
use crate::bases::LocationController;
use crate::flight::Space;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::NeuroNetDealer;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::screens::find_window;
use crate::test::MarketTest;
use crate::test::RouteSteps;
use crate::test::SinglePlayerSaveRoute;
use crate::test::TestDriver;
use crate::test::TestRoute;
use crate::test::VendorsRoute;
use liberty_game::TestCommand;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CharacterId;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::IdString;
use liberty_game::common::MarketGoodInfo;
use liberty_game::common::ReputationVibe;
use liberty_game::common::Side;
use liberty_game::common::Universe;
use liberty_game::content::Story;
use liberty_game::content::players::ContentPlayer;
use liberty_game::content::players::ContentPlayerStats;
use liberty_game::server::RankSource;
use liberty_game::server::ServerModule;
use liberty_game::server::SessionSettings;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::rc::Rc;

struct GatedGood {
    good: GoodId,
    archetype_id: ArchetypeId,
    level: u32,
    price: i32,
    extra: i32,
}

pub struct FreeplayRoute;

impl FreeplayRoute {
    pub const ROUTE: TestRoute = TestRoute::new("freeplay", || Box::pin(Self::run()));
    const START_BASE: &str = "Li01_01_Base";
    const START_SHIP: &str = "ge_fighter";
    const START_CASH: i32 = 500;
    const STORY_SYSTEM: &str = "FP7_system";
    const EARNED: i32 = 1_000_000;
    const ANSWER_TIME: u64 = 10000;
    const SHOW_TIME: u64 = 2000;
    const REFUSE_TIME: u64 = 2000;
    const FREEPLAY_SAVE: &str = "LibertyFreeplaySave";
    fn story_running() -> bool {
        Side::Server.run(|| {
            ServerModule::current()
                .controller_index
                .borrow()
                .values()
                .filter_map(|entry| entry.instance.borrow().clone())
                .any(|instance| (instance as Rc<dyn Any>).downcast::<Story>().is_ok())
        })
    }
    fn freeplay_session() -> bool {
        let client = SessionSettings::current();
        let server = Side::Server.run(SessionSettings::current);
        !client.story
            && !server.story
            && client.rank_source == RankSource::Worth
            && server.rank_source == RankSource::Worth
            && !Self::story_running()
    }
    fn level() -> u32 {
        let mut rank = 0;
        ReputationVibe::get_rank(Player::reputation(), &mut rank);
        rank
    }
    fn in_space() -> bool {
        TestDriver::in_environment(&Space::get_environment())
            && !Space::is_loading()
            && Space::get_player().is_some()
    }
    fn listed_story(id: &CharacterId) -> Option<bool> {
        LoginManager::instance()
            .find_character(id)
            .map(|character| character.story.get())
    }
    fn gated_good() -> Option<GatedGood> {
        let market = LocationController::instance().get_market(Player::get_base())?;
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Equipment);
        let feeling = NeuroNetInventoryBase::get_base_feeling();
        let scale = Side::Server.run(ContentPlayerStats::census_toughness_scale);
        let worth = Side::Server.run(|| {
            ContentPlayer::find(Player::client_id()).map_or(0.0, |player| player.get_worth())
        });
        let level = Self::level() as f32;
        goods
            .iter()
            .filter(|entry| MarketGoodInfo::is_sold_by_base(&entry.entry))
            .filter_map(|entry| {
                let good = entry.entry.good_id.get();
                let required = market.get_required_level(good);
                let price = FloatConversion::float_to_int(market.get_price(good));
                let extra = (price + price / 10 - Player::cash()).max(0);
                let level_worth = scale
                    .iter()
                    .find(|point| point.rank as f32 >= required)?
                    .worth;
                let archetype_id = GoodList::find_by_id(good)?.archetype_id.get();
                (required > level
                    && market.get_required_reputation(good) <= feeling
                    && worth + (extra as f32) < level_worth as f32)
                    .then_some(GatedGood {
                        good,
                        archetype_id,
                        level: FloatConversion::float_to_int(required) as u32,
                        price,
                        extra,
                    })
            })
            .min_by_key(|gated| (gated.level, gated.price))
    }
    async fn check_dealer(good: GoodId, buyable: bool) {
        let market = LocationController::instance().get_market(Player::get_base());
        VendorsRoute::show_vendor(VendorsRoute::EQUIPMENT_DEALER).await;
        RouteSteps::until(
            || Player::rank_level() != u32::MAX,
            Self::ANSWER_TIME,
            "the dealer got no level",
        )
        .await;
        let shown = find_window::<NeuroNetDealer>("NN_Dealer").is_some()
            && market
                .is_some_and(|market| !Player::is_below_level(market.get_required_level(good)));
        VendorsRoute::close_vendor(VendorsRoute::EQUIPMENT_DEALER).await;
        Self::check(
            shown == buyable,
            if buyable {
                "the dealer shows the item locked at a high enough level"
            } else {
                "the dealer shows the item buyable below its level"
            },
        )
        .await;
    }
    async fn check(passed: bool, why: &str) {
        if !passed {
            RouteSteps::fail::<()>(why).await;
        }
    }
    async fn run() {
        Intro::choose_menu_button(IntroState::NewGame);
        RouteSteps::wait(Self::SHOW_TIME).await;
        TestDriver::capture("newgame");
        NeuroNetExit::click_new_game(IntroState::Freeplay);
        TestDriver::report("new game: freeplay");
        RouteSteps::when(TestDriver::idle_in_base).await;
        Self::check(
            Self::freeplay_session(),
            "the freeplay game runs with the story on",
        )
        .await;
        Self::check(
            Player::get_base() == Universe::get_base_id(Some(Self::START_BASE)),
            "the freeplay game does not start docked at Planet Manhattan",
        )
        .await;
        Self::check(
            Player::ship_archetype()
                == Archetype::get_ship_id(IdString::new_name(Some(Self::START_SHIP))),
            "the freeplay game does not start in the opening ship",
        )
        .await;
        Self::check(
            Player::cash() == Self::START_CASH,
            &format!("the freeplay game starts with {} credits", Player::cash()),
        )
        .await;
        Self::check(
            Player::with_mission_objectives_by_id(|objectives| objectives.borrow().is_empty()),
            "the freeplay game has mission objectives",
        )
        .await;
        let start_level = Self::level();
        TestDriver::report(&format!(
            "docked on Planet Manhattan, {} credits, level {start_level}",
            Player::cash()
        ));
        let Some(gated) = Self::gated_good() else {
            return RouteSteps::fail(
                "Planet Manhattan sells no equipment above the start level that can be paid for below its level",
            )
            .await;
        };
        if gated.extra > 0 {
            TestDriver::command(TestCommand::Earn(gated.extra));
            RouteSteps::until(
                || Player::cash() >= gated.price,
                Self::ANSWER_TIME,
                "the cash did not change after earning",
            )
            .await;
        }
        let cash = Player::cash();
        Player::request_buy_good(gated.good, 1, None);
        RouteSteps::wait(Self::REFUSE_TIME).await;
        Self::check(
            Player::cash() == cash && MarketTest::cargo_count(gated.archetype_id) == 0,
            "the server sold equipment above the player's level",
        )
        .await;
        Self::check_dealer(gated.good, false).await;
        TestDriver::report(&format!(
            "level {}, {} credits: a level {} item for {} credits is refused and shown locked",
            Self::level(),
            Player::cash(),
            gated.level,
            gated.price
        ));
        TestDriver::command(TestCommand::Earn(Self::EARNED));
        RouteSteps::until_why(
            || Self::level() >= gated.level,
            Self::ANSWER_TIME,
            || format!("the level stayed {} after earning", Self::level()),
        )
        .await;
        Self::check_dealer(gated.good, true).await;
        let cash = Player::cash();
        Player::request_buy_good(gated.good, 1, None);
        RouteSteps::until(
            || Player::cash() < cash && MarketTest::cargo_count(gated.archetype_id) == 1,
            Self::ANSWER_TIME,
            "the item was not sold once the level was high enough",
        )
        .await;
        TestDriver::report(&format!(
            "level {}: the item is shown buyable and sold",
            Self::level()
        ));
        let saved_level = Self::level();
        let saved_cash = Player::cash();
        TestDriver::report(&format!("earned {}: level {saved_level}", Self::EARNED));
        let Some(saved_game) = SinglePlayerSaveRoute::save_game(Self::FREEPLAY_SAVE).await else {
            return;
        };
        Self::check(
            Self::listed_story(&saved_game) == Some(false),
            "the freeplay save is not listed as a freeplay game",
        )
        .await;
        TestDriver::command(TestCommand::Earn(Self::EARNED));
        RouteSteps::until(
            || Player::cash() != saved_cash,
            Self::ANSWER_TIME,
            "the cash did not change after earning",
        )
        .await;
        ClientMain::set_character(saved_game.clone(), false);
        RouteSteps::until_why(
            || TestDriver::idle_in_base() && Player::cash() == saved_cash,
            Self::ANSWER_TIME,
            || format!("the freeplay save loaded with {} credits", Player::cash()),
        )
        .await;
        Self::check(
            Self::freeplay_session(),
            "the freeplay save loaded with the story on",
        )
        .await;
        Self::check(
            Self::level() == saved_level,
            &format!(
                "the freeplay save loaded at level {}, was {saved_level}",
                Self::level()
            ),
        )
        .await;
        TestDriver::report(&format!(
            "loaded the freeplay save: {saved_cash} credits, level {saved_level}"
        ));
        KeyMap::send_event(UserCommand::ExitGame, false);
        RouteSteps::when(TestDriver::reach_idle_menu).await;
        Intro::choose_new_game(IntroState::NewGame);
        TestDriver::report("new game: story mode");
        RouteSteps::when(Self::in_space).await;
        Self::check(
            SessionSettings::current().story && Self::story_running(),
            "story mode runs without the story",
        )
        .await;
        Self::check(
            Player::system() == Universe::get_system_id(Some(Self::STORY_SYSTEM)),
            "story mode does not start Mission 1 at Freeport 7",
        )
        .await;
        TestDriver::report("story mode started Mission 1");
        KeyMap::send_event(UserCommand::ExitGame, false);
        RouteSteps::when(TestDriver::reach_idle_menu).await;
        Intro::start_game(saved_game);
        TestDriver::report("loading the freeplay save from the main menu");
        RouteSteps::until_why(
            || TestDriver::idle_in_base() && Player::cash() == saved_cash,
            Self::ANSWER_TIME,
            || format!("the freeplay save loaded with {} credits", Player::cash()),
        )
        .await;
        Self::check(
            Self::freeplay_session(),
            "the freeplay save loaded from the main menu with the story on",
        )
        .await;
        TestDriver::report("loaded the freeplay save from the main menu; loading the story save");
        let Some(story_game) =
            TestDriver::save_file().map(|file| CharacterId::new_name(Some(&file)))
        else {
            return RouteSteps::fail("LIBERTY_TEST_SAVE is not set").await;
        };
        Self::check(
            Self::listed_story(&story_game) == Some(true),
            "the story save is not listed as a story game",
        )
        .await;
        ClientMain::set_character(story_game, false);
        RouteSteps::until(
            || {
                (TestDriver::idle_in_base() || Self::in_space())
                    && SessionSettings::current().story
                    && Self::story_running()
            },
            Self::ANSWER_TIME,
            "the story save did not load as a story game",
        )
        .await;
        TestDriver::report("loaded the story save as a story game");
        TestDriver::finish(true, None);
    }
}
