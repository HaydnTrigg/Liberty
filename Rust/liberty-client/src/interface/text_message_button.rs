use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextWindow;
use crate::interface::TextWindowBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TextMessageButton {
    pub this: Weak<Self>,
    pub base: TextWindowBase,
    pub message: Cell<i32>,
}

impl TextMessageButton {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextWindowBase::new(),
            message: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        text: Option<&str>,
        width: f32,
        height: f32,
        message: i32,
    ) {
        self.message.set(message);
        self.setup(parent, None);
        self.base.width.set(width);
        self.base.height.set(height);
        self.set_text(text);
        self.set_font(Some("ButtonText"), 1.0);
    }
}

impl LinkTree<dyn Window3D> for TextMessageButton {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for TextMessageButton {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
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
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::text_window_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::text_window_on_close(self)
    }
    fn on_mouse_enter(&self, _mouse: Vector) {
        InterfaceSound::play_rollover();
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.r#type.get() == WindowEventType::Pressed
            && mouse_event.key.get() == KeyMap::KEY_BUTTON0
            && let Some(parent) = self.window3_d_base().parent()
        {
            return parent.handle_command(
                WindowCommand::TextMessageButtonClicked,
                None,
                self.message.get(),
            );
        }
        false
    }
    fn draw(&self) {
        crate::interface::text_window_draw(self)
    }
}

impl TextWindow for TextMessageButton {
    fn text_window_base(&self) -> &TextWindowBase {
        &self.base
    }
    fn text_window_rc(&self) -> Rc<dyn TextWindow> {
        self.rc()
    }
}
