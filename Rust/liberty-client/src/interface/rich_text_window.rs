use crate::common::FrameTiming;
use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextEditWindowBase;
use crate::interface::UIRichTextWindow;
use crate::interface::UITextEdit;
use crate::interface::UITextMessageButton;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::base_rich_text_window_delete;
use crate::interface::base_rich_text_window_setup;
use crate::interface::base_rich_text_window_update;
use crate::interface::window_cast;
use crate::screens::ChatTextInputDisplay;
use crate::screens::MessageWindow;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextArea;
use liberty_game::common::RichTextLayout;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RichTextWindowBase {
    pub this: Weak<Self>,
    pub base: BaseRichTextWindowBase,
    pub list: Rc<dyn RenderDisplayList>,
    pub wrap: Cell<bool>,
}

impl RichTextWindowBase {
    pub const TEXT_MARGIN: i32 = 2;
    pub fn new() -> Self {
        let base = BaseRichTextWindowBase::new();
        base.dirty_layout.set(false);
        base.dirty_image.set(false);
        Self {
            this: Weak::new(),
            base,
            list: RenderDisplayListBase::new_rc(),
            wrap: Cell::new(true),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        });
        window.base.initialize_tip(window.clone());
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Default for RichTextWindowBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait RichTextWindow: BaseRichTextWindow {
    fn rich_text_window_base(&self) -> &RichTextWindowBase;
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow>;
    fn clear(&self) {
        let list = &self.rich_text_window_base().list;
        if !list.render_display_list_base().nodes.borrow().is_empty() {
            list.render_display_list_base().nodes.borrow_mut().clear();
            self.invalidate(true, true);
        }
    }
    fn append(&self, other: &Rc<dyn RenderDisplayList>) {
        let others = other.render_display_list_base().nodes.borrow().clone();
        if !others.is_empty() {
            let list = &self.rich_text_window_base().list;
            for node in &others {
                let copy = RdlEntry::duplicate(node);
                list.render_display_list_base()
                    .nodes
                    .borrow_mut()
                    .push(copy);
            }
            self.invalidate(true, true);
        }
    }
    fn append_node(&self, node: &Rc<dyn RdlNode>) {
        let entry = RdlEntry::new(node);
        self.rich_text_window_base()
            .list
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .push(entry);
        self.invalidate(true, true);
    }
}

pub fn rich_text_window_delete<This: RichTextWindow + ?Sized>(this: &This) {
    this.rich_text_window_base().list.delete();
    base_rich_text_window_delete(this);
}

pub fn rich_text_window_layout_lines<This: RichTextWindow + ?Sized>(this: &This) {
    let base = this.base_rich_text_window_base();
    let context = base.context();
    let window = this.rich_text_window_base();
    let text_height = RichTextLayout::layout(
        &context,
        &window.list,
        &base.lines,
        RichTextArea {
            x: RichTextWindowBase::TEXT_MARGIN,
            y: 0,
            width: base.pixel_width.get() - RichTextWindowBase::TEXT_MARGIN * 2,
        },
        false,
        window.wrap.get(),
    );
    base.text_height.set(text_height);
}

pub fn rich_text_window_update<This: RichTextWindow + ?Sized>(this: &This) {
    this.rich_text_window_base()
        .list
        .update(FrameTiming::get_delta() as f32);
    base_rich_text_window_update(this);
}

pub fn rich_text_window_setup<This: RichTextWindow + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let result = base_rich_text_window_setup(this, parent, setup);
    this.rich_text_window_base()
        .list
        .render_display_list_base()
        .nodes
        .borrow_mut()
        .clear();
    result
}

impl LinkTree<dyn Window3D> for RichTextWindowBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for RichTextWindowBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        rich_text_window_delete(self)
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
        rich_text_window_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        rich_text_window_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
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
        crate::interface::base_rich_text_window_draw(self)
    }
}

impl WindowControl for RichTextWindowBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for RichTextWindowBase {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        rich_text_window_layout_lines(self)
    }
}

impl RichTextWindow for RichTextWindowBase {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        self
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl IDataViewOwner for RichTextWindowBase {}

window_cast!(RichTextWindow: RichTextWindowBase, UIRichTextWindow, RichTextEditWindowBase, UITextEdit, UITextMessageButton, MessageWindow, ChatTextInputDisplay);
