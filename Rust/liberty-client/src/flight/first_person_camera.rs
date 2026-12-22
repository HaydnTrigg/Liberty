use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::common::CameraDistances;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::common::OpenGl;
use crate::common::SoundViewMode;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::CurrentSystem;
use crate::flight::EffectSystem;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::HudCamera;
use crate::flight::HudCameraBase;
use crate::flight::Space;
use crate::flight::hud_camera_activate;
use crate::flight::hud_camera_delete;
use crate::flight::hud_camera_handle;
use crate::flight::hud_camera_set_target;
use crate::flight::hud_camera_update;
use crate::interface::EventIHandler;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::CompoundInstances;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::SpaceObject;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorManagerCameraView;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static FIRST_PERSON_CAMERA_LAST_FORWARD_SPEED: Cell<f32> = Cell::new(Default::default());
    static FIRST_PERSON_CAMERA_SWAY: Cell<f32> = Cell::new(Default::default());
}

pub struct FirstPersonCamera {
    pub this: Weak<Self>,
    pub base: HudCameraBase,
    pub cockpit_position: Cell<Vector>,
    pub cockpit_orientation: Cell<Matrix3>,
    pub camera_part_position: Cell<Vector>,
    pub camera_part_orientation: Cell<Matrix3>,
    pub eye_position: Cell<Vector>,
    pub cockpit_model: Rc<dyn ObjectHandle>,
    pub camera_mode_pending: Cell<bool>,
}

impl FirstPersonCamera {
    fn last_forward_speed() -> f32 {
        FIRST_PERSON_CAMERA_LAST_FORWARD_SPEED.with(Cell::get)
    }
    fn set_last_forward_speed(value: f32) {
        FIRST_PERSON_CAMERA_LAST_FORWARD_SPEED.with(|cell| cell.set(value));
    }
    fn sway() -> f32 {
        FIRST_PERSON_CAMERA_SWAY.with(Cell::get)
    }
    fn set_sway(value: f32) {
        FIRST_PERSON_CAMERA_SWAY.with(|cell| cell.set(value));
    }
    pub const COCKPIT_SWAY_MAX: f32 = 0.3;
    pub const COCKPIT_PIVOT_HEIGHT: f32 = 1.5;
    pub const COCKPIT_ROLL_PER_TURN_RATE: f32 = -4.0;
    pub const COCKPIT_ROLL_MAX: f32 = 4.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudCameraBase::new(),
            cockpit_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cockpit_orientation: Cell::new(Matrix3::identity()),
            camera_part_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            camera_part_orientation: Cell::new(Matrix3::identity()),
            eye_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cockpit_model: ObjectHandleBase::new_rc(),
            camera_mode_pending: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self, file: &str) {
        let mut ini = IniReader::new();
        let mut mesh = String::new();
        let mut materials = String::new();
        if !ini.open(file) {
            Log::warning(&format!("cockpit file not found '{file}'"));
        }
        while ini.read_header() {
            if ini.is_header("Cockpit") {
                while ini.read_value() {
                    if ini.is_value("mesh") {
                        mesh = ini.value();
                    } else if ini.is_value("material_library") {
                        materials = ini.value();
                    }
                }
            } else if ini.is_header("Camera") {
                Log::warning(&format!(
                    "header [Camera] is no longer supported, found in file ({file})"
                ));
            }
        }
        if !mesh.is_empty() {
            self.cockpit_model.load_model(Some(&mesh), Some(&materials));
        }
        self.cockpit_model.set_position(Vector::new(0.0, 0.0, 0.0));
        self.cockpit_model.update_instance();

        let cockpit = self
            .cockpit_model
            .object_handle_base()
            .instance
            .borrow()
            .clone();
        let camera_part = cockpit.and_then(|cockpit| {
            CompoundInstances::self_and_parts(&cockpit)
                .into_iter()
                .rfind(|part| {
                    part.part_name()
                        .name
                        .as_deref()
                        .is_some_and(|name| name.contains("cam"))
                })
        });
        if let Some(camera_part) = camera_part {
            self.camera_part_orientation.set(camera_part.orientation());
            self.camera_part_position.set(camera_part.position());
        }

        HudCameraBase::check_aspect(&self.engine_camera_rc());
    }
    pub fn release_cockpit(&self) {
        self.cockpit_model.unload();
    }
}

impl EngineCamera for FirstPersonCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        &self.base.base.base
    }
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera> {
        self.rc()
    }
    fn get_velocity(&self) -> Vector {
        crate::flight::game_camera_get_velocity(self)
    }
    fn set_parameter(&self, name: Option<&str>, value: Option<&str>) -> bool {
        crate::flight::game_camera_set_parameter(self, name, value)
    }
}

impl GameCamera for FirstPersonCamera {
    fn game_camera_base(&self) -> &GameCameraBase {
        &self.base.base
    }
    fn game_camera_rc(&self) -> Rc<dyn GameCamera> {
        self.rc()
    }
    fn is_finished(&self) -> bool {
        crate::flight::hud_camera_is_finished(self)
    }
    fn delete(&self) {
        self.cockpit_model.delete();
        hud_camera_delete(self);
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        hud_camera_set_target(self, object);
        if let Some(ship) = self.game_camera_base().target.get() {
            self.set_transform(ship.get_transform());
            let mut cockpit_position = self.cockpit_position.get();
            let mut cockpit_orientation = self.cockpit_orientation.get();
            HudCameraBase::find_cockpit(&ship, &mut cockpit_position, &mut cockpit_orientation);
            self.cockpit_position.set(cockpit_position);
            self.cockpit_orientation.set(cockpit_orientation);

            let ship_orientation = self.engine_camera_base().transform.get().orientation;
            let orientation = ship_orientation * cockpit_orientation;
            let mut position = ship.get_position();
            position += ship_orientation * cockpit_position;
            position += orientation * self.camera_part_position.get();
            self.eye_position.set(position);
            self.set_transform(Transform::new(orientation, position));
        }
        self.camera_mode_pending.set(true);
    }
    fn activate(&self, pane: ViewPane) -> bool {
        hud_camera_activate(self, pane)
    }
    fn deactivate(&self) {
        crate::flight::hud_camera_deactivate(self)
    }
    fn update(&self, delta: f32) {
        if HudCameraBase::target_ship(self.game_camera_base().target.get().as_ref()).is_some() {
            let ship = self.required_target();
            let orientation = ship.get_orientation();
            let mut frame = orientation * self.cockpit_orientation.get();
            let mut position = ship.get_position();
            let behavior = BehaviorManager::get_or_create(Some(&ship));
            if self.camera_mode_pending.get()
                && let Some(behavior) = behavior
            {
                behavior
                    .camera_mode
                    .set(BehaviorManagerCameraView::FirstPerson);
            }
            position += orientation * self.cockpit_position.get();
            self.eye_position.set(position);
            self.cockpit_model.set_position(position);
            self.cockpit_model.set_orientation(frame);
            self.cockpit_model.update_instance();

            let velocity = Matrix3::transpose_multiply(orientation, ship.get_velocity());
            let mut acceleration = 0.0f32;
            if delta > 0.0 {
                acceleration = (velocity.z - Self::last_forward_speed()) / delta;
            }
            let mut target_sway = ((1.0 - 1.0 / (f64::from(acceleration.abs()) + 1.0))
                * f64::from(Self::COCKPIT_SWAY_MAX)) as f32;
            if acceleration < 0.0 {
                target_sway = -target_sway;
            }
            Self::set_last_forward_speed(velocity.z);
            let mut step = (f64::from(target_sway - Self::sway()) * 0.01) as f32;
            let limit = (f64::from(delta) * 3.0) as f32;
            if step < -limit {
                step = -limit;
            } else if step > limit {
                step = limit;
            }
            Self::set_sway(Self::sway() + step);

            frame = self.cockpit_model.get_orientation();
            position = self.cockpit_model.get_position() + frame * self.camera_part_position.get();

            let turn = Matrix3::transpose_multiply(orientation, ship.get_angular_velocity());
            let mut angle = turn.y * Self::COCKPIT_ROLL_PER_TURN_RATE;
            angle = angle.clamp(-Self::COCKPIT_ROLL_MAX, Self::COCKPIT_ROLL_MAX);
            let roll = OrientationMatrices::from_yaw_pitch_roll(Vector::new(0.0, 0.0, angle));

            let pivot = Vector::new(0.0, Self::COCKPIT_PIVOT_HEIGHT, 0.0);
            let offset =
                self.camera_part_position.get() - self.camera_part_orientation.get() * pivot;
            let eye = roll * (pivot + Vector::new(0.0, 0.0, -Self::sway())) + offset;
            self.eye_position
                .set(frame * eye + self.cockpit_model.get_position());

            if f64::from(
                PerformanceOptions::require_callback("cockpit")
                    .performance_options_callback_class_base()
                    .applied
                    .get(),
            ) < 0.999
            {
                self.eye_position.set(position);
                frame = frame * self.camera_part_orientation.get();
            } else {
                frame = frame * self.camera_part_orientation.get() * roll;
            }
            self.shake(&mut frame);
            self.set_transform(Transform::new(frame, self.eye_position.get()));
        }
        hud_camera_update(self, delta);
        self.camera_mode_pending.set(false);
    }
    fn render(&self) {
        if self.game_camera_base().target.get().is_none() {
            return;
        }

        self.render_own();
        let shown = f64::from(
            PerformanceOptions::require_callback("cockpit")
                .performance_options_callback_class_base()
                .applied
                .get(),
        );
        if shown > 0.999 || ClientConfig::is_option_on(ConfigOption::Hud) {
            OpenGl::clear(false, true);
        }
        self.draw_stars_first();
        if shown > 0.999 {
            let camera: Rc<dyn IRenderCamera> = self.rc();
            let near_clip = self.z_near();
            let far_clip = self.z_far();
            self.set_clip(
                CameraDistances::COCKPIT_Z_NEAR,
                CameraDistances::COCKPIT_Z_FAR,
            );
            OpenGl::set_camera(Some(&camera));
            let player = Space::get_player().map(|player| player.require_client::<ClientShip>());
            let in_jump_tunnel = player
                .as_ref()
                .filter(|player| HudCameraBase::in_jump_tunnel(player));
            if let Some(player) = in_jump_tunnel {
                EngineLightBase::disable_all();
                let jump_effect = player.jump_effect.borrow().clone();
                if let Some(ambient) = jump_effect.and_then(|jump_effect| jump_effect.ambient.get())
                {
                    EngineLightBase::set_ambient(ambient);
                }
            } else {
                let mut center = Vector::default();
                let radius = self.cockpit_model.get_bounding_sphere(&mut center);
                let all_light_kinds =
                    f64::from(EffectSystem::get_generic_effect_performance()) >= 0.999;
                let mut immersion = 0.0f32;
                let nebula = player.and_then(|player| player.get_zone(&mut immersion));
                CurrentSystem::light_object(
                    center,
                    radius,
                    Some(&camera),
                    nebula.as_ref(),
                    immersion,
                    all_light_kinds,
                );
            }
            RenderHost::pipeline()
                .borrow_mut()
                .set_depth_range(0.75, 1.0);
            if self.cockpit_model.is_valid() {
                self.cockpit_model.draw_instance(&camera, true);
            }
            RenderHost::pipeline()
                .borrow_mut()
                .set_depth_range(0.0, 0.75);
            self.set_clip(near_clip, far_clip);
        }
        self.render_hud();
        self.draw_stars_second();
    }
    fn draw_stars(&self) {}
    fn get_sound_view_mode(&self) -> SoundViewMode {
        crate::flight::hud_camera_get_sound_view_mode(self)
    }
}

impl HudCamera for FirstPersonCamera {
    fn hud_camera_base(&self) -> &HudCameraBase {
        &self.base
    }
    fn hud_camera_rc(&self) -> Rc<dyn HudCamera> {
        self.rc()
    }
}

impl IRenderCamera for FirstPersonCamera {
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
    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility {
        crate::common::engine_camera_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool {
        crate::common::engine_camera_point_to_screen(self, screen_x, screen_y, depth, world_vector)
    }
    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32 {
        crate::common::engine_camera_screen_to_point(self, world_vector, screen_x, screen_y)
    }
}

impl IFxCamera for FirstPersonCamera {
    fn position(&self) -> Vector {
        crate::common::engine_camera_position(self)
    }
    fn orientation(&self) -> Matrix3 {
        crate::common::engine_camera_orientation(self)
    }
    fn inverse_transform(&self) -> Transform {
        crate::common::engine_camera_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}

impl EventIHandler for FirstPersonCamera {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() {
            return false;
        }
        hud_camera_handle(self, event)
    }
}
