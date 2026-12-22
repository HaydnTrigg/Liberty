use crate::ClientMain;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::Letterbox;
use crate::flight::CameraTransformControl;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::GameObjectGeoTransformControl;
use crate::flight::Space;
use crate::flight::game_camera_activate;
use crate::flight::game_camera_deactivate;
use crate::flight::game_camera_delete;
use crate::screens::Player;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_game::common::BaseWatcher;
use liberty_game::common::SpaceObject;
use liberty_game::server::InvincibilityReason;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornPlayer;
use liberty_thorn::ThornState;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScriptCamera {
    pub this: Weak<Self>,
    pub base: GameCameraBase,
    pub script_player: RefCell<Option<Rc<ThornPlayer>>>,
    pub camera_control: Rc<CameraTransformControl>,
    pub object_control: Rc<GameObjectGeoTransformControl>,
    pub camera_entity: RefCell<Option<Rc<dyn ThornEntity>>>,
    pub object_entity: RefCell<Option<Rc<dyn ThornEntity>>>,
    pub script_file: RefCell<String>,
    pub frame: Cell<Transform>,
}

impl ScriptCamera {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameCameraBase::new(),
            script_player: RefCell::new(None),
            camera_control: CameraTransformControl::new(),
            object_control: GameObjectGeoTransformControl::new(),
            camera_entity: RefCell::new(None),
            object_entity: RefCell::new(None),
            script_file: RefCell::new(String::new()),
            frame: Cell::new(Transform::identity()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release_script(&self) {
        if self.script_player.borrow().is_none() {
            return;
        }

        let camera_entity = self.camera_entity.borrow_mut().take();
        if let Some(camera_entity) = camera_entity {
            camera_entity.release();
        }
        let object_entity = self.object_entity.borrow_mut().take();
        if let Some(object_entity) = object_entity {
            object_entity.release();
        }
        *self.script_player.borrow_mut() = None;
        self.script_file.borrow_mut().clear();
        self.object_control.object.clear();
    }
    pub fn set_script(
        &self,
        script_file: Option<&str>,
        object: Option<&Rc<dyn SpaceObject>>,
        script_frame: Option<Transform>,
    ) {
        self.release_script();
        self.object_control.object.copy_from(object);
        *self.script_file.borrow_mut() = script_file.unwrap_or("").to_string();
        if let Some(given) = script_frame {
            self.frame.set(given);
        }
    }
}

impl EngineCamera for ScriptCamera {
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

impl GameCamera for ScriptCamera {
    fn game_camera_base(&self) -> &GameCameraBase {
        &self.base
    }
    fn game_camera_rc(&self) -> Rc<dyn GameCamera> {
        self.rc()
    }
    fn is_finished(&self) -> bool {
        self.script_player
            .borrow()
            .as_ref()
            .is_none_or(|script_player| script_player.state() == ThornState::Complete)
    }
    fn delete(&self) {
        self.object_control.delete();
        game_camera_delete(self);
    }
    fn activate(&self, pane: ViewPane) -> bool {
        let script_player = Rc::new(ThornPlayer::new());
        *self.script_player.borrow_mut() = Some(script_player.clone());

        self.object_control.frame.set(self.frame.get());
        let file = DataFolder::full_path(&self.script_file.borrow());
        if !script_player.load_script(&file) {
            Log::warning(&format!("ScriptCamera load failed: {file}"));
            return false;
        }

        for entity in script_player.entities() {
            if entity.base().entity_type.get() == ThornEntityType::Monitor {
                entity.bind(self.camera_control.clone());
                *self.camera_entity.borrow_mut() = Some(entity.clone());
            }
            if entity.base().user_string("main_object").is_some() {
                entity.bind(self.object_control.clone());
                *self.object_entity.borrow_mut() = Some(entity);
            }
        }
        script_player.start(0);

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
        self.release_script();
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
    fn update(&self, delta: f32) {
        let script_player = self.script_player.borrow().clone();
        let Some(script_player) = script_player else {
            return;
        };

        script_player.update(FloatConversion::double_to_int(f64::from(delta) * 1000.0));
        self.set_transform(
            self.frame.get()
                * Transform::new(
                    self.camera_control.orientation.get(),
                    self.camera_control.position.get(),
                ),
        );
    }
}

impl IRenderCamera for ScriptCamera {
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

impl IFxCamera for ScriptCamera {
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
