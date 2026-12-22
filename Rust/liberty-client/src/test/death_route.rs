use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_platform::DotNetRandom;
use std::rc::Rc;

pub struct DeathRoute {
    death: String,
    target: ObjectId,
    point: Vector,
    goal: Vector,
    radius: f32,
    launch: bool,
    backing: bool,
    moving: u64,
    leg_start: u64,
    last_status: u64,
    died_at: Option<u64>,
    random: DotNetRandom,
}

impl DeathRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("death-run", || Box::pin(Self::run()))
    };
    const RUN_UP_GAP: f32 = 1500.0;
    const STALL_TIME: u64 = 1000;
    const LEG_TIME: u64 = 8000;
    const STATUS_INTERVAL: u64 = 5000;
    const DEATH_VIEW_TIME: u64 = 3000;
    async fn run() {
        let point = Autopilot::read_position("LIBERTY_TEST_POINT").unwrap_or_default();
        let mut route = Self {
            death: TestDriver::variable("LIBERTY_TEST_DEATH").unwrap_or_default(),
            target: TestDriver::variable("LIBERTY_TEST_TARGET")
                .map_or(ObjectId::none(), |target| {
                    ObjectId::from_nickname(Some(&target))
                }),
            point,
            goal: point,
            radius: TestDriver::variable("LIBERTY_TEST_RADIUS")
                .and_then(|radius| radius.trim().parse().ok())
                .unwrap_or(0.0),
            launch: Player::is_docked(),
            backing: false,
            moving: 0,
            leg_start: 0,
            last_status: 0,
            died_at: None,
            random: DotNetRandom::new(1),
        };
        RouteSteps::every(|| route.update()).await;
    }
    fn update(&mut self) {
        let now = Autopilot::game_now();
        if TestDriver::died() {
            match self.died_at {
                None => {
                    self.died_at = Some(now);
                    TestDriver::report("the ship is destroyed");
                }
                Some(died_at) if now.wrapping_sub(died_at) > Self::DEATH_VIEW_TIME => {
                    TestDriver::finish(true, None)
                }
                Some(_) => {}
            }
            return;
        }
        if self.launch {
            TestDriver::launch_and_fly();
            self.launch = !TestDriver::in_control_in_space();
            return;
        }
        if !TestDriver::in_control_in_space() {
            return;
        }
        let ship = Autopilot::player_ship();
        if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            let distance = (self.point - Autopilot::player_object().get_position()).magnitude();
            TestDriver::report(&format!(
                "{}; hull {:.0}; {distance:.0} m from the point",
                self.death,
                ship.get_hit_points()
            ));
        }
        match self.death.as_str() {
            "fly" => Self::fly_at(self.point),
            "ram" => self.ram(&ship),
            "roam" => self.roam(),
            _ => PlayerControls::set_throttle(0.0),
        }
    }
    fn fly_at(point: Vector) {
        if Autopilot::face(point) {
            PlayerControls::set_throttle(1.0);
            PlayerControls::set_cruise(true);
        }
    }
    fn ram(&mut self, ship: &Rc<Ship>) {
        let Some(target) = ObjectDatabase::find_by_id(self.target, ObjectKind::Solar) else {
            TestDriver::finish(false, Some("the object to ram is not in the system"));
            return;
        };
        let object = Autopilot::common_object(&target).expect("The target has no common object.");
        let center = object.get_center_of_mass();
        let away = Autopilot::player_object().get_position() - center;
        let gap = away.magnitude() - object.get_radius();
        let now = Autopilot::game_now();
        if ship.get_velocity().magnitude() > 20.0 || self.moving == 0 {
            self.moving = now;
        }
        if if self.backing {
            gap > Self::RUN_UP_GAP
        } else {
            now.wrapping_sub(self.moving) > Self::STALL_TIME
        } {
            self.backing = !self.backing;
            self.moving = now;
            Autopilot::set_last_order(0);
        }
        Self::fly_at(if self.backing {
            center + away * ((object.get_radius() + Self::RUN_UP_GAP * 2.0) / away.magnitude())
        } else {
            center
        });
    }
    fn roam(&mut self) {
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.leg_start) > Self::LEG_TIME
            || (self.goal - Autopilot::player_object().get_position()).magnitude() < 300.0
        {
            self.leg_start = now;
            Autopilot::set_last_order(0);
            let mut offset = || (self.random.next_double() as f32 * 1.4 - 0.7) * self.radius;
            let (x, y, z) = (offset(), offset() * 0.2, offset());
            self.goal = self.point + Vector::new(x, y, z);
        }
        Self::fly_at(self.goal);
    }
}
