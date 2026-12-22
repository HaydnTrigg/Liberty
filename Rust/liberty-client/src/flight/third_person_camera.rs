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
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::GameObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorManagerCameraView;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThirdPersonCamera {
    pub this: Weak<Self>,
    pub base: HudCameraBase,
    pub cockpit_position: Cell<Vector>,
    pub cockpit_orientation: Cell<Matrix3>,
    pub eye_position: Cell<Vector>,
    pub level_camera: Cell<bool>,
    pub offset: Cell<Vector>,
    pub extra_offset: Cell<Vector>,
    pub last_view_orientation: Cell<Matrix3>,
    pub view_direction: Cell<Vector>,
    pub angular_speed: Cell<f32>,
    pub target_orientation: Cell<Matrix3>,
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
    pub up_direction: Cell<Vector>,
    pub view_kept: Cell<bool>,
}

impl ThirdPersonCamera {
    pub const PITCH_YAW_GAIN: f32 = 0.8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudCameraBase::new(),
            cockpit_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cockpit_orientation: Cell::new(Matrix3::identity()),
            eye_position: Cell::new(Vector::default()),
            level_camera: Cell::new(true),
            offset: Cell::new(Vector::new(0.0, 7.0, 60.0)),
            extra_offset: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            last_view_orientation: Cell::new(Matrix3::identity()),
            view_direction: Cell::new(Vector::new(0.0, 0.0, -1.0)),
            angular_speed: Cell::new(0.0),
            target_orientation: Cell::new(Matrix3::default()),
            angular_acceleration: Cell::new(MathConstants::PI / 64.0),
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
            up_direction: Cell::new(Vector::new(0.0, 1.0, 0.0)),
            view_kept: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn upright(orientation: Matrix3, up_axis: Vector) -> Matrix3 {
        let z_axis = orientation.get_k();
        let mut x_axis;
        if f64::from(Vector::dot(up_axis, z_axis).abs()) < 0.999 {
            x_axis = Vector::cross(up_axis, z_axis);
            x_axis.normalize();
        } else {
            x_axis = orientation.get_i();
        }
        let y_axis = Vector::cross(z_axis, x_axis);
        let mut result = Matrix3::default();
        result.set_i(x_axis);
        result.set_j(y_axis);
        result.set_k(z_axis);
        result
    }
    pub fn facing(up_axis: Vector, direction: Vector, orientation: Matrix3) -> Matrix3 {
        if f64::from(Vector::dot(up_axis, direction).abs()) >= 0.9999 {
            return orientation;
        }
        let mut side = Vector::cross(direction, up_axis);
        side.normalize();
        let mut top = Vector::cross(side, direction);
        top.normalize();
        let mut result = Matrix3::default();
        result.set_i(side);
        result.set_j(top);
        result.set_k(-direction);
        result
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
    pub fn compute_view(&self, view: &mut Transform, delta_time: f32, reset: bool) -> bool {
        if HudCameraBase::target_ship(self.game_camera_base().target.get().as_ref()).is_none() {
            return false;
        }

        let target = self.required_target();
        let ship = target.require_client_game_object();
        let orientation = ship.get_orientation();
        let mut view_orientation = orientation;
        let mut position = ship.get_position();
        let speed = ship.get_velocity().magnitude();
        let behavior = BehaviorManager::get_or_create(Some(&target));
        if reset {
            self.last_speed.set(speed);
            self.lagged_speed.set(speed);
            self.lag_distance.set(0.0);
            self.view_direction.set(Vector::new(0.0, 0.0, -1.0));
            self.last_view_orientation.set(ship.get_orientation());
            self.up_direction
                .set(self.last_view_orientation.get().get_j());
            if let Some(behavior) = &behavior {
                behavior
                    .camera_mode
                    .set(BehaviorManagerCameraView::ThirdPerson);
                behavior.submit_camera_up(self.last_view_orientation.get().get_j());
            }
        }

        let mut distance = speed * self.distance_per_speed;
        let acceleration = if delta_time > 0.00001 {
            (speed - self.last_speed.get()) / delta_time
        } else {
            0.0
        };
        self.lag_distance
            .set(self.lag_distance.get() + (speed - self.lagged_speed.get()) * delta_time);
        if self.lag_distance.get() < 0.0 {
            self.lag_distance.set(0.0);
        }
        let lag_distance = self.lag_distance.get();
        let catch_up = (lag_distance * lag_distance * 0.02 + 1.0) * self.catch_up_rate;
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
        distance += lag_distance;
        let mut eye_offset = self.cockpit_position.get();
        eye_offset += self.offset.get() + self.extra_offset.get() + Vector::new(0.0, 0.0, distance);

        if let Some(behavior) = behavior
            .filter(|behavior| self.level_camera.get() && behavior.get_camera_level_status())
        {
            if behavior.get_user_turning_input_state() {
                behavior.submit_camera_up(self.last_view_orientation.get().get_j());
                let from = Quaternion::from_matrix(Self::upright(
                    view_orientation,
                    self.up_direction.get(),
                ));
                let toward = Quaternion::from_matrix(Self::upright(
                    view_orientation,
                    self.last_view_orientation.get().get_j(),
                ));
                let turned = Matrix3::from_quaternion(Quaternion::slerp(
                    from,
                    toward,
                    delta_time * self.level_rate,
                ));
                view_orientation = turned;
                self.up_direction.set(turned.get_j());
            } else {
                let mut ship_up = behavior.get_ship_up_direction();
                let client_ship = ship.require_client::<ClientShip>();
                if HudCameraBase::in_jump_tunnel(&client_ship)
                    && (ship_up.x != 0.0 || ship_up.y != 1.0 || ship_up.z != 0.0)
                {
                    ship_up = Vector::new(0.0, 1.0, 0.0);
                    behavior.set_ship_up_direction(Vector::new(0.0, 1.0, 0.0));
                }
                let mut level = Self::upright(view_orientation, ship_up);
                let mut tilt = Vector::dot(ship_up, self.up_direction.get());
                let agreement = Vector::dot(level.get_j(), orientation.get_j());
                if tilt > -0.99 {
                    if tilt.abs() < 0.9999 {
                        let toward = Quaternion::from_matrix(level);
                        let from = Quaternion::from_matrix(Self::upright(
                            view_orientation,
                            self.up_direction.get(),
                        ));
                        if tilt < 0.0 {
                            tilt = 0.0;
                        }
                        level = Matrix3::from_quaternion(Quaternion::slerp(
                            from,
                            toward,
                            (tilt + 1.0) * self.level_rate * delta_time * 0.5,
                        ));
                        ship_up = level.get_j();
                    }
                    self.up_direction.set(ship_up);
                    view_orientation = level;
                    behavior.submit_camera_up(level.get_j());
                } else if f64::from(agreement) > 0.995 {
                    self.up_direction.set(ship_up);
                }
            }
        }

        if reset {
            self.last_view_orientation.set(view_orientation);
            position += view_orientation * eye_offset;
        } else {
            let previous = Quaternion::from_matrix(view_orientation);
            let mut axis = Vector::default();
            ship.get_axis_throttle(&mut axis);
            axis = Matrix3::transpose_multiply(view_orientation, axis);
            let mut turn = Matrix3::identity();
            if axis.x > 0.0 {
                turn.x_rotate_right(-(axis.x * self.vertical_turn_up_angle.get()));
                turn.y_rotate_right(-(axis.y * self.horizontal_turn_angle.get()));
            } else {
                turn.x_rotate_right(-(axis.x * self.vertical_turn_down_angle.get()));
                turn.y_rotate_right(
                    (f64::from(-(axis.y * self.horizontal_turn_angle.get()))
                        * (f64::from(axis.x.abs() * Self::PITCH_YAW_GAIN) + 1.0))
                        as f32,
                );
            }
            view_orientation = view_orientation * turn;

            let aim = Self::facing(
                view_orientation.get_j(),
                orientation * self.view_direction.get(),
                view_orientation,
            );
            let aimed = Quaternion::from_matrix(aim);
            let turned = Quaternion::from_matrix(view_orientation);
            let mut cosine = Vector::dot(aim.get_k(), view_orientation.get_k());
            cosine = cosine.clamp(0.0, 1.0);
            let angle = cosine.acos();
            let mut spin = (1.0 / delta_time) * angle;
            if spin - self.angular_speed.get() > self.angular_acceleration.get() {
                spin = self.angular_acceleration.get() + self.angular_speed.get();
            }
            let mut slerp_amount = 1.0f32;
            if f64::from(angle) > 0.0001 {
                slerp_amount = (delta_time / angle) * spin;
            }
            if slerp_amount > self.angular_slerp_multiplier.get() {
                slerp_amount = self.angular_slerp_multiplier.get();
                spin = (1.0 / delta_time) * slerp_amount * angle;
            }
            self.angular_speed.set(spin);
            view_orientation =
                Matrix3::from_quaternion(Quaternion::slerp(aimed, turned, slerp_amount));
            position += view_orientation * eye_offset;
            self.view_direction.set(-Matrix3::transpose_multiply(
                orientation,
                view_orientation.get_k(),
            ));
            self.last_view_orientation.set(view_orientation);
            let now = Quaternion::from_matrix(view_orientation);
            view_orientation = Matrix3::from_quaternion(Quaternion::slerp(
                now,
                previous,
                self.turn_look_ahead_slerp_amount.get(),
            ));
        }

        self.eye_position.set(position);
        self.last_speed.set(speed);
        self.shake(&mut view_orientation);
        view.orientation = view_orientation;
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
    fn get_velocity(&self) -> Vector {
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
        self.extra_offset.set(Vector::new(0.0, 0.0, 0.0));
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
                    self.offset.set(Vector::new(
                        0.0,
                        client_archetype.camera_offset_up.get(),
                        client_archetype.camera_offset_back.get(),
                    ));
                }
            }

            self.target_orientation.set(ship.get_orientation());
            self.up_direction.set(self.target_orientation.get().get_j());
            self.set_transform(ship.get_transform());
            let mut cockpit_position = self.cockpit_position.get();
            let mut cockpit_orientation = self.cockpit_orientation.get();
            HudCameraBase::find_cockpit(&ship, &mut cockpit_position, &mut cockpit_orientation);
            self.cockpit_position.set(cockpit_position);
            self.cockpit_orientation.set(cockpit_orientation);

            let mut view = Transform::identity();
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
            let mut view = Transform::identity();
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

impl IFxCamera for ThirdPersonCamera {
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
