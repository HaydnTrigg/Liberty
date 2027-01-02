use crate::ClientConfig;
use crate::bases::ScriptSequence;
use crate::flight::ClientGameObject;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use crate::test::TradeLaneRoute;
use liberty_game::TestCommand;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::SimpleObject;
use liberty_game::common::ai::BehaviorType;
use std::rc::Rc;

pub struct WaypointRoute;

impl WaypointRoute {
    pub const ROUTE: TestRoute = TestRoute::new("waypoints", || Box::pin(Self::run(false)));
    pub const BACKGROUND: TestRoute =
        TestRoute::new("waypoints-background", || Box::pin(Self::run(true)));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-waypoints", || Box::pin(Self::run_multiplayer(false)));
    pub const MULTIPLAYER_BACKGROUND: TestRoute = TestRoute::new("mp-waypoints-background", || {
        Box::pin(Self::run_multiplayer(true))
    });
    const BEYOND_LANE: f32 = 3000.0;
    const ANSWER_TIME: u64 = 10000;
    const RIDE_TIME: u64 = 120000;
    const SETTLE_TIME: u64 = 1000;
    async fn run(background: bool) {
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Self::ride(background).await;
    }
    async fn run_multiplayer(background: bool) {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        ClientConfig::current().run_inactive.set(false);
        Self::ride(background).await;
    }
    fn is_ring(object: &Rc<dyn ClientGameObject>) -> bool {
        Autopilot::solar_of(object)
            .is_some_and(|solar| solar.get_object_type() == ObjectType::TradelaneRing)
    }
    fn walk(ring: &Rc<dyn ClientGameObject>, forward: bool) -> Vec<Rc<dyn ClientGameObject>> {
        std::iter::successors(Some(ring.clone()), |ring| {
            Autopilot::next_ring(ring, forward)
        })
        .collect()
    }
    fn ring_waypoints(rings: &[ObjectId]) -> usize {
        (0..Player::waypoint_count())
            .filter_map(Player::get_waypoint)
            .filter(|waypoint| rings.contains(&waypoint.object_id.get()))
            .count()
    }
    async fn ride(background: bool) {
        TestDriver::command(TestCommand::NoTradeLaneAttacks);
        PlayerControls::set_throttle(0.0);
        let Some(nearest) = Autopilot::nearest(ObjectKind::Solar, f32::MAX, Self::is_ring) else {
            return RouteSteps::fail("the system has no trade lane").await;
        };
        let (ahead, behind) = (Self::walk(&nearest, true), Self::walk(&nearest, false));
        let rings: Vec<ObjectId> = ahead
            .iter()
            .chain(&behind)
            .map(|ring| ring.get_id())
            .collect();
        let lane = if ahead.len() >= behind.len() {
            ahead
        } else {
            behind
        };
        let [.., before_last, last] = lane.as_slice() else {
            return RouteSteps::fail("the nearest trade lane has one ring").await;
        };
        let last = last.get_position();
        let destination =
            last + (last - before_last.get_position()).normalize() * Self::BEYOND_LANE;

        Player::clear_waypoints();
        Player::request_best_path(
            Autopilot::player_object().get_position(),
            destination,
            ObjectId::none(),
            Player::system(),
            false,
        );
        RouteSteps::until(
            || Self::ring_waypoints(&rings) > 0,
            Self::ANSWER_TIME,
            "the best path has no waypoint at the lane's rings",
        )
        .await;
        let lane_waypoints = Self::ring_waypoints(&rings);
        TestDriver::report(&format!(
            "{} waypoint(s), {lane_waypoints} at the rings of a lane of {} rings",
            Player::waypoint_count(),
            lane.len()
        ));

        if background {
            TestDriver::deactivate(0);
        }
        let Some(entry) = Autopilot::ring_toward(&nearest, destination) else {
            return RouteSteps::fail("the lane does not carry toward its end").await;
        };
        if !TestDriver::dock_with(entry.get_id()) {
            return;
        }
        RouteSteps::until(
            || {
                TestDriver::in_control_in_space()
                    && Autopilot::player_behavior() != BehaviorType::Dock
                    && (Autopilot::player_object().get_position() - last).length()
                        < TradeLaneRoute::ARRIVED_DISTANCE
            },
            Self::RIDE_TIME,
            "the ship did not ride the lane to its end",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        if background {
            TestDriver::activate();
        }

        let left = Self::ring_waypoints(&rings);
        TestDriver::report(&format!(
            "{} of {lane_waypoints} lane waypoint(s) completed, {} waypoint(s) left",
            lane_waypoints - left,
            Player::waypoint_count()
        ));
        if left > 0 {
            return RouteSteps::fail("a waypoint the ship passed was not completed").await;
        }
        TestDriver::finish(true, None);
    }
}
