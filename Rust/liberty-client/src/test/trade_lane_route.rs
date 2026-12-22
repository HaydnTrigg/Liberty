use crate::flight::Hud;
use crate::flight::PlayerControls;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ObjectId;
use liberty_game::common::Timing;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::ai::BehaviorType;
use liberty_game::content::SpacePop;
use liberty_platform::clock;
use liberty_platform::eq_ignore_case;

pub struct TradeLaneRoute;

impl TradeLaneRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("tradelane", || Box::pin(Self::run()))
    };
    const DEFAULT_RING_PREFIX: &str = "Ku01_Trade_Lane_Ring_";
    const DEFAULT_FIRST_RING: i32 = 47;
    const DEFAULT_LAST_RING: i32 = 53;
    pub const ARRIVED_DISTANCE: f32 = 5000.0;
    pub fn find_object(nickname: &str) -> Option<Vector> {
        let system = Universe::get_system(Player::system())?;
        let object = UniverseStarSystemSystemObject::new();
        (0..system.get_object_count() as i32).find_map(|index| {
            (system.get_object(index, &object)
                && eq_ignore_case(&object.nickname.borrow(), nickname))
            .then(|| object.position.get())
        })
    }
    fn ring_ahead(rings: &[String], last_ring: Vector) -> &str {
        let position = Autopilot::player_object().get_position();
        let distance_left = (position - last_ring).magnitude();
        let mut ahead = &rings[rings.len() - 1];
        let mut ahead_distance = f32::MAX;
        for ring in &rings[..rings.len() - 1] {
            if let Some(ring_position) = Self::find_object(ring)
                .filter(|&ring_position| (ring_position - last_ring).magnitude() < distance_left)
            {
                let distance = (ring_position - position).magnitude();
                if distance < ahead_distance {
                    ahead = ring;
                    ahead_distance = distance;
                }
            }
        }
        ahead
    }
    fn find_lane(rings: &[String]) -> Option<Vector> {
        let last_ring = if rings.len() < 2 {
            None
        } else {
            Self::find_object(&rings[rings.len() - 1])
                .filter(|_| Self::find_object(&rings[0]).is_some())
        };
        if last_ring.is_none() {
            TestDriver::finish(false, Some("the system does not have the lane's rings"));
        }
        last_ring
    }
    async fn run() {
        let named: Option<Vec<Vec<String>>> =
            TestDriver::variable("LIBERTY_TEST_LANE").map(|lanes| {
                let rings = |lane: &str| {
                    lane.split(',')
                        .map(str::trim)
                        .filter(|ring| !ring.is_empty())
                        .map(str::to_string)
                        .collect()
                };
                lanes
                    .split(';')
                    .filter(|lane| !lane.is_empty())
                    .map(rings)
                    .collect()
            });
        let strict = named.is_some();
        let lanes = named.unwrap_or_else(|| {
            vec![
                (Self::DEFAULT_FIRST_RING..=Self::DEFAULT_LAST_RING)
                    .map(|ring| format!("{}{ring}", Self::DEFAULT_RING_PREFIX))
                    .collect(),
            ]
        });

        RouteSteps::when(TestDriver::in_control_in_space).await;
        let Some(mut last_ring) = Self::find_lane(&lanes[0]) else {
            return;
        };
        if strict {
            SpacePop::set_tradelane_attacks(false);
        }
        PlayerControls::set_throttle(0.0);
        let space_entered = Timing::get_global_time();
        let real_start = clock::timestamp();
        let pass = || {
            TestDriver::report(&format!(
                "flight {:.1} game seconds in {:.1} real seconds",
                Timing::get_global_time() - space_entered,
                clock::elapsed_seconds(real_start)
            ));
            TestDriver::finish(true, None);
        };

        for (index, rings) in lanes.iter().enumerate() {
            if index > 0 {
                let Some(ring) = Self::find_lane(rings) else {
                    return;
                };
                last_ring = ring;
            }
            if TestDriver::dock_with(ObjectId::from_nickname(Some(&rings[0]))) {
                TestDriver::report(&format!("in space, docking with {}", rings[0]));
            }
            loop {
                RouteSteps::when(TestDriver::in_control_in_space).await;
                if Autopilot::player_behavior() == BehaviorType::Dock {
                    continue;
                }
                if (Autopilot::player_object().get_position() - last_ring).magnitude()
                    < Self::ARRIVED_DISTANCE
                {
                    PlayerControls::set_throttle(0.0);
                    break;
                }
                let ring = Self::ring_ahead(rings, last_ring);
                if strict {
                    TestDriver::finish(
                        false,
                        Some(&format!("the ship left the lane before {ring}")),
                    );
                    return;
                }
                Hud::target_object(ObjectId::from_nickname(Some(ring)), 0);
                KeyMap::send_event(UserCommand::ManeuverDock, false);
                if Autopilot::player_behavior() == BehaviorType::Dock {
                    TestDriver::report(&format!("out of the lane, docking with {ring}"));
                } else {
                    TestDriver::report(&format!(
                        "out of the lane before {ring}, which refuses to dock (the lane disrupted)"
                    ));
                    pass();
                    return;
                }
            }
            RouteSteps::when(TestDriver::in_control_in_space).await;
        }
        pass();
    }
}
