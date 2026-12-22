use crate::common::Rgba;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextWindow;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonControlBase;
use crate::interface::WireButtonSpec;
use crate::interface::WireStaticControl;
use crate::interface::WireStaticControlBase;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::JustifyNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextStyle;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RichTextWireButtonControl {
    pub this: Weak<Self>,
    pub base: WireButtonControlBase,
    pub rich_text: RefCell<Option<Rc<dyn RichTextWindow>>>,
}

impl RichTextWireButtonControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WireButtonControlBase::new(),
            rich_text: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_rich_text(&self) -> Rc<dyn RichTextWindow> {
        self.rich_text
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The button has no text window."))
    }
    pub fn rich_text_reference(&self) -> Option<Rc<dyn RichTextWindow>> {
        self.rich_text.borrow().clone()
    }
    pub fn initialize_rich_text_button(&self, spec: WireButtonSpec<'_>, infocard: StringId) {
        self.initialize_wire_button(spec);

        let text = self.window3_d_base().name().unwrap_or_default() + "Text";
        let window = WindowManager::create_window(
            Some(text),
            Some("RichTextWin".to_string()),
            Some(&self.window3_d_rc()),
            None,
        );
        let rich_text = window.map(|window| {
            <dyn RichTextWindow>::cast_window(&window)
                .unwrap_or_else(|| panic!("Unable to cast the window to RichTextWindow."))
        });
        *self.rich_text.borrow_mut() = rich_text.clone();
        let Some(rich_text) = rich_text else {
            return;
        };

        let control = self.window_control_base();
        let offset = control.offset.get();
        let size = control.size.get();
        rich_text.set_position(Vector::new(offset.x - size.x, offset.y + size.y, offset.z));
        rich_text.set_size(size.x * 2.0, size.y * 2.0);
        rich_text.set_auto_scroll_bar(false);
        rich_text.base_rich_text_window_base().no_hit.set(true);
        rich_text.set_vertical_align(RichTextAlignment::Center);
        if infocard != StringId::None {
            let list = RenderDisplayListBase::new_rc() as Rc<dyn RenderDisplayList>;
            let style = StyleNode::new_new_style_id(TextStyle::Button) as Rc<dyn RdlNode>;
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&style));
            let justify = JustifyNode::new(TextJustify::Center) as Rc<dyn RdlNode>;
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&justify));
            RichText::read_infocard(infocard, &list);
            rich_text.append(&list);
            list.delete();
        }
    }
}

impl LinkTree<dyn Window3D> for RichTextWireButtonControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for RichTextWireButtonControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::wire_button_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::wire_button_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::wire_static_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::wire_static_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::wire_static_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::wire_button_control_update(self)
    }
    fn on_mouse_enter(&self, mouse: Vector) {
        crate::interface::wire_button_control_on_mouse_enter(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        crate::interface::wire_button_control_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::wire_button_control_on_mouse_button(self, mouse_event)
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
        crate::interface::wire_static_control_draw(self)
    }
}

impl WindowControl for RichTextWireButtonControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        crate::interface::wire_button_control_show_tool_tip(self)
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        crate::interface::wire_static_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        crate::interface::wire_static_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        crate::interface::wire_static_control_set_selected(self, selected)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::wire_static_control_handle_message(self, message, sender, value)
    }
}

impl WireStaticControl for RichTextWireButtonControl {
    fn wire_static_control_base(&self) -> &WireStaticControlBase {
        &self.base.base
    }
    fn wire_static_control_rc(&self) -> Rc<dyn WireStaticControl> {
        self.rc()
    }
}

impl WireButtonControl for RichTextWireButtonControl {
    fn wire_button_control_base(&self) -> &WireButtonControlBase {
        &self.base
    }
    fn wire_button_control_rc(&self) -> Rc<dyn WireButtonControl> {
        self.rc()
    }
}

impl IDataViewOwner for RichTextWireButtonControl {}
