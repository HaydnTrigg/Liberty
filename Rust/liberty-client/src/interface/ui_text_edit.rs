use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextEditWindowBase;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::UIPage;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::rich_text_window_setup;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct UITextEdit {
    pub this: Weak<Self>,
    pub base: RichTextEditWindowBase,
}

impl UITextEdit {
    pub fn new() -> Rc<Self> {
        let edit = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RichTextEditWindowBase::new(),
        });
        edit.base.base.base.initialize_tip(edit.clone());
        edit
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for UITextEdit {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UITextEdit {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::rich_text_edit_window_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::base_rich_text_window_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::base_rich_text_window_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let text_parameters =
            setup.map(|setup| UIPage::text_parameters(setup.clone() as Rc<dyn Any>));

        let result = rich_text_window_setup(self, parent, None);
        self.reset_text("TextEdit");
        if let Some(text_parameters) = text_parameters {
            let window = self.base_rich_text_window_base();
            window
                .width
                .set(text_parameters.ui_page_size_parameters_base().width.get());
            window
                .height
                .set(text_parameters.ui_page_size_parameters_base().height.get());
            let text = text_parameters
                .ui_page_text_parameters_base()
                .text
                .borrow()
                .clone();
            self.reset_text(&text);
        }
        self.set_pass_cancel(false);
        result
    }

    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::rich_text_edit_window_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::rich_text_edit_window_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::base_rich_text_window_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::rich_text_edit_window_draw(self)
    }
}

impl WindowControl for UITextEdit {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for UITextEdit {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base.base.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        crate::interface::rich_text_window_layout_lines(self)
    }
}

impl RichTextWindow for UITextEdit {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        &self.base.base
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl RichTextEditWindow for UITextEdit {
    fn rich_text_edit_window_base(&self) -> &RichTextEditWindowBase {
        &self.base
    }
    fn rich_text_edit_window_rc(&self) -> Rc<dyn RichTextEditWindow> {
        self.rc()
    }
}

impl IDataViewOwner for UITextEdit {}

impl EventIHandler for UITextEdit {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        crate::interface::rich_text_edit_window_handle(self, event)
    }
}
