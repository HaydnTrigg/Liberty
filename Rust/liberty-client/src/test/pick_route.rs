use crate::ClientConfig;
use crate::ClientMain;
use crate::common::DisplayManager;
use crate::common::DisplayMode;
use crate::common::EngineCameraBase;
use crate::common::InterfaceLayout;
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
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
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
        let mut screen = Vector::default();
        if !camera.vector_to_screen(&mut screen, ring.get_center_of_mass()) {
            return false;
        }
        let mouse = Mouse::position();
        let per_count = PlatformMouse::pixels_per_count();
        let counts = |to: f32, from: i32| ((to - from as f32) / per_count).round() as i32;
        let (x, y) = (counts(screen.x, mouse.x), counts(screen.y, mouse.y));
        PlatformMouse::inject(x, y, 0);
        x == 0 && y == 0
    }
    fn place_ship(ring: Vector, planet: Vector, radius: f32, angle: f32) {
        let up = Vector::new(0.0, 1.0, 0.0);
        let mut away = ring - planet;
        away.normalize();
        let mut side = Vector::cross(up, away);
        side.normalize();
        let (sine, cosine) = angle.to_radians().sin_cos();
        let mut back = away * cosine + side * sine;
        back.normalize();
        let mut right = Vector::cross(up, back);
        right.normalize();
        let mut orientation = Matrix3::default();
        orientation.set_i(right);
        orientation.set_j(Vector::cross(back, right));
        orientation.set_k(back);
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
                display.interface_layout.get(),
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
            for layout in InterfaceLayout::ALL {
                DisplayManager::set_interface_layout(layout);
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
