use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::Destination;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use crate::test::TradeLaneRoute;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::Timing;
use liberty_game::common::Universe;
use liberty_game::common::ai::BehaviorType;
use liberty_game::content::SpacePop;

struct GateFlight {
    gate: Destination,
    exit: Destination,
    dock_time: f64,
    sample_time: f64,
    arrival_time: Option<f64>,
}

pub struct GateRoute;

impl GateRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("gate", || Box::pin(Self::run()))
    };
    async fn next_step() {
        RouteSteps::next().await;
        if TestDriver::died() {
            RouteSteps::end(false, "the ship was destroyed").await
        }
    }
    async fn in_control() {
        loop {
            Self::next_step().await;
            if TestDriver::in_control_in_space() {
                return;
            }
        }
    }
    async fn run() {
        let system = TestDriver::variable("LIBERTY_TEST_GATE_SYSTEM");
        let exit = Autopilot::read_position("LIBERTY_TEST_GATE_EXIT");
        let (Some(gate), Some(system), Some(position)) = (Destination::try_read(), system, exit)
        else {
            TestDriver::finish(false, Some("the gate is not set"));
            return;
        };
        let exit = Destination {
            system: Universe::get_system_id(Some(&system)),
            position,
            ..gate
        };
        let lane = TestDriver::variable("LIBERTY_TEST_LANE").unwrap_or_default();
        let lane: Vec<&str> = lane.split(',').filter(|ring| !ring.is_empty()).collect();
        Autopilot::protect_from_launch();

        if let [first, .., last] | [first @ last] = lane[..] {
            Self::ride_lane(first, last).await;
        }
        loop {
            Self::in_control().await;
            if TestDriver::dock_with(gate.dock) {
                break;
            }
        }
        Autopilot::protect();
        let mut flight = GateFlight {
            gate,
            exit,
            dock_time: Timing::get_global_time(),
            sample_time: 0.0,
            arrival_time: None,
        };
        loop {
            Self::next_step().await;
            if Space::get_player().is_some() {
                flight.watch();
            }
        }
    }
    async fn ride_lane(first: &str, last: &str) {
        loop {
            Self::in_control().await;
            Autopilot::protect();
            SpacePop::set_tradelane_attacks(false);
            if TestDriver::dock_with(ObjectId::from_nickname(Some(first))) {
                break;
            }
        }
        loop {
            Self::in_control().await;
            Autopilot::protect();
            if Autopilot::stuck() {
                TestDriver::finish(false, Some("the ship has stopped moving in the lane"));
            }
            if Autopilot::player_behavior() != BehaviorType::Dock {
                break;
            }
        }
        let position = Autopilot::player_object().get_position();
        if TradeLaneRoute::find_object(last)
            .is_none_or(|end| (position - end).magnitude() > TradeLaneRoute::ARRIVED_DISTANCE)
        {
            RouteSteps::end(false, "the ship left the lane before its end").await
        }
        PlayerControls::set_throttle(0.0);
        TestDriver::report("out of the lane");
        Autopilot::moved();
    }
}

impl GateFlight {
    const SAMPLE_INTERVAL: f64 = 0.5;
    const ARRIVAL_WAIT: f64 = 1.0;
    const EXIT_RANGE: f32 = 3000.0;
    fn watch(&mut self) {
        let in_control = TestDriver::in_control_in_space();
        let time = Timing::get_global_time();
        let arrived = Player::system() == self.exit.system
            && (Autopilot::player_object().get_position() - self.exit.position).magnitude()
                < Self::EXIT_RANGE;
        if time - self.sample_time >= Self::SAMPLE_INTERVAL {
            self.sample_time = time;
            self.sample(time - self.dock_time, arrived, in_control);
            if std::env::var_os("LIBERTY_TEST_GATE_CAPTURE").is_some() {
                TestDriver::capture(&format!("t{:06.2}", time - self.dock_time));
            }
        }
        if in_control && arrived {
            Autopilot::protect();
            let arrival_time = *self.arrival_time.get_or_insert(time);
            if time - arrival_time >= Self::ARRIVAL_WAIT {
                TestDriver::finish(true, None);
            }
        } else if in_control
            && Player::system() == self.gate.system
            && self.arrival_time.is_none()
            && Autopilot::player_behavior() != BehaviorType::Dock
        {
            TestDriver::finish(false, Some("the ship gave up the dock"));
        } else if in_control && Autopilot::stuck() {
            TestDriver::finish(false, Some("the ship has stopped moving"));
        }
    }
    fn sample(&self, time: f64, arrived: bool, in_control: bool) {
        let ship = Autopilot::player_ship();
        let (place, name) = if arrived {
            (self.exit, "exit")
        } else {
            (self.gate, "gate")
        };
        let position = Autopilot::player_object().get_position() - place.position;
        let heading = Autopilot::forward(&ship);
        TestDriver::report(&format!(
            "sample {time:.2} {name} {} {} {:.1} {:.1} {:.1} {:.3} {:.3} {:.3} {:.1}",
            i32::from(in_control),
            Autopilot::behavior(&ship).0,
            position.x,
            position.y,
            position.z,
            heading.x,
            heading.y,
            heading.z,
            ship.get_velocity().magnitude()
        ));
    }
}
