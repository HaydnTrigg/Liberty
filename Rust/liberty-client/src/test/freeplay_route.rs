use crate::ClientMain;
use crate::LoginManager;
use crate::flight::Space;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::NeuroNetExit;
use crate::screens::Player;
use crate::test::RouteSteps;
use crate::test::SinglePlayerSaveRoute;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestCommand;
use liberty_game::common::Archetype;
use liberty_game::common::CharacterId;
use liberty_game::common::IdString;
use liberty_game::common::ReputationVibe;
use liberty_game::common::Side;
use liberty_game::common::Universe;
use liberty_game::content::Story;
use liberty_game::server::RankSource;
use liberty_game::server::ServerModule;
use liberty_game::server::SessionSettings;
use std::any::Any;
use std::rc::Rc;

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
        TestDriver::command(TestCommand::Earn(Self::EARNED));
        RouteSteps::until_why(
            || Self::level() > start_level,
            Self::ANSWER_TIME,
            || format!("the level stayed {} after earning", Self::level()),
        )
        .await;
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
