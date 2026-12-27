use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_game::TestCommand;
use liberty_game::TestServer;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use std::rc::Rc;

pub struct RamRoute;

impl RamRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("ram", || Box::pin(Self::run()))
    };
    const SETTLE_TIME: u64 = 2000;
    const STILL_SPEED: f32 = 1.0;
    const FOUND_RANGE: f32 = 50.0;
    const ASTEROID_RANGE: f32 = 2000.0;
    fn target() -> Option<ObjectId> {
        match TestDriver::variable("LIBERTY_TEST_TARGET").as_deref() {
            Some("ship") => Some(ObjectId::none()),
            Some("asteroid") => {
                Autopilot::nearest(ObjectKind::Asteroid, Self::ASTEROID_RANGE, |_| true)
                    .map(|asteroid| asteroid.get_id())
            }
            Some(nickname) => Some(ObjectId::from_nickname(Some(nickname))),
            None => None,
        }
    }
    fn ship_near(point: Vec3) -> Option<Rc<Ship>> {
        Autopilot::nearest(ObjectKind::Ship, f32::MAX, |object| {
            (object.get_position() - point).length() < Self::FOUND_RANGE
        })
        .and_then(|object| Autopilot::ship_of(&object))
    }
    async fn run() {
        RouteSteps::when(|| {
            if TestDriver::in_control_in_space() {
                return true;
            }
            TestDriver::launch_and_fly();
            false
        })
        .await;
        Autopilot::protect();
        PlayerControls::set_throttle(0.0);
        RouteSteps::when(|| Autopilot::player_ship().get_velocity().length() < Self::STILL_SPEED)
            .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let Some(target) = Self::target() else {
            TestDriver::finish(false, Some("no target to ram (LIBERTY_TEST_TARGET)"));
            return;
        };
        let player = Autopilot::player_object();
        let starts =
            TestServer::ram_starts(player.get_position(), player.get_orientation(), target);
        TestDriver::command(TestCommand::Ram(target));
        TestDriver::report(&format!(
            "sent {} ship(s) at {}",
            starts.len(),
            TestDriver::variable("LIBERTY_TEST_TARGET").unwrap_or_default()
        ));
        let mut rams: Vec<(Rc<Ship>, f32)> = Vec::new();
        RouteSteps::when(|| {
            rams = starts
                .iter()
                .filter_map(|&start| Self::ship_near(start))
                .map(|ship| {
                    let hit_points = ship.get_hit_points();
                    (ship, hit_points)
                })
                .collect();
            rams.len() == starts.len()
        })
        .await;
        TestDriver::report("the ram ship(s) are flying");
        RouteSteps::when(|| {
            rams.iter()
                .any(|(ship, hit_points)| ship.get_hit_points() < *hit_points)
        })
        .await;
        let Some((ship, hit_points)) = rams.iter().find(|(ship, hit_points)| {
            let left = ship.get_hit_points();
            left > 0.0 && left < *hit_points
        }) else {
            TestDriver::finish(
                false,
                Some("the ram ship was lost without being damaged first"),
            );
            return;
        };
        TestDriver::report(&format!(
            "a ram ship collided and lost {:.1} hit points",
            hit_points - ship.get_hit_points()
        ));
        TestDriver::finish(true, None);
    }
}
