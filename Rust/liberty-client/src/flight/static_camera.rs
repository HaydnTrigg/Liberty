use crate::ClientMain;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::Letterbox;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::Space;
use crate::flight::game_camera_activate;
use crate::flight::game_camera_deactivate;
use crate::interface::UserCommand;
use crate::screens::Player;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::server::InvincibilityReason;
use std::rc::Rc;
use std::rc::Weak;

pub struct StaticCamera {
    pub this: Weak<Self>,
    pub base: GameCameraBase,
}

impl StaticCamera {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameCameraBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EngineCamera for StaticCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        &self.base.base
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

impl GameCamera for StaticCamera {
    fn game_camera_base(&self) -> &GameCameraBase {
        &self.base
    }
    fn game_camera_rc(&self) -> Rc<dyn GameCamera> {
        self.rc()
    }
    fn handle_key_event(&self, event: &[UserCommand]) -> bool {
        if event[0] == UserCommand::Cancel {
            Space::set_view("player");
        }
        false
    }
    fn activate(&self, pane: ViewPane) -> bool {
        let result = game_camera_activate(self, pane);
        Letterbox::set(1.0, 3.0);
        if let Some(player) = Space::get_player() {
            ClientMain::server().request_invincibility(
                player.get_id(),
                true,
                InvincibilityReason::CutScene,
                Player::client_id(),
            );
        }
        result
    }
    fn deactivate(&self) {
        game_camera_deactivate(self);
        if let Some(player) = Space::get_player() {
            ClientMain::server().request_invincibility(
                player.get_id(),
                false,
                InvincibilityReason::CutScene,
                Player::client_id(),
            );
        }
        Letterbox::set(0.0, 3.0);
    }
}

impl IRenderCamera for StaticCamera {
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

impl IFxCamera for StaticCamera {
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
