use crate::ClientConfig;
use crate::ClientMain;
use crate::common::DisplayManager;
use crate::interface::CharacterPageButton;
use crate::interface::Intro;
use crate::interface::PilotPageButton;
use crate::interface::Window3D;
use crate::test::FramesRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec2;
use glam::Vec3;

pub struct MultiplayerPreviewRoute;

impl MultiplayerPreviewRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-preview", || Box::pin(Self::run()));
    const SIZES: [(u32, u32); 3] = [(1024, 768), (1920, 1080), (2048, 864)];
    const MODE_TIME: u64 = 5000;
    const SHOW_TIME: u64 = 5000;
    const SETTLE_TIME: u64 = 1000;
    const HEAD_ROOM: f32 = 0.02;
    const FRAMING_TOLERANCE: f32 = 0.03;
    async fn run() {
        RouteSteps::when(TestDriver::find_server).await;
        if !TestDriver::login_server().await {
            return;
        }
        Intro::show_characters();
        RouteSteps::when(Intro::is_character_select_idle).await;
        let mut first_head = None;
        let mut failures = Vec::new();
        for (width, height) in Self::SIZES {
            let mode = ClientConfig::current().display.as_ref().duplicate();
            mode.width.set(width);
            mode.height.set(height);
            DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
            RouteSteps::until(
                || {
                    DisplayManager::screen_width() == width as i32
                        && DisplayManager::screen_height() == height as i32
                },
                Self::MODE_TIME,
                &format!("the window did not become {width}x{height}"),
            )
            .await;
            RouteSteps::wait(Self::SETTLE_TIME).await;
            Intro::click_character_select(CharacterPageButton::New);
            RouteSteps::until(
                || {
                    Intro::get_pilot_select().is_some_and(|page| {
                        let preview = &page.controls().base_costume;
                        preview.window3d_base().visible.get() && preview.character.is_valid()
                    })
                },
                Self::SHOW_TIME,
                "the new character's preview was not shown",
            )
            .await;
            RouteSteps::wait(Self::SETTLE_TIME).await;
            let Some(head) = Self::head_in_pane() else {
                return RouteSteps::fail("the preview's character has no bones").await;
            };
            FramesRoute::capture(&format!("preview-{width}x{height}")).await;
            RouteSteps::wait(Self::SETTLE_TIME).await;
            let where_head = format!(
                "{width}x{height}: the head's top is {:.3} of the preview down and {:.3} across",
                head.y, head.x
            );
            let first = *first_head.get_or_insert(head);
            if head.y < Self::HEAD_ROOM || head.x < 0.0 || head.x > 1.0 {
                failures.push(format!("{where_head}, outside it"));
            } else if (head - first).abs().max_element() > Self::FRAMING_TOLERANCE {
                failures.push(format!(
                    "{where_head}, not {:.3} down and {:.3} across as at {}x{}",
                    first.y,
                    first.x,
                    Self::SIZES[0].0,
                    Self::SIZES[0].1
                ));
            }
            TestDriver::report(&where_head);
            Intro::click_pilot_select(PilotPageButton::Back);
            RouteSteps::when(Intro::is_character_select_idle).await;
        }
        let failed = failures.join("; ");
        TestDriver::finish(
            failed.is_empty(),
            Some(failed.as_str()).filter(|failed| !failed.is_empty()),
        );
    }
    fn head_in_pane() -> Option<Vec2> {
        let page = Intro::get_pilot_select()?;
        let preview = page.controls().base_costume.clone();
        let deformable = preview.character.deformable.borrow().clone()?;
        let top = deformable
            .parts()
            .iter()
            .flat_map(|part| {
                part.skeleton()
                    .bones()
                    .iter()
                    .map(|bone| bone.transform().translation)
                    .collect::<Vec<Vec3>>()
            })
            .max_by(|a, b| a.y.total_cmp(&b.y))?;
        let camera = preview.camera.clone();
        let mut screen = Vec3::ZERO;
        camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, top);
        let pane = camera.pane();
        Some(Vec2::new(
            (screen.x - pane.left as f32) / (pane.right - pane.left + 1) as f32,
            (screen.y - pane.top as f32) / (pane.bottom - pane.top + 1) as f32,
        ))
    }
}
