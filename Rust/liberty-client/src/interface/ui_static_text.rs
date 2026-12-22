use crate::common::Rgba;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticText;
use crate::interface::StaticTextBase;
use crate::interface::TextWindow;
use crate::interface::TextWindowBase;
use crate::interface::UIPage;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::text_window_draw;
use crate::interface::text_window_setup;
use crate::interface::window3_d_place;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct UIStaticText {
    pub this: Weak<Self>,
    pub base: StaticTextBase,
    pub box_width: Cell<f32>,
    pub box_height: Cell<f32>,
}

impl UIStaticText {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StaticTextBase::new(),
            box_width: Cell::new(0.0),
            box_height: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn projected_width(orientation: Matrix3, width: f32, depth: f32) -> f32 {
        ((orientation * Vector::new(width, 0.0, depth)).x
            - (orientation * Vector::new(0.0, 0.0, depth)).x)
            .abs()
    }
    pub fn projected_height(orientation: Matrix3, height: f32, depth: f32) -> f32 {
        ((orientation * Vector::new(0.0, height, depth)).y
            - (orientation * Vector::new(0.0, 0.0, depth)).y)
            .abs()
    }
}

impl LinkTree<dyn Window3D> for UIStaticText {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIStaticText {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::text_window_delete(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::text_window_hit_test(self, mouse)
    }
    fn place(&self, placement: Transform) {
        window3_d_place(self, placement);

        let orientation = placement.orientation;
        let base = self.text_window_base();
        base.width.set(Self::projected_width(
            orientation,
            self.box_width.get(),
            placement.translation.z,
        ));
        base.height.set(Self::projected_height(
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
        let text_parameters =
            setup.map(|setup| UIPage::text_parameters(setup.clone() as Rc<dyn Any>));

        text_window_setup(self, parent, setup);
        self.window3_d_base().active.set(false);
        self.set_text(Some("StaticText"));
        if let Some(text_parameters) = text_parameters {
            let base = self.text_window_base();
            let size = text_parameters.ui_page_size_parameters_base();
            self.box_width.set(size.width.get());
            base.width.set(size.width.get());
            self.box_height.set(size.height.get());
            base.height.set(size.height.get());
            let text = text_parameters
                .ui_page_text_parameters_base()
                .text
                .borrow()
                .clone();
            self.set_text(Some(&text));
            base.back_color.set(Rgba {
                r: 0,
                g: 0,
                b: 0,
                a: 255,
            });
        }
        true
    }
    fn on_close(&self) {
        crate::interface::text_window_on_close(self)
    }
    fn draw(&self) {
        text_window_draw(self)
    }
}

impl TextWindow for UIStaticText {
    fn text_window_base(&self) -> &TextWindowBase {
        &self.base.base
    }
    fn text_window_rc(&self) -> Rc<dyn TextWindow> {
        self.rc()
    }
}

impl StaticText for UIStaticText {
    fn static_text_base(&self) -> &StaticTextBase {
        &self.base
    }
    fn static_text_rc(&self) -> Rc<dyn StaticText> {
        self.rc()
    }
}
