use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ShipViewControl;
use crate::interface::ShipViewControlBase;
use crate::interface::UIPage;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::ship_view_control_setup;
use crate::interface::window3_d_place;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UI_SHIP_VIEW_CONTROL_RECTANGLE_COLOR: RefCell<Vec<f32>> = RefCell::new(vec![0.529412, 0.764706, 0.87451, 0.486275]);
    static UI_SHIP_VIEW_CONTROL_WIRE_COLOR: RefCell<Vec<f32>> = RefCell::new(vec![0.529412, 0.764706, 0.87451, 0.486275]);
}

pub struct UIShipViewControl {
    pub this: Weak<Self>,
    pub base: ShipViewControlBase,
    pub half: Cell<Vector>,
}

impl UIShipViewControl {
    pub fn with_rectangle_color<R>(f: impl FnOnce(&RefCell<Vec<f32>>) -> R) -> R {
        UI_SHIP_VIEW_CONTROL_RECTANGLE_COLOR.with(f)
    }
    pub fn with_wire_color<R>(f: impl FnOnce(&RefCell<Vec<f32>>) -> R) -> R {
        UI_SHIP_VIEW_CONTROL_WIRE_COLOR.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipViewControlBase::new(),
            half: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for UIShipViewControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIShipViewControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::ship_view_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::ship_view_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::ship_view_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn place(&self, placement: Transform) {
        let mut placed = placement;
        let to_middle = placement.orientation * self.half.get();
        placed.translation = placement.translation + to_middle;
        window3_d_place(self, placed);
        self.set_view_size(to_middle);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let size_parameters =
            setup.map(|setup| UIPage::size_parameters(setup.clone() as Rc<dyn Any>));

        let result = ship_view_control_setup(self, parent, None);
        if result {
            if let Some(size_parameters) = size_parameters {
                let size = size_parameters.ui_page_size_parameters_base();
                self.half.set(Vector::new(
                    size.width.get() * 0.5,
                    size.height.get() * -0.5,
                    0.0,
                ));
            }
            self.set_rotation_speed(Vector::new(0.0, 0.0, 30.0));
            self.set_ypr(Vector::new(0.0, 270.0, 0.0));
            self.set_hardpoint_position(Vector::new(0.0, 0.0, 0.0));
            let rectangle_color = Self::with_rectangle_color(|color| color.borrow().clone());
            self.set_rectangle_color(&rectangle_color);
            let wire_color = Self::with_wire_color(|color| color.borrow().clone());
            self.set_wire_color(&wire_color);
        }
        result
    }

    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::ship_view_control_update(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::ship_view_control_on_mouse_button(self, mouse_event)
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
        crate::interface::ship_view_control_draw(self)
    }
}

impl WindowControl for UIShipViewControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl ShipViewControl for UIShipViewControl {
    fn ship_view_control_base(&self) -> &ShipViewControlBase {
        &self.base
    }
    fn ship_view_control_rc(&self) -> Rc<dyn ShipViewControl> {
        self.rc()
    }
}

impl IDataViewOwner for UIShipViewControl {}
