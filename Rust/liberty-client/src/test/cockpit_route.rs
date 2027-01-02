use crate::ClientConfig;
use crate::ClientMain;
use crate::bases::Gameflow;
use crate::common::DisplayManager;
use crate::flight::Hud;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::interface::ButtonControlBase;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::test::DockRoute;
use crate::test::FlyRoute;
use crate::test::FramesRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_engine::cameras::ViewPane;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::BaseId;
use liberty_game::common::ObjectId;

type Pixels = (Vec<[u8; 3]>, i32, i32);

pub struct CockpitRoute;

impl CockpitRoute {
    pub const ROUTE: TestRoute = TestRoute::new("cockpit", || Box::pin(Self::run()));
    const WIDE_SIZE: (u32, u32) = (1856, 1000);
    const SETTLE_TIME: u64 = 2000;
    const SWITCH_TIME: u64 = 5000;
    const BRIGHT: u8 = 128;
    const DARK: u8 = 64;
    const DARKENED_SHARE: f64 = 0.5;
    async fn run() {
        FlyRoute::start();
        let mut launch_base = BaseId::none();
        RouteSteps::when(|| {
            if Player::is_docked() {
                launch_base = Player::get_base();
            }
            TestDriver::launch_and_fly()
        })
        .await;
        PlayerControls::set_throttle(0.0);
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let chase = Self::frame("chase").await;
        Self::switch(UserCommand::CockpitCameraMode, true).await;
        Self::check(&chase, "cockpit").await;
        Self::windows("cockpit").await;
        Self::switch(UserCommand::AutoTurret, false).await;
        FramesRoute::capture("turret").await;
        Self::switch(UserCommand::AutoTurret, true).await;
        Self::check(&chase, "cockpit-after-turret").await;
        Self::switch(UserCommand::CockpitCameraMode, false).await;
        Self::check(&chase, "chase-after").await;

        let mode = ClientConfig::current().display.as_ref().duplicate();
        mode.width.set(Self::WIDE_SIZE.0);
        mode.height.set(Self::WIDE_SIZE.1);
        DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
        RouteSteps::until(
            || DisplayManager::screen_width() == Self::WIDE_SIZE.0 as i32,
            Self::SWITCH_TIME,
            "the window did not widen",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let wide = Self::frame("chase-wide").await;
        Self::switch(UserCommand::CockpitCameraMode, true).await;
        Self::check(&wide, "cockpit-wide").await;

        let dock = DockRoute::nearest_dock(launch_base);
        if dock == ObjectId::none() {
            RouteSteps::fail::<()>("the base launched from has no dock in the system").await;
        }
        if !TestDriver::dock_with(dock) {
            return;
        }
        TestDriver::report("docking");
        RouteSteps::when(|| TestDriver::in_environment(&Gameflow::get()) && Player::is_docked())
            .await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        PlayerControls::set_throttle(0.0);
        if !Space::is_inside() {
            RouteSteps::fail::<()>("the ship launched in the chase view, not the cockpit").await;
        }
        RouteSteps::wait(Self::SETTLE_TIME).await;
        Self::check(&wide, "cockpit-relaunched").await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        TestDriver::finish(true, None);
    }
    async fn frame(name: &str) -> Pixels {
        FramesRoute::capture(name).await;
        let path = format!(
            "{}\\{name}.bmp",
            TestDriver::variable("LIBERTY_USER_DATA").unwrap_or_default()
        );
        let mut pixels = None;
        RouteSteps::until(
            || {
                pixels = Self::read_bitmap(&path);
                pixels.is_some()
            },
            Self::SWITCH_TIME,
            "the frame was not saved",
        )
        .await;
        pixels.unwrap_or_default()
    }
    fn read_bitmap(path: &str) -> Option<Pixels> {
        let file = FileSystem::read_all_bytes(path).ok()?;
        let field = |at: usize| Some(i32::from_le_bytes(file.get(at..at + 4)?.try_into().ok()?));
        let (offset, width, height) = (field(10)? as usize, field(18)?, field(22)?);
        let row_bytes = ((width * 3 + 3) & !3) as usize;
        if file.len() < offset + row_bytes * height as usize {
            return None;
        }
        let pixels = (0..height as usize)
            .rev()
            .flat_map(|row| {
                let start = offset + row * row_bytes;
                file[start..start + width as usize * 3]
                    .as_chunks::<3>()
                    .0
                    .iter()
                    .copied()
            })
            .collect();
        Some((pixels, width, height))
    }
    async fn check(reference: &Pixels, name: &str) {
        let pixels = Self::frame(name).await;
        let share = Self::darkened_share(reference, &pixels);
        let what = format!(
            "{name}: {:.1}% of the bright HUD button pixels went dark",
            share * 100.0
        );
        if share > Self::DARKENED_SHARE {
            RouteSteps::fail::<()>(&format!("{what}, the HUD is not drawn")).await;
        }
        TestDriver::report(&what);
    }
    fn button_panes() -> Vec<ViewPane> {
        let mut panes = Vec::new();
        WindowManager::find_open(|window| {
            if let Some(button) = ButtonControlBase::cast_window(window)
                && button.window3d_base().visible.get()
            {
                let center = button.mouse_area_transform().translation;
                let half = button.window_control_base().size.get() * Vec3::new(1.0, -1.0, 0.0);
                panes.push(Hud::get_screen_rect(center - half, center + half));
            }
            false
        });
        panes
    }
    fn darkened_share((before, width, height): &Pixels, (after, _, _): &Pixels) -> f64 {
        let (mut darkened, mut count) = (0usize, 0usize);
        for pane in Self::button_panes() {
            for y in pane.top.max(0)..pane.bottom.min(*height) {
                for x in pane.left.max(0)..pane.right.min(*width) {
                    let index = (y * width + x) as usize;
                    let (before, after) = (before[index], after[index]);
                    if before.iter().all(|&channel| channel < Self::BRIGHT) {
                        continue;
                    }
                    count += 1;
                    darkened += usize::from(after.iter().all(|&channel| channel < Self::DARK));
                }
            }
        }
        if count == 0 {
            return 1.0;
        }
        darkened as f64 / count as f64
    }
    async fn windows(view: &str) {
        for (window, key) in [
            ("navmap", UserCommand::NavMap),
            ("inventory", UserCommand::Inventory),
        ] {
            KeyMap::send_event(key, false);
            RouteSteps::until(
                NeuroNet::is_window_open,
                Self::SWITCH_TIME,
                &format!("the {window} did not open"),
            )
            .await;
            RouteSteps::wait(Self::SETTLE_TIME).await;
            FramesRoute::capture(&format!("{view}-{window}")).await;
            KeyMap::send_event(key, false);
            RouteSteps::until(
                || !NeuroNet::is_window_open(),
                Self::SWITCH_TIME,
                &format!("the {window} did not close"),
            )
            .await;
            RouteSteps::wait(Self::SETTLE_TIME).await;
        }
    }
    async fn switch(key: UserCommand, inside: bool) {
        KeyMap::send_event(key, false);
        RouteSteps::until(
            || Space::is_inside() == inside,
            Self::SWITCH_TIME,
            "the view did not switch",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
    }
}
