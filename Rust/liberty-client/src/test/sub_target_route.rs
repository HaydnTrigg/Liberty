use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::ScreenFade;
use crate::flight::Hud;
use crate::flight::HudTarget;
use crate::flight::HudTargetBase;
use crate::flight::ObjectKind;
use crate::flight::TargetWindowMode;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_game::common::ObjectId;
use liberty_game::common::SimpleObject;
use liberty_game::common::SubObjectIds;
use liberty_platform::WindowMode;
use std::collections::BTreeMap;
use std::rc::Rc;

pub struct SubTargetRoute;

impl SubTargetRoute {
    pub const ROUTE: TestRoute = TestRoute::new("subtarget", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("subtarget-mp", || Box::pin(Self::run_multiplayer()));
    pub const TARGET_RANGE: f32 = 3000.0;
    pub const PARTS_CHECKED: usize = 2;
    pub const WIDE_SIZE: (u32, u32) = (1600, 900);
    pub const SETTLE_TIME: u64 = 1500;
    pub const STEP_TIME: u64 = 10000;
    pub const FADE_TIME: u64 = 30000;
    pub const MARKER_REACH: i32 = 18;
    pub const MARKER_TOLERANCE: f32 = 2.0;
    pub const MARKER_PIXELS: usize = 20;
    fn hud() -> Option<Rc<HudTarget>> {
        HudTarget::current()
    }
    fn nearest_ship() -> Option<ObjectId> {
        let player = Autopilot::player_object();
        Autopilot::objects(ObjectKind::Ship)
            .into_iter()
            .filter(|object| !Autopilot::same(object, &player))
            .filter(|object| {
                Autopilot::ship_of(object).is_some_and(|ship| ship.get_hit_points() > 0.0)
            })
            .map(|object| {
                let distance = (object.get_position() - player.get_position()).length();
                (object.get_id(), distance)
            })
            .filter(|&(_, distance)| distance < Self::TARGET_RANGE)
            .min_by(|first, second| first.1.total_cmp(&second.1))
            .map(|(id, _)| id)
    }
    fn showing(target: ObjectId) -> bool {
        Self::hud().is_some_and(|hud| {
            hud.hud_target_base_base().is_open.get()
                && hud.mode.get() == TargetWindowMode::Target
                && hud
                    .hud_target_base_base()
                    .shown_object
                    .get()
                    .is_some_and(|object| object.get_id() == target)
        })
    }
    fn sub_target() -> u16 {
        Autopilot::find_player_ship().map_or(SubObjectIds::NONE, |ship| ship.sub_target.get())
    }
    fn is_red(pixel: u32) -> bool {
        let [blue, green, red, _] = pixel.to_le_bytes();
        red >= 250 && green.max(blue) < 200
    }
    fn marker_offset(expected: Vec3) -> Option<(f32, usize)> {
        let (pixels, width, height) = TestDriver::capture_pixels()?;
        let (center_x, center_y) = (expected.x.round() as i32, expected.y.round() as i32);
        let mut sum = (0.0, 0.0);
        let mut count = 0;
        for y in (center_y - Self::MARKER_REACH).max(0)..(center_y + Self::MARKER_REACH).min(height)
        {
            for x in
                (center_x - Self::MARKER_REACH).max(0)..(center_x + Self::MARKER_REACH).min(width)
            {
                if Self::is_red(pixels[(y * width + x) as usize]) {
                    sum.0 += x as f32;
                    sum.1 += y as f32;
                    count += 1;
                }
            }
        }
        if count < Self::MARKER_PIXELS {
            return Some((f32::INFINITY, count));
        }
        let middle = Vec3::new(sum.0 / count as f32, sum.1 / count as f32, 0.0);
        Some(((middle - expected.with_z(0.0)).length(), count))
    }
    async fn check_part(part: usize) {
        let before = Self::sub_target();
        KeyMap::send_event(UserCommand::NextSubtarget, false);
        RouteSteps::until(
            || {
                let sub_target = Self::sub_target();
                sub_target != before
                    && Self::hud().is_some_and(|hud| hud.flash.sub_object.get() == sub_target)
            },
            Self::STEP_TIME,
            "the next sub-target was not chosen",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let sub_target = Self::sub_target();
        let mut result = None;
        RouteSteps::until(
            || {
                if FrameTiming::frame_count() % FrameTiming::render_every() != 0 {
                    return false;
                }
                let Some(expected) = Self::hud().and_then(|hud| hud.flash_position()) else {
                    return false;
                };
                TestDriver::capture(&format!("subtarget-{part}"));
                result = Self::marker_offset(expected).map(|found| (expected, found));
                result.is_some()
            },
            Self::STEP_TIME,
            "the target view was not drawn",
        )
        .await;
        let (expected, (offset, count)) = result.expect("The marker was not measured.");
        TestDriver::report(&format!(
            "sub-target {sub_target}: part at ({:.0}, {:.0}), {count} marker pixels, {offset:.1} pixels off",
            expected.x, expected.y
        ));
        if offset > Self::MARKER_TOLERANCE {
            RouteSteps::fail::<()>(&format!(
                "the marker of sub-target {sub_target} is not over its part"
            ))
            .await;
        }
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        Self::check_target().await;
    }
    async fn run_multiplayer() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Self::check_target().await;
    }
    async fn check_target() {
        TestDriver::report("in space");
        RouteSteps::until(
            || ScreenFade::alpha() <= 0.0,
            Self::FADE_TIME,
            "the screen did not fade in",
        )
        .await;
        let mut target = None;
        RouteSteps::until(
            || {
                target = Self::nearest_ship();
                target.is_some()
            },
            Self::STEP_TIME,
            "no ship is near",
        )
        .await;
        let target = target.expect("There is no target.");
        Hud::target_object(target, SubObjectIds::NONE);
        KeyMap::send_event(UserCommand::SwitchToTarget, false);
        RouteSteps::until(
            || Self::showing(target),
            Self::STEP_TIME,
            "the target view does not show the target",
        )
        .await;
        let mut parts = BTreeMap::new();
        let count = Self::hud().map_or(0, |hud| hud.list_parts(&mut parts)) as usize;
        TestDriver::report(&format!("target {target}, {count} parts"));
        if count < Self::PARTS_CHECKED {
            RouteSteps::fail::<()>("the target has too few parts").await;
        }
        for part in 0..Self::PARTS_CHECKED {
            Self::check_part(part).await;
        }
        let (width, height) = Self::WIDE_SIZE;
        DisplayManager::set_window_mode(WindowMode::Windowed, width, height);
        RouteSteps::until(
            || {
                DisplayManager::screen_width() == width as i32
                    && DisplayManager::screen_height() == height as i32
            },
            Self::STEP_TIME,
            "the window was not widened",
        )
        .await;
        TestDriver::report(&format!("window {width}x{height}"));
        for part in Self::PARTS_CHECKED..Self::PARTS_CHECKED * 2 {
            Self::check_part(part).await;
        }
        TestDriver::finish(true, None);
    }
}
