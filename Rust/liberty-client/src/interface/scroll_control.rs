use crate::client_config::ClientConfig;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::Mouse;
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
use crate::interface::MouseRay;
use crate::interface::Object3D;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::move_to_parent;
use crate::interface::parent_control;
use crate::interface::parent_hardpoint;
use crate::interface::window_control_delete;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_turn_to;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ScrollPartSpec<'a> {
    pub mesh: Option<&'a str>,
    pub offset: Vector,
    pub hardpoint: Option<&'a str>,
    pub mouse: Vector,
    pub no_mesh_render: bool,
}

#[derive(Clone, Copy)]
pub struct ScrollThumbSpec<'a> {
    pub mesh: Option<&'a str>,
    pub first_offset: Vector,
    pub last_offset: Vector,
    pub first_hardpoint: Option<&'a str>,
    pub last_hardpoint: Option<&'a str>,
    pub mouse: Vector,
    pub no_mesh_render: bool,
}

#[derive(Clone, Copy)]
pub struct ScrollControlSpec<'a> {
    pub back: ScrollPartSpec<'a>,
    pub next_button: ScrollPartSpec<'a>,
    pub previous_button: ScrollPartSpec<'a>,
    pub thumb: ScrollThumbSpec<'a>,
    pub min_range: i32,
    pub max_range: i32,
    pub page_size: i32,
    pub slider_behavior: bool,
}

pub struct ScrollControl {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub back_mesh: Rc<Object3D>,
    pub back_offset: Cell<Vector>,
    pub back_transform: Cell<Transform>,
    pub back_mouse: Cell<WindowSize>,
    pub back_no_mesh_render: Cell<bool>,
    pub back_hardpoint: Cell<Transform>,
    pub next_button_mesh: Rc<Object3D>,
    pub next_button_offset: Cell<Vector>,
    pub next_button_transform: Cell<Transform>,
    pub next_button_mouse: Cell<WindowSize>,
    pub next_button_no_mesh_render: Cell<bool>,
    pub next_button_hardpoint: Cell<Transform>,
    pub previous_button_mesh: Rc<Object3D>,
    pub previous_button_offset: Cell<Vector>,
    pub previous_button_transform: Cell<Transform>,
    pub previous_button_mouse: Cell<WindowSize>,
    pub previous_button_no_mesh_render: Cell<bool>,
    pub previous_button_hardpoint: Cell<Transform>,
    pub thumb_mesh: Rc<Object3D>,
    pub thumb_first_transform: Cell<Transform>,
    pub thumb_last_transform: Cell<Transform>,
    pub thumb_first_offset: Cell<Vector>,
    pub thumb_last_offset: Cell<Vector>,
    pub thumb_transform: Cell<Transform>,
    pub thumb_mouse: Cell<WindowSize>,
    pub thumb_no_mesh_render: Cell<bool>,
    pub thumb_first_hardpoint: Cell<Transform>,
    pub thumb_last_hardpoint: Cell<Transform>,
    pub min_range: Cell<i32>,
    pub max_range: Cell<i32>,
    pub page_size: Cell<i32>,
    pub scroll_position: Cell<i32>,
    pub line_size: i32,
    pub slider_behavior: Cell<bool>,
    pub thumb_visible: Cell<bool>,
    pub repeat_time: Cell<f32>,
    pub dragging: Cell<bool>,
    pub paging: Cell<bool>,
    pub next_button_pressed: Cell<bool>,
    pub previous_button_pressed: Cell<bool>,
    pub thumb_hover: Cell<bool>,
    pub next_button_hover: Cell<bool>,
    pub previous_button_hover: Cell<bool>,
    pub page_back: Cell<bool>,
}

impl ScrollControl {
    pub const REPEAT_INTERVAL: f64 = 0.3;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            back_mesh: Object3D::new(),
            back_offset: Cell::new(Vector::default()),
            back_transform: Cell::new(Transform::identity()),
            back_mouse: Cell::new(WindowSize::new()),
            back_no_mesh_render: Cell::new(false),
            back_hardpoint: Cell::new(Transform::identity()),
            next_button_mesh: Object3D::new(),
            next_button_offset: Cell::new(Vector::default()),
            next_button_transform: Cell::new(Transform::identity()),
            next_button_mouse: Cell::new(WindowSize::new()),
            next_button_no_mesh_render: Cell::new(false),
            next_button_hardpoint: Cell::new(Transform::identity()),
            previous_button_mesh: Object3D::new(),
            previous_button_offset: Cell::new(Vector::default()),
            previous_button_transform: Cell::new(Transform::identity()),
            previous_button_mouse: Cell::new(WindowSize::new()),
            previous_button_no_mesh_render: Cell::new(false),
            previous_button_hardpoint: Cell::new(Transform::identity()),
            thumb_mesh: Object3D::new(),
            thumb_first_transform: Cell::new(Transform::identity()),
            thumb_last_transform: Cell::new(Transform::identity()),
            thumb_first_offset: Cell::new(Vector::default()),
            thumb_last_offset: Cell::new(Vector::default()),
            thumb_transform: Cell::new(Transform::identity()),
            thumb_mouse: Cell::new(WindowSize::new()),
            thumb_no_mesh_render: Cell::new(false),
            thumb_first_hardpoint: Cell::new(Transform::identity()),
            thumb_last_hardpoint: Cell::new(Transform::identity()),
            min_range: Cell::new(0),
            max_range: Cell::new(0),
            page_size: Cell::new(1),
            scroll_position: Cell::new(0),
            line_size: 1,
            slider_behavior: Cell::new(false),
            thumb_visible: Cell::new(false),
            repeat_time: Cell::new(0.0),
            dragging: Cell::new(false),
            paging: Cell::new(false),
            next_button_pressed: Cell::new(false),
            previous_button_pressed: Cell::new(false),
            thumb_hover: Cell::new(false),
            next_button_hover: Cell::new(false),
            previous_button_hover: Cell::new(false),
            page_back: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update_thumb(&self) {
        let minimum = self.min_range.get();
        let maximum = self.max_range.get();
        let position = self.scroll_position.get();
        if minimum < maximum && minimum <= position && maximum >= position {
            self.thumb_visible.set(true);
            let first = self.thumb_first_transform.get();
            let fraction =
                position.wrapping_sub(minimum) as f32 / maximum.wrapping_sub(minimum) as f32;
            let transform = Transform::new(
                first.orientation,
                first.translation
                    + (self.thumb_last_transform.get().translation - first.translation) * fraction,
            );
            self.thumb_transform.set(transform);
            Self::place_model(&self.thumb_mesh, transform);
        } else {
            self.thumb_visible.set(false);
        }
    }
    pub fn place_parts(&self) {
        if parent_control(self).is_some() {
            let position = self.get_position();
            let place = |hardpoint: &Cell<Transform>, offset: &Cell<Vector>| {
                let mut transform = hardpoint.get();
                transform.translation += offset.get() + position;
                transform
            };
            self.back_transform
                .set(place(&self.back_hardpoint, &self.back_offset));
            self.next_button_transform
                .set(place(&self.next_button_hardpoint, &self.next_button_offset));
            self.previous_button_transform.set(place(
                &self.previous_button_hardpoint,
                &self.previous_button_offset,
            ));
            self.thumb_first_transform
                .set(place(&self.thumb_first_hardpoint, &self.thumb_first_offset));
            self.thumb_last_transform
                .set(place(&self.thumb_last_hardpoint, &self.thumb_last_offset));
        }

        Self::place_model(&self.back_mesh, self.back_transform.get());
        Self::place_model(&self.next_button_mesh, self.next_button_transform.get());
        Self::place_model(
            &self.previous_button_mesh,
            self.previous_button_transform.get(),
        );
        self.update_thumb();
    }
    pub fn set_page_direction(&self, screen_x: u32, screen_y: u32) {
        let thumb = self.thumb_transform.get() * Vector::default();
        let mut along = 0.0;
        let mut length = 0.0;
        let position = self.scroll_position.get();

        if self.max_range.get().wrapping_sub(position).abs()
            < self.min_range.get().wrapping_sub(position).abs()
        {
            let first = self.thumb_first_transform.get() * Vector::default();
            let measured = Self::measure_along(
                first,
                thumb,
                screen_x as f32,
                screen_y as f32,
                &mut along,
                &mut length,
            );
            self.page_back.set(!measured || along < length);
        } else {
            let last = self.thumb_last_transform.get() * Vector::default();
            let measured = Self::measure_along(
                last,
                thumb,
                screen_x as f32,
                screen_y as f32,
                &mut along,
                &mut length,
            );
            self.page_back
                .set(!measured || along.partial_cmp(&length).is_none_or(Ordering::is_ge));
        }
    }
    pub fn step_back(&self, step: i32) {
        self.scroll_position
            .set(self.scroll_position.get().wrapping_sub(step));
        if self.scroll_position.get() < self.min_range.get() {
            self.scroll_position.set(self.min_range.get());
        }
        self.update_thumb();
        self.notify();
    }
    pub fn step_forward(&self, step: i32) {
        self.scroll_position
            .set(self.scroll_position.get().wrapping_add(step));
        if self.scroll_position.get() > self.max_range.get() {
            self.scroll_position.set(self.max_range.get());
        }
        self.update_thumb();
        self.notify();
    }
    pub fn page(&self) {
        let thumb = self.thumb_transform.get() * Vector::default();
        let end = (if self.page_back.get() {
            self.thumb_first_transform.get()
        } else {
            self.thumb_last_transform.get()
        }) * Vector::default();
        let mouse = Mouse::position();
        let mut along = 0.0;
        let mut length = 0.0;
        if Self::measure_along(
            end,
            thumb,
            mouse.x as f32,
            mouse.y as f32,
            &mut along,
            &mut length,
        ) && along < length
        {
            if self.page_back.get() {
                self.step_back(self.page_size.get());
            } else {
                self.step_forward(self.page_size.get());
            }
        }
    }
    pub fn drag(&self, screen_x: u32, screen_y: u32) {
        let first = self.thumb_first_transform.get() * Vector::default();
        let last = self.thumb_last_transform.get() * Vector::default();
        let mut along = 0.0;
        let mut length = 0.0;
        if Self::measure_along(
            first,
            last,
            screen_x as f32,
            screen_y as f32,
            &mut along,
            &mut length,
        ) {
            let fraction = along / length;
            let minimum = self.min_range.get();
            let maximum = self.max_range.get();
            let steps = FloatConversion::double_to_int(
                ((fraction * maximum.wrapping_sub(minimum) as f32) as f64 + 0.5).floor(),
            );
            self.scroll_position.set(minimum.wrapping_add(steps));
            if self.scroll_position.get() > maximum {
                self.scroll_position.set(maximum);
            }
            if self.scroll_position.get() < minimum {
                self.scroll_position.set(minimum);
            }
            self.update_thumb();
            self.notify();
        }
    }
    pub fn notify(&self) {
        self.notify_parent(
            ControlNotification::ScrollChanged,
            self.scroll_position.get(),
        );
    }
    pub fn set_mesh(&self, file: &str, mesh: &Rc<Object3D>, part_transform: Transform) {
        mesh.release();
        if !file.is_empty() {
            mesh.load(Some(file), None, false);
        }
        Self::place_model(mesh, part_transform);
        self.update_hardpoint();
    }
    pub fn initialize(&self, spec: ScrollControlSpec<'_>) {
        let ScrollControlSpec {
            back:
                ScrollPartSpec {
                    mesh: back_mesh,
                    offset: back_offset,
                    hardpoint: back_hardpoint,
                    mouse: back_mouse,
                    no_mesh_render: back_no_mesh_render,
                },
            next_button:
                ScrollPartSpec {
                    mesh: next_button_mesh,
                    offset: next_button_offset,
                    hardpoint: next_button_hardpoint,
                    mouse: next_button_mouse,
                    no_mesh_render: next_button_no_mesh_render,
                },
            previous_button:
                ScrollPartSpec {
                    mesh: previous_button_mesh,
                    offset: previous_button_offset,
                    hardpoint: previous_button_hardpoint,
                    mouse: previous_button_mouse,
                    no_mesh_render: previous_button_no_mesh_render,
                },
            thumb:
                ScrollThumbSpec {
                    mesh: thumb_mesh,
                    first_offset: thumb_first_offset,
                    last_offset: thumb_last_offset,
                    first_hardpoint: thumb_first_hardpoint,
                    last_hardpoint: thumb_last_hardpoint,
                    mouse: thumb_mouse,
                    no_mesh_render: thumb_no_mesh_render,
                },
            min_range,
            max_range,
            page_size,
            slider_behavior,
        } = spec;
        if let Some(back_mesh) = back_mesh {
            self.set_mesh(back_mesh, &self.back_mesh, self.back_transform.get());
        }
        self.back_offset.set(back_offset);
        self.place_parts();
        Self::move_model(&self.back_mesh, self.back_transform.get().translation);
        if back_hardpoint.is_some() {
            self.back_hardpoint
                .set(parent_hardpoint(self, back_hardpoint));
        }
        self.back_mouse.set(back_mouse.into());
        self.back_no_mesh_render.set(back_no_mesh_render);

        if let Some(next_button_mesh) = next_button_mesh {
            self.set_mesh(
                next_button_mesh,
                &self.next_button_mesh,
                self.next_button_transform.get(),
            );
        }
        self.next_button_offset.set(next_button_offset);
        self.place_parts();
        Self::move_model(
            &self.next_button_mesh,
            self.next_button_transform.get().translation,
        );
        if next_button_hardpoint.is_some() {
            self.next_button_hardpoint
                .set(parent_hardpoint(self, next_button_hardpoint));
        }
        self.next_button_mouse.set(next_button_mouse.into());
        self.next_button_no_mesh_render
            .set(next_button_no_mesh_render);

        if let Some(previous_button_mesh) = previous_button_mesh {
            self.set_mesh(
                previous_button_mesh,
                &self.previous_button_mesh,
                self.previous_button_transform.get(),
            );
            self.previous_button_offset.set(previous_button_offset);
            self.place_parts();
            Self::move_model(
                &self.previous_button_mesh,
                self.previous_button_transform.get().translation,
            );
            if previous_button_hardpoint.is_some() {
                self.previous_button_hardpoint
                    .set(parent_hardpoint(self, previous_button_hardpoint));
            }
            self.previous_button_mouse.set(previous_button_mouse.into());
            self.previous_button_no_mesh_render
                .set(previous_button_no_mesh_render);
        }

        if let Some(thumb_mesh) = thumb_mesh {
            self.set_mesh(thumb_mesh, &self.thumb_mesh, self.thumb_transform.get());
        }
        self.thumb_first_offset.set(thumb_first_offset);
        self.place_parts();
        Self::move_model(&self.thumb_mesh, self.thumb_transform.get().translation);
        self.thumb_last_offset.set(thumb_last_offset);
        self.place_parts();
        Self::move_model(&self.thumb_mesh, self.thumb_transform.get().translation);
        if thumb_first_hardpoint.is_some() {
            self.thumb_first_hardpoint
                .set(parent_hardpoint(self, thumb_first_hardpoint));
        }
        if thumb_last_hardpoint.is_some() {
            self.thumb_last_hardpoint
                .set(parent_hardpoint(self, thumb_last_hardpoint));
        }
        self.thumb_mouse.set(thumb_mouse.into());
        self.thumb_no_mesh_render.set(thumb_no_mesh_render);
        self.min_range.set(min_range);
        self.max_range.set(max_range);
        self.page_size.set(page_size);
        self.slider_behavior.set(slider_behavior);
    }
    pub fn place_model(mesh: &Rc<Object3D>, part_transform: Transform) {
        if let Some(instance) = mesh.instance() {
            instance.set_transform(part_transform);
            instance.update_joints();
        }
    }
    pub fn move_model(mesh: &Rc<Object3D>, position: Vector) {
        if let Some(instance) = mesh.instance() {
            instance.set_position(position);
            instance.update_joints();
        }
    }
    pub fn measure_along(
        from: Vector,
        to_point: Vector,
        screen_x: f32,
        screen_y: f32,
        along: &mut f32,
        length: &mut f32,
    ) -> bool {
        let camera = WindowManager::camera();
        let mut from_screen = Vector::default();
        let mut to_screen = Vector::default();
        if !camera.point_to_screen(
            &mut from_screen.x,
            &mut from_screen.y,
            &mut from_screen.z,
            from,
        ) || !camera.point_to_screen(
            &mut to_screen.x,
            &mut to_screen.y,
            &mut to_screen.z,
            to_point,
        ) {
            return false;
        }

        let line = to_screen - from_screen;
        let line_length = FastMath::length(line);
        let point_offset = Vector::new(screen_x, screen_y, 0.0) - from_screen;
        let point_distance = FastMath::length(point_offset);
        if line_length == 0.0 || point_distance == 0.0 {
            return false;
        }

        *along = Vector::dot(line / line_length, point_offset / point_distance) * point_distance;
        *length = line_length;
        true
    }
}

impl LinkTree<dyn Window3D> for ScrollControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ScrollControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.back_mesh.release();
        self.previous_button_mesh.release();
        self.next_button_mesh.release();
        self.thumb_mesh.release();
        if self.dragging.get()
            || self.paging.get()
            || self.next_button_pressed.get()
            || self.previous_button_pressed.get()
        {
            WindowManager::release_capture(Some(&self.window3_d_rc()));
        }
        self.thumb_mesh.delete();
        self.previous_button_mesh.delete();
        self.next_button_mesh.delete();
        self.back_mesh.delete();
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        self.back_mouse.get().hit(self.back_transform.get(), mouse)
            || self
                .next_button_mouse
                .get()
                .hit(self.next_button_transform.get(), mouse)
            || self
                .previous_button_mouse
                .get()
                .hit(self.previous_button_transform.get(), mouse)
            || (self.thumb_visible.get()
                && self
                    .thumb_mouse
                    .get()
                    .hit(self.thumb_transform.get(), mouse))
    }
    fn move_to(&self, position: Vector) {
        window_control_move_to(self, position);
        self.place_parts();
    }
    fn turn_to(&self, orientation: Matrix3) {
        window3_d_turn_to(self, orientation);
        self.place_parts();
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
                if ini.is_value("back_mesh") {
                    self.set_mesh(&ini.value(), &self.back_mesh, self.back_transform.get());
                } else if ini.is_value("back_offset") {
                    self.back_offset.set(ini.get_vector());
                    self.place_parts();
                    Self::move_model(&self.back_mesh, self.back_transform.get().translation);
                } else if ini.is_value("back_hp") {
                    self.back_hardpoint
                        .set(parent_hardpoint(self, Some(&ini.value())));
                } else if ini.is_value("back_mouse") {
                    self.back_mouse.set(ini.get_vector().into());
                } else if ini.is_value("back_no_mesh_render") {
                    self.back_no_mesh_render.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("nextb_mesh") {
                    self.set_mesh(
                        &ini.value(),
                        &self.next_button_mesh,
                        self.next_button_transform.get(),
                    );
                } else if ini.is_value("nextb_offset") {
                    self.next_button_offset.set(ini.get_vector());
                    self.place_parts();
                    Self::move_model(
                        &self.next_button_mesh,
                        self.next_button_transform.get().translation,
                    );
                } else if ini.is_value("nextb_hp") {
                    self.next_button_hardpoint
                        .set(parent_hardpoint(self, Some(&ini.value())));
                } else if ini.is_value("nextb_mouse") {
                    self.next_button_mouse.set(ini.get_vector().into());
                } else if ini.is_value("nextb_no_mesh_render") {
                    self.next_button_no_mesh_render
                        .set(ini.get_number(0) != 0.0);
                } else if ini.is_value("prevb_mesh") {
                    self.set_mesh(
                        &ini.value(),
                        &self.previous_button_mesh,
                        self.previous_button_transform.get(),
                    );
                } else if ini.is_value("prevb_offset") {
                    self.previous_button_offset.set(ini.get_vector());
                    self.place_parts();
                    Self::move_model(
                        &self.previous_button_mesh,
                        self.previous_button_transform.get().translation,
                    );
                } else if ini.is_value("prevb_hp") {
                    self.previous_button_hardpoint
                        .set(parent_hardpoint(self, Some(&ini.value())));
                } else if ini.is_value("prevb_mouse") {
                    self.previous_button_mouse.set(ini.get_vector().into());
                } else if ini.is_value("prevb_no_mesh_render") {
                    self.previous_button_no_mesh_render
                        .set(ini.get_number(0) != 0.0);
                } else if ini.is_value("thumb_mesh") {
                    self.set_mesh(&ini.value(), &self.thumb_mesh, self.thumb_transform.get());
                } else if ini.is_value("thumb_offset0") {
                    self.thumb_first_offset.set(ini.get_vector());
                    self.place_parts();
                    Self::move_model(&self.thumb_mesh, self.thumb_transform.get().translation);
                } else if ini.is_value("thumb_offset1") {
                    self.thumb_last_offset.set(ini.get_vector());
                    self.place_parts();
                    Self::move_model(&self.thumb_mesh, self.thumb_transform.get().translation);
                } else if ini.is_value("thumb_hp0") {
                    self.thumb_first_hardpoint
                        .set(parent_hardpoint(self, Some(&ini.value())));
                } else if ini.is_value("thumb_hp1") {
                    self.thumb_last_hardpoint
                        .set(parent_hardpoint(self, Some(&ini.value())));
                } else if ini.is_value("thumb_mouse") {
                    self.thumb_mouse.set(ini.get_vector().into());
                } else if ini.is_value("thumb_no_mesh_render") {
                    self.thumb_no_mesh_render.set(ini.get_number(0) != 0.0);
                } else if ini.is_value("min_range") {
                    self.min_range
                        .set(FloatConversion::double_to_int(ini.get_number(0)));
                } else if ini.is_value("max_range") {
                    self.max_range
                        .set(FloatConversion::double_to_int(ini.get_number(0)));
                } else if ini.is_value("page_size") {
                    self.page_size
                        .set(FloatConversion::double_to_int(ini.get_number(0)));
                } else if ini.is_value("slider_behavior") {
                    self.slider_behavior.set(ini.get_number(0) != 0.0);
                }
            }
        }

        move_to_parent(self);
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        self.update_own();

        if !self.thumb_visible.get() {
            WindowManager::release_capture(Some(&self.window3_d_rc()));
            self.dragging.set(false);
            self.paging.set(false);
            self.next_button_pressed.set(false);
            self.previous_button_pressed.set(false);
            return;
        }

        if self.dragging.get() {
            let mouse = Mouse::position();
            self.drag(mouse.x as u32, mouse.y as u32);
            return;
        }
        if !(self.paging.get()
            || self.next_button_pressed.get()
            || self.previous_button_pressed.get())
            || (FrameTiming::total_time() - self.repeat_time.get() as f64)
                .partial_cmp(&Self::REPEAT_INTERVAL)
                .is_none_or(Ordering::is_le)
        {
            return;
        }
        if self.paging.get() {
            self.page();
        } else if self.next_button_pressed.get() {
            if self.scroll_position.get() < self.max_range.get() {
                self.step_forward(self.line_size);
            }
        } else if self.scroll_position.get() > self.min_range.get() {
            self.step_back(self.line_size);
        }
        self.repeat_time.set(FrameTiming::total_time() as f32);
    }
    fn on_mouse_over(&self, mouse: Vector) {
        self.on_mouse_enter(mouse);
    }
    fn on_mouse_enter(&self, mouse: Vector) {
        self.next_button_hover.set(
            self.next_button_mouse
                .get()
                .hit(self.next_button_transform.get(), mouse),
        );
        self.previous_button_hover.set(
            self.previous_button_mouse
                .get()
                .hit(self.previous_button_transform.get(), mouse),
        );
        self.thumb_hover.set(false);
        if self.thumb_visible.get() {
            self.thumb_hover.set(
                self.thumb_mouse
                    .get()
                    .hit(self.thumb_transform.get(), mouse),
            );
            if self.thumb_hover.get() {
                self.next_button_hover.set(false);
                self.previous_button_hover.set(false);
            }
        }
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        self.on_mouse_enter(mouse);
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if !self.thumb_visible.get() {
            return false;
        }

        let left = mouse_event.key.get() == KeyMap::KEY_BUTTON0;
        let released = left && mouse_event.r#type.get() == WindowEventType::Released;
        if self.dragging.get()
            || self.next_button_pressed.get()
            || self.previous_button_pressed.get()
            || self.paging.get()
        {
            if released {
                WindowManager::release_capture(Some(&self.window3_d_rc()));
                if self.dragging.get() {
                    self.dragging.set(false);
                } else if self.next_button_pressed.get() {
                    self.next_button_pressed.set(false);
                } else if self.previous_button_pressed.get() {
                    self.previous_button_pressed.set(false);
                } else {
                    self.paging.set(false);
                }
            }
            return true;
        }

        if !left || mouse_event.r#type.get() != WindowEventType::Pressed {
            return true;
        }

        let mut direction = Vector::default();
        MouseRay::pixel_direction(&mut direction);
        let mouse = Mouse::position();

        if self
            .thumb_mouse
            .get()
            .hit(self.thumb_transform.get(), direction)
        {
            WindowManager::set_capture_window3_d(self.window3_d_rc());
            self.dragging.set(true);
            self.drag(mouse.x as u32, mouse.y as u32);
        } else if self
            .next_button_mouse
            .get()
            .hit(self.next_button_transform.get(), direction)
        {
            WindowManager::set_capture_window3_d(self.window3_d_rc());
            if self.scroll_position.get() < self.max_range.get() {
                self.step_forward(self.line_size);
            }
            self.next_button_pressed.set(true);
            self.repeat_time.set(FrameTiming::total_time() as f32);
        } else if self
            .previous_button_mouse
            .get()
            .hit(self.previous_button_transform.get(), direction)
        {
            WindowManager::set_capture_window3_d(self.window3_d_rc());
            if self.scroll_position.get() > self.min_range.get() {
                self.step_back(self.line_size);
            }
            self.previous_button_pressed.set(true);
            self.repeat_time.set(FrameTiming::total_time() as f32);
        } else if self
            .back_mouse
            .get()
            .hit(self.back_transform.get(), direction)
        {
            WindowManager::set_capture_window3_d(self.window3_d_rc());
            if self.slider_behavior.get() {
                self.dragging.set(true);
                self.drag(mouse.x as u32, mouse.y as u32);
            } else {
                self.paging.set(true);
                self.repeat_time.set(FrameTiming::total_time() as f32);
                self.set_page_direction(mouse.x as u32, mouse.y as u32);
                self.page();
            }
        }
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
        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::NeuroNet)
        {
            return;
        }

        self.draw_own();
        if !self.thumb_visible.get() {
            return;
        }

        let color = InterfaceColors::light_blue();
        let highlight = Rgba {
            r: 245,
            g: 234,
            b: 82,
            a: 255,
        };
        let camera: Rc<dyn IRenderCamera> = WindowManager::camera();

        if let Some(instance) = self.back_mesh.instance() {
            if !self.back_no_mesh_render.get() {
                self.back_mesh.set_color(color);
                self.back_mesh.draw(&camera, false, 1.0);
            }
            OpenGl::disable(GlCapability::DepthTest);
            Wireframe::draw(Some(&camera), Some(&instance), true, color, true, 1.0);
        }

        if self.next_button_mesh.instance().is_some() {
            if !self.next_button_no_mesh_render.get() {
                self.next_button_mesh.set_color(
                    if self.next_button_pressed.get() || self.next_button_hover.get() {
                        highlight
                    } else {
                        color
                    },
                );
                self.next_button_mesh.draw(&camera, false, 1.0);
            }
            OpenGl::disable(GlCapability::DepthTest);
        }

        if self.previous_button_mesh.instance().is_some() {
            if !self.previous_button_no_mesh_render.get() {
                self.previous_button_mesh.set_color(
                    if self.previous_button_pressed.get() || self.previous_button_hover.get() {
                        highlight
                    } else {
                        color
                    },
                );
                self.previous_button_mesh.draw(&camera, false, 1.0);
            }
            OpenGl::disable(GlCapability::DepthTest);
        }

        if let Some(instance) = self.thumb_mesh.instance() {
            if !self.thumb_no_mesh_render.get() {
                self.thumb_mesh.set_color(color);
                self.thumb_mesh.draw(&camera, false, 1.0);
                OpenGl::disable(GlCapability::DepthTest);
            }
            let thumb_wire = if self.dragging.get() || self.thumb_hover.get() {
                highlight
            } else {
                color
            };
            Wireframe::draw(Some(&camera), Some(&instance), true, thumb_wire, true, 1.0);
            OpenGl::disable(GlCapability::DepthTest);
        }
    }
}

impl WindowControl for ScrollControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn update_hardpoint(&self) {}
    fn set_model_offset(&self, offset: Vector) {
        self.base.offset.set(offset);
        self.place_parts();
    }
    fn set_scroll_range(&self, first: i32, last: i32) {
        self.min_range.set(first);
        self.max_range.set(last);
        if first > last {
            self.max_range.set(first);
            self.min_range.set(last);
        }
        if self.scroll_position.get() > self.max_range.get() {
            self.scroll_position.set(self.max_range.get());
        }
        if self.scroll_position.get() < self.min_range.get() {
            self.scroll_position.set(self.min_range.get());
        }
        self.update_thumb();
        self.notify();
    }
    fn set_scroll_position(&self, position: i32) {
        self.scroll_position.set(position);
        if position < self.min_range.get() {
            self.scroll_position.set(self.min_range.get());
        }
        if self.scroll_position.get() > self.max_range.get()
            && self.max_range.get() > self.min_range.get()
        {
            self.scroll_position.set(self.max_range.get());
        }
        self.update_thumb();
    }
    fn get_scroll_position(&self) -> i32 {
        self.scroll_position.get()
    }
    fn move_hardpoint(&self, delta: Vector) {
        for hardpoint in [
            &self.back_hardpoint,
            &self.next_button_hardpoint,
            &self.previous_button_hardpoint,
            &self.thumb_first_hardpoint,
            &self.thumb_last_hardpoint,
        ] {
            let mut transform = hardpoint.get();
            transform.translation += delta;
            hardpoint.set(transform);
        }
    }
}

impl IDataViewOwner for ScrollControl {}
