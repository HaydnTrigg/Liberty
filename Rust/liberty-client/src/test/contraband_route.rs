use crate::common::FrameTiming;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::screens::NeuroNetMissionMessage;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::Patrol;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestHooks;
use liberty_game::common::EquipmentItem;
use liberty_game::common::GoodList;
use liberty_game::common::ObjectId;
use liberty_game::common::SimpleObject;
use liberty_game::common::ai::BehaviorType;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static CONTRABAND_ROUTE_HAIL_END: Cell<u64> = const { Cell::new(0) };
    static CONTRABAND_ROUTE_SATISFIED: Cell<Option<bool>> = const { Cell::new(None) };
}

pub struct ContrabandRoute {
    patrol: Patrol,
    cruised: bool,
    launched: bool,
    asked: bool,
    last_status: u64,
    died_at: Option<u64>,
    pieces: i32,
    total: i32,
    given: i32,
    last_drop: f64,
}

impl ContrabandRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("contraband-run", || Box::pin(Self::run()))
    };
    const HAIL_WAIT: u64 = 120000;
    const STATUS_INTERVAL: u64 = 10000;
    const DEATH_VIEW_TIME: u64 = 3000;
    const DROP_INTERVAL: f64 = 0.5;
    fn is_player(ship: ObjectId) -> bool {
        Space::get_player().is_some_and(|player| player.get_id() == ship)
    }
    async fn run() {
        let mut route = Self {
            patrol: Patrol::start(),
            cruised: false,
            launched: false,
            asked: false,
            last_status: 0,
            died_at: None,
            pieces: TestDriver::variable("LIBERTY_TEST_GIVE")
                .and_then(|pieces| pieces.trim().parse().ok())
                .unwrap_or(0),
            total: 0,
            given: 0,
            last_drop: 0.0,
        };
        TestHooks::add_scan_resolved(Rc::new(|ship, satisfied| {
            if Self::is_player(ship) {
                CONTRABAND_ROUTE_SATISFIED.set(Some(satisfied));
                TestDriver::report(if satisfied {
                    "the scanner took the cargo"
                } else {
                    "the scanner turned hostile"
                });
            }
        }));
        TestHooks::add_ship_hailed(Rc::new(|ship| {
            if Self::is_player(ship) {
                CONTRABAND_ROUTE_HAIL_END.set(Autopilot::game_now() + Self::HAIL_WAIT);
                TestDriver::report("hailed for a scan");
            }
        }));
        RouteSteps::every(|| route.update()).await;
    }
    fn wanted_cargo() -> Option<Rc<EquipmentItem>> {
        Player::find_cargo(GoodList::get_archetype_id(
            NeuroNetMissionMessage::scan_good(),
        ))
    }
    fn give(&mut self) {
        if let Some(satisfied) = CONTRABAND_ROUTE_SATISFIED.get() {
            TestDriver::finish(
                satisfied,
                Some("the scanner turned hostile although all the cargo was given"),
            );
            return;
        }
        if self.given >= self.total
            || FrameTiming::total_time() - self.last_drop < Self::DROP_INTERVAL
        {
            return;
        }
        let Some(item) = Self::wanted_cargo() else {
            return;
        };
        self.last_drop = FrameTiming::total_time();
        let piece = ((self.total + self.pieces - 1) / self.pieces).min(self.total - self.given);
        Autopilot::player_object().jettison_cargo(item.get_id(), piece as u32, Player::client_id());
        self.given += piece;
        TestDriver::report(&format!(
            "dropped {piece} units ({} of {})",
            self.given, self.total
        ));
    }
    fn update(&mut self) {
        let now = Autopilot::game_now();
        if TestDriver::died() {
            let died_at = *self.died_at.get_or_insert(now);
            if now.wrapping_sub(died_at) > Self::DEATH_VIEW_TIME {
                let why = if self.asked {
                    "the ship died after the cargo was given"
                } else {
                    "the ship died before anyone asked for the cargo"
                };
                TestDriver::finish(self.asked && self.pieces == 0, Some(why));
            }
            return;
        }
        if !self.launched {
            TestDriver::launch_and_fly();
            self.launched = TestDriver::in_control_in_space();
            return;
        }
        if !TestDriver::in_control_in_space() {
            return;
        }
        if !self.cruised && Autopilot::player_ship().is_cruise_active() {
            self.cruised = true;
            TestDriver::report("cruising, though it should not");
        }
        if !self.asked
            && let Some(window) = Autopilot::cargo_scan_window()
        {
            self.asked = true;
            if self.pieces == 0 {
                TestDriver::report("asked to drop the cargo; refusing");
            } else {
                self.total = Self::wanted_cargo().map_or(0, |item| item.count.get());
                TestDriver::report(&format!(
                    "asked to drop the cargo; giving {} units in {} drops",
                    self.total, self.pieces
                ));
                let window: Rc<dyn Window3D> = window;
                WindowManager::destroy(Some(&window));
            }
        }
        if self.asked && self.pieces != 0 {
            self.give();
        }
        if self.asked || now < CONTRABAND_ROUTE_HAIL_END.get() {
            if Autopilot::player_behavior() != BehaviorType::FreeFlight {
                KeyMap::send_event(UserCommand::ManeuverFreeFlight, false);
            }
            Autopilot::cruise_off(&Autopilot::player_ship());
            PlayerControls::set_throttle(0.0);
        } else {
            self.patrol.fly();
        }
        if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            let doing = match (self.asked, self.pieces) {
                (false, _) => "waiting to be asked",
                (true, 0) => "waiting to be killed",
                (true, _) => "waiting for the scanner",
            };
            TestDriver::report(&format!(
                "{doing}; hull {:.0}",
                Autopilot::player_ship().get_hit_points()
            ));
        }
    }
}
