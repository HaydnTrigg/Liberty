use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientShip;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::SoundViewMode;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::HudCamera;
use crate::flight::HudCameraBase;
use crate::flight::hud_camera_activate;
use crate::flight::hud_camera_handle;
use crate::flight::hud_camera_set_target;
use crate::flight::hud_camera_update;
use crate::interface::EventIHandler;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use glam::{Affine3, Mat3, Quat, Vec2, Vec3};
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::mat3_from_quat;
use liberty_files::ini::IniReader;
use liberty_game::common::GameObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorManagerCameraView;
use liberty_platform::Log;
use std::cell::Cell;
use std::f32::consts::PI;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThirdPersonCamera {
    pub this: Weak<Self>,
    pub base: HudCameraBase,
    pub cockpit_position: Cell<Vec3>,
    pub cockpit_orientation: Cell<Mat3>,
    pub eye_position: Cell<Vec3>,
    pub level_camera: Cell<bool>,
    pub offset: Cell<Vec3>,
    pub extra_offset: Cell<Vec3>,
    pub last_view_orientation: Cell<Mat3>,
    pub view_direction: Cell<Vec3>,
    pub angular_speed: Cell<f32>,
    pub target_orientation: Cell<Mat3>,
    pub angular_acceleration: Cell<f32>,
    pub angular_slerp_multiplier: Cell<f32>,
    pub horizontal_turn_angle: Cell<f32>,
    pub vertical_turn_up_angle: Cell<f32>,
    pub vertical_turn_down_angle: Cell<f32>,
    pub turn_look_ahead_slerp_amount: Cell<f32>,
    pub last_speed: Cell<f32>,
    pub distance_per_speed: f32,
    pub catch_up_rate: f32,
    pub lagged_speed: Cell<f32>,
    pub lag_distance: Cell<f32>,
    pub level_rate: f32,
    pub up_direction: Cell<Vec3>,
    pub view_kept: Cell<bool>,
}

impl ThirdPersonCamera {
    pub const PITCH_YAW_GAIN: f32 = 0.8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudCameraBase::new(),
            cockpit_position: Cell::new(Vec3::new(0.0, 0.0, 0.0)),
            cockpit_orientation: Cell::new(Mat3::IDENTITY),
            eye_position: Cell::new(Vec3::default()),
            level_camera: Cell::new(true),
            offset: Cell::new(Vec3::new(0.0, 7.0, 60.0)),
            extra_offset: Cell::new(Vec3::new(0.0, 0.0, 0.0)),
            last_view_orientation: Cell::new(Mat3::IDENTITY),
            view_direction: Cell::new(Vec3::new(0.0, 0.0, -1.0)),
            angular_speed: Cell::new(0.0),
            target_orientation: Cell::new(Mat3::default()),
            angular_acceleration: Cell::new(PI / 64.0),
            angular_slerp_multiplier: Cell::new(2.0),
            horizontal_turn_angle: Cell::new(0.2),
            vertical_turn_up_angle: Cell::new(0.1),
            vertical_turn_down_angle: Cell::new(0.2),
            turn_look_ahead_slerp_amount: Cell::new(0.5),
            last_speed: Cell::new(0.0),
            distance_per_speed: 0.05,
            catch_up_rate: 40.0,
            lagged_speed: Cell::new(0.0),
            lag_distance: Cell::new(0.0),
            level_rate: 2.0,
            up_direction: Cell::new(Vec3::new(0.0, 1.0, 0.0)),
            view_kept: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn upright(orientation: Mat3, up_axis: Vec3) -> Mat3 {
        let z_axis = orientation.z_axis;
        let mut x_axis;
        if f64::from(Vec3::dot(up_axis, z_axis).abs()) < 0.999 {
            x_axis = Vec3::cross(up_axis, z_axis);
            x_axis = x_axis.normalize();
        } else {
            x_axis = orientation.x_axis;
        }
        let y_axis = Vec3::cross(z_axis, x_axis);

        Mat3::from_cols(x_axis, y_axis, z_axis)
    }
    pub fn facing(up_axis: Vec3, direction: Vec3, orientation: Mat3) -> Mat3 {
        if f64::from(Vec3::dot(up_axis, direction).abs()) >= 0.9999 {
            return orientation;
        }
        let mut side = Vec3::cross(direction, up_axis);
        side = side.normalize();
        let mut top = Vec3::cross(side, direction);
        top = top.normalize();

        Mat3::from_cols(side, top, -direction)
    }
    pub fn load(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::warning(&format!("third person cockpit file not found '{file}'"));
        }
        while ini.read_header() {
            if ini.is_header("ThirdPerson") {
                Log::warning(&format!("[ThirdPerson] is obsolete in file {file}"));
            }
        }

        HudCameraBase::check_aspect(&self.engine_camera_rc());
    }
    pub fn compute_view(&self, view: &mut Affine3, delta_time: f32, reset: bool) -> bool {
        if HudCameraBase::target_ship(self.game_camera_base().target.get().as_ref()).is_none() {
            return false;
        }

        let target = self.required_target();
        let ship = target.require_client_game_object();
        let orientation = ship.get_orientation();
        let mut view_orientation = orientation;
        let mut position = ship.get_position();
        let speed = ship.get_velocity().length();
        let behavior = BehaviorManager::get_or_create(Some(&target));
        if reset {
            self.last_speed.set(speed);
            self.lagged_speed.set(speed);
            self.lag_distance.set(0.0);
            self.view_direction.set(Vec3::new(0.0, 0.0, -1.0));
            self.last_view_orientation.set(ship.get_orientation());
            self.up_direction
                .set(self.last_view_orientation.get().y_axis);
            if let Some(behavior) = &behavior {
                behavior
                    .camera_mode
                    .set(BehaviorManagerCameraView::ThirdPerson);
                behavior.submit_camera_up(self.last_view_orientation.get().y_axis);
            }
        }

        let camera_speed = HudCameraBase::camera_speed().scale();
        let response_time = delta_time * camera_speed;
        let mut distance = speed * self.distance_per_speed;
        let acceleration = if delta_time > 0.00001 {
            (speed - self.last_speed.get()) / delta_time
        } else {
            0.0
        };
        let lag_distance = self.lag_distance.get();
        let catch_up =
            (lag_distance * lag_distance * 0.02 + 1.0) * self.catch_up_rate * camera_speed;
        if f64::from(lag_distance) > 0.01 || acceleration > catch_up {
            self.lagged_speed
                .set(self.lagged_speed.get() + catch_up * delta_time);
            let mut max_lagged_speed = lag_distance * 0.04;
            max_lagged_speed = max_lagged_speed * max_lagged_speed * speed + speed;
            if self.lagged_speed.get() > max_lagged_speed {
                self.lagged_speed.set(max_lagged_speed);
            }
        } else {
            self.lagged_speed.set(speed);
        }
        self.lag_distance
            .set((lag_distance + (speed - self.lagged_speed.get()) * delta_time).max(0.0));
        distance += self.lag_distance.get();
        let mut eye_offset = self.cockpit_position.get();
        eye_offset += self.offset.get() + self.extra_offset.get() + Vec3::new(0.0, 0.0, distance);

        if let Some(behavior) = behavior
            .filter(|behavior| self.level_camera.get() && behavior.get_camera_level_status())
        {
            if behavior.get_user_turning_input_state() {
                behavior.submit_camera_up(self.last_view_orientation.get().y_axis);
                let from =
                    Quat::from_mat3(&Self::upright(view_orientation, self.up_direction.get()));
                let toward = Quat::from_mat3(&Self::upright(
                    view_orientation,
                    self.last_view_orientation.get().y_axis,
                ));
                let share = HudCameraBase::frame_share(
                    self.level_rate / HudCameraBase::REFERENCE_FRAME_RATE,
                    response_time,
                );
                let turned = mat3_from_quat(Quat::slerp(from, toward, share));
                view_orientation = turned;
                self.up_direction.set(turned.y_axis);
            } else {
                let mut ship_up = behavior.get_ship_up_direction();
                let client_ship = ship.require_client::<ClientShip>();
                if HudCameraBase::in_jump_tunnel(&client_ship)
                    && (ship_up.x != 0.0 || ship_up.y != 1.0 || ship_up.z != 0.0)
                {
                    ship_up = Vec3::new(0.0, 1.0, 0.0);
                    behavior.set_ship_up_direction(Vec3::new(0.0, 1.0, 0.0));
                }
                let mut level = Self::upright(view_orientation, ship_up);
                let mut tilt = Vec3::dot(ship_up, self.up_direction.get());
                let agreement = Vec3::dot(level.y_axis, orientation.y_axis);
                if tilt > -0.99 {
                    if tilt.abs() < 0.9999 {
                        let toward = Quat::from_mat3(&level);
                        let from = Quat::from_mat3(&Self::upright(
                            view_orientation,
                            self.up_direction.get(),
                        ));
                        if tilt < 0.0 {
                            tilt = 0.0;
                        }
                        let share = HudCameraBase::frame_share(
                            (tilt + 1.0) * self.level_rate * 0.5
                                / HudCameraBase::REFERENCE_FRAME_RATE,
                            response_time,
                        );
                        level = mat3_from_quat(Quat::slerp(from, toward, share));
                        ship_up = level.y_axis;
                    }
                    self.up_direction.set(ship_up);
                    view_orientation = level;
                    behavior.submit_camera_up(level.y_axis);
                } else if f64::from(agreement) > 0.995 {
                    self.up_direction.set(ship_up);
                }
            }
        }

        if reset {
            self.last_view_orientation.set(view_orientation);
            position += view_orientation * eye_offset;
        } else {
            let previous = Quat::from_mat3(&view_orientation);
            let mut axis = Vec3::default();
            ship.get_axis_throttle(&mut axis);
            axis = view_orientation.transpose() * axis;
            let mut turn = Mat3::IDENTITY;
            if axis.x > 0.0 {
                turn *= Mat3::from_rotation_x(-(axis.x * self.vertical_turn_up_angle.get()));
                turn *= Mat3::from_rotation_y(-(axis.y * self.horizontal_turn_angle.get()));
            } else {
                turn *= Mat3::from_rotation_x(-(axis.x * self.vertical_turn_down_angle.get()));
                turn *= Mat3::from_rotation_y(
                    (f64::from(-(axis.y * self.horizontal_turn_angle.get()))
                        * (f64::from(axis.x.abs() * Self::PITCH_YAW_GAIN) + 1.0))
                        as f32,
                );
            }
            view_orientation *= turn;

            let aim = Self::facing(
                view_orientation.y_axis,
                orientation * self.view_direction.get(),
                view_orientation,
            );
            let aimed = Quat::from_mat3(&aim);
            let turned = Quat::from_mat3(&view_orientation);
            let mut cosine = Vec3::dot(aim.z_axis, view_orientation.z_axis);
            cosine = cosine.clamp(0.0, 1.0);
            let angle = cosine.acos();
            let mut spin = (1.0 / delta_time) * angle;
            let acceleration = self.angular_acceleration.get()
                * response_time
                * HudCameraBase::REFERENCE_FRAME_RATE;
            if spin - self.angular_speed.get() > acceleration {
                spin = acceleration + self.angular_speed.get();
            }
            let mut slerp_amount = 1.0f32;
            if f64::from(angle) > 0.0001 {
                slerp_amount = (delta_time / angle) * spin;
            }
            let most =
                HudCameraBase::frame_share(self.angular_slerp_multiplier.get(), response_time);
            if slerp_amount > most {
                slerp_amount = most;
                spin = (1.0 / delta_time) * slerp_amount * angle;
            }
            self.angular_speed.set(spin);
            view_orientation = mat3_from_quat(Quat::slerp(aimed, turned, slerp_amount));
            position += view_orientation * eye_offset;
            self.view_direction
                .set(-(orientation.transpose() * view_orientation.z_axis));
            self.last_view_orientation.set(view_orientation);
            let now = Quat::from_mat3(&view_orientation);
            view_orientation = mat3_from_quat(Quat::slerp(
                now,
                previous,
                self.turn_look_ahead_slerp_amount.get(),
            ));
        }

        self.eye_position.set(position);
        self.last_speed.set(speed);
        self.shake(&mut view_orientation, delta_time);
        view.matrix3 = view_orientation;
        view.translation = self.eye_position.get();
        true
    }
}

impl EngineCamera for ThirdPersonCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        &self.base.base.base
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

impl GameCamera for ThirdPersonCamera {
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
        hud_camera_set_target(self, object);
        self.extra_offset.set(Vec3::new(0.0, 0.0, 0.0));
        if let Some(ship) = self.game_camera_base().target.get() {
            if let Some(common_ship) = HudCameraBase::target_ship(Some(&ship)) {
                let client_object = common_ship
                    .get_archetype()
                    .archetype_root_base()
                    .client_object
                    .borrow()
                    .clone();
                if let Some(client_object) = client_object {
                    let client_archetype =
                        ArchetypeClient::cast_object::<ArchetypeClientShip>(&client_object)
                            .expect("Specified cast is not valid.");
                    self.angular_slerp_multiplier
                        .set(client_archetype.camera_angular_slerp_multiplier.get());
                    self.angular_acceleration
                        .set(client_archetype.camera_angular_acceleration.get());
                    self.horizontal_turn_angle
                        .set(client_archetype.camera_horizontal_turn_angle.get());
                    self.vertical_turn_up_angle
                        .set(client_archetype.camera_vertical_turn_up_angle.get());
                    self.vertical_turn_down_angle
                        .set(client_archetype.camera_vertical_turn_down_angle.get());
                    self.turn_look_ahead_slerp_amount
                        .set(client_archetype.camera_turn_look_ahead_slerp_amount.get());
                    self.offset.set(Vec3::new(
                        0.0,
                        client_archetype.camera_offset_up.get(),
                        client_archetype.camera_offset_back.get(),
                    ));
                }
            }

            self.target_orientation.set(ship.get_orientation());
            self.up_direction.set(self.target_orientation.get().y_axis);
            self.set_transform(ship.get_transform());
            let mut cockpit_position = self.cockpit_position.get();
            let mut cockpit_orientation = self.cockpit_orientation.get();
            HudCameraBase::find_cockpit(&ship, &mut cockpit_position, &mut cockpit_orientation);
            self.cockpit_position.set(cockpit_position);
            self.cockpit_orientation.set(cockpit_orientation);

            let mut view = Affine3::IDENTITY;
            self.compute_view(&mut view, 0.0, true);
            self.eye_position.set(view.translation);
            self.set_transform(view);
        } else {
            Log::error("no object linked to third person camera");
        }
        self.view_kept.set(true);
    }
    fn activate(&self, pane: ViewPane) -> bool {
        EventIHandler::add(self, UserCommand::ToggleLevelCamera);
        hud_camera_activate(self, pane)
    }
    fn deactivate(&self) {
        crate::flight::hud_camera_deactivate(self)
    }
    fn update(&self, delta: f32) {
        if !self.view_kept.get() {
            let mut view = Affine3::IDENTITY;
            if self.compute_view(&mut view, delta, false) {
                self.set_transform(view);
            } else {
                Log::warning(
                    "third person camera unable to calculate viewer transform, missing linked ship",
                );
            }
        }
        hud_camera_update(self, delta);
        self.view_kept.set(false);
    }
    fn render(&self) {
        crate::flight::hud_camera_render(self)
    }
    fn get_sound_view_mode(&self) -> SoundViewMode {
        crate::flight::hud_camera_get_sound_view_mode(self)
    }
}

impl HudCamera for ThirdPersonCamera {
    fn hud_camera_base(&self) -> &HudCameraBase {
        &self.base
    }
    fn hud_camera_rc(&self) -> Rc<dyn HudCamera> {
        self.rc()
    }
}

impl IRenderCamera for ThirdPersonCamera {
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

impl IFxCamera for ThirdPersonCamera {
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

impl EventIHandler for ThirdPersonCamera {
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

        if event != UserCommand::ToggleLevelCamera {
            return false;
        }
        self.level_camera.set(!self.level_camera.get());
        if let Some(behavior) =
            BehaviorManager::get_or_create(self.game_camera_base().target.get().as_ref())
        {
            behavior.update_level_camera(self.level_camera.get());
        }
        true
    }
}
