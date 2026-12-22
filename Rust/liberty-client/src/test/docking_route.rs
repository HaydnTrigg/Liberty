use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::test::Autopilot;
use crate::test::Destination;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::Timing;
use std::cell::Cell;

thread_local! {
    static DOCKING_ROUTE_LANDED_TIME: Cell<f64> = const { Cell::new(0.0) };
    static DOCKING_ROUTE_LAST_STATUS: Cell<u64> = const { Cell::new(0) };
}

pub struct DockingRoute;

impl DockingRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("docking", || Box::pin(Self::run()))
    };
    const STATUS_INTERVAL: u64 = 10000;
    const BASE_WAIT: f64 = 1.0;
    async fn run() {
        let base = Destination::try_read();
        if base.is_none() {
            TestDriver::finish(false, Some("the base is not set"));
        }
        let base = base.unwrap_or_default();
        Autopilot::protect_from_launch();
        RouteSteps::when(|| Self::dock(base)).await;
        TestDriver::finish(true, None);
    }
    pub fn dock(place: Destination) -> bool {
        if TestDriver::idle_in_base() {
            if DOCKING_ROUTE_LANDED_TIME.get() == 0.0 {
                DOCKING_ROUTE_LANDED_TIME.set(Timing::get_global_time());
                TestDriver::report(&format!("in the base, waiting {} seconds", Self::BASE_WAIT));
            }
            return Timing::get_global_time() - DOCKING_ROUTE_LANDED_TIME.get() >= Self::BASE_WAIT;
        }
        if TestDriver::died() {
            TestDriver::finish(false, Some("the ship was destroyed on the way to the base"));
            return false;
        }
        if !TestDriver::in_control_in_space() {
            return false;
        }
        Autopilot::protect();
        if Autopilot::stuck() {
            TestDriver::finish(
                false,
                Some("the ship has stopped moving on the way to the base"),
            );
            return false;
        }
        let now = Autopilot::game_now();
        if now.wrapping_sub(DOCKING_ROUTE_LAST_STATUS.get()) >= Self::STATUS_INTERVAL {
            DOCKING_ROUTE_LAST_STATUS.set(now);
            let distance = (place.position - Autopilot::player_object().get_position()).magnitude();
            TestDriver::report(&format!(
                "docking with the base; {}, {distance:.0} m away",
                Autopilot::player_behavior().0
            ));
        }
        Autopilot::dock_at(
            place.dock,
            ObjectDatabase::find_by_id(place.dock, ObjectKind::Solar).as_ref(),
        );
        false
    }
}
