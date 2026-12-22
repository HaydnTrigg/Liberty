use crate::common::EngineCamera;
use crate::common::EngineLightBase;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgb;
use crate::interface::InterfaceColors;
use crate::interface::Object3D;
use crate::interface::WindowManager;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::OrientationMatrices;
use liberty_platform::FloatConversion;
use liberty_platform::interop::Rect;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommView {
    pub this: Weak<Self>,
    pub shown: Cell<bool>,
    pub static_rect: Cell<Rect>,
    pub window_position: Cell<Vector>,
    pub button_position: Cell<Vector>,
    pub window_width: Cell<f32>,
    pub window_height: Cell<f32>,
    pub progress: Cell<f32>,
    pub opening: Cell<bool>,
    pub closing: Cell<bool>,
    pub show_static: Cell<bool>,
    pub corner_model: Rc<Object3D>,
    pub corners: RefCell<Vec<Transform>>,
}

impl CommView {
    pub fn new() -> Rc<Self> {
        let view = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            shown: Cell::new(false),
            static_rect: Cell::new(Default::default()),
            window_position: Cell::new(Default::default()),
            button_position: Cell::new(Default::default()),
            window_width: Cell::new(0.0),
            window_height: Cell::new(0.0),
            progress: Cell::new(0.0),
            opening: Cell::new(false),
            closing: Cell::new(false),
            show_static: Cell::new(false),
            corner_model: Object3D::new(),
            corners: RefCell::new(vec![Transform::identity(); 4]),
        });
        view.reset();
        view
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        if self.corner_model.is_valid() {
            self.corner_model.release();
        }
        self.corner_model.delete();
    }
    pub fn reset(&self) {
        self.shown.set(false);
        self.button_position.set(Vector::new(0.0, 0.0, -2.0));
        self.window_position.set(Vector::new(0.3, 0.3, -1.0));
        self.opening.set(false);
        self.closing.set(false);
        self.progress.set(0.0);
        self.static_rect.set(Rect {
            left: 0,
            top: 0,
            right: 1,
            bottom: 1,
        });
        self.show_static.set(true);
        self.window_width.set(0.2);
        self.window_height.set(0.2);
    }
    pub fn finish(&self) {
        if self.opening.get() {
            self.progress.set(1.0);
            self.opening.set(false);
            self.shown.set(true);
        } else if self.closing.get() {
            self.progress.set(0.0);
            self.closing.set(false);
            self.shown.set(false);
        }
    }
    pub fn open(&self) {
        self.opening.set(true);
        self.closing.set(false);
        self.shown.set(true);
    }
    pub fn close(&self) -> bool {
        if !self.shown.get() || self.closing.get() {
            return false;
        }
        self.opening.set(false);
        self.closing.set(true);
        true
    }
    pub fn is_open(&self) -> bool {
        self.shown.get() && !self.closing.get()
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        if ini.is_value("corner") {
            self.corner_model.load(Some(&ini.value()), None, false);
            self.corner_model.set_color(InterfaceColors::light_blue());
            return true;
        }
        if ini.is_value("btn_pos") {
            let z = ini.get_float(2);
            let y = ini.get_float(1);
            let x = ini.get_float(0);
            self.button_position.set(Vector::new(x, y, z));
            return true;
        }
        if ini.is_value("win_pos") {
            let z = ini.get_float(2);
            let y = ini.get_float(1);
            let x = ini.get_float(0);
            self.window_position.set(Vector::new(x, y, z));
            return true;
        }
        if ini.is_value("win_size") {
            self.window_width.set(ini.get_float(0));
            self.window_height.set(ini.get_float(1));
            return true;
        }
        if ini.is_value("fly_time") {
            return true;
        }
        if ini.is_value("static") {
            self.show_static.set(ini.get_float(0) != 0.0);
            return true;
        }
        false
    }
    pub fn layout(&self, camera: &Rc<dyn EngineCamera>) {
        let mut along = self.progress.get() * 2.5;
        along = along.clamp(0.0, 1.0);
        let mut size = self.progress.get();
        size = size.clamp(0.0, 1.0);
        let position = self.button_position.get()
            + (self.window_position.get() - self.button_position.get()) * along;
        let width = size * self.window_width.get() * 0.5;
        let height = size * self.window_height.get() * 0.5;

        let mut transform = Transform::identity();
        transform.translation = position + Vector::new(-width, height, 0.0);
        let first = transform;
        transform.orientation =
            OrientationMatrices::from_euler_angles(Vector::new(0.0, 180.0, 0.0));
        transform.translation = position + Vector::new(width, height, 0.0);
        let second = transform;
        transform.orientation =
            OrientationMatrices::from_euler_angles(Vector::new(180.0, 0.0, 0.0));
        transform.translation = position + Vector::new(-width, -height, 0.0);
        let third = transform;
        transform.orientation =
            OrientationMatrices::from_euler_angles(Vector::new(180.0, 180.0, 0.0));
        transform.translation = position + Vector::new(width, -height, 0.0);
        let fourth = transform;
        self.corners
            .borrow_mut()
            .copy_from_slice(&[first, second, third, fourth]);

        let mut top_left = Vector::default();
        let mut bottom_right = Vector::default();
        camera.vector_to_screen(&mut top_left, first.translation);
        camera.vector_to_screen(&mut bottom_right, fourth.translation);
        self.static_rect.set(Rect {
            left: FloatConversion::float_to_int(top_left.x),
            top: FloatConversion::float_to_int(top_left.y),
            right: FloatConversion::float_to_int(bottom_right.x),
            bottom: FloatConversion::float_to_int(bottom_right.y),
        });
    }
    pub fn draw(&self) {
        EngineLightBase::disable_all();
        EngineLightBase::set_ambient(Rgb {
            r: 255,
            g: 255,
            b: 255,
        });
        if self.corner_model.is_valid() {
            let camera: Rc<dyn IRenderCamera> = WindowManager::camera();
            OpenGl::set_camera(Some(&camera));
            for corner_index in 0..4 {
                let corner = self.corners.borrow()[corner_index];
                self.corner_model.set_transform(corner);
                self.corner_model.draw_instance(&camera, true);
            }
        }
    }
}
