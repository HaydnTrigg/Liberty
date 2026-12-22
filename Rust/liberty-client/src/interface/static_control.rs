use crate::client_config::ClientConfig;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::GlCapability;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::common::Wireframe;
use crate::config_option::ConfigOption;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::IniWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::move_children;
use crate::interface::move_to_parent;
use crate::interface::request_text_tip;
use crate::interface::window3_d_turn_to;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::CompareFunction;
use liberty_platform::FloatConversion;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderOptions;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct StaticSpec<'a> {
    pub model: Option<&'a str>,
    pub position: Vector,
    pub hardpoint: Option<&'a str>,
    pub size: Vector,
    pub z_enable: bool,
    pub z_clear: bool,
    pub no_mesh_render: bool,
    pub no_wire_render: bool,
    pub no_coloring: bool,
    pub render_to_window: bool,
    pub force_radius: i32,
}

pub struct StaticControl {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub no_mesh_render: Cell<bool>,
    pub no_wire_render: Cell<bool>,
    pub no_coloring: Cell<bool>,
    pub custom_colors: Cell<bool>,
    pub render_to_window: Cell<bool>,
    pub z_clear: Cell<bool>,
    pub camera: Rc<dyn EngineCamera>,
    pub mesh_color: Cell<Rgba>,
    pub wire_color: Cell<Rgba>,
    pub force_radius: Cell<f32>,
}

impl StaticControl {
    pub const RENDER_TO_WINDOW_POSITION: Vector = Vector::new(0.0, 0.0, -87.0);
    pub const RENDER_TO_WINDOW_FOV_Y: f32 = 35.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            no_mesh_render: Cell::new(false),
            no_wire_render: Cell::new(false),
            no_coloring: Cell::new(false),
            custom_colors: Cell::new(false),
            render_to_window: Cell::new(false),
            z_clear: Cell::new(false),
            camera: EngineCameraBase::new_rc(),
            mesh_color: Cell::new(Rgba::new()),
            wire_color: Cell::new(Rgba::new()),
            force_radius: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn place_object(&self) {
        if let Some(instance) = self.base.object.instance() {
            instance.set_transform(Transform::from_translation(self.get_position()));
            instance.update_joints();
        }
    }
    fn find_hardpoint(&self, hardpoint: &str, parent: Option<&Rc<dyn Window3D>>) {
        *self.base.hardpoint.borrow_mut() = hardpoint.to_string();
        let mut transform = Transform::identity();
        if let Some(control) = parent.and_then(|parent| parent.as_control()) {
            self.base
                .hardpoint_found
                .set(control.get_hardpoint_transform(Some(hardpoint), &mut transform));
        }
        self.base.hardpoint_transform.set(transform);
    }
    pub fn initialize(&self, spec: StaticSpec<'_>) {
        let StaticSpec {
            model,
            position,
            hardpoint,
            size,
            z_enable,
            z_clear,
            no_mesh_render,
            no_wire_render,
            no_coloring,
            render_to_window,
            force_radius,
        } = spec;
        if let Some(model) = model {
            self.set_model(model.to_string(), None);
        }
        self.base.size.set(size.into());
        self.base.offset.set(position);
        self.place_object();

        if let Some(hardpoint) = hardpoint {
            self.find_hardpoint(hardpoint, self.window3_d_base().parent().as_ref());
        }

        self.base.z_enable.set(z_enable);
        self.z_clear.set(z_clear);
        self.no_mesh_render.set(no_mesh_render);
        self.no_wire_render.set(no_wire_render);
        self.no_coloring.set(no_coloring);
        self.render_to_window.set(render_to_window);
        self.force_radius.set(force_radius as f32);
    }
    pub fn set_render_flags(
        &self,
        no_mesh_render: bool,
        no_wire_render: bool,
        z_enable: bool,
        no_coloring: bool,
    ) {
        self.no_mesh_render.set(no_mesh_render);
        self.no_wire_render.set(no_wire_render);
        self.base.z_enable.set(z_enable);
        self.no_coloring.set(no_coloring);
    }
    pub fn set_instance(&self, instance: Option<Rc<EngineInstance>>) {
        self.base.object.release();
        *self.base.object.base.instance.borrow_mut() = instance;
        self.place_object();
    }
    pub fn set_colors(&self, mesh_color: Rgba, wire_color: Rgba) {
        self.custom_colors.set(true);
        self.mesh_color.set(mesh_color);
        self.wire_color.set(wire_color);
    }
}

impl LinkTree<dyn Window3D> for StaticControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for StaticControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        self.move_to_own(self.get_hardpoint_position() + position);
        if let Some(instance) = self.base.object.instance() {
            instance.set_position(self.get_position());
            instance.update_joints();
        }
        move_children(self);
    }
    fn turn_to(&self, orientation: Matrix3) {
        let model_orientation = orientation * self.get_hardpoint_orientation();
        window3_d_turn_to(self, model_orientation);
        if let Some(instance) = self.base.object.instance() {
            instance.set_orientation(model_orientation);
            instance.update_joints();
        }
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.setup_own(parent);

        if let Some(setup) = IniWindowSetup::from_setup(setup) {
            let mut ini = setup.reader();
            while ini.read_value() {
                if ini.is_value("mesh") {
                    self.set_model(ini.value(), None);
                } else if ini.is_value("mouse_size") {
                    self.base.size.set(ini.get_vector().into());
                } else if ini.is_value("offset") {
                    self.base.offset.set(ini.get_vector());
                    self.place_object();
                } else if ini.is_value("hardpoint") {
                    self.find_hardpoint(&ini.value(), parent);
                } else if ini.is_value("no_z_enable") {
                    self.base.z_enable.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("zclear") {
                    self.z_clear.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("no_mesh_render") {
                    self.no_mesh_render.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("no_wire_render") {
                    self.no_wire_render.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("no_coloring") {
                    self.no_coloring.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("render_to_window") {
                    self.render_to_window.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("force_radius") {
                    self.force_radius.set(ini.get_number(0) as f32);
                }
            }
        }

        move_to_parent(self);
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.key.get() != KeyMap::KEY_BUTTON0 {
            return false;
        }

        let message = if mouse_event.r#type.get() == WindowEventType::DoubleClicked {
            ControlNotification::StaticDoubleClicked
        } else {
            ControlNotification::StaticClicked
        };
        self.notify_parent(message, 0);
        true
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        self.draw_own();
        if !ClientConfig::is_option_on(ConfigOption::NeuroNet)
            || !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::DrawStaticControls)
        {
            return;
        }

        EngineLightBase::disable_all();
        let object = &self.base.object;
        let Some(instance) = object.instance() else {
            return;
        };

        let (mut color, mut wire) = if self.custom_colors.get() {
            (self.mesh_color.get(), self.wire_color.get())
        } else {
            (InterfaceColors::light_blue(), InterfaceColors::light_blue())
        };
        if !self.window3_d_base().active.get() {
            wire = InterfaceColors::gray();
        }
        if self.no_coloring.get() {
            color = Rgba {
                r: 255,
                g: 255,
                b: 255,
                a: 255,
            };
        }

        let (radius, _) = instance.get_bounding_sphere(true);
        let mut scale = 1.0;
        if self.force_radius.get() != 0.0 {
            scale = self.force_radius.get() / radius;
        }

        let camera = WindowManager::camera();
        let mut view: Rc<dyn IRenderCamera> = camera.clone();
        let mut viewport = [0; 4];
        let mut position = Vector::default();
        if self.render_to_window.get() {
            OpenGl::get_viewport(&mut viewport);
            position = object.get_position();

            let size: Vector = self.base.size.get().into();
            let mut screen = Vector::default();
            let mut pane = ViewPane::default();
            camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, position - size);
            pane.left = FloatConversion::float_to_int(screen.x);
            pane.bottom = FloatConversion::float_to_int(screen.y);
            camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, position + size);
            pane.right = FloatConversion::float_to_int(screen.x);
            pane.top = FloatConversion::float_to_int(screen.y);
            if pane.left < 0 || pane.top < 0 || pane.right < 0 || pane.bottom < 0 {
                pane = ViewPane::default();
            }
            pane.left += 2;
            pane.right -= 2;
            pane.top += 2;
            pane.bottom -= 2;
            let screen_width = DisplayManager::screen_width();
            let screen_height = DisplayManager::screen_height();
            if pane.top >= screen_height
                || pane.bottom >= screen_height
                || pane.left >= screen_width
                || pane.right >= screen_width
            {
                return;
            }
            if pane.left < 0 || pane.right < 0 || pane.top < 0 || pane.bottom < 0 {
                return;
            }

            object.set_position(Self::RENDER_TO_WINDOW_POSITION);
            instance.update_joints();
            self.camera.set_pane(pane);
            self.camera.set_clip(
                camera.engine_camera_base().near_clip.get(),
                camera.engine_camera_base().far_clip.get(),
            );
            self.camera.set_fov_y(Self::RENDER_TO_WINDOW_FOV_Y);
            view = self.camera.clone();
            OpenGl::set_viewport_to_camera(Some(&view));
            OpenGl::perspective_camera(Some(&view));
        }

        let z_enable = self.base.z_enable.get();
        if !self.no_mesh_render.get() {
            object.set_color(color);
            if !z_enable {
                OpenGl::disable(GlCapability::DepthTest);
                object.draw(&view, false, scale);
            } else if self.z_clear.get() {
                OpenGl::enable(GlCapability::DepthTest);
                let pipeline = RenderHost::pipeline();
                pipeline.borrow_mut().states().z_function = CompareFunction::Always;
                pipeline.borrow_mut().states().z_write_enable = true;
                let mut modifier = Transform::identity();
                modifier.orientation.scale(scale);
                RenderHost::renderer().render_instance(
                    view.as_ref(),
                    Some(&instance),
                    1.0,
                    RenderOptions {
                        local_scale: true,
                        ..Default::default()
                    },
                    Some(modifier),
                    None,
                );
            } else {
                OpenGl::enable(GlCapability::DepthTest);
                object.draw(&view, true, scale);
            }
        }
        OpenGl::disable(GlCapability::DepthTest);

        if !self.no_wire_render.get() {
            if z_enable {
                Wireframe::draw(Some(&view), Some(&instance), true, wire, false, scale);
            } else {
                Wireframe::draw_hidden_line(Some(&view), Some(&instance), true, wire, scale);
            }
        }

        if self.render_to_window.get() {
            OpenGl::set_camera(Some(&(camera as Rc<dyn IRenderCamera>)));
            OpenGl::set_viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
            object.set_position(position);
        }
        OpenGl::disable(GlCapability::DepthTest);
    }
}

impl WindowControl for StaticControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        let position = match self.base.object.instance() {
            Some(instance) => instance.transform().translation,
            None => self.get_position(),
        };
        request_text_tip(
            self.base.tool_tip.get(),
            UserCommand::None,
            position,
            self.base.size.get().into(),
        );
    }
}

impl IDataViewOwner for StaticControl {}
