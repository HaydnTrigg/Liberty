use crate::ClientConfig;
use crate::ClientMain;
use crate::common::DisplayManager;
use crate::common::DisplayMode;
use crate::common::EngineCameraBase;
use crate::common::InterfaceWidth;
use crate::common::Mouse;
use crate::flight::ClientGameObject;
use crate::flight::HudTargetableObjects;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::{IVec2, Mat3, Vec2, Vec3, Vec3Swizzles};
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::space::SpaceObjects;
use liberty_graphics::AntiAliasing;
use liberty_platform::GameWindow;
use liberty_platform::WindowMode;
use liberty_platform::input::Mouse as PlatformMouse;
use std::rc::Rc;

pub struct PickRoute;

impl PickRoute {
    pub const ROUTE: TestRoute = TestRoute::new("pick", || Box::pin(Self::run()));
    const PLANET: &str = "Li01_01";
    const RING: &str = "Dock_Ring_Li01_01";
    const ANTI_ALIASING: [AntiAliasing; 3] =
        [AntiAliasing::Off, AntiAliasing::Msaa4, AntiAliasing::Ssaa2];
    const ANGLES: [f32; 2] = [0.0, 8.0];
    const INTERFACE_WIDTHS: [InterfaceWidth; 3] = [
        InterfaceWidth::BOXED,
        InterfaceWidth::new(0.5),
        InterfaceWidth::FULL,
    ];
    const RING_RADII_AWAY: f32 = 3.0;
    const SETTLE_TIME: u64 = 500;
    fn object_type(id: ObjectId) -> ObjectType {
        ObjectDatabase::find_by_id(id, ObjectKind::Any)
            .and_then(|object| {
                SimpleObjectBase::cast(object.common_object().as_ref())
                    .map(|simple| simple.get_object_type())
            })
            .unwrap_or(ObjectType::None)
    }
    fn mouse_on(ring: &Rc<dyn ClientGameObject>) -> bool {
        let Some(camera) = EngineCameraBase::current_engine_camera() else {
            return false;
        };
        let mut screen = Vec3::ZERO;
        if !camera.vector_to_screen(&mut screen, ring.get_center_of_mass()) {
            return false;
        }
        let mouse = Mouse::position();
        let mouse = Vec2::new(mouse.x as f32, mouse.y as f32);
        let counts = ((screen.xy() - mouse) / PlatformMouse::pixels_per_count())
            .round()
            .as_ivec2();
        PlatformMouse::inject(counts.x, counts.y, 0);
        counts == IVec2::ZERO
    }
    fn place_ship(ring: Vec3, planet: Vec3, radius: f32, angle: f32) {
        let away = (ring - planet).normalize();
        let side = Vec3::Y.cross(away).normalize();
        let (sine, cosine) = angle.to_radians().sin_cos();
        let back = (away * cosine + side * sine).normalize();
        let right = Vec3::Y.cross(back).normalize();
        let orientation = Mat3::from_cols(right, back.cross(right), back);
        let ship = Autopilot::player_ship();
        Autopilot::set_directive(&ship, BehaviorType::FreeFlight, None);
        PlayerControls::set_throttle(0.0);
        SpaceObjects::relocate(
            ship.get_id(),
            Player::system(),
            ring + back * (radius * Self::RING_RADII_AWAY),
            orientation,
        );
    }
    async fn check(
        ring: &Rc<dyn ClientGameObject>,
        planet: &Rc<dyn ClientGameObject>,
        failure: &mut Option<String>,
    ) {
        let radius = ring.required_common_object().hierarchy_radius();
        for angle in Self::ANGLES {
            Self::place_ship(ring.get_position(), planet.get_position(), radius, angle);
            RouteSteps::wait(Self::SETTLE_TIME).await;
            RouteSteps::when(|| Self::mouse_on(ring)).await;
            RouteSteps::next().await;
            let hud = HudTargetableObjects::current().expect("There is no HUD.");
            let hovered = hud.scanner_list.borrow().as_ref().and_then(|list| {
                usize::try_from(hud.hover_index.get())
                    .ok()
                    .and_then(|index| list.objects[index].get())
            });
            let hovered = hovered.map_or(ObjectId::none(), |object| object.get_id());
            hud.choose_click_target(true);
            let clicked = hud.click_target_id.get();
            let display = ClientConfig::current().display.clone();
            let what = format!(
                "{:?} {:?} window {:?} interface {}x{} angle {angle}: hover {:?}, click {:?}",
                DisplayManager::interface_width(),
                display.anti_aliasing.get(),
                GameWindow::main().map(|window| window.client_size()),
                DisplayManager::screen_width(),
                DisplayManager::screen_height(),
                Self::object_type(hovered),
                Self::object_type(clicked)
            );
            TestDriver::report(&what);
            if (hovered != ring.get_id() || clicked != ring.get_id()) && failure.is_none() {
                *failure = Some(format!("the docking ring was not picked: {what}"));
            }
        }
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        let find = |nickname| {
            ObjectDatabase::find_by_id(ObjectId::from_nickname(Some(nickname)), ObjectKind::Solar)
        };
        let (Some(planet), Some(ring)) = (find(Self::PLANET), find(Self::RING)) else {
            TestDriver::finish(
                false,
                Some("Planet Manhattan or its docking ring is missing"),
            );
            return;
        };
        let mut failure = None;
        for anti_aliasing in Self::ANTI_ALIASING {
            for width in Self::INTERFACE_WIDTHS {
                DisplayManager::set_interface_width(width);
                let mode = DisplayMode::duplicate(&ClientConfig::current().display);
                mode.width.set(800);
                mode.height.set(600);
                mode.window_mode.set(WindowMode::Windowed);
                mode.anti_aliasing.set(anti_aliasing);
                DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
                Self::check(&ring, &planet, &mut failure).await;
                if let Some(window) = GameWindow::main() {
                    window.set_mode(WindowMode::Windowed, 1920, 1080, false);
                }
                Self::check(&ring, &planet, &mut failure).await;
            }
        }
        TestDriver::finish(failure.is_none(), failure.as_deref());
    }
}
