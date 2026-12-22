use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ListBox;
use crate::interface::ListBoxBase;
use crate::interface::UIPage;
use crate::interface::UIStaticText;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowEvent;
use crate::interface::list_box_draw;
use crate::interface::window3_d_place;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct UIListBox {
    pub this: Weak<Self>,
    pub base: ListBoxBase,
    pub box_width: Cell<f32>,
    pub box_height: Cell<f32>,
}

impl UIListBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ListBoxBase::new(),
            box_width: Cell::new(0.0),
            box_height: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for UIListBox {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIListBox {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::list_box_delete(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::list_box_hit_test(self, mouse)
    }
    fn place(&self, placement: Transform) {
        window3_d_place(self, placement);

        let orientation = self.window3_d_base().transform.get().orientation;
        self.base.width.set(UIStaticText::projected_width(
            orientation,
            self.box_width.get(),
            placement.translation.z,
        ));
        self.base.height.set(UIStaticText::projected_height(
            orientation,
            self.box_height.get(),
            placement.translation.z,
        ));
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let size_parameters =
            setup.map(|setup| UIPage::size_parameters(setup.clone() as Rc<dyn Any>));

        self.reset();
        self.setup_own(parent);
        if let Some(size_parameters) = size_parameters {
            let size = size_parameters.ui_page_size_parameters_base();
            self.box_width.set(size.width.get());
            self.base.width.set(size.width.get());
            self.box_height.set(size.height.get());
            self.base.height.set(size.height.get());
        }
        true
    }
    fn update(&self) {
        crate::interface::list_box_update(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::list_box_on_mouse_button(self, mouse_event)
    }
    fn draw(&self) {
        list_box_draw(self)
    }
}

impl ListBox for UIListBox {
    fn list_box_base(&self) -> &ListBoxBase {
        &self.base
    }
    fn list_box_rc(&self) -> Rc<dyn ListBox> {
        self.rc()
    }
}
