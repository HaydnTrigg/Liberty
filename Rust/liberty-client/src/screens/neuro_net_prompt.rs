use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextEditWindowBase;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWireButtonControl;
use crate::interface::StaticSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window_control_handle_command;
use crate::interface::window3_d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::PromptAnswer;
use crate::screens::PromptKind;
use crate::screens::PromptSetup;
use crate::screens::add_node;
use crate::screens::append_style;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::justify_node;
use crate::screens::same_object;
use crate::screens::show_node;
use crate::screens::style_node;
use crate::screens::styled_list;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::StringId;
use liberty_game::common::TextJustify;
use liberty_game::common::TextSpanNode;
use liberty_game::common::TextStyle;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetPrompt {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub answer: RefCell<Option<Rc<Cell<PromptAnswer>>>>,
    pub entered_text: RefCell<Option<Rc<RefCell<String>>>>,
    pub kind: Cell<PromptKind>,
    pub text: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub edit_box: RefCell<Option<Rc<dyn RichTextEditWindow>>>,
    pub close_button: RefCell<Option<Rc<dyn ButtonControl>>>,
    pub second_button: RefCell<Option<Rc<RichTextWireButtonControl>>>,
    pub first_button: RefCell<Option<Rc<RichTextWireButtonControl>>>,
}

impl NeuroNetPrompt {
    pub fn new() -> Rc<Self> {
        WindowManager::set_modal_count(WindowManager::modal_count() + 1);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            answer: RefCell::new(None),
            entered_text: RefCell::new(None),
            kind: Cell::new(PromptKind::default()),
            text: RefCell::new(None),
            edit_box: RefCell::new(None),
            close_button: RefCell::new(None),
            second_button: RefCell::new(None),
            first_button: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_text(&self, ids: StringId, style: TextStyle) {
        if let Some(text) = current(&self.text)
            && ids != StringId::None
        {
            let list = styled_list(style);
            if RichText::read_infocard(ids, &list) {
                text.clear();
                text.append(&list);
            }
            list.delete();
        }
    }
    pub fn set_text_list(&self, list: &Rc<dyn RenderDisplayList>, style: TextStyle) {
        if let Some(text) = current(&self.text) {
            text.clear();
            show_node(&text, style_node(style));
            text.append(list);
        }
    }
    pub fn set_choice(&self, choice_index: i32, list: &Rc<dyn RenderDisplayList>) {
        let button = match choice_index {
            0 => current(&self.first_button),
            1 => current(&self.second_button),
            _ => None,
        };
        let Some(button) = button else {
            return;
        };
        let button_text = button.required_rich_text();
        button_text.clear();
        show_node(&button_text, style_node(TextStyle::Button));
        show_node(&button_text, justify_node(TextJustify::Center));
        button_text.append(list);
    }
    pub fn close(&self, answer: PromptAnswer) {
        if let (Some(edit_box), Some(entered_text)) =
            (current(&self.edit_box), current(&self.entered_text))
        {
            let mut text = String::new();
            edit_box.get_text(&mut text, 1024);
            *entered_text.borrow_mut() = text;
        }
        if let Some(cell) = current(&self.answer) {
            cell.set(answer);
        }
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
}

impl LinkTree<dyn Window3D> for NeuroNetPrompt {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetPrompt {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        WindowManager::set_modal_count(WindowManager::modal_count() - 1);
        WindowManager::set_focus(None);
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !window3_d_setup(self, parent, None) {
            return false;
        }
        Mouse::set_cursor(Some("Arrow"), false);
        let kind = Window3DBase::require_setup::<PromptSetup>(setup).kind();
        self.kind.set(kind);
        self.create_static(
            Some("PromptFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\errorexplanation.cmp"),
                position: Vector::new(0.0, 0.0, -1.7),
                hardpoint: None,
                size: GeneralDialogs::ORIGIN,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let text_position = Vector::new(
            GeneralDialogs::PROMPT_TEXT_X,
            GeneralDialogs::PROMPT_TEXT_Y,
            -1.0,
        );
        let text = self.create_rich_text(
            Some("PromptText"),
            GeneralDialogs::PROMPT_TEXT_WIDTH,
            GeneralDialogs::PROMPT_TEXT_HEIGHT,
            text_position,
            true,
        );
        *self.text.borrow_mut() = Some(text);
        if kind == PromptKind::TextEntry {
            let edit_box = create_window::<RichTextEditWindowBase>(
                "PromptEdit",
                "RichTextEditWin",
                Some(&self.window3_d_rc()),
                None,
            );
            *self.edit_box.borrow_mut() =
                edit_box.map(|edit_box| edit_box as Rc<dyn RichTextEditWindow>);
        }
        if let Some(edit_box) = current(&self.edit_box) {
            edit_box.set_size(
                GeneralDialogs::PROMPT_EDIT_WIDTH,
                GeneralDialogs::PROMPT_EDIT_HEIGHT,
            );
            edit_box.set_position(Vector::new(
                GeneralDialogs::PROMPT_EDIT_X,
                GeneralDialogs::PROMPT_EDIT_Y,
                -1.0,
            ));
            edit_box.base_rich_text_window_base().outline.set(false);
            edit_box.set_password(true);
            edit_box.set_use_style(true);
            edit_box.set_ime(false);
            let edit_base = edit_box.rich_text_edit_window_base();
            append_style(&edit_base.style, TextStyle::Text);
            edit_base
                .prefix
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();
            add_node(&edit_base.prefix, justify_node(TextJustify::Center));
            add_node(&edit_base.prefix, TextSpanNode::new(" ", -1));
            edit_box.rebuild();
            edit_box.focus();
        }
        let first_tip = if kind == PromptKind::TextEntry {
            GeneralDialogs::IDS_OK_TIP
        } else {
            StringId::None
        };
        let make_button = |name: &str, x: f32, tip: StringId, ids: StringId| {
            let (position, size) = (Vector::new(x, -0.065, -1.0), Vector::new(0.05, 0.017, 0.0));
            Some(self.create_rich_text_button(
                Some(name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position,
                    size,
                    white: false,
                    tool_tip: tip,
                    command: UserCommand::None,
                    sides: None,
                },
                ids,
            ))
        };
        match kind {
            PromptKind::TextEntry => {
                *self.first_button.borrow_mut() =
                    make_button("PromptOk", 0.0, first_tip, ResourceStrings::IDS_OK)
            }
            PromptKind::YesNo => {
                *self.first_button.borrow_mut() =
                    make_button("PromptYes", -0.07, first_tip, ResourceStrings::IDS_YES);
                *self.second_button.borrow_mut() =
                    make_button("PromptNo", 0.07, StringId::None, ResourceStrings::IDS_NO);
            }
            PromptKind::Choice => {
                *self.first_button.borrow_mut() =
                    make_button("PromptYes", -0.07, first_tip, StringId::None);
                *self.second_button.borrow_mut() =
                    make_button("PromptNo", 0.07, StringId::None, StringId::None);
            }
        }
        let close_button = self.create_button_control(
            Some("PromptExit"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.345, 0.105, -1.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        *self.close_button.borrow_mut() = Some(close_button);
        self.window3_d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3_d_base()
            .layer
            .set(GeneralDialogs::DIALOG_LAYER);
        match kind {
            PromptKind::YesNo => {
                self.add(UserCommand::Yes);
                self.add(UserCommand::No);
                self.add(UserCommand::Cancel);
            }
            PromptKind::Choice => self.add(UserCommand::Cancel),
            PromptKind::TextEntry => {}
        }
        WindowManager::set_focus(Some(self.window3_d_rc()));
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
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
        match command {
            WindowCommand::EditEntered => {
                self.close(PromptAnswer::Yes);
                return true;
            }
            WindowCommand::EditCancelled => {
                self.close(PromptAnswer::No);
                return true;
            }
            _ => {}
        }
        window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetPrompt {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vector) {
        GeneralDialogs::show_dialog_at(&self.window_control_rc(), offset);
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            let choice = self.kind.get() == PromptKind::Choice;
            if same_object(sender, current(&self.close_button).as_ref()) {
                self.close(PromptAnswer::No);
            } else if same_object(sender, current(&self.second_button).as_ref()) {
                self.close(if choice {
                    PromptAnswer::SecondChoice
                } else {
                    PromptAnswer::No
                });
            } else if same_object(sender, current(&self.first_button).as_ref()) {
                self.close(if choice {
                    PromptAnswer::FirstChoice
                } else {
                    PromptAnswer::Yes
                });
            }
        }
        false
    }
}

impl IDataViewOwner for NeuroNetPrompt {}

impl EventIHandler for NeuroNetPrompt {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Yes => {
                self.close(PromptAnswer::Yes);
                true
            }
            UserCommand::Cancel | UserCommand::No => {
                self.close(PromptAnswer::No);
                true
            }
            _ => false,
        }
    }
}
