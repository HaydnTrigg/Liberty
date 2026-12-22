use crate::bases::LocationController;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::RoomId;

pub struct BarRoute;

impl BarRoute {
    pub const ROUTE: TestRoute = TestRoute::new("bar", || Box::pin(Self::run()));
    pub const SETTLE_TIME: u64 = 2000;
    pub const ROOM_TIME: u64 = 15000;
    pub const APART_TIME: u64 = 500;
    pub const CHANGE: i32 = 24;
    pub const MIN_MOVED: i32 = 50;
    pub const MAX_MOVED_SHARE: i32 = 20;
    async fn run() {
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("save loaded");
        RouteSteps::when(TestDriver::idle_in_base).await;
        let bar = TestDriver::find_room("bar");
        if bar == RoomId::none() {
            RouteSteps::fail::<()>("the save's base has no bar").await;
        }
        TestDriver::report(&format!(
            "in the base; going to the bar 0x{:08x}",
            bar.value
        ));
        let controller = LocationController::instance();
        controller.go_to_location_later(bar, 0.0, true);
        RouteSteps::until_why(
            || Self::in_bar(bar),
            Self::ROOM_TIME,
            || {
                let characters = Self::character_count(bar).unwrap_or(-1);
                format!("the bar was not entered with its characters (room 0x{:08x}, {characters} characters)", controller.current_room.get().value)
            },
        )
        .await;
        TestDriver::report(&format!(
            "in the bar with {} characters",
            Self::character_count(bar).unwrap_or(0)
        ));
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let Some((first, width, height)) =
            TestDriver::capture_pixels().filter(|_| TestDriver::capture("bar"))
        else {
            return RouteSteps::fail("the bar could not be captured").await;
        };
        TestDriver::report(&format!("bar captured ({width} x {height})"));
        RouteSteps::wait(Self::APART_TIME).await;
        let Some((second, ..)) =
            TestDriver::capture_pixels().filter(|&(_, second_width, second_height)| {
                second_width == width && second_height == height
            })
        else {
            return RouteSteps::fail("the bar's second capture failed").await;
        };
        let moved = Self::moved(&first, &second);
        TestDriver::report(&format!("{moved} pixels moved"));
        if moved < Self::MIN_MOVED {
            RouteSteps::fail::<()>("nothing in the bar moved (no animated characters drawn)").await;
        }
        if moved > width * height / Self::MAX_MOVED_SHARE {
            RouteSteps::fail::<()>(
                "too much of the bar moved (characters drawn with broken skins?)",
            )
            .await;
        }
        TestDriver::finish(true, None);
    }
    fn character_count(bar: RoomId) -> Option<i32> {
        LocationController::instance()
            .get_characters(bar)
            .map(|characters| characters.count())
    }
    fn in_bar(bar: RoomId) -> bool {
        let controller = LocationController::instance();
        let characters = Self::character_count(bar);
        controller.current_room.get() == bar
            && controller.is_room_loaded(bar)
            && TestDriver::idle_in_base()
            && characters.is_some_and(|count| count > 0)
    }
    fn moved(first: &[u32], second: &[u32]) -> i32 {
        let channel = |pixel: u32, shift: u32| ((pixel >> shift) & 0xFF) as i32;
        let changed = |first: u32, second: u32| {
            [0, 8, 16]
                .iter()
                .any(|&shift| (channel(first, shift) - channel(second, shift)).abs() > Self::CHANGE)
        };
        first
            .iter()
            .zip(second)
            .filter(|&(&first, &second)| changed(first, second))
            .count() as i32
    }
}
