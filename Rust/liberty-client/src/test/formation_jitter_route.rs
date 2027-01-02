use crate::bases::ScriptSequence;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::interface::UserCommand;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ObjectId;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::ShipAiTrailDirective;

pub struct FormationJitterRoute;

impl FormationJitterRoute {
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-formation-jitter", || Box::pin(Self::run()));
    pub const LEAD: TestRoute = TestRoute::new("mp-lead-jitter", || Box::pin(Self::run_lead()));
    const SEARCH_TIME: u64 = 60000;
    const FORMATION_TIME: u64 = 30000;
    const HOLD_TIME: u64 = 40000;
    const LEADER_SPEED: f32 = 40.0;
    const LEADER_RANGE: f32 = 4000.0;
    const WING_RANGE: f32 = 300.0;
    const CLOSE_RANGE: f32 = 150.0;
    const CLOSE_TIME: u64 = 90000;
    const TRAIL_DISTANCE: f32 = 300.0;
    const TRAIL_RANGE: f32 = 450.0;
    const TRAIL_TIME: u64 = 90000;
    fn moving() -> Option<ObjectId> {
        let player = Autopilot::player_object();
        let own = player.get_position();
        Autopilot::objects(ObjectKind::Ship)
            .into_iter()
            .filter(|ship| {
                !Autopilot::same(ship, &player)
                    && Autopilot::common_object(ship)
                        .is_some_and(|common| common.get_velocity().length() > Self::LEADER_SPEED)
                    && ship.get_position().distance(own) < Self::LEADER_RANGE
            })
            .min_by(|a, b| {
                a.get_position()
                    .distance(own)
                    .total_cmp(&b.get_position().distance(own))
            })
            .map(|ship| ship.get_id())
    }
    fn distance_to(id: ObjectId) -> f32 {
        ObjectDatabase::find_by_id(id, ObjectKind::Ship).map_or(f32::INFINITY, |ship| {
            ship.get_position()
                .distance(Autopilot::player_object().get_position())
        })
    }
    async fn run_lead() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        let mut target = ObjectId::none();
        RouteSteps::until(
            || Self::moving().inspect(|found| target = *found).is_some(),
            Self::SEARCH_TIME,
            "no moving NPC in range",
        )
        .await;
        TestDriver::report(&format!("trailing 0x{:08x}", target.value));
        Autopilot::set_target_id(target);
        Hud::target_object(target, 0);
        let trail = ShipAiTrailDirective::new();
        trail.target.set(target);
        trail.distance.set(Self::TRAIL_DISTANCE);
        Autopilot::set_directive(&Autopilot::player_ship(), BehaviorType::Trail, Some(trail));
        RouteSteps::until(
            || Self::distance_to(target) < Self::TRAIL_RANGE,
            Self::TRAIL_TIME,
            "the player did not reach the target",
        )
        .await;
        TestDriver::report("behind the target");
        RouteSteps::wait(Self::hold_time()).await;
        TestDriver::report(&format!(
            "distance at the end {:.0}",
            Self::distance_to(target)
        ));
        TestDriver::finish(true, None);
    }
    fn leader() -> Option<ObjectId> {
        let player = Autopilot::player_object();
        let own = player.get_position();
        let ships: Vec<_> = Autopilot::objects(ObjectKind::Ship)
            .into_iter()
            .filter(|ship| !Autopilot::same(ship, &player))
            .collect();
        ships
            .iter()
            .filter(|ship| {
                let speed = Autopilot::common_object(ship)
                    .map_or(0.0, |common| common.get_velocity().length());
                let position = ship.get_position();
                speed > Self::LEADER_SPEED
                    && position.distance(own) < Self::LEADER_RANGE
                    && ships.iter().any(|other| {
                        !Autopilot::same(other, ship)
                            && other.get_position().distance(position) < Self::WING_RANGE
                    })
            })
            .min_by(|a, b| {
                a.get_position()
                    .distance(own)
                    .total_cmp(&b.get_position().distance(own))
            })
            .map(|ship| ship.get_id())
    }
    fn closest() -> f32 {
        let player = Autopilot::player_object();
        let own = player.get_position();
        Autopilot::objects(ObjectKind::Ship)
            .into_iter()
            .filter(|ship| !Autopilot::same(ship, &player))
            .map(|ship| ship.get_position().distance(own))
            .fold(f32::INFINITY, f32::min)
    }
    fn hold_time() -> u64 {
        TestDriver::variable("LIBERTY_TEST_JITTER_HOLD")
            .and_then(|seconds| seconds.parse::<u64>().ok())
            .map_or(Self::HOLD_TIME, |seconds| seconds * 1000)
    }
    async fn run() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        let mut leader = ObjectId::none();
        RouteSteps::until(
            || Self::leader().inspect(|found| leader = *found).is_some(),
            Self::SEARCH_TIME,
            "no moving NPC wing in range",
        )
        .await;
        TestDriver::report(&format!("formation with 0x{:08x}", leader.value));
        RouteSteps::until(
            || {
                Autopilot::order(
                    leader,
                    UserCommand::ManeuverFormation,
                    BehaviorType::Formation,
                );
                Autopilot::player_behavior() == BehaviorType::Formation
            },
            Self::FORMATION_TIME,
            "the player did not enter formation",
        )
        .await;
        TestDriver::report("in formation");
        RouteSteps::until(
            || Self::closest() < Self::CLOSE_RANGE,
            Self::CLOSE_TIME,
            "the player did not reach the wing",
        )
        .await;
        TestDriver::report("with the wing");
        Hud::target_object(leader, 0);
        RouteSteps::wait(Self::hold_time()).await;
        TestDriver::report(&format!(
            "behaviour at the end {:?}",
            Autopilot::player_behavior()
        ));
        TestDriver::finish(true, None);
    }
}
