use crate::bases::ScriptSequence;
use crate::flight::PlayerControls;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_game::TestCommand;
use liberty_game::TestServer;
use liberty_game::common::GameObject;

pub struct RelocateRoute;

impl RelocateRoute {
    pub const ROUTE: TestRoute = TestRoute::new("relocate", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-relocate", || Box::pin(Self::run_multiplayer()));
    const STILL_SPEED: f32 = 1.0;
    const ANSWER_TIME: u64 = 5000;
    const STAY_TIME: u64 = 3000;
    const RANGE: f32 = 100.0;
    async fn run() {
        FlyRoute::start();
        Self::relocate().await;
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        Self::relocate().await;
    }
    fn distance(place: Vec3) -> f32 {
        (Autopilot::player_object().get_position() - place).length()
    }
    async fn relocate() {
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        PlayerControls::set_throttle(0.0);
        RouteSteps::when(|| Autopilot::player_ship().get_velocity().length() < Self::STILL_SPEED)
            .await;
        let place = Autopilot::player_object().get_position() + TestServer::RELOCATE_OFFSET;
        TestDriver::command(TestCommand::Relocate);
        RouteSteps::until_why(
            || Self::distance(place) < Self::RANGE,
            Self::ANSWER_TIME,
            || {
                format!(
                    "the server moved the player's ship to {place}, but it is {:.0} m from there",
                    Self::distance(place)
                )
            },
        )
        .await;
        RouteSteps::wait(Self::STAY_TIME).await;
        let distance = Self::distance(place);
        if distance >= Self::RANGE {
            RouteSteps::fail::<()>(&format!(
                "the player's ship left the place the server moved it to and is {distance:.0} m from there"
            ))
            .await;
        }
        TestDriver::report(&format!(
            "the server moved the player's ship to {place}; it is {distance:.0} m from there"
        ));
        TestDriver::finish(true, None);
    }
}
