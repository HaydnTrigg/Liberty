use crate::common::ObjectHandle;
use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::UIPage;
use crate::interface::UIPageTextMessageButtonParameters;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::base_rich_text_window_draw;
use crate::interface::base_rich_text_window_move_to;
use crate::interface::rich_text_window_delete;
use crate::interface::rich_text_window_setup;
use crate::interface::same_window;
use crate::interface::window_control_turn_to;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::JustifyNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextAttributesNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderAttributes;
use liberty_game::common::TextStyle;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UI_TEXT_MESSAGE_BUTTON_NORMAL_ATTRIBUTES: Rc<TextRenderAttributes> = UITextMessageButton::initial_normal_attributes();
    static UI_TEXT_MESSAGE_BUTTON_DISABLED_ATTRIBUTES: Rc<TextRenderAttributes> = UITextMessageButton::initial_disabled_attributes();
}

pub struct UITextMessageButton {
    pub this: Weak<Self>,
    pub base: RichTextWindowBase,
    pub enabled: Cell<bool>,
    pub box_width: Cell<f32>,
    pub box_height: Cell<f32>,
    pub message: Cell<i32>,
    pub text: Rc<dyn RenderDisplayList>,
    pub attributes: Rc<TextRenderAttributes>,
}

impl UITextMessageButton {
    pub const DEFAULT_BUTTON_MODEL: &str = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
    fn initial_normal_attributes() -> Rc<TextRenderAttributes> {
        TextRenderAttributes::new_new_flags_new_color(8, 0xE0C387)
    }
    pub fn normal_attributes() -> Rc<TextRenderAttributes> {
        UI_TEXT_MESSAGE_BUTTON_NORMAL_ATTRIBUTES.with(Clone::clone)
    }
    fn initial_disabled_attributes() -> Rc<TextRenderAttributes> {
        TextRenderAttributes::new_new_flags_new_color(8, 0x808080)
    }
    pub fn disabled_attributes() -> Rc<TextRenderAttributes> {
        UI_TEXT_MESSAGE_BUTTON_DISABLED_ATTRIBUTES.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        let button = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RichTextWindowBase::new(),
            enabled: Cell::new(false),
            box_width: Cell::new(0.0),
            box_height: Cell::new(0.0),
            message: Cell::new(0),
            text: RenderDisplayListBase::new_rc(),
            attributes: TextRenderAttributes::new(),
        });
        button.base.base.initialize_tip(button.clone());
        button
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn rebuild(&self) {
        self.clear();
        self.append_node(&(JustifyNode::new(TextJustify::Center) as Rc<dyn RdlNode>));
        self.append_node(&(StyleNode::new_new_style_id(TextStyle::Button) as Rc<dyn RdlNode>));
        self.append_node(
            &(TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                &self.attributes,
                0xFFFFFF00,
                0,
            ) as Rc<dyn RdlNode>),
        );
        self.append_node(&(RdlReferenceNode::new(self.text.clone()) as Rc<dyn RdlNode>));
    }
}

impl LinkTree<dyn Window3D> for UITextMessageButton {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UITextMessageButton {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.text.delete();
        rich_text_window_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::base_rich_text_window_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        let center = self.window3_d_base().transform.get().orientation
            * Vector::new(
                self.box_width.get() * 0.5,
                self.box_height.get() * -0.5,
                0.0,
            )
            + position;
        let scale = -1.0 / position.z;
        let offset_cell = &self.window_control_base().offset;
        let mut offset = offset_cell.get();
        offset.x = center.x * scale - position.x;
        offset.y = center.y * scale - position.y;
        offset.z = -1.0 - position.z;
        offset_cell.set(offset);
        base_rich_text_window_move_to(self, position);
    }
    fn turn_to(&self, orientation: Matrix3) {
        window_control_turn_to(self, orientation);
        let object = &self.window_control_base().object;
        if object.is_valid() {
            let identity = Matrix3::identity();
            let instance = object.base.instance.borrow().clone();
            if let Some(instance) = &instance {
                instance.set_orientation(identity);
            }
            let instance = object.base.instance.borrow().clone();
            if let Some(instance) = &instance {
                instance.update_joints();
            }
        }
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let button_parameters = setup.map(|setup| {
            UIPage::cast_parameters::<UIPageTextMessageButtonParameters>(
                setup.clone() as Rc<dyn Any>
            )
        });

        let result = rich_text_window_setup(self, parent, None);
        self.enabled.set(true);
        self.attributes.copy_from(&Self::normal_attributes());
        if let Some(button_parameters) = &button_parameters {
            let window = self.base_rich_text_window_base();
            let size = &button_parameters.base.base;
            self.box_width.set(size.width.get());
            window.width.set(size.width.get());
            self.box_height.set(size.height.get());
            window.height.set(size.height.get());
            if button_parameters.ids.get() != StringId::None {
                RichText::read_infocard(button_parameters.ids.get(), &self.text);
            } else {
                let text = button_parameters.base.text.borrow().clone();
                let node = TextNode::new_new_text_length(&text, -1) as Rc<dyn RdlNode>;
                self.text
                    .render_display_list_base()
                    .nodes
                    .borrow_mut()
                    .push(RdlEntry::new(&node));
            }
            self.message.set(button_parameters.message.get());
        }
        self.set_vertical_align(RichTextAlignment::Center);

        let model = button_parameters
            .as_ref()
            .and_then(|button_parameters| button_parameters.model.borrow().clone());
        if let Some(model) = model
            && model != "<none>"
        {
            if model == "<default>" {
                self.set_model(Self::DEFAULT_BUTTON_MODEL.to_string(), None);
            } else {
                self.set_model(model, None);
            }
        }
        self.rebuild();
        result
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::rich_text_window_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_enter(&self, _mouse: Vector) {
        if self.enabled.get() {
            InterfaceSound::play_rollover();
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.r#type.get() == WindowEventType::Pressed
            && mouse_event.key.get() == KeyMap::KEY_BUTTON0
            && self.enabled.get()
        {
            if let Some(parent) = self.window3_d_base().parent() {
                parent.handle_command(
                    WindowCommand::TextMessageButtonClicked,
                    None,
                    self.message.get(),
                );
            }
            return true;
        }
        false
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
        let mouse_over = same_window(
            WindowManager::mouse_over().as_ref(),
            Some(&self.window3_d_rc()),
        );
        let blink = InterfaceColors::blink_color(InterfaceColors::yellow());
        let attributes = &self.attributes;
        if self.enabled.get() {
            if mouse_over {
                if attributes.r() != blink.r
                    || attributes.g() != blink.g
                    || attributes.b() != blink.b
                {
                    attributes.set_r(blink.r);
                    attributes.set_g(blink.g);
                    attributes.set_b(blink.b);
                    self.rebuild();
                }
            } else if attributes.color() != Self::normal_attributes().color() {
                attributes.copy_from(&Self::normal_attributes());
                self.rebuild();
            }
        } else if attributes.color() != Self::disabled_attributes().color() {
            attributes.copy_from(&Self::disabled_attributes());
            self.rebuild();
        }

        base_rich_text_window_draw(self);
    }
}

impl WindowControl for UITextMessageButton {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for UITextMessageButton {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        crate::interface::rich_text_window_layout_lines(self)
    }
}

impl RichTextWindow for UITextMessageButton {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        &self.base
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl IDataViewOwner for UITextMessageButton {}
