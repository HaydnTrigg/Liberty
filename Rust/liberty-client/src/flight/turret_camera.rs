use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::SoundViewMode;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::Hud;
use crate::flight::HudCamera;
use crate::flight::HudCameraBase;
use crate::flight::hud_camera_activate;
use crate::flight::hud_camera_handle;
use crate::flight::hud_camera_set_target;
use crate::flight::hud_camera_update;
use crate::interface::EventIHandler;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::SpaceObject;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TurretCamera {
    pub this: Weak<Self>,
    pub base: HudCameraBase,
    pub offset: Cell<Vector>,
    pub view_yaw: Cell<f32>,
    pub yaw: Cell<f32>,
    pub view_pitch: Cell<f32>,
    pub pitch: Cell<f32>,
    pub yaw_key: Cell<f32>,
    pub pitch_key: Cell<f32>,
    pub key_speed: f32,
    pub yaw_rotate_speed: Cell<f32>,
    pub pitch_rotate_speed: Cell<f32>,
    pub acceleration_speed: Cell<f32>,
    pub button_held_seconds: Cell<f32>,
}

impl TurretCamera {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudCameraBase::new(),
            offset: Cell::new(Vector::new(0.0, 5.0, 25.0)),
            view_yaw: Cell::new(0.0),
            yaw: Cell::new(0.0),
            view_pitch: Cell::new(0.0),
            pitch: Cell::new(0.0),
            yaw_key: Cell::new(0.0),
            pitch_key: Cell::new(0.0),
            key_speed: 0.75,
            yaw_rotate_speed: Cell::new(2.0),
            pitch_rotate_speed: Cell::new(1.5),
            acceleration_speed: Cell::new(5.0),
            button_held_seconds: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::warning(&format!("turret camera file not found '{file}'"));
        }
        while ini.read_header() {
            if ini.is_header("Turret") {
                Log::warning(&format!("[Turret] is obsolete in file {file}"));
            } else if ini.is_header("TurretCamera") {
                while ini.read_value() {
                    if ini.is_value("tether") {
                        self.offset.set(Vector::new(
                            ini.get_float(0),
                            ini.get_float(1),
                            ini.get_float(2),
                        ));
                    } else if ini.is_value("yaw_rotate_speed") {
                        self.yaw_rotate_speed.set(ini.get_float(0));
                    } else if ini.is_value("pitch_rotate_speed") {
                        self.pitch_rotate_speed.set(ini.get_float(0));
                    } else if ini.is_value("accel_speed") {
                        self.acceleration_speed.set(ini.get_float(0));
                    }
                }
            }
        }
    }
    pub fn compute_view(&self, view: &mut Transform, delta_time: f32) {
        let Some(ship) = self.game_camera_base().target.get() else {
            return;
        };
        if HudCameraBase::target_ship(Some(&ship)).is_none() {
            return;
        }

        let frame = ship.get_orientation();
        let mut yaw_step = 0.0f32;
        let mut pitch_step = 0.0f32;
        if Mouse::left_down() || Hud::is_hidden() {
            self.button_held_seconds
                .set(self.button_held_seconds.get() + FrameTiming::get_delta() as f32);
            if self.button_held_seconds.get() >= 0.25 {
                let reach_x = DisplayManager::layout_width() as f32 * 0.5;
                let reach_y = DisplayManager::layout_height() as f32 * 0.5;
                yaw_step = (Mouse::position().x as f32
                    - DisplayManager::screen_width() as f32 * 0.5)
                    / reach_x
                    * self.yaw_rotate_speed.get()
                    * delta_time;
                pitch_step = (Mouse::position().y as f32
                    - DisplayManager::screen_height() as f32 * 0.5)
                    / reach_y
                    * self.pitch_rotate_speed.get()
                    * delta_time;
            }
        } else {
            self.button_held_seconds.set(0.0);
            if self.yaw_key.get() != 0.0 {
                yaw_step = self.yaw_rotate_speed.get() * self.yaw_key.get() * delta_time;
            }
            if self.pitch_key.get() != 0.0 {
                pitch_step = self.pitch_rotate_speed.get() * self.pitch_key.get() * delta_time;
            }
        }

        if yaw_step != 0.0 || pitch_step != 0.0 {
            let full_turn = 2.0 * MathConstants::PI;
            self.yaw.set(self.yaw.get() + yaw_step);
            if self.yaw.get() > full_turn {
                self.yaw.set(self.yaw.get() - full_turn);
                self.view_yaw.set(self.view_yaw.get() - full_turn);
            } else if self.yaw.get() < 0.0 {
                self.yaw.set(self.yaw.get() + full_turn);
                self.view_yaw.set(self.view_yaw.get() + full_turn);
            }

            self.pitch.set(self.pitch.get() + pitch_step);
            if self.pitch.get() > MathConstants::PI / 3.0 {
                self.pitch.set(MathConstants::PI / 3.0);
            } else if self.pitch.get() < -MathConstants::PI / 3.0 {
                self.pitch.set(-MathConstants::PI / 3.0);
            }
        }

        let rate = delta_time * self.acceleration_speed.get();
        if rate > 1.0 {
            self.view_yaw.set(self.yaw.get());
            self.view_pitch.set(self.pitch.get());
        } else {
            self.view_yaw
                .set(self.view_yaw.get() + (self.yaw.get() - self.view_yaw.get()) * rate);
            self.view_pitch
                .set(self.view_pitch.get() + (self.pitch.get() - self.view_pitch.get()) * rate);
        }

        let mut orientation = frame;
        orientation.y_rotate_right(-self.view_yaw.get());
        orientation.x_rotate_right(-self.view_pitch.get());
        self.shake(&mut orientation);
        let mut place = orientation * self.offset.get();
        place += ship.get_position();
        *view = Transform::new(orientation, place);
    }
}

impl EngineCamera for TurretCamera {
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

impl GameCamera for TurretCamera {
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
        crate::flight::hud_camera_delete(self)
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.view_yaw.set(0.0);
        self.view_pitch.set(0.0);
        self.yaw.set(0.0);
        self.pitch.set(0.0);
        hud_camera_set_target(self, object);
        let mut view = Transform::identity();
        self.compute_view(&mut view, 0.0);
        self.set_transform(view);
    }
    fn activate(&self, pane: ViewPane) -> bool {
        for command in [
            UserCommand::LookRotateCameraLeft,
            UserCommand::LookRotateCameraRight,
            UserCommand::LookRotateCameraUp,
            UserCommand::LookRotateCameraDown,
            UserCommand::LookRotateCameraReset,
        ] {
            EventIHandler::add(self, command);
        }
        hud_camera_activate(self, pane)
    }
    fn deactivate(&self) {
        crate::flight::hud_camera_deactivate(self)
    }
    fn update(&self, delta: f32) {
        let mut view = Transform::identity();
        self.compute_view(&mut view, delta);
        self.set_transform(view);
        hud_camera_update(self, delta);
    }
    fn render(&self) {
        crate::flight::hud_camera_render(self)
    }
    fn get_sound_view_mode(&self) -> SoundViewMode {
        crate::flight::hud_camera_get_sound_view_mode(self)
    }
}

impl HudCamera for TurretCamera {
    fn hud_camera_base(&self) -> &HudCameraBase {
        &self.base
    }
    fn hud_camera_rc(&self) -> Rc<dyn HudCamera> {
        self.rc()
    }
}

impl IRenderCamera for TurretCamera {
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

impl IFxCamera for TurretCamera {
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

impl EventIHandler for TurretCamera {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() {
            return false;
        }
        if hud_camera_handle(self, event) {
            return true;
        }

        let down = KeyMap::state().key_map_state_base().down.get();
        match event {
            UserCommand::LookRotateCameraLeft => {
                self.yaw_key.set(if down { -self.key_speed } else { 0.0 })
            }
            UserCommand::LookRotateCameraRight => {
                self.yaw_key.set(if down { self.key_speed } else { 0.0 })
            }
            UserCommand::LookRotateCameraUp => {
                self.pitch_key.set(if down { -self.key_speed } else { 0.0 })
            }
            UserCommand::LookRotateCameraDown => {
                self.pitch_key.set(if down { self.key_speed } else { 0.0 })
            }
            UserCommand::LookRotateCameraReset => {
                self.view_yaw.set(0.0);
                self.view_pitch.set(0.0);
                self.yaw.set(0.0);
                self.pitch.set(0.0);
            }
            _ => return false,
        }
        true
    }
}
