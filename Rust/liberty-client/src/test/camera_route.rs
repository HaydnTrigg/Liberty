use crate::PerformanceOptions;
use crate::common::FrameTiming;
use crate::flight::CameraSpeed;
use crate::flight::GameCamera;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_engine::cameras::IFxCamera;
use std::rc::Rc;

pub struct CameraRoute;

impl CameraRoute {
    pub const ROUTE: TestRoute = TestRoute::new("camera", || Box::pin(Self::run()));
    pub const SETTLE_SECONDS: f64 = 2.0;
    pub const HOLD_SECONDS: f64 = 1.5;
    pub const WATCH_SECONDS: f64 = 4.0;
    async fn run() {
        if let Some(scale) =
            TestDriver::variable("LIBERTY_TEST_CAMERA_SPEED").and_then(|value| value.parse().ok())
        {
            PerformanceOptions::require_callback(PerformanceOptions::CAMERA_SPEED)
                .set_value(CameraSpeed::from_scale(scale).share());
        }
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        let space = Space::instance();
        if !Self::is_current(&space.third_person) {
            RouteSteps::fail::<()>("the chase camera is not the view").await;
        }
        Self::record("turn", |held| {
            PlayerControls::set_direction(if held { 1.0 } else { 0.0 }, 0.0, 0.0)
        })
        .await;
        PlayerControls::set_throttle(0.0);
        Self::record("throttle", |held| {
            PlayerControls::set_throttle(if held { 1.0 } else { 0.0 })
        })
        .await;
        PlayerControls::set_throttle(1.0);
        KeyMap::send_event(UserCommand::AutoTurret, false);
        RouteSteps::when(|| Self::is_current(&space.turret)).await;
        Self::record("turret", |held| {
            space
                .turret
                .yaw_key
                .set(if held { space.turret.key_speed } else { 0.0 })
        })
        .await;
        TestDriver::finish(true, None);
    }
    fn is_current<T: GameCamera>(camera: &Rc<T>) -> bool {
        Space::instance()
            .camera
            .borrow()
            .as_ref()
            .is_some_and(|current| std::ptr::addr_eq(Rc::as_ptr(current), Rc::as_ptr(camera)))
    }
    async fn record(phase: &str, mut hold: impl FnMut(bool)) {
        RouteSteps::wait((Self::SETTLE_SECONDS * 1000.0) as u64).await;
        let start = FrameTiming::total_time();
        let mut held = true;
        hold(held);
        RouteSteps::when(|| {
            let time = FrameTiming::total_time() - start;
            if held && time >= Self::HOLD_SECONDS {
                held = false;
                hold(held);
            }
            Self::sample(phase, time);
            time >= Self::WATCH_SECONDS
        })
        .await;
    }
    fn sample(phase: &str, time: f64) {
        let space = Space::instance();
        let Some(ship) = Space::get_player() else {
            return;
        };
        let orientation = ship.get_orientation();
        let local = orientation.transpose();
        let (eye, view) = if phase == "turret" {
            (space.turret.position(), space.turret.orientation())
        } else {
            (
                space.third_person.eye_position.get(),
                space.third_person.orientation(),
            )
        };
        let offset = local * (eye - ship.get_position());
        let turn = local * ship.get_angular_velocity();
        let look = (local * view.z_axis).normalize();
        let mut axis = Vec3::ZERO;
        ship.get_axis_throttle(&mut axis);
        let lag = if phase == "turret" {
            Vec3::new(
                space.turret.yaw.get() - space.turret.view_yaw.get(),
                0.0,
                0.0,
            )
        } else {
            space.third_person.view_direction.get()
        };
        TestDriver::report(&format!(
            "sample {phase} {time:.5} {:.4} {:.4} {:.4} {:.5} {:.5} {:.5} {:.3} {:.5} {:.5} {:.5} {:.5} {:.4}",
            offset.x,
            offset.y,
            offset.z,
            look.x.atan2(look.z),
            turn.y,
            turn.x,
            ship.get_velocity().length(),
            axis.x,
            axis.y,
            lag.x,
            lag.y,
            space.third_person.lag_distance.get()
        ));
    }
}
