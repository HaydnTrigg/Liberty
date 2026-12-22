use crate::common::FormattedStringExtensionsTrait;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::HudWaypoint;
use crate::flight::Space;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::MissionTest;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_game::common::SystemId;
use liberty_game::common::ai::BehaviorType;

pub struct SinglePlayerMissionRoute;

impl SinglePlayerMissionRoute {
    pub const ROUTE: TestRoute = TestRoute::new("sp-mission", || Box::pin(Self::run()));
    pub const TARGET_TIME: u64 = 5000;
    pub const CLOSE_IN: f32 = 300.0;
    async fn run() {
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("save loaded");
        MissionTest::accept_first_job().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;

        let start = Autopilot::game_now();
        let mut objective = Vector::default();
        RouteSteps::when(|| Self::goto_objective(start, &mut objective)).await;
        let start_distance = (objective - Autopilot::player_object().get_position()).magnitude();
        TestDriver::report(&format!(
            "going to the objective, {start_distance:.0} m away"
        ));

        RouteSteps::when(|| Self::fly(objective, start_distance)).await;
        TestDriver::finish(true, None);
    }
    fn goto_objective(start: u64, objective: &mut Vector) -> bool {
        let Some(first) = Player::get_objective(0)
            .filter(|first| first.get_location(objective, &mut SystemId::none()))
        else {
            TestDriver::finish(false, Some("the mission's objective has no place"));
            return false;
        };
        HudContactList::show_objective(0);
        let target = first
            .get_object()
            .or_else(|| HudWaypoint::current()?.get_object());
        let ship = Autopilot::find_player_ship();
        if let Some(target) = target.as_ref().filter(|_| ship.is_some()) {
            Hud::target_object(target.get_id(), 0);
            KeyMap::send_event(UserCommand::ManeuverGoto, false);
        }
        if target.is_some()
            && ship.is_some_and(|ship| Autopilot::behavior(&ship) == BehaviorType::Goto)
        {
            return true;
        }
        if Autopilot::game_now().wrapping_sub(start) > Self::TARGET_TIME {
            TestDriver::finish(
                false,
                Some(if target.is_none() {
                    "the objective was not targeted"
                } else {
                    "the ship did not take the goto"
                }),
            );
        }
        false
    }
    fn fly(objective: Vector, start_distance: f32) -> bool {
        let Some(player) = Space::get_player().filter(|_| Player::get_objective_count() != 0)
        else {
            TestDriver::finish(false, Some("the ship or the objectives are gone"));
            return false;
        };
        let distance = (objective - player.get_position()).magnitude();
        if start_distance - distance < Self::CLOSE_IN && distance > Self::CLOSE_IN {
            return false;
        }
        let Some(text) = Self::objective_text() else {
            return false;
        };
        TestDriver::report(&format!("{distance:.0} m from the objective; \"{text}\""));
        true
    }
    fn objective_text() -> Option<String> {
        let objective = Autopilot::active_objective().and_then(Player::get_objective)?;
        let mut text = String::new();
        objective.text.format(&mut text, 255);
        text.contains(|character: char| !character.is_whitespace())
            .then_some(text)
    }
}
