use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::GameState;
use crate::ListServer;
use crate::LoginManager;
use crate::ModalFuture;
use crate::ServerLocation;
use crate::bases::CharacterScripts;
use crate::bases::ClientObjectsTrait;
use crate::bases::GameEnvironment;
use crate::bases::GameEnvironmentBase;
use crate::bases::GameEnvironmentKind;
use crate::common::ArchetypeCache;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientShip;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::MaterialHookups;
use crate::common::ModelLibraryRegister;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::common::SoundPersistence;
use crate::flight::ClientFuseDatabase;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::ClientShipRemoteSync;
use crate::flight::CollisionPass;
use crate::flight::CurrentSystem;
use crate::flight::DepthSort;
use crate::flight::DockAssist;
use crate::flight::EffectSystem;
use crate::flight::FirstPersonCamera;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::GameLightBase;
use crate::flight::GateTunnel;
use crate::flight::Hud;
use crate::flight::HudCameraBase;
use crate::flight::HudStatus;
use crate::flight::HudTargetableObjects;
use crate::flight::HudWaypoint;
use crate::flight::JumpEffect;
use crate::flight::JumpState;
use crate::flight::LightAnimations;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::RearViewCamera;
use crate::flight::ScriptCamera;
use crate::flight::ShipKeyCommand;
use crate::flight::SpaceRandom;
use crate::flight::StarEffects;
use crate::flight::StaticCamera;
use crate::flight::StaticDockingCamera;
use crate::flight::ThirdPersonCamera;
use crate::flight::TradeLane;
use crate::flight::TurretCamera;
use crate::flight::same_client_object;
use crate::interface::ButtonIcons;
use crate::interface::EventIHandler;
use crate::interface::KeyMap;
use crate::interface::LoadingScreen;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::interface::WireControls;
use crate::screens::Chat;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetExit;
use crate::screens::Player;
use glam::{Affine3, Mat3, Vec2, Vec3};
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::AnimationDatabase;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeIClientObject;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::ControlExclusion;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GeometrySphere;
use liberty_game::common::LoadingProgress;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemCreateParameters;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ReputationVibe;
use liberty_game::common::RoomId;
use liberty_game::common::Ship;
use liberty_game::common::ShipCreateParameters;
use liberty_game::common::SimpleObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::common::SystemId;
use liberty_game::common::Watcher;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::server::InterfaceState;
use liberty_game::server::InvincibilityReason;
use liberty_game::server::SessionSettings;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPACE_CREATE_SHIP_ANSWERED: Cell<bool> = Cell::new(Default::default());
    static SPACE_SHIP_LAUNCHED: Cell<bool> = Cell::new(Default::default());

    static SPACE_ENVIRONMENT: RefCell<Option<Rc<SpaceSpaceEnvironment>>> = RefCell::new(Default::default());
}

pub struct Space;

impl Space {
    pub fn create_ship_answered() -> bool {
        SPACE_CREATE_SHIP_ANSWERED.with(Cell::get)
    }
    pub fn set_create_ship_answered(value: bool) {
        SPACE_CREATE_SHIP_ANSWERED.with(|cell| cell.set(value));
    }
    pub fn ship_launched() -> bool {
        SPACE_SHIP_LAUNCHED.with(Cell::get)
    }
    pub fn set_ship_launched(value: bool) {
        SPACE_SHIP_LAUNCHED.with(|cell| cell.set(value));
    }
    pub fn exclude_death() -> ControlExclusion {
        ControlExclusion::new(true, true, false)
    }
    pub const CUT_COSINE: f32 = 0.95;
    pub const DEATH_NEAR_RANGE: f32 = 50.0;
    pub const DEATH_SHAKE_TIME: f32 = 2.0;
    pub fn with_environment<R>(
        f: impl FnOnce(&RefCell<Option<Rc<SpaceSpaceEnvironment>>>) -> R,
    ) -> R {
        SPACE_ENVIRONMENT.with(f)
    }
    pub fn get_player() -> Option<Rc<dyn ClientGameObject>> {
        Self::instance()
            .player
            .get()
            .map(|player| player.require_client_game_object())
    }
    pub fn get_client_id() -> ClientId {
        Player::client_id()
    }
    pub fn is_player_ship(id: ObjectId) -> bool {
        id.is_valid() && Self::instance().player_ship_id.get() == id
    }
    pub fn landed(base: BaseId) {
        Player::set_base(base);
        Player::set_location(RoomId::none());
        Self::instance().state.set(GameState::RefreshBase);
    }
    pub fn start_death_view() {
        let space = Self::instance();
        let death = &space.death;

        if let Some(spatial) = ObjectDatabase::instance().get_spatial(ObjectTypeSet::solars()) {
            let found = SpatialPartitionQueryResult::new();
            if spatial.query(
                GeometrySphere::new_sphere_center_sphere_radius(
                    space.required_camera().position(),
                    Self::DEATH_NEAR_RANGE,
                ),
                &found,
            ) > 0
            {
                Self::release_status_keys();
                death.max_speed.set(100.0);
            } else {
                if HudStatus::required().rear_view.get() {
                    KeyMap::send_event(UserCommand::RearViewCameraModeOff, false);
                }
                death.max_speed.set(200.0);
            }
        } else {
            death.max_speed.set(200.0);
        }
        death.slowdown.set(0.5);

        if space.is_camera(&space.first_person) {
            space.set_camera("third_person", space.player.get().as_ref());
        }

        let view = EngineCameraBase::current_engine_camera()
            .expect("There is no current camera.")
            .engine_camera_base()
            .transform
            .get();
        death.set_transform(view);
        death.rotation.set(view.matrix3);
        death.place.set(view.translation);
        death.time_left.set(death.duration);
        death.drift_factor.set(1.0);

        let ship = space
            .player
            .get()
            .and_then(|player| player.get_common_object())
            .and_then(|object| object.as_equipped_object());
        if let Some(ship) = ship {
            let exclusion = &ship.equipped_object_base().control_exclusion;
            if !(exclusion.get().behavior() || exclusion.get().scripted()) {
                exclusion.set(Self::exclude_death());
            }
        }
        space.set_camera("death", space.player.get().as_ref());
    }
    pub fn set_pending_system(system: SystemId) {
        Self::instance().pending_system.set(system);
    }
    pub fn end_docking() {
        Self::instance().ship_docking.set(false);
        Self::instance().ship_docking_started.set(false);
    }
    pub fn set_pending_base(base: BaseId) {
        Self::instance().pending_base.set(base);
    }
    pub fn is_loading() -> bool {
        Self::instance().loading.get()
    }
    pub fn get_environment() -> Rc<dyn GameEnvironment> {
        Self::instance()
    }
    pub fn get_first_person_camera() -> Option<Rc<dyn IRenderCamera>> {
        Some(Self::instance().first_person.clone())
    }
    pub fn get_third_person_camera() -> Option<Rc<dyn IRenderCamera>> {
        Some(Self::instance().third_person.clone())
    }
    pub fn get_turret_camera() -> Option<Rc<dyn IRenderCamera>> {
        Some(Self::instance().turret.clone())
    }
    fn is_current<T: EngineCamera>(camera: &Rc<T>) -> bool {
        EngineCameraBase::current()
            .is_some_and(|current| std::ptr::addr_eq(Rc::as_ptr(&current), Rc::as_ptr(camera)))
    }
    pub fn is_inside() -> bool {
        Self::is_current(&Self::instance().first_person)
    }
    pub fn is_docking_view() -> bool {
        Self::is_current(&Self::instance().docking)
    }
    pub fn set_view(name: &str) {
        let space = Self::instance();
        if space.active.get() {
            space.set_camera(name, None);
        }
    }
    pub fn set_script_camera(
        object: Option<&Rc<dyn SpaceObject>>,
        transform: Option<Affine3>,
        script: Option<&str>,
    ) {
        let space = Self::instance();
        space.script.set_script(script, object, transform);
        if space.active.get() {
            space.set_camera("script", None);
        }
        space.script_camera_set.set(true);
    }
    pub fn is_script_camera_set() -> bool {
        Self::instance().script_camera_set.get()
    }
    pub fn set_static_camera(transform: Affine3) {
        let space = Self::instance();
        space.static_camera.set_transform(transform);
        if space.active.get() {
            space.set_camera("static", None);
        }
    }
    pub fn set_docking_camera(transform: Affine3) {
        let space = Self::instance();
        space.docking.set_transform(transform);
        if space.active.get() {
            space.set_camera("docking", None);
        }
    }
    pub fn fade_out_docking_camera(time: f32) {
        let space = Self::instance();
        if !space.is_camera(&space.docking) {
            Log::error(
                "static docking camera must be the active camera before setting the fade out timer",
            );
        }
        space.docking.fade_out(time);
    }
    pub fn set_camera_cut() {
        let camera = Self::instance().camera.borrow().clone();
        if let Some(camera) = camera {
            camera.engine_camera_base().cut.set(true);
        }
    }
    pub fn release_status_keys() {
        let status = HudStatus::required();
        if status.rear_view.get() {
            KeyMap::send_event(UserCommand::RearViewCameraModeOff, false);
        }
        if status.turret_view.get() {
            KeyMap::send_event(UserCommand::AutoTurret, false);
        }
    }
    pub fn handle_key_command(command: &Rc<ShipKeyCommand>) -> bool {
        let space = Self::instance();
        if space.active.get() {
            return space.key_command(command);
        }
        false
    }
    pub fn instance() -> Rc<SpaceSpaceEnvironment> {
        if let Some(environment) = SPACE_ENVIRONMENT.with(|cell| cell.borrow().clone()) {
            return environment;
        }
        let environment = SpaceSpaceEnvironment::new();
        SPACE_ENVIRONMENT.with(|cell| *cell.borrow_mut() = Some(environment.clone()));
        environment
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SpaceInsideView {
    #[default]
    FirstPerson = 0,
    ThirdPerson = 1,
}

pub struct SpaceScopedFlag<'a> {
    flag: &'a Cell<bool>,
}

impl<'a> SpaceScopedFlag<'a> {
    pub fn new(flag: &'a Cell<bool>) -> Self {
        flag.set(true);
        Self { flag }
    }
}

impl Drop for SpaceScopedFlag<'_> {
    fn drop(&mut self) {
        self.flag.set(false);
    }
}

pub struct SpaceDeathCamera {
    pub this: Weak<Self>,
    pub base: GameCameraBase,
    pub velocity: Cell<Vec3>,
    pub rotation: Cell<Mat3>,
    pub place: Cell<Vec3>,
    pub drift_factor: Cell<f32>,
    pub time_left: Cell<f32>,
    pub duration: f32,
    pub slowdown: Cell<f32>,
    pub max_speed: Cell<f32>,
}

impl SpaceDeathCamera {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameCameraBase::new(),
            velocity: Cell::new(Default::default()),
            rotation: Cell::new(Default::default()),
            place: Cell::new(Default::default()),
            drift_factor: Cell::new(1.0),
            time_left: Cell::new(0.0),
            duration: 1.5,
            slowdown: Cell::new(0.85),
            max_speed: Cell::new(100.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EngineCamera for SpaceDeathCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        &self.base.base
    }
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera> {
        self.rc()
    }
    fn get_velocity(&self) -> Vec3 {
        crate::flight::game_camera_get_velocity(self)
    }
    fn set_parameter(&self, name: Option<&str>, value: Option<&str>) -> bool {
        crate::flight::game_camera_set_parameter(self, name, value)
    }
}

impl GameCamera for SpaceDeathCamera {
    fn game_camera_base(&self) -> &GameCameraBase {
        &self.base
    }
    fn game_camera_rc(&self) -> Rc<dyn GameCamera> {
        self.rc()
    }
    fn is_finished(&self) -> bool {
        self.time_left.get() == 0.0
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.base.target.copy_from(object);
        if let Some(target) = self.base.target.get() {
            let ship = target
                .get_common_object()
                .and_then(|object| object.downcast::<Ship>());
            if ship.is_some_and(|ship| ship.atmosphere_solar.borrow().is_some()) {
                self.max_speed.set(50.0);
                self.slowdown.set(0.85);
            }
            self.velocity.set(self.required_target().get_velocity());
            let magnitude = self.velocity.get().length();
            if magnitude > self.max_speed.get() {
                self.velocity
                    .set(self.velocity.get() * (1.0 / magnitude) * self.max_speed.get());
            }
        } else {
            self.velocity.set(Vec3::new(-1.0, 0.0, 0.0));
        }
    }
    fn update(&self, delta: f32) {
        if self.is_finished() {
            return;
        }
        if self.time_left.get() > 0.0 {
            self.time_left.set(self.time_left.get() - delta);
            if self.time_left.get() < 0.0 {
                self.time_left.set(0.0);
            }
        }

        let camera = &self.base.base;
        let elapsed = self.duration - self.time_left.get();
        if elapsed < Space::DEATH_SHAKE_TIME {
            let fade = (Space::DEATH_SHAKE_TIME - elapsed) * 0.5;
            let angle = fade * fade * 0.03;
            let mut rotation = self.rotation.get();
            rotation = Mat3::from_rotation_y(SpaceRandom::range(-angle, angle)) * rotation;
            rotation = Mat3::from_rotation_z(SpaceRandom::range(-angle, angle)) * rotation;
            self.rotation.set(rotation);
        }
        camera.inverse_out_of_date.set(true);
        camera.transform.set(Affine3::from_mat3_translation(
            self.rotation.get(),
            camera.transform.get().translation,
        ));

        self.drift_factor
            .set(self.drift_factor.get() - delta * self.slowdown.get());
        if self.drift_factor.get() < 0.0 {
            self.drift_factor.set(0.0);
        }
        self.place
            .set(self.place.get() + self.velocity.get() * (delta * self.drift_factor.get()));
        camera.inverse_out_of_date.set(true);
        camera.transform.set(Affine3::from_mat3_translation(
            camera.transform.get().matrix3,
            self.place.get(),
        ));
    }
}

impl IRenderCamera for SpaceDeathCamera {
    fn pane(&self) -> ViewPane {
        crate::common::engine_camera_pane(self)
    }
    fn fov_x(&self) -> f32 {
        crate::common::engine_camera_fov_x(self)
    }
    fn fov_y(&self) -> f32 {
        crate::common::engine_camera_fov_y(self)
    }
    fn z_near(&self) -> f32 {
        crate::common::engine_camera_z_near(self)
    }
    fn z_far(&self) -> f32 {
        crate::common::engine_camera_z_far(self)
    }
    fn aspect(&self) -> f32 {
        crate::common::engine_camera_aspect(self)
    }
    fn horizontal_projection_constant(&self) -> f32 {
        crate::common::engine_camera_horizontal_projection_constant(self)
    }
    fn vertical_projection_constant(&self) -> f32 {
        crate::common::engine_camera_vertical_projection_constant(self)
    }
    fn object_visibility(&self, view_position: Vec3, radius: f32) -> Visibility {
        crate::common::engine_camera_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vec3,
    ) -> bool {
        crate::common::engine_camera_point_to_screen(self, screen_x, screen_y, depth, world_vector)
    }
    fn screen_to_point(&self, world_vector: &mut Vec3, screen: Vec2) -> f32 {
        crate::common::engine_camera_screen_to_point(self, world_vector, screen)
    }
}

impl IFxCamera for SpaceDeathCamera {
    fn position(&self) -> Vec3 {
        crate::common::engine_camera_position(self)
    }
    fn orientation(&self) -> Mat3 {
        crate::common::engine_camera_orientation(self)
    }
    fn inverse_transform(&self) -> Affine3 {
        crate::common::engine_camera_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}

pub struct SpaceSpaceEnvironment {
    pub this: Weak<Self>,
    pub base: GameEnvironmentBase,
    pub active: Cell<bool>,
    pub ship_lost_message_shown: Cell<bool>,
    pub loading: Cell<bool>,
    pub first_person: Rc<FirstPersonCamera>,
    pub third_person: Rc<ThirdPersonCamera>,
    pub turret: Rc<TurretCamera>,
    pub rear_view: Rc<RearViewCamera>,
    pub death: Rc<SpaceDeathCamera>,
    pub script: Rc<ScriptCamera>,
    pub static_camera: Rc<StaticCamera>,
    pub docking: Rc<StaticDockingCamera>,
    pub camera: RefCell<Option<Rc<dyn GameCamera>>>,
    pub last_inside_view: Cell<SpaceInsideView>,
    pub script_camera_set: Cell<bool>,
    pub launch_hold: Cell<bool>,
    pub ship_docking: Cell<bool>,
    pub ship_docking_started: Cell<bool>,
    pub player: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub player_ship_id: Cell<ObjectId>,
    pub state: Cell<GameState>,
    pub pending_system: Cell<SystemId>,
    pub pending_base: Cell<BaseId>,
}

impl SpaceSpaceEnvironment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameEnvironmentBase::new(),
            active: Cell::new(false),
            ship_lost_message_shown: Cell::new(false),
            loading: Cell::new(false),
            first_person: FirstPersonCamera::new(),
            third_person: ThirdPersonCamera::new(),
            turret: TurretCamera::new(),
            rear_view: RearViewCamera::new(),
            death: SpaceDeathCamera::new(),
            script: ScriptCamera::new(),
            static_camera: StaticCamera::new(),
            docking: StaticDockingCamera::new(),
            camera: RefCell::new(None),
            last_inside_view: Cell::new(SpaceInsideView::ThirdPerson),
            script_camera_set: Cell::new(false),
            launch_hold: Cell::new(false),
            ship_docking: Cell::new(false),
            ship_docking_started: Cell::new(false),
            player: Watcher::new(None),
            player_ship_id: Cell::new(Default::default()),
            state: Cell::new(GameState::None),
            pending_system: Cell::new(Default::default()),
            pending_base: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_camera(&self) -> Rc<dyn GameCamera> {
        self.current_camera().expect("There is no view.")
    }
    fn required_player(&self) -> Rc<dyn SpaceObject> {
        self.player.get().expect("There is no player's ship.")
    }
    fn current_camera(&self) -> Option<Rc<dyn GameCamera>> {
        self.camera.borrow().clone()
    }
    fn is_camera<T: GameCamera>(&self, camera: &Rc<T>) -> bool {
        self.camera
            .borrow()
            .as_ref()
            .is_some_and(|current| std::ptr::addr_eq(Rc::as_ptr(current), Rc::as_ptr(camera)))
    }
    fn player_ship(&self) -> Option<Rc<Ship>> {
        self.player
            .get()
            .and_then(|player| player.get_common_object())
            .and_then(|object| object.downcast::<Ship>())
    }
    pub fn load_cameras(&self) {
        let file = DataFolder::full_path("cameras.ini");
        let mut ini = IniReader::new();
        if !ini.open(&file) {
            return;
        }

        while ini.read_header() {
            let view: Rc<dyn EngineCamera> = if ini.is_header("WinCamera") {
                WindowManager::camera()
            } else if ini.is_header("CockpitCamera") {
                self.first_person.clone()
            } else if ini.is_header("ThirdPersonCamera") {
                self.third_person.clone()
            } else if ini.is_header("TurretCamera") {
                self.turret.clone()
            } else if ini.is_header("RearViewCamera") {
                self.rear_view.clone()
            } else if ini.is_header("DeathCamera") {
                self.death.clone()
            } else {
                Log::warning(&format!("Unknown camera type? ({})", ini.header()));
                continue;
            };

            while ini.read_value() {
                let name = ini.name().to_string();
                let value = ini.value();
                if !view.set_parameter(Some(&name), Some(&value)) {
                    Log::warning(&format!(
                        "[{}] unknown property '{name} = {value}'",
                        ini.header()
                    ));
                }
            }
        }
    }
    pub fn switch_camera(&self, next: Option<Rc<dyn GameCamera>>, force: bool) {
        let camera = self.current_camera();
        let same = match (&camera, &next) {
            (Some(camera), Some(next)) => Rc::ptr_eq(camera, next),
            (None, None) => true,
            _ => false,
        };
        if same && !force {
            return;
        }

        let last_direction = camera
            .as_ref()
            .map_or(Mat3::IDENTITY, |camera| camera.orientation())
            .z_axis;
        let had_no_camera = camera.is_none();
        if let Some(camera) = camera {
            camera.deactivate();
            *self.camera.borrow_mut() = None;
            EngineCameraBase::set_current(None);
        }

        if let Some(next) = &next {
            next.set_target(self.player.get().as_ref());
            next.activate(DisplayManager::window_pane());

            let mut color = [0; 3];
            CurrentSystem::get_clear_color(next.position(), &mut color);
            next.set_clear_color(color[0], color[1], color[2]);
            next.game_camera_base().clear_depth.set(true);
            next.clear();
        }
        *self.camera.borrow_mut() = next.clone();
        EngineCameraBase::set_current(next.clone().map(|next| next as Rc<dyn EngineCamera>));

        let current_direction = next
            .as_ref()
            .map_or(Mat3::IDENTITY, |next| next.orientation())
            .z_axis;
        if (Vec3::dot(last_direction, current_direction) < Space::CUT_COSINE || had_no_camera)
            && let Some(camera) = self.current_camera()
        {
            camera.engine_camera_base().cut.set(true);
        }
    }
    pub fn set_camera(&self, name: &str, object: Option<&Rc<dyn SpaceObject>>) {
        let mut scripted = false;
        let next: Option<Rc<dyn GameCamera>> = match name {
            "player" => {
                Space::release_status_keys();
                let next: Rc<dyn GameCamera> = match self.last_inside_view.get() {
                    SpaceInsideView::ThirdPerson => self.third_person.clone(),
                    SpaceInsideView::FirstPerson => self.first_person.clone(),
                };
                Mouse::set_cursor(Some("Cross"), true);
                Mouse::set_is_enabled(true);
                Some(next)
            }
            "first_person" => {
                Space::release_status_keys();
                self.last_inside_view.set(SpaceInsideView::FirstPerson);
                Mouse::set_cursor(Some("Cross"), true);
                Mouse::set_is_enabled(true);
                Some(self.first_person.clone())
            }
            "third_person" => {
                Space::release_status_keys();
                self.last_inside_view.set(SpaceInsideView::ThirdPerson);
                Mouse::set_cursor(Some("Cross"), true);
                Mouse::set_is_enabled(true);
                Some(self.third_person.clone())
            }
            "turret" => {
                Mouse::set_cursor(Some("Cross"), true);
                Mouse::set_is_enabled(true);
                Some(self.turret.clone())
            }
            "rearview" => {
                Mouse::set_cursor(Some("Cross"), true);
                Mouse::set_is_enabled(true);
                Some(self.rear_view.clone())
            }
            "death" => {
                Mouse::set_is_enabled(false);
                Some(self.death.clone())
            }
            "script" => {
                scripted = true;
                Mouse::set_is_enabled(false);
                Some(self.script.clone())
            }
            "static" => {
                Mouse::set_is_enabled(false);
                Some(self.static_camera.clone())
            }
            "docking" => {
                Mouse::set_is_enabled(false);
                Some(self.docking.clone())
            }
            _ => None,
        };

        if let Some(next) = next {
            self.switch_camera(Some(next.clone()), scripted);
            if object.is_some() {
                next.set_target(object);
            }
        }
    }
    pub fn key_command(&self, command: &Rc<ShipKeyCommand>) -> bool {
        if let Some(camera) = self.current_camera() {
            if command.event.get() == UserCommand::None {
                return true;
            }
            if camera.handle_key_event(&[command.event.get()]) {
                return true;
            }
        }
        if command.event.get() < UserCommand::Cancel {
            return false;
        }

        if let Some(camera) = self.current_camera() {
            let object = camera
                .game_camera_base()
                .target
                .get()
                .map(|object| object.require_client_game_object());
            if let Some(object) = object
                && object.client_game_object_base().kind == ObjectKind::Ship
            {
                object.require_client_equipped_object().key_command(command);
            }
        }
        true
    }
    pub fn carry_out_pending(&self) {
        if self.pending_system.get() != SystemId::none() {
            let ship = self.required_player().required_common_object();
            LoadingProgress::refresh();
            let parameters = PhysicsSystemCreateParameters::new();
            parameters.mass.set(ship.get_mass());
            parameters.has_inertia.set(true);
            parameters
                .moment_of_inertia
                .set(ship.get_moment_of_inertia());
            parameters
                .collision_state
                .set(PhysicsSystem::get_collision_state(&ship));
            let mut linear_damping = parameters.linear_damping.get();
            let mut angular_damping = parameters.angular_damping.get();
            PhysicsSystem::get_damping(&ship, &mut linear_damping, &mut angular_damping);
            parameters.linear_damping.set(linear_damping);
            parameters.angular_damping.set(angular_damping);
            parameters
                .collision_group
                .set(PhysicsSystem::get_collision_group(&ship));
            ship.unmake_physical();
            CurrentSystem::unload(Space::get_player().as_ref());
            Player::set_system_system_id(self.pending_system.get());
            CurrentSystem::load(self.pending_system.get());
            parameters.system.set(self.pending_system.get());
            ship.remake_physical(&parameters, 0.0);
            ClientMain::server()
                .system_switch_out_complete(self.player_ship_id.get(), Player::client_id());
            self.pending_system.set(SystemId::none());
        } else if self.pending_base.get() != BaseId::none() {
            Player::set_base(self.pending_base.get());
            Player::set_location(RoomId::none());
            self.state.set(GameState::Base);
            self.pending_base.set(BaseId::none());
        }
    }
    pub fn update_docking(&self) {
        if self.launch_hold.get() {
            if self
                .player_ship()
                .is_some_and(|ship| !ship.equipped_object_base().control_exclusion.get().player())
            {
                self.launch_hold.set(false);
                if !self.script_camera_set.get() {
                    self.set_camera("player", None);
                }
            }
        } else if !self.ship_docking.get() {
            let watched = self.required_camera().game_camera_base().target.get();
            if let Some(ship) = self.player_ship()
                && same_client_object(watched.as_ref(), self.player.get().as_ref())
            {
                let mut port = None;
                let mut index = -1;
                let docking = ship
                    .get_behavior_interface()
                    .is_some_and(|behavior| behavior.get_docking_port(&mut port, &mut index));
                self.ship_docking.set(docking);
                if docking {
                    ClientMain::server().request_invincibility(
                        ship.get_id(),
                        true,
                        InvincibilityReason::Docking,
                        Player::client_id(),
                    );
                    let mut r#type = ObjectType::None;
                    if let Some(port) = port {
                        port.query_object_type(&mut r#type);
                        if r#type == ObjectType::DockingRing || r#type == ObjectType::Station {
                            let mut view = Affine3::IDENTITY;
                            if ClientShip::get_dock_camera(
                                &port.require_client_game_object(),
                                index as u32,
                                &mut view,
                            ) {
                                Space::set_docking_camera(view);
                            }
                        }
                    }
                    Space::release_status_keys();
                    if !Letterbox::is_on() {
                        Letterbox::set(1.0, 3.0);
                        Mouse::set_is_enabled(false);
                    }
                    ship.equipped_object_base()
                        .control_exclusion
                        .set(ControlExclusion::new(false, false, true));
                }
            }
        }

        if self.ship_docking.get()
            && let Some(player) = self.player.get()
        {
            let ship = player.require_client::<ClientShip>();
            if self.ship_docking_started.get() {
                if ship.jump_state.get() == JumpState::None {
                    self.ship_docking_started.set(false);
                    self.ship_docking.set(false);
                }
            } else if ship.jump_state.get() != JumpState::None {
                self.ship_docking_started.set(true);
            }
        }
    }
    async fn enter_space(&self) {
        let _loading = SpaceScopedFlag::new(&self.loading);
        LoadingScreen::show();
        NeuroNet::create(true);
        LoadingProgress::refresh();
        self.active.set(true);
        KeyMap::activate_map(Some("IDR_SPACE"));

        ClientMain::server().request_create_ship(Player::client_id());
        Space::set_create_ship_answered(false);
        LoginManager::wait_for_answer(
            &Space::create_ship_answered,
            LoginManager::ANSWER_NOTICE_TIME,
            LoginManager::ANSWER_TIMEOUT,
        )
        .await;
        if !Space::create_ship_answered() {
            Self::note_no_answer();
            self.state.set(GameState::None);
            return;
        }

        LoadingProgress::refresh();
        JumpEffect::load();
        StarEffects::load_shapes();
        LoadingProgress::refresh();

        LightAnimations::load_animations(&DataFolder::path("fx\\lightanim.ini"));
        ClientFuseDatabase::load();
        let tunnels = ClientConfig::current().gate_tunnels.borrow().clone();
        GateTunnel::load_all(&DataFolder::path(&tunnels));
        ArchetypeClientIniSound::load_persistent(SoundPersistence::Space);
        LoadingProgress::refresh();

        CurrentSystem::load(Player::system());
        LoadingProgress::refresh();
        self.create_player_ship();
        LoadingProgress::refresh();
        ClientMain::server().update();
        LoadingProgress::refresh();

        let root: Rc<dyn ArchetypeRoot> = self
            .required_player()
            .require_client::<ClientShip>()
            .common_ship()
            .ship_archetype();
        let cockpit = root
            .require_client_object::<ArchetypeClientShip>()
            .cockpit
            .borrow()
            .value();
        let file = if cockpit.is_empty() {
            Log::warning("ship has no cockpit definition");
            DataFolder::path("cockpits\\cockpit.ini")
        } else {
            DataFolder::path(&cockpit)
        };
        self.first_person.load(&file);
        self.third_person.load(&file);
        self.turret.load(&file);
        self.rear_view.load(&file);

        Hud::load();
        self.ship_docking.set(false);
        LoadingProgress::refresh();
        self.switch_camera(None, false);
        HudCameraBase::set_shake_angle(0.0);
        LoadingProgress::refresh();
        self.load_cameras();
        LoadingProgress::refresh();
        ScreenFade::fade_in(true);
        self.ship_lost_message_shown.set(false);

        let events = [
            UserCommand::NextObject,
            UserCommand::PreviousObject,
            UserCommand::Cancel,
            UserCommand::CockpitCameraMode,
            UserCommand::RearViewCameraModeOff,
            UserCommand::RearViewCameraMode,
            UserCommand::AutoTurret,
        ];
        for event in events {
            self.add(event);
        }
        LoadingProgress::refresh();
        NeuroNetArrivalText::show_system_delayed();

        self.launch_hold.set(true);
        if (Hud::interface_state() & InterfaceState::Cockpit) == InterfaceState::Cockpit {
            self.last_inside_view.set(SpaceInsideView::FirstPerson);
        }
        if self.current_camera().is_none() {
            self.set_camera("player", None);
        }

        LoginManager::wait_for_answer(
            &Space::ship_launched,
            LoginManager::ANSWER_NOTICE_TIME,
            LoginManager::ANSWER_TIMEOUT,
        )
        .await;
        if !Space::ship_launched() {
            Self::note_no_answer();
        }
        self.state.set(GameState::None);
        if SessionSettings::current().max_players > 1 {
            Chat::show_message_window(true);
        }
        LoadingProgress::refresh();
    }
    fn note_no_answer() {
        if ListServer::location() == ServerLocation::Local {
            ClientMain::set_return_to_intro(true);
        } else {
            ClientMain::set_server_connection_lost(true);
        }
    }
    fn update_space(&self, delta: f32) -> GameState {
        if self.current_camera().is_none() {
            return GameState::Intro;
        }

        if !FrameTiming::is_game_suspended() {
            self.state.set(GameState::None);
            ObjectDatabase::update(delta);
            AnimationDatabase::update(delta);
            PhysicsSystem::update(CurrentSystem::get_id(), delta);
            ObjectDatabase::move_beams(delta);
            CollisionPass::update();
            DockAssist::update(delta);
            TradeLane::update_all(delta);
            if ClientConfig::is_option_on(ConfigOption::Lighting) {
                GameLightBase::update_lights(delta);
                GameLightBase::build_tree();
            }
            self.update_docking();
            if let Some(camera) = self.current_camera() {
                camera.update(delta);
            }
            CurrentSystem::update(delta);
            ModelLibraryRegister::update(delta);
        }
        if let Some(waypoint) = HudWaypoint::current() {
            waypoint.check_reached();
        }

        Sound::set_view_mode(self.required_camera().get_sound_view_mode());
        let render_camera = || {
            self.current_camera()
                .map(|camera| camera as Rc<dyn IRenderCamera>)
        };
        Sound::update_all(render_camera().as_ref(), delta);

        let drawn = DisplayManager::begin_scene();
        if drawn {
            ButtonIcons::load();
            Hud::update_mouse_steering();
            HudTargetableObjects::hide_indicators_in_letterbox();
            DisplayManager::begin_world();
            if let Some(camera) = self.current_camera() {
                camera.setup();
                camera.render();
            }
            DisplayManager::end_world();
            OpenGl::set_viewport_to_camera(None);
            WireControls::flush();
            ButtonIcons::flush();
            Font::flush();
            WindowManager::draw();
            if delta > 0.0 && !FrameTiming::is_suspended() {
                ScreenFade::update(FrameTiming::get_delta() as f32);
                ScreenFade::draw(render_camera().as_ref());
            }
            DisplayManager::end_scene();
        }

        ObjectDatabase::remove_gone();
        if !FrameTiming::is_game_suspended() {
            ObjectDatabase::update_remote(delta);
        }
        self.carry_out_pending();

        if let Some(player) = self.player.get() {
            Player::set_position(player.get_position());
            Player::set_orientation(player.get_orientation());
        }

        if self
            .current_camera()
            .is_some_and(|camera| camera.is_finished())
        {
            let player = self.player.get();
            if player.is_none() {
                if !self.ship_lost_message_shown.get() {
                    NeuroNetExit::show_ship_lost_message();
                    self.ship_lost_message_shown.set(true);
                }
            } else {
                self.set_camera("player", player.as_ref());
                self.script_camera_set.set(false);
            }
        }

        if drawn {
            DisplayManager::swap_buffers();
        }
        LoadingScreen::start();
        self.state.get()
    }
    pub fn create_player_ship(&self) {
        let ship = ClientShip::new();
        let archetype = Archetype::require_ship(Player::ship_archetype());
        archetype.load();
        let root: Rc<dyn ArchetypeRoot> = archetype.clone();
        ship.make_common_object(&root);
        archetype.release();
        let common_ship = ship.common_ship();

        let parameters = ShipCreateParameters::new();
        let equipped = &parameters.base;
        let simple = &equipped.base;
        simple.id.set(Player::ship_id());
        *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
        simple.owner_player.set(Player::client_id());
        equipped.vibe.set(Player::reputation());
        *equipped.costume.borrow_mut() = Player::get_comm_costume();
        equipped.voice_id.set(Player::voice());
        simple
            .hit_points
            .set(Player::hull_status() * archetype.archetype_root_base().hit_points.get());
        equipped
            .equipment
            .copy_from(&EquipmentItemVector::new_list(&Player::equipment()));
        *equipped.collision_groups.borrow_mut() = Player::collision_groups();
        let mut rank = 0;
        ReputationVibe::get_rank(Player::reputation(), &mut rank);
        parameters.rank.set(rank);
        common_ship.initialize_create_parameters_2(&parameters);

        let root: Rc<dyn ArchetypeRoot> = common_ship.ship_archetype();
        root.require_client_object::<ArchetypeClientShip>().load();
        ArchetypeClient::load_equipment(&equipped.equipment);
        MaterialHookups::hook_up_instance(ship.get_instance().as_ref());
        ship.on_created();

        let object: Rc<dyn ClientGameObject> = ship.clone();
        ObjectDatabase::add(&object);
        *ship.remote.borrow_mut() = Some(ClientShipRemoteSync::new());
        common_ship.enable_collisions(true);

        self.player_ship_id.set(Player::ship_id());
        let player: Rc<dyn SpaceObject> = ship;
        self.player.copy_from(Some(&player));
        Space::set_ship_launched(false);
        ClientMain::server().player_launch(Player::ship_id(), Player::client_id());
    }
}

impl GameEnvironment for SpaceSpaceEnvironment {
    fn game_environment_base(&self) -> &GameEnvironmentBase {
        &self.base
    }
    fn game_environment_rc(&self) -> Rc<dyn GameEnvironment> {
        self.rc()
    }
    fn get_kind(&self) -> GameEnvironmentKind {
        GameEnvironmentKind::Space
    }
    fn init(&self) {}
    fn shutdown(&self) {
        CurrentSystem::shutdown();
        self.leave();
        GameObjectBase::release_all();
        DepthSort::shutdown();
    }
    fn refresh_view(&self) {
        if let Some(camera) = self.current_camera() {
            camera.set_view_pane(DisplayManager::window_pane());
        }
    }
    fn enter(&self, _skip_arrival: bool) -> ModalFuture<bool> {
        let this = self.rc();
        Box::pin(async move {
            this.enter_space().await;
            true
        })
    }
    fn leave(&self) {
        KeyMap::deactivate_map(Some("IDR_SPACE"));
        self.remove_all();
        ArchetypeCache::instance().release();
        CharacterScripts::reset_scripts();
        self.switch_camera(None, false);
        self.first_person.release_cockpit();
        Hud::unload();
        self.launch_hold.set(false);
        self.script_camera_set.set(false);
        self.ship_docking.set(false);
        WindowManager::set_neuro_net_dialog_open(false);
        self.ship_docking_started.set(false);

        if let Some(ship) = self.player_ship() {
            let exclusion = &ship.equipped_object_base().control_exclusion;
            if exclusion.get().any() {
                exclusion.set(ControlExclusion::none());
            }
        }
        self.active.set(false);

        CurrentSystem::unload(None);
        Mouse::set_cursor(Some("Arrow"), true);
        GameObjectBase::release_all();
        DepthSort::shutdown();
        ClientFuseDatabase::shutdown_default();
        JumpEffect::unload();
        StarEffects::unload_shapes();
        GateTunnel::unload_all();
        EffectSystem::remove_all();
        GameLightBase::clear_tree();
        GameLightBase::release_lights();
        LightAnimations::free_animations();
        Sound::shutdown();
        ArchetypeClientIniSound::release_persistent(SoundPersistence::Space);
        NeuroNet::destroy();
    }
    fn update(&self, delta_time: f32) -> ModalFuture<GameState> {
        let this = self.rc();
        Box::pin(async move { this.update_space(delta_time) })
    }
}

impl EventIHandler for SpaceSpaceEnvironment {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::CockpitCameraMode => {
                if NeuroNet::is_unavailable() {
                    return false;
                }
                match self.last_inside_view.get() {
                    SpaceInsideView::FirstPerson => {
                        self.last_inside_view.set(SpaceInsideView::ThirdPerson);
                        Space::set_view("third_person");
                        Hud::update_interface_state(InterfaceState(
                            Hud::interface_state().0 & !InterfaceState::Cockpit.0,
                        ));
                    }
                    SpaceInsideView::ThirdPerson => {
                        self.last_inside_view.set(SpaceInsideView::FirstPerson);
                        Space::set_view("first_person");
                        Hud::update_interface_state(InterfaceState(
                            Hud::interface_state().0 | InterfaceState::Cockpit.0,
                        ));
                    }
                }
                true
            }
            UserCommand::AutoTurret => {
                if NeuroNet::is_unavailable() {
                    return false;
                }
                let status = HudStatus::required();
                status.turret_view.set(!status.turret_view.get());
                if status.turret_view.get() {
                    if let Some(behavior) =
                        BehaviorManager::get_or_create(self.player.get().as_ref())
                    {
                        behavior.reset_current_behavior_direction();
                    }
                    Space::set_view("turret");
                } else {
                    KeyMap::send_event(UserCommand::LookRotateCameraReset, false);
                    Space::set_view("player");
                }
                status.show_mode_texts();
                true
            }
            UserCommand::RearViewCameraMode => {
                if NeuroNet::is_unavailable() && !HudStatus::required().rear_view.get() {
                    return false;
                }
                let status = HudStatus::required();
                status
                    .rear_view
                    .set(KeyMap::state().key_map_state_base().down.get());
                if status.rear_view.get() {
                    Space::set_view("rearview");
                } else if self.is_camera(&self.rear_view) {
                    Space::set_view(if status.turret_view.get() {
                        "turret"
                    } else {
                        "player"
                    });
                }
                status.show_mode_texts();
                true
            }
            UserCommand::RearViewCameraModeOff => {
                let status = HudStatus::required();
                status.rear_view.set(false);
                if self.is_camera(&self.rear_view) {
                    Space::set_view(if status.turret_view.get() {
                        "turret"
                    } else {
                        "player"
                    });
                }
                status.show_mode_texts();
                true
            }
            UserCommand::Cancel => {
                if self.ship_docking.get() {
                    let Some(behavior) = self
                        .player_ship()
                        .and_then(|ship| ship.get_behavior_interface())
                    else {
                        return false;
                    };
                    let mut port = None;
                    let mut index = -1;
                    behavior.get_docking_port(&mut port, &mut index);
                    if let Some(port) = port {
                        let mut target = BaseId::none();
                        port.get_dock_target(&mut target);
                        if target != BaseId::none() {
                            ClientMain::server().dock(target, Player::client_id());
                            return true;
                        }
                    }
                }
                false
            }
            _ => false,
        }
    }
}
