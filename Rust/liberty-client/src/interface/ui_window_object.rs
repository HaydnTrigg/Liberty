use crate::common::ObjectHandle;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UIPage;
use crate::interface::UIPageWindowObjectParameters;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowObject;
use crate::interface::WindowObjectBase;
use crate::interface::window_object_move_to;
use crate::interface::window3_d_place;
use crate::interface::window3_d_setup;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct UIWindowObject {
    pub this: Weak<Self>,
    pub base: WindowObjectBase,
    pub box_width: Cell<f32>,
    pub box_height: Cell<f32>,
    pub distance: Cell<f32>,
}

impl UIWindowObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowObjectBase::new(),
            box_width: Cell::new(0.0),
            box_height: Cell::new(0.0),
            distance: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for UIWindowObject {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIWindowObject {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_object_delete(self)
    }
    fn move_to(&self, position: Vector) {
        window_object_move_to(self, position);
        self.base.object.update_instance();
    }
    fn place(&self, placement: Transform) {
        let mut position = placement.translation;
        let center = placement.orientation
            * Vector::new(
                self.box_width.get() * 0.5,
                self.box_height.get() * -0.5,
                0.0,
            )
            + position;
        let scale = self.distance.get() / position.z;
        position.z = self.distance.get();
        position.x = center.x * scale;
        position.y = center.y * scale;

        let mut placed = Transform::identity();
        placed.translation = position;
        window3_d_place(self, placed);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let Some(object_parameters) = setup.map(|setup| {
            UIPage::cast_parameters::<UIPageWindowObjectParameters>(setup.clone() as Rc<dyn Any>)
        }) else {
            return false;
        };

        self.box_width.set(object_parameters.base.width.get());
        self.box_height.set(object_parameters.base.height.get());
        self.distance.set(object_parameters.distance.get());

        let file = object_parameters.file.borrow().clone();
        if !self.base.object.load(file.as_deref(), None, false) {
            return false;
        }
        window3_d_setup(self, parent, setup)
    }

    fn on_close(&self) {
        crate::interface::window_object_on_close(self)
    }
    fn update(&self) {
        crate::interface::window_object_update(self)
    }
    fn draw(&self) {
        crate::interface::window_object_draw(self)
    }
}

impl WindowObject for UIWindowObject {
    fn window_object_base(&self) -> &WindowObjectBase {
        &self.base
    }
    fn window_object_rc(&self) -> Rc<dyn WindowObject> {
        self.rc()
    }
}
