use crate::ClientMain;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::screens::MissionObjectiveWindow;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetStoryStar;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::SinglePlayerSaveRoute;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestCommand;
use liberty_game::common::FormattedText;
use liberty_game::common::ReputationVibe;
use liberty_game::common::Side;
use liberty_game::content::players::ContentPlayer;
use liberty_game::content::players::ContentPlayerStats;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LEVEL_UP_ROUTE_SHOWN: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
    static LEVEL_UP_ROUTE_WINDOW: RefCell<Weak<MissionObjectiveWindow>> = const { RefCell::new(Weak::new()) };
}

pub struct LevelUpRoute;

impl LevelUpRoute {
    pub const ROUTE: TestRoute = TestRoute::new("level-up", || Box::pin(Self::run()));
    pub const MULTIPLAYER_ROUTE: TestRoute =
        TestRoute::new("mp-level-up", || Box::pin(Self::run_multiplayer()));
    const ANSWER_TIME: u64 = 10000;
    const QUIET_TIME: u64 = 4000;
    const CAPTURE_TIME: u64 = 1200;
    const MENU_TIME: u64 = 2000;
    const FIRST_EARNED: i32 = 100_000;
    const SECOND_EARNED: i32 = 1_000_000;
    const SAVE: &str = "LibertyLevelUpSave";
    fn level() -> u32 {
        let mut rank = 0;
        ReputationVibe::get_rank(Player::reputation(), &mut rank);
        rank
    }
    fn text(formatted: &Rc<FormattedText>) -> String {
        let mut buffer = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        NeuroNetStoryStar::format_text(formatted, &mut buffer, 0, NeuroNet::BUFFER_SIZE, false);
        NeuroNetStoryStar::text_of(&buffer, 0)
    }
    fn notice(level: u32) -> String {
        let text = FormattedText::new();
        text.begin_mad_lib(NeuroNetStoryStar::IDS_LEVEL_UP);
        text.append_int(level);
        let notice = FormattedText::duplicate(&text);
        NeuroNetStoryStar::resolve_text(&notice);
        Self::text(&notice)
    }
    fn watch() {
        let Some(window) =
            MissionObjectiveWindow::with_instance(|instance| instance.borrow().clone())
        else {
            return;
        };
        let window = Rc::downgrade(&window);
        if LEVEL_UP_ROUTE_WINDOW.with(|seen| seen.borrow().ptr_eq(&window)) {
            return;
        }
        LEVEL_UP_ROUTE_WINDOW.with(|seen| *seen.borrow_mut() = window);
        if let Some(first) = NeuroNetStoryStar::objectives()
            .first()
            .filter(|first| first.string_id.get() == NeuroNetStoryStar::IDS_LEVEL_UP)
        {
            let text = Self::text(first);
            TestDriver::report(&format!("shown: {text}"));
            LEVEL_UP_ROUTE_SHOWN.with(|shown| shown.borrow_mut().push(text));
        }
    }
    fn shown() -> Vec<String> {
        LEVEL_UP_ROUTE_SHOWN.with(|shown| shown.borrow().clone())
    }
    async fn watch_for(time: u64) {
        let start = Autopilot::game_now();
        RouteSteps::when(|| {
            Self::watch();
            Autopilot::game_now().wrapping_sub(start) > time
        })
        .await;
    }
    async fn check_shown(expected: &[String], when: &str) {
        let shown = Self::shown();
        if shown != expected {
            RouteSteps::fail::<()>(&format!(
                "{when}: the level-up notices shown were {shown:?}, expected {expected:?}"
            ))
            .await;
        }
    }
    async fn level_up(earned: i32, expected: &mut Vec<String>, when: &str) {
        let level = Self::level();
        TestDriver::command(TestCommand::Earn(earned));
        RouteSteps::until_why(
            || {
                Self::watch();
                Self::level() > level && Self::shown().len() > expected.len()
            },
            Self::ANSWER_TIME,
            || {
                format!(
                    "{when}: earning {earned} credits at level {level} showed {:?} at level {}",
                    Self::shown(),
                    Self::level()
                )
            },
        )
        .await;
        expected.push(Self::notice(Self::level()));
        Self::watch_for(Self::CAPTURE_TIME).await;
        TestDriver::capture(&format!("levelup-{when}"));
        Self::watch_for(Self::QUIET_TIME).await;
        Self::check_shown(expected, when).await;
        Player::request_rank_level();
        RouteSteps::until(
            || Player::rank_level() != u32::MAX,
            Self::ANSWER_TIME,
            "the server sent no level",
        )
        .await;
        if Player::rank_level() != Self::level() {
            RouteSteps::fail::<()>(&format!(
                "{when}: the client shows level {}, the server has level {}",
                Self::level(),
                Player::rank_level()
            ))
            .await;
        }
        TestDriver::report(&format!(
            "{when}: level {level} to {} shown once",
            Self::level()
        ));
    }
    fn next_level_worth() -> i32 {
        let level = Self::level() as i32;
        let worth = Side::Server.run(|| {
            ContentPlayer::find(Player::client_id()).map_or(0.0, |player| player.get_worth())
        });
        Side::Server
            .run(ContentPlayerStats::census_toughness_scale)
            .iter()
            .find(|point| point.rank > level)
            .map_or(0, |point| point.worth as i32 - worth as i32 + 1)
    }
    async fn run() {
        Intro::choose_menu_button(IntroState::NewGame);
        RouteSteps::wait(Self::MENU_TIME).await;
        NeuroNetExit::click_new_game(IntroState::Freeplay);
        RouteSteps::when(TestDriver::idle_in_base).await;
        Self::watch_for(Self::QUIET_TIME).await;
        Self::check_shown(&[], "a new freeplay game").await;
        let start_level = Self::level();
        let mut expected = Vec::new();
        Self::level_up(Self::next_level_worth(), &mut expected, "docked").await;
        if Self::level() != start_level + 1 {
            RouteSteps::fail::<()>(&format!(
                "earning enough for level {} reached level {}",
                start_level + 1,
                Self::level()
            ))
            .await;
        }
        let saved_level = Self::level();
        let Some(saved_game) = SinglePlayerSaveRoute::save_game(Self::SAVE).await else {
            return;
        };
        let worth = Side::Server.run(|| {
            ContentPlayer::find(Player::client_id()).map_or(0.0, |player| player.get_worth())
        });
        TestDriver::command(TestCommand::Earn(-(worth as i32)));
        RouteSteps::until_why(
            || {
                Self::watch();
                Self::level() < saved_level
            },
            Self::ANSWER_TIME,
            || format!("the level stayed {} after losing worth", Self::level()),
        )
        .await;
        TestDriver::report(&format!("lost worth: level {}", Self::level()));
        ClientMain::set_character(saved_game, false);
        RouteSteps::until_why(
            || {
                Self::watch();
                TestDriver::idle_in_base() && Self::level() == saved_level
            },
            Self::ANSWER_TIME,
            || {
                format!(
                    "the save loaded at level {}, was {saved_level}",
                    Self::level()
                )
            },
        )
        .await;
        Self::watch_for(Self::QUIET_TIME).await;
        Self::check_shown(&expected, "after loading the save").await;
        TestDriver::report(&format!(
            "loaded the save at level {saved_level}: no notice"
        ));
        TestDriver::finish(true, None);
    }
    async fn run_multiplayer() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::idle_in_base).await;
        Self::watch_for(Self::QUIET_TIME).await;
        Self::check_shown(&[], "after logging in").await;
        let mut expected = Vec::new();
        Self::level_up(Self::FIRST_EARNED, &mut expected, "docked").await;
        TestDriver::launch();
        RouteSteps::when(|| {
            Self::watch();
            TestDriver::in_control_in_space()
        })
        .await;
        Self::level_up(Self::SECOND_EARNED, &mut expected, "space").await;
        TestDriver::finish(true, None);
    }
}
