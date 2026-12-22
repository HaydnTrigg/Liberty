use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::SoundViewMode;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::HudCamera;
use crate::flight::HudCameraBase;
use crate::flight::hud_camera_activate;
use crate::flight::hud_camera_update;
use crate::interface::EventIHandler;
use crate::interface::UserCommand;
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

pub struct RearViewCamera {
    pub this: Weak<Self>,
    pub base: HudCameraBase,
    pub offset: Cell<Vector>,
}

impl RearViewCamera {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudCameraBase::new(),
            offset: Cell::new(Vector::new(0.0, 5.0, 20.0)),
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
            Log::warning(&format!("rearview camera file not found '{file}'"));
        }
        while ini.read_header() {
            if ini.is_header("RearView") {
                Log::warning(&format!("[RearView] is obsolete in file {file}"));
            } else if ini.is_header("RearViewCamera") {
                while ini.read_value() {
                    if ini.is_value("view_position") {
                        self.offset.set(Vector::new(
                            ini.get_float(0),
                            ini.get_float(1),
                            ini.get_float(2),
                        ));
                    }
                }
            }
        }
    }
}

impl EngineCamera for RearViewCamera {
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

impl GameCamera for RearViewCamera {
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
        crate::flight::hud_camera_set_target(self, object)
    }
    fn activate(&self, pane: ViewPane) -> bool {
        hud_camera_activate(self, pane)
    }
    fn deactivate(&self) {
        crate::flight::hud_camera_deactivate(self)
    }
    fn update(&self, delta: f32) {
        if HudCameraBase::target_ship(self.game_camera_base().target.get().as_ref()).is_some() {
            let mut orientation = self.required_target().get_orientation();
            orientation.y_rotate_right(MathConstants::PI);
            self.shake(&mut orientation);
            let mut place = orientation * self.offset.get();
            place += self.required_target().get_position();
            self.set_transform(Transform::new(orientation, place));
        }
        hud_camera_update(self, delta);
    }
    fn render(&self) {
        crate::flight::hud_camera_render(self)
    }
    fn get_sound_view_mode(&self) -> SoundViewMode {
        crate::flight::hud_camera_get_sound_view_mode(self)
    }
}

impl HudCamera for RearViewCamera {
    fn hud_camera_base(&self) -> &HudCameraBase {
        &self.base
    }
    fn hud_camera_rc(&self) -> Rc<dyn HudCamera> {
        self.rc()
    }
}

impl IRenderCamera for RearViewCamera {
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

impl IFxCamera for RearViewCamera {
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

impl EventIHandler for RearViewCamera {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        crate::flight::hud_camera_handle(self, event)
    }
}
