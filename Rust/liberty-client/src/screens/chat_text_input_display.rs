use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::KeyMapState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextEditWindowBase;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowSize;
use crate::interface::rich_text_edit_window_delete;
use crate::interface::rich_text_edit_window_draw;
use crate::interface::rich_text_edit_window_handle;
use crate::interface::rich_text_edit_window_handle_key;
use crate::interface::rich_text_edit_window_update;
use crate::interface::rich_text_window_setup;
use crate::screens::Chat;
use crate::screens::ChatChatImage;
use crate::screens::ChatGroupMembers;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::add_node;
use crate::screens::append_style;
use crate::screens::current;
use crate::screens::text_node;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_game::server::ChatId;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ChatTextInputDisplay {
    pub this: Weak<Self>,
    pub base: RichTextEditWindowBase,
    pub members: RefCell<Option<Rc<ChatGroupMembers>>>,
    pub members_changes: Cell<i32>,
    pub background: Rc<ChatChatImage>,
    pub target: Cell<ChatId>,
    pub system_name: Rc<dyn RenderDisplayList>,
    pub local_name: Rc<dyn RenderDisplayList>,
    pub group_name: Rc<dyn RenderDisplayList>,
    pub console_name: Rc<dyn RenderDisplayList>,
    pub universe_name: Rc<dyn RenderDisplayList>,
}

impl ChatTextInputDisplay {
    pub const IDS_SYSTEM: StringId = StringId(393275);
    pub const IDS_LOCAL: StringId = StringId(393274);
    pub const IDS_GROUP: StringId = StringId(393273);
    pub const IDS_CONSOLE: StringId = StringId(393272);
    pub const IDS_UNIVERSE: StringId = StringId(393276);
    pub fn new() -> Rc<Self> {
        let list = || -> Rc<dyn RenderDisplayList> { RenderDisplayListBase::new_rc() };
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RichTextEditWindowBase::new(),
            members: RefCell::new(None),
            members_changes: Cell::new(0),
            background: ChatChatImage::new("ChatBackground"),
            target: Cell::new(ChatId::new()),
            system_name: list(),
            local_name: list(),
            group_name: list(),
            console_name: list(),
            universe_name: list(),
        });
        window
            .base_rich_text_window_base()
            .initialize_tip(window.clone());
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn members(&self) -> Rc<ChatGroupMembers> {
        current(&self.members).expect("The chat input has no members.")
    }
    pub fn next_target(&self) {
        let mut next = ChatId::new();
        let own_id = ChatId::new_client(Player::client_id());
        let target = self.target.get();
        if target == ChatId::system() {
            next = self
                .members()
                .ids()
                .into_iter()
                .find(|&id| !id.is_channel && id != own_id)
                .unwrap_or_else(ChatId::system);
        } else if target == ChatId::group() {
            next = ChatId::system();
        } else {
            let ids = self.members().ids();
            if let Some(index) = ids.iter().position(|&id| id == target) {
                next = ids[index + 1..]
                    .iter()
                    .copied()
                    .find(|&id| id != own_id)
                    .unwrap_or_else(ChatId::group);
            }
        }
        if next == ChatId::group() && !Chat::group_has_players() {
            next = ChatId::system();
        }
        self.set_target(next);
    }
    pub fn previous_target(&self) {
        let own_id = ChatId::new_client(Player::client_id());
        let target = self.target.get();
        let last_player = |ids: &[ChatId]| {
            ids.iter()
                .rev()
                .copied()
                .take_while(|id| !id.is_channel)
                .find(|&id| id != own_id)
                .unwrap_or_else(ChatId::system)
        };
        let mut previous = if target == ChatId::system() && Chat::group_has_players() {
            ChatId::group()
        } else {
            let ids = self.members().ids();
            if target == ChatId::group() || target == ChatId::system() {
                last_player(&ids)
            } else {
                ids.iter()
                    .position(|&id| id == target)
                    .map_or_else(ChatId::system, |index| last_player(&ids[..index]))
            }
        };
        if previous == ChatId::group() && !Chat::group_has_players() {
            previous = ChatId::system();
        }
        self.set_target(previous);
    }
    pub fn set_target(&self, id: ChatId) {
        let mut text = " ";
        let (style, name, color) = if id == ChatId::system() {
            (
                TextStyle::System,
                Some(self.system_name.clone()),
                InterfaceColors::light_blue(),
            )
        } else if id == ChatId::local() {
            (
                TextStyle::Local,
                Some(self.local_name.clone()),
                InterfaceColors::green(),
            )
        } else if id == ChatId::group() {
            (
                TextStyle::Group,
                Some(self.group_name.clone()),
                Chat::COLOR_GROUP,
            )
        } else if id == ChatId::universe() {
            (
                TextStyle::Universe,
                Some(self.universe_name.clone()),
                Chat::COLOR_UNIVERSE,
            )
        } else if id == ChatId::console() {
            (
                TextStyle::Console,
                Some(self.console_name.clone()),
                InterfaceColors::green(),
            )
        } else {
            let name = match current(&self.members) {
                Some(members) => members.find_name(id),
                None => {
                    text = " ????";
                    None
                }
            };
            (TextStyle::Private, name, InterfaceColors::green())
        };
        self.set_outline_color(color);
        self.target.set(id);
        let prefix = &self.base.prefix;
        prefix.render_display_list_base().nodes.borrow_mut().clear();
        append_style(prefix, style);
        add_node(prefix, text_node(text));
        if let Some(name) = name {
            Chat::append_nodes(prefix, &name);
        }
        add_node(prefix, text_node("->"));
        self.base
            .style
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        append_style(&self.base.style, style);
    }
}

impl LinkTree<dyn Window3D> for ChatTextInputDisplay {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ChatTextInputDisplay {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.universe_name.delete();
        self.console_name.delete();
        self.group_name.delete();
        self.local_name.delete();
        self.system_name.delete();
        self.background.delete();
        rich_text_edit_window_delete(self);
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let result = rich_text_window_setup(self, parent, None);
        let base = self.base_rich_text_window_base();
        base.outline.set(true);
        self.background.repeat_width.set(0.08);
        self.background.repeat_height.set(0.05333333);
        base.width.set(Chat::INPUT_WIDTH);
        base.height.set(Chat::INPUT_HEIGHT);
        Chat::read_text(
            &self.system_name,
            TextStyle::None,
            Self::IDS_SYSTEM,
            "DEBUG - system",
        );
        Chat::read_text(
            &self.local_name,
            TextStyle::None,
            Self::IDS_LOCAL,
            "DEBUG - local",
        );
        Chat::read_text(
            &self.group_name,
            TextStyle::None,
            Self::IDS_GROUP,
            "DEBUG - group",
        );
        Chat::read_text(
            &self.console_name,
            TextStyle::None,
            Self::IDS_CONSOLE,
            "DEBUG - console",
        );
        Chat::read_text(
            &self.universe_name,
            TextStyle::None,
            Self::IDS_UNIVERSE,
            "DEBUG - universe",
        );
        if let Some(members) = Chat::group_members() {
            *self.members.borrow_mut() = Some(members);
        }
        self.set_use_style(true);
        self.set_target(ChatId::system());
        self.rebuild();
        let (half_width, half_height) = (base.width.get() * 0.5, base.height.get() * 0.5);
        self.window_control_base()
            .size
            .set(WindowSize::new_x_y_z(half_width, half_height, 0.0));
        self.window_control_base()
            .mouse_area_offset
            .set(Vector::new(half_width, half_height, 0.0));
        self.window3_d_base().z_order.set(7);
        self.window3_d_base().layer.set(NeuroNet::TOP_LAYER);
        result
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if let Some(members) = current(&self.members)
            && self.members_changes.get() != members.change_count.get()
        {
            if !members.has(self.target.get()) {
                Chat::set_chat_target(ChatId::system());
                self.rebuild();
            }
            self.members_changes.set(members.change_count.get());
        }
        rich_text_edit_window_update(self);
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
        NeuroNet::flush_controls();
        if !self.background.loaded.get() {
            self.background.load();
        }
        let base = self.base_rich_text_window_base();
        self.background.draw(
            self.window3_d_base().transform.get(),
            base.width.get(),
            base.height.get(),
        );
        rich_text_edit_window_draw(self);
    }
}

impl WindowControl for ChatTextInputDisplay {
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

impl BaseRichTextWindow for ChatTextInputDisplay {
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

impl RichTextWindow for ChatTextInputDisplay {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        &self.base.base
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl RichTextEditWindow for ChatTextInputDisplay {
    fn rich_text_edit_window_base(&self) -> &RichTextEditWindowBase {
        &self.base
    }
    fn rich_text_edit_window_rc(&self) -> Rc<dyn RichTextEditWindow> {
        self.rc()
    }
    fn on_focus(&self) {
        EventIHandler::add(self, UserCommand::Pause);
    }
    fn on_unfocus(&self) {
        EventIHandler::remove(self, UserCommand::Pause);
    }
    fn handle_key(&self, state: &Rc<dyn KeyMapState>) -> bool {
        let key_state = state.key_map_state_base();
        if key_state.down.get() && self.window3_d_base().active.get() {
            match key_state.key.get() {
                VirtualKey::Return => {
                    if self.get_length() > 0 {
                        Chat::send(&self.base.text, self.target.get());
                    }
                    self.clear_text();
                    Chat::set_input_open(false);
                    return true;
                }
                VirtualKey::Escape => {
                    self.clear_text();
                    Chat::set_input_open(false);
                    return true;
                }
                VirtualKey::Up => {
                    self.previous_target();
                    self.rebuild();
                    return true;
                }
                VirtualKey::Down => {
                    self.next_target();
                    self.rebuild();
                    return true;
                }
                _ => {}
            }
        }
        rich_text_edit_window_handle_key(self, state)
    }
}

impl IDataViewOwner for ChatTextInputDisplay {}

impl EventIHandler for ChatTextInputDisplay {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Pause {
            return rich_text_edit_window_handle(self, event);
        }
        self.clear_text();
        Chat::set_input_open(false);
        KeyMap::send_event(UserCommand::Pause, false);
        true
    }
}
