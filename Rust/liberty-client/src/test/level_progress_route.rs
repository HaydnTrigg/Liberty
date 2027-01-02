use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetPlayerInfo;
use crate::screens::current;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestCommand;
use liberty_game::common::Side;
use liberty_game::content::players::ContentPlayerStats;

#[derive(Clone, Copy, PartialEq)]
struct Shown {
    level: i32,
    worth: i32,
    needed: i32,
}

pub struct LevelProgressRoute;

impl LevelProgressRoute {
    pub const ROUTE: TestRoute = TestRoute::new("level-progress", || Box::pin(Self::run()));
    const ANSWER_TIME: u64 = 10000;
    const SHOW_TIME: u64 = 2000;
    const RESEND_TIME: u64 = 2000;
    fn number(line: i32) -> Option<i32> {
        let window = NeuroNetPlayerInfo::with_open_window(current)?;
        let text = window.controls().statistic_values[line as usize].get_text()?;
        let digits: String = text.chars().filter(char::is_ascii_digit).collect();
        digits.parse().ok()
    }
    fn shown() -> Option<Shown> {
        Some(Shown {
            level: Self::number(NeuroNetPlayerInfo::STATISTIC_RANK)?,
            worth: Self::number(NeuroNetPlayerInfo::STATISTIC_WORTH)?,
            needed: Self::number(NeuroNetPlayerInfo::STATISTIC_MONEY_TO_NEXT_RANK)?,
        })
    }
    fn next_level_worth(level: i32) -> Option<i32> {
        Side::Server
            .run(ContentPlayerStats::census_toughness_scale)
            .iter()
            .find(|point| point.rank == level + 1)
            .map(|point| point.worth as i32)
    }
    async fn check_shown(why: &str) -> Shown {
        RouteSteps::until(|| Self::shown().is_some(), Self::ANSWER_TIME, why).await;
        let Some(shown) = Self::shown() else {
            return RouteSteps::fail(why).await;
        };
        let Some(next_worth) = Self::next_level_worth(shown.level) else {
            return RouteSteps::fail(&format!("level {} has no next level", shown.level)).await;
        };
        if shown.needed != next_worth - shown.worth {
            return RouteSteps::fail(&format!(
                "level {}, worth {}: {} shown to the next level, {} needed for {next_worth}",
                shown.level,
                shown.worth,
                shown.needed,
                next_worth - shown.worth
            ))
            .await;
        }
        TestDriver::report(&format!(
            "level {}, worth {}: {} shown to the next level at {next_worth}",
            shown.level, shown.worth, shown.needed
        ));
        shown
    }
    async fn open_player_info() {
        let mut last_sent = None;
        RouteSteps::until(
            || {
                if NeuroNetPlayerInfo::with_open_window(current).is_some() {
                    return true;
                }
                let now = Autopilot::game_now();
                if !NeuroNet::is_unavailable()
                    && !NeuroNet::is_window_open()
                    && last_sent.is_none_or(|sent: u64| now.wrapping_sub(sent) > Self::RESEND_TIME)
                {
                    KeyMap::send_event(UserCommand::PlayerStatistics, false);
                    last_sent = Some(now);
                }
                false
            },
            Self::ANSWER_TIME,
            "the player information screen did not open",
        )
        .await;
    }
    async fn run() {
        Intro::choose_menu_button(IntroState::NewGame);
        RouteSteps::wait(Self::SHOW_TIME).await;
        NeuroNetExit::click_new_game(IntroState::Freeplay);
        TestDriver::report("new game: freeplay");
        RouteSteps::when(TestDriver::idle_in_base).await;
        RouteSteps::wait(Self::SHOW_TIME).await;
        Self::open_player_info().await;
        let start =
            Self::check_shown("the player information screen shows no credits to the next level")
                .await;
        TestDriver::command(TestCommand::Earn(start.needed));
        RouteSteps::until(
            || Self::shown().is_some_and(|shown| shown.worth != start.worth),
            Self::ANSWER_TIME,
            "the shown worth did not change after earning",
        )
        .await;
        let earned =
            Self::check_shown("the player information screen lost the credits to the next level")
                .await;
        if earned.level <= start.level || earned.needed == start.needed {
            return RouteSteps::fail(&format!(
                "earning {} credits left level {} and {} to the next level",
                start.needed, earned.level, earned.needed
            ))
            .await;
        }
        RouteSteps::wait(Self::SHOW_TIME).await;
        TestDriver::capture("progress");
        TestDriver::finish(true, None);
    }
}
