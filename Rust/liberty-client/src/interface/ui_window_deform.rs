use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::interface::EngineCharacter;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UIPage;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowManager;
use crate::interface::window3d_delete;
use crate::interface::window3d_draw;
use crate::interface::window3d_place;
use crate::interface::window3d_setup;
use crate::interface::window3d_update;
use glam::{Affine3, Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct UIWindowDeform {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub character: Rc<EngineCharacter>,
    pub camera: Rc<dyn EngineCamera>,
    pub box_width: Cell<f32>,
    pub box_height: Cell<f32>,
    pub distance: Cell<f32>,
    pub floor_height: Cell<f32>,
}

impl UIWindowDeform {
    pub fn new() -> Rc<Self> {
        let character = EngineCharacter::new();
        let camera = EngineCameraBase::new_rc() as Rc<dyn EngineCamera>;
        let window_camera = WindowManager::camera();
        let window_camera = window_camera.engine_camera_base();
        camera.set_viewport(window_camera.screen_pane.get());
        camera.set_clip(window_camera.near_clip.get(), window_camera.far_clip.get());
        camera.set_fov_x(window_camera.half_fov.get().x);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Window3DBase::new(),
            character,
            camera,
            box_width: Cell::new(0.0),
            box_height: Cell::new(0.0),
            distance: Cell::new(-5.0),
            floor_height: Cell::new(-1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release_character(&self) {
        if self.character.is_valid() {
            self.character.destroy();
        }
    }
    pub fn place_character(&self) {
        let character_transform = Affine3::from_mat3_translation(
            Mat3::from_rotation_y(180.0f32.to_radians()),
            Vec3::new(0.0, 0.0, self.distance.get()),
        );
        self.character.set_floor_height(self.floor_height.get());
        self.character.set_position(character_transform.translation);
        self.character.set_orientation(character_transform.matrix3);
    }
    pub fn set_costume(&self, name: Option<&str>) {
        self.release_character();

        let Some(costumes) = CostumeDescriptions::get() else {
            return;
        };

        let id = costumes.find_costume_id(name);
        if id == 0 {
            return;
        }

        let mut parts = Costume::new();
        costumes.get_costume_id(id as i32, &mut parts);
        if !self.character.create(&parts) {
            Log::notice(&format!(
                "Failed to create costume \"{}\".",
                name.unwrap_or("")
            ));
            return;
        }
        if self.character.is_valid() {
            self.place_character();
        }
    }
}

impl LinkTree<dyn Window3D> for UIWindowDeform {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIWindowDeform {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.release_character();
        self.character.delete();
        window3d_delete(self);
    }
    fn move_to(&self, position: Vec3) {
        let mut transform = self.window3d_base().transform.get();
        transform.translation = position;
        self.window3d_base().transform.set(transform);
        if self.character.is_valid() {
            self.place_character();
            self.character.advance(0.0);
        }
    }
    fn place(&self, placement: Affine3) {
        let width = self.box_width.get();
        let height = self.box_height.get();
        let mut placed = placement;
        placed.translation =
            placement.translation + placement.matrix3 * Vec3::new(width * 0.5, height * -0.5, 0.0);
        window3d_place(self, placed);

        let transform = self.window3d_base().transform.get();
        let top_left = transform.transform_point3(Vec3::new(width * -0.5, height * 0.5, 0.0));
        let bottom_right = transform.transform_point3(Vec3::new(width * 0.5, height * -0.5, 0.0));

        let mut screen_top_left = Vec3::default();
        let mut screen_bottom_right = Vec3::default();
        let camera = WindowManager::camera();
        camera.point_to_screen(
            &mut screen_top_left.x,
            &mut screen_top_left.y,
            &mut screen_top_left.z,
            top_left,
        );
        camera.point_to_screen(
            &mut screen_bottom_right.x,
            &mut screen_bottom_right.y,
            &mut screen_bottom_right.z,
            bottom_right,
        );

        let pane = ViewPane {
            left: FloatConversion::float_to_int(screen_top_left.x),
            top: FloatConversion::float_to_int(screen_top_left.y),
            right: FloatConversion::float_to_int(screen_bottom_right.x),
            bottom: FloatConversion::float_to_int(screen_bottom_right.y),
        };
        self.camera.set_pane(pane);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let size_parameters =
            setup.map(|setup| UIPage::size_parameters(setup.clone() as Rc<dyn Any>));

        window3d_setup(self, parent, setup);
        if let Some(size_parameters) = size_parameters {
            self.box_width
                .set(size_parameters.ui_page_size_parameters_base().width.get());
            self.box_height
                .set(size_parameters.ui_page_size_parameters_base().height.get());
        }
        true
    }
    fn update(&self) {
        window3d_update(self);

        if self.character.is_valid() {
            self.character.advance(FrameTiming::get_delta() as f32);
        }
    }
    fn draw(&self) {
        if self.character.is_valid() {
            let meshes = [0i32; 4];
            let camera = self.camera.clone() as Rc<dyn IRenderCamera>;
            OpenGl::set_camera(Some(&camera));
            OpenGl::set_viewport_to_camera(Some(&camera));
            OpenGl::enable(GlCapability::DepthTest);
            let pipeline = RenderHost::pipeline();
            pipeline.borrow_mut().states().cull_mode = CullMode::Clockwise;
            pipeline.borrow_mut().states().z_function = CompareFunction::LessEqual;
            let deformable = self.character.deformable.borrow().clone();
            if let Some(deformable) = &deformable {
                deformable.deform(&meshes, 0.0);
            }
            let deformable = self.character.deformable.borrow().clone();
            if let Some(deformable) = &deformable {
                deformable.render(&*camera, None);
            }
            OpenGl::disable(GlCapability::DepthTest);
            let window_camera = WindowManager::camera() as Rc<dyn IRenderCamera>;
            OpenGl::set_camera(Some(&window_camera));
            OpenGl::set_viewport_to_camera(Some(&window_camera));
        }
        window3d_draw(self);
    }
}
