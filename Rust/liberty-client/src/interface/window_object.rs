use crate::common::ObjectHandle;
use crate::interface::Object3D;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowManager;
use crate::interface::window3_d_delete;
use crate::interface::window3_d_draw;
use crate::interface::window3_d_on_close;
use crate::interface::window3_d_update;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_graphics::CompareFunction;
use liberty_rendering::interop::RenderHost;
use std::rc::Rc;

pub struct WindowObjectBase {
    pub base: Window3DBase,
    pub object: Rc<Object3D>,
}

impl WindowObjectBase {
    pub fn new() -> Self {
        Self {
            base: Window3DBase::new(),
            object: Object3D::new(),
        }
    }
}

impl Default for WindowObjectBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait WindowObject: Window3D {
    fn window_object_base(&self) -> &WindowObjectBase;
    fn window_object_rc(&self) -> Rc<dyn WindowObject>;
    fn set_transform(&self, transform: Transform) {
        self.window3_d_base().transform.set(transform);
        let object = &self.window_object_base().object;
        object.set_transform(transform);
        object.update_instance();
    }
    fn create(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        file: Option<&str>,
        materials: Option<&str>,
    ) {
        if self
            .window_object_base()
            .object
            .load(file, materials, false)
        {
            self.setup(parent, None);
        }
    }
}

pub fn window_object_on_close<This: WindowObject + ?Sized>(this: &This) {
    let object = &this.window_object_base().object;
    if object.is_valid() {
        object.release();
    }
    window3_d_on_close(this);
}

pub fn window_object_move_to<This: WindowObject + ?Sized>(this: &This, position: Vector) {
    this.move_to_own(position);
    this.window_object_base().object.set_position(position);
}

pub fn window_object_update<This: WindowObject + ?Sized>(this: &This) {
    window3_d_update(this);
    this.window_object_base()
        .object
        .set_transform(this.window3_d_base().transform.get());
}

pub fn window_object_delete<This: WindowObject + ?Sized>(this: &This) {
    this.window_object_base().object.delete();
    window3_d_delete(this);
}

pub fn window_object_draw<This: WindowObject + ?Sized>(this: &This) {
    if !this.window3_d_base().visible.get() {
        return;
    }

    window3_d_draw(this);
    let pipeline = RenderHost::pipeline();
    pipeline.borrow_mut().states().z_function = CompareFunction::Always;
    pipeline.borrow_mut().states().z_write_enable = true;
    this.window_object_base().object.draw(
        &(WindowManager::camera() as Rc<dyn IRenderCamera>),
        false,
        1.0,
    );
}
