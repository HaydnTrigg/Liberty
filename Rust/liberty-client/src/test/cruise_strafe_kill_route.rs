use crate::ClientMain;
use crate::flight::ClientEngine;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientShip;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::interface::KeyBinding;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::ClientId;
use liberty_game::common::EngineEquip;
use liberty_game::common::EngineEquipCruiseState;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::StrafeDirection;
use liberty_game::server::ServerModule;
use liberty_game::server::space::ServerSpace;
use liberty_platform::Keyboard;
use liberty_platform::VirtualKey;
use std::any::Any;
use std::rc::Rc;

pub struct CruiseStrafeKillRoute;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum PressOrder {
    Together,
    KillFirst,
    StrafeFirst,
}

#[derive(Clone, Copy)]
struct PressCase {
    charging: bool,
    order: PressOrder,
    strafe: UserCommand,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum CruiseShown {
    Killed,
    Normal,
    Charging,
    Cruising,
}

impl CruiseStrafeKillRoute {
    pub const ROUTE: TestRoute = TestRoute::new("cruise-strafe-kill", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new(
            "mp-cruise-strafe-kill",
            || Box::pin(Self::run_multiplayer()),
        );
    const CASES: [PressCase; 5] = [
        PressCase {
            charging: false,
            order: PressOrder::Together,
            strafe: UserCommand::ManeuverSlideEvadeLeft,
        },
        PressCase {
            charging: true,
            order: PressOrder::Together,
            strafe: UserCommand::ManeuverSlideEvadeLeft,
        },
        PressCase {
            charging: false,
            order: PressOrder::KillFirst,
            strafe: UserCommand::ManeuverSlideEvadeRight,
        },
        PressCase {
            charging: false,
            order: PressOrder::StrafeFirst,
            strafe: UserCommand::ManeuverSlideEvadeRight,
        },
        PressCase {
            charging: true,
            order: PressOrder::KillFirst,
            strafe: UserCommand::ManeuverSlideEvadeLeft,
        },
    ];
    const CRUISE_TIME: u64 = 15000;
    const CHARGING_TIME: u64 = 1000;
    const CRUISING_TIME: u64 = 1000;
    const HOLD_TIME: u64 = 3000;
    const SETTLE_TIME: u64 = 500;
    const RELEASE_TIME: u64 = 1000;
    const RESTORE_TIME: u64 = 2000;
    const REPEAT_FRAMES: u32 = 2;
    const SPEED_GAIN: f32 = 1.0;
    const MEET_TIME: u64 = 30000;
    const WATCH_TIME: u64 = 40000;
    const LINGER_TIME: u64 = 3000;
    const EFFECT_TIME: u64 = 500;
    const WATCHED_TIME: u64 = 2000;
    fn key(command: UserCommand) -> VirtualKey {
        let binding = KeyBinding::new();
        if !KeyMap::find_binding(command, &binding) {
            TestDriver::finish(false, Some(&format!("{command:?} has no key")));
        }
        binding.key.get()
    }
    fn engine_of(ship: &Rc<Ship>) -> Option<Rc<EngineEquip>> {
        EngineEquip::cast(
            ship.equipped_object_base()
                .equip_manager
                .find_first(EquipType::Engine)
                .as_ref(),
        )
    }
    fn server_ship() -> Option<Rc<Ship>> {
        if !ServerModule::is_loaded() {
            return None;
        }
        let object = ServerSpace::get_live_object(Player::ship_id())?;
        ReadOnlySpaceObject::get_common_object(&*object)?.downcast::<Ship>()
    }
    fn shown(engine: &Rc<EngineEquip>) -> CruiseShown {
        if !engine.is_active() {
            CruiseShown::Killed
        } else if !engine.is_cruise_engaged() {
            CruiseShown::Normal
        } else if engine.cruise_charge_time_elapsed.get() < engine.get_cruise_charge_time() {
            CruiseShown::Charging
        } else {
            CruiseShown::Cruising
        }
    }
    fn effect_state(ship: &Rc<Ship>) -> EngineEquipCruiseState {
        Self::client_engine_of(ship).map_or(EngineEquipCruiseState::Off, |engine| {
            engine.cruise_state.get()
        })
    }
    fn forward_speed(ship: &Rc<Ship>) -> f32 {
        ship.get_velocity().dot(Autopilot::forward(ship))
    }
    fn describe(name: &str, ship: &Rc<Ship>) -> String {
        let Some(engine) = Self::engine_of(ship) else {
            return format!("{name}[no engine]");
        };
        let orientation = ship.get_orientation();
        let velocity = ship.get_velocity();
        format!(
            "{name}[{:?} charge={:.2} throttle={:.2} strafe={:?} forward={:.1} side={:.1} up={:.1}]",
            Self::shown(&engine),
            engine.cruise_charge_time_elapsed.get(),
            ship.get_throttle(),
            ship.get_strafe_direction(),
            Self::forward_speed(ship),
            velocity.dot(orientation.x_axis),
            velocity.dot(orientation.y_axis),
        )
    }
    fn log(stage: &str) {
        let ship = Autopilot::player_ship();
        let server =
            Self::server_ship().map_or(String::new(), |server| Self::describe(" server", &server));
        TestDriver::print(&format!(
            "cruise-strafe-kill {} {stage} {} effect={:?}{server}",
            Autopilot::game_now(),
            Self::describe("client", &ship),
            Self::effect_state(&Autopilot::player_ship()),
        ));
    }
    fn check(case: usize, stage: &str, passed: bool, why: &str) {
        if !passed {
            TestDriver::finish(false, Some(&format!("case {case} {stage}: {why}")));
        }
    }
    fn check_held(case: usize, press: &PressCase) {
        let ship = Autopilot::player_ship();
        let engine = Self::engine_of(&ship).expect("The player's ship has no engine.");
        let shown = Self::shown(&engine);
        Self::check(
            case,
            "held",
            shown != CruiseShown::Charging && shown != CruiseShown::Cruising,
            &format!("the ship is still {shown:?}"),
        );
        let effect = Self::effect_state(&Autopilot::player_ship());
        Self::check(
            case,
            "held",
            effect != EngineEquipCruiseState::Charging && effect != EngineEquipCruiseState::Charged,
            &format!("the engine still shows the cruise effect ({effect:?})"),
        );
        Self::check(
            case,
            "held",
            !engine.is_active() || ship.get_throttle() == 0.0,
            &format!(
                "the engine still pushes at {:.2} throttle",
                ship.get_throttle()
            ),
        );
        let direction = crate::flight::HudManeuvers::strafe_key_direction(press.strafe);
        Self::check(
            case,
            "held",
            ship.get_strafe_direction() == direction,
            &format!("the ship strafes {:?}", ship.get_strafe_direction()),
        );
        if let Some(server) = Self::server_ship() {
            let server_engine = Self::engine_of(&server).expect("The server's ship has no engine.");
            let shown = Self::shown(&server_engine);
            Self::check(
                case,
                "held",
                shown != CruiseShown::Charging && shown != CruiseShown::Cruising,
                &format!("the server's ship is still {shown:?}"),
            );
        }
    }
    fn check_released(case: usize) {
        let ship = Autopilot::player_ship();
        let engine = Self::engine_of(&ship).expect("The player's ship has no engine.");
        let shown = Self::shown(&engine);
        Self::check(
            case,
            "released",
            shown == CruiseShown::Killed,
            &format!("the engine is {shown:?}, not killed"),
        );
        Self::check(
            case,
            "released",
            ship.get_strafe_direction() == StrafeDirection::None,
            &format!("the ship still strafes {:?}", ship.get_strafe_direction()),
        );
        let effect = Self::effect_state(&Autopilot::player_ship());
        Self::check(
            case,
            "released",
            effect == EngineEquipCruiseState::Off || effect == EngineEquipCruiseState::Disrupted,
            &format!("the engine shows {effect:?}"),
        );
        if let Some(server) = Self::server_ship() {
            let server_engine = Self::engine_of(&server).expect("The server's ship has no engine.");
            let shown = Self::shown(&server_engine);
            Self::check(
                case,
                "released",
                shown == CruiseShown::Killed,
                &format!("the server's engine is {shown:?}, not killed"),
            );
        }
    }
    async fn logged_wait(stage: &str, time: u64, mut each: impl FnMut(u64)) {
        let start = Autopilot::game_now();
        RouteSteps::when(|| {
            let elapsed = Autopilot::game_now().wrapping_sub(start);
            Self::log(stage);
            each(elapsed);
            elapsed > time
        })
        .await;
    }
    async fn enter_cruise(case: usize, press: &PressCase) {
        KeyMap::send_event(UserCommand::Cruise, false);
        RouteSteps::until(
            || {
                let engine = Self::engine_of(&Autopilot::player_ship());
                engine.is_some_and(|engine| {
                    let shown = Self::shown(&engine);
                    if press.charging {
                        shown == CruiseShown::Charging
                    } else {
                        shown == CruiseShown::Cruising
                    }
                })
            },
            Self::CRUISE_TIME,
            &format!("case {case}: the ship did not start cruising"),
        )
        .await;
        RouteSteps::wait(if press.charging {
            Self::CHARGING_TIME
        } else {
            Self::CRUISING_TIME
        })
        .await;
        let wanted = if press.charging {
            CruiseShown::Charging
        } else {
            CruiseShown::Cruising
        };
        let engine = Self::engine_of(&Autopilot::player_ship()).expect("no engine");
        Self::check(
            case,
            "before",
            Self::shown(&engine) == wanted,
            &format!("the ship is {:?}, not {wanted:?}", Self::shown(&engine)),
        );
        Self::log("before");
    }
    async fn press(press: &PressCase, strafe: VirtualKey, kill: VirtualKey) {
        let window = ClientMain::main_window();
        let first = match press.order {
            PressOrder::Together | PressOrder::StrafeFirst => [strafe, kill],
            PressOrder::KillFirst => [kill, strafe],
        };
        Keyboard::post_down(window, first[0], false);
        if press.order != PressOrder::Together {
            RouteSteps::next().await;
            Self::log("pressed-first");
        }
        Keyboard::post_down(window, first[1], false);
    }
    async fn run_case(case: usize, press: PressCase) {
        let strafe = Self::key(press.strafe);
        let kill = Self::key(UserCommand::ManeuverEngineKill);
        TestDriver::report(&format!(
            "case {case}: {} then {:?} {:?} and engine kill",
            if press.charging {
                "charging"
            } else {
                "cruising"
            },
            press.order,
            press.strafe
        ));
        Self::enter_cruise(case, &press).await;
        Self::press(&press, strafe, kill).await;
        let window = ClientMain::main_window();
        let mut frame = 0u32;
        Self::logged_wait("held", Self::HOLD_TIME, |elapsed| {
            frame += 1;
            if frame.is_multiple_of(Self::REPEAT_FRAMES) {
                Keyboard::post_down(window, strafe, true);
                Keyboard::post_down(window, kill, true);
            }
            if elapsed > Self::SETTLE_TIME {
                Self::check_held(case, &press);
            }
        })
        .await;
        Keyboard::post_up(window, strafe);
        Keyboard::post_up(window, kill);
        Self::logged_wait("released", Self::RELEASE_TIME, |_| {}).await;
        Self::check_released(case);
        KeyMap::send_event(UserCommand::ManeuverEngineKill, false);
        PlayerControls::set_throttle(1.0);
        let start_speed = Self::forward_speed(&Autopilot::player_ship());
        Self::logged_wait("restored", Self::RESTORE_TIME, |_| {}).await;
        let ship = Autopilot::player_ship();
        let engine = Self::engine_of(&ship).expect("no engine");
        Self::check(
            case,
            "restored",
            Self::shown(&engine) == CruiseShown::Normal
                && Self::forward_speed(&ship) > start_speed + Self::SPEED_GAIN,
            &format!(
                "the engine is {:?} and the ship went from {start_speed:.1} to {:.1} m/s",
                Self::shown(&engine),
                Self::forward_speed(&ship)
            ),
        );
        TestDriver::report(&format!("case {case} passed"));
    }
    fn other_player_ship() -> Option<Rc<Ship>> {
        Autopilot::objects(ObjectKind::Ship)
            .iter()
            .filter_map(Autopilot::ship_of)
            .find(|ship| {
                ship.get_owner_player() != ClientId::none() && ship.get_id() != Player::ship_id()
            })
    }
    fn client_engine_of(ship: &Rc<Ship>) -> Option<Rc<ClientEngine>> {
        let object: Rc<dyn Any> = ObjectDatabase::find_by_id(ship.get_id(), ObjectKind::Ship)?;
        let ship = object.downcast::<ClientShip>().ok()?;
        let equipment = ship.client_equipped_object_base().client_equipment.borrow();
        equipment
            .iter()
            .find_map(|equip| equip.downcast::<ClientEngine>())
    }
    async fn watch() {
        let mut cruised = false;
        let mut stalled: Option<u64> = None;
        let mut ended: Option<u64> = None;
        RouteSteps::until(
            || {
                let Some(other) = Self::other_player_ship() else {
                    return false;
                };
                let Some(engine) = Self::engine_of(&other) else {
                    return false;
                };
                let now = Autopilot::game_now();
                let shown = Self::shown(&engine);
                let effect = Self::effect_state(&other);
                TestDriver::print(&format!(
                    "cruise-strafe-kill {now} watched {} effect={effect:?}",
                    Self::describe("other", &other)
                ));
                if shown == CruiseShown::Charging || shown == CruiseShown::Cruising {
                    Self::check(
                        0,
                        "watched",
                        ended.is_none(),
                        &format!("the other's ship is {shown:?} again"),
                    );
                    cruised = true;
                    if other.get_throttle() != 0.0 {
                        stalled = None;
                        return false;
                    }
                    let stalled_at = *stalled.get_or_insert(now);
                    Self::check(
                        0,
                        "watched",
                        now.wrapping_sub(stalled_at) < Self::EFFECT_TIME,
                        &format!(
                            "the other's ship stays {shown:?} at no throttle, showing {effect:?}"
                        ),
                    );
                    return false;
                }
                if !cruised {
                    return false;
                }
                let ended_at = *ended.get_or_insert_with(|| {
                    TestDriver::report("the other's cruise ended");
                    now
                });
                let since = now.wrapping_sub(ended_at);
                if since > Self::EFFECT_TIME {
                    Self::check(
                        0,
                        "watched",
                        effect != EngineEquipCruiseState::Charging
                            && effect != EngineEquipCruiseState::Charged,
                        &format!("the other's engine still shows {effect:?}"),
                    );
                }
                since > Self::WATCHED_TIME
            },
            Self::WATCH_TIME,
            "the other's ship did not cruise and stop cruising",
        )
        .await;
    }
    async fn run_multiplayer() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        RouteSteps::until(
            || Self::other_player_ship().is_some(),
            Self::MEET_TIME,
            "the other player's ship did not show",
        )
        .await;
        TestDriver::report("the other player's ship is here");
        if TestDriver::role() == "a" {
            PlayerControls::set_throttle(1.0);
            RouteSteps::wait(Self::CRUISING_TIME).await;
            Self::run_case(0, Self::CASES[0]).await;
            RouteSteps::wait(Self::LINGER_TIME).await;
        } else {
            PlayerControls::set_throttle(0.0);
            Self::watch().await;
        }
        TestDriver::finish(true, None);
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        PlayerControls::set_throttle(1.0);
        RouteSteps::wait(Self::CRUISING_TIME).await;
        for (case, press) in Self::CASES.into_iter().enumerate() {
            Self::run_case(case, press).await;
        }
        TestDriver::finish(true, None);
    }
}
