use crate::ClientMain;
use crate::common::ModelLoader;
use crate::common::PipelineVertex;
use crate::common::PrimitiveBuilder;
use crate::common::PrimitiveBuilderBase;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::common::utf16_length;
use crate::interface::BaseRichTextWindow;
use crate::interface::EventIHandler;
use crate::interface::InterfaceColors;
use crate::interface::RichText;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextWindow;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::screens::ChatTextInputDisplay;
use crate::screens::MessageWindow;
use crate::screens::NeuroNetGroupControl;
use crate::screens::Player;
use crate::screens::add_node;
use crate::screens::append_style;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::find_window;
use crate::screens::justify_node;
use crate::screens::reference_node;
use crate::screens::same_object;
use crate::screens::text_node;
use indexmap::IndexMap;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::BinaryRdlReader;
use liberty_game::common::BinaryRdlWriter;
use liberty_game::common::ClientId;
use liberty_game::common::GameMode;
use liberty_game::common::ObjectId;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlReader;
use liberty_game::common::RdlWriter;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextLayout;
use liberty_game::common::StringId;
use liberty_game::common::StyleCollection;
use liberty_game::common::SystemId;
use liberty_game::common::TextAttributesNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextRenderAttributes;
use liberty_game::common::TextSpanNode;
use liberty_game::common::TextStyle;
use liberty_game::common::Universe;
use liberty_game::server::ChatId;
use liberty_game::server::GroupMessage;
use liberty_game::server::GroupMessageType;
use liberty_graphics::TextureAddress;
use liberty_graphics::textures::TextureLease;
use liberty_graphics::textures::TextureSet;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::hash::Hash;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CHAT_LOG_FALLBACK_LINE: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
    static CHAT_CHAT_LOG: RefCell<Option<Rc<ChatChatLog>>> = const { RefCell::new(None) };
    static CHAT_SYSTEM_NAMES: RefCell<Option<Rc<ChatNameCache<SystemId>>>> = const { RefCell::new(None) };
    static CHAT_SHIP_NAMES: RefCell<Option<Rc<ChatNameCache<ArchetypeId>>>> = const { RefCell::new(None) };
    static CHAT_BASE_NAMES: RefCell<Option<Rc<ChatNameCache<BaseId>>>> = const { RefCell::new(None) };
    static CHAT_GROUP_MEMBERS: RefCell<Option<Rc<ChatGroupMembers>>> = const { RefCell::new(None) };
    static CHAT_MESSAGE_WINDOW: RefCell<Option<Rc<MessageWindow>>> = const { RefCell::new(None) };
    static CHAT_GROUP_CONTROL: RefCell<Option<Rc<NeuroNetGroupControl>>> = const { RefCell::new(None) };
    static CHAT_MESSAGE_WINDOW_SHOWN: Cell<bool> = const { Cell::new(false) };
    static CHAT_MESSAGE_OF_THE_DAY_VERSION: Cell<i32> = const { Cell::new(0) };
    static CHAT_CHAT_TARGET: Cell<ChatId> = Cell::new(ChatId::default());
    static CHAT_MESSAGE_OF_THE_DAY: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
    static CHAT_PREFIXES: Rc<ChatChatPrefixes> = ChatChatPrefixes::new();
}

pub type ChatGroupRowComparer = fn(&ChatGroupRow, &ChatGroupRow) -> i32;

pub struct Chat;

impl Chat {
    const CHAT_STYLES: [ChatChatStyle; 23] = [
        ChatChatStyle::new(TextStyle::PlayerName, 0x10, 0xFFFFFF),
        ChatChatStyle::new(TextStyle::Console, 0x16, 0x1DBF3B),
        ChatChatStyle::new(TextStyle::Universe, 0x00, 0xFFFFFF),
        ChatChatStyle::new(TextStyle::System, 0x00, 0xE0C387),
        ChatChatStyle::new(TextStyle::Local, 0x00, 0x1DBF3B),
        ChatChatStyle::new(TextStyle::Private, 0x02, 0x1DBF3B),
        ChatChatStyle::new(TextStyle(0xE784), 0x01, 0xFFFFFF),
        ChatChatStyle::new(TextStyle::Notice, 0x01, 0x1D1DBF),
        ChatChatStyle::new(TextStyle::Group, 0x00, 0xFD7EFF),
        ChatChatStyle::new(TextStyle(0x66B7), 0x01, 0x52EAF5),
        ChatChatStyle::new(TextStyle(0x2B34), 0x06, 0x52EAF5),
        ChatChatStyle::new(TextStyle(0x66AC), 0x00, 0xFFFFFF),
        ChatChatStyle::new(TextStyle::Button, 0x08, 0xE0C387),
        ChatChatStyle::new(TextStyle::Title, 0x18, 0xE0C387),
        ChatChatStyle::new(TextStyle::Subtitle, 0x18, 0xE0C387),
        ChatChatStyle::new(TextStyle::Column, 0x08, 0xE0C387),
        ChatChatStyle::new(TextStyle::ColumnSorted, 0x08, 0x52EAF5),
        ChatChatStyle::new(TextStyle::Row, 0x00, 0xE0C387),
        ChatChatStyle::new(TextStyle::RowSelected, 0x00, 0x52EAF5),
        ChatChatStyle::new(TextStyle::RowInactive, 0x00, 0xB6B6B6),
        ChatChatStyle::new(TextStyle::ListValue, 0x08, 0xE0C387),
        ChatChatStyle::new(TextStyle::SelectedValue, 0x08, 0x52EAF5),
        ChatChatStyle::new(TextStyle::InactiveValue, 0x08, 0xB6B6B6),
    ];
    pub const COLUMN_TITLES: [StringId; 4] = [
        StringId(0x6002E),
        StringId(0x6002D),
        StringId(0x6002F),
        StringId(0x60030),
    ];
    pub const COLUMN_POSITIONS: [f32; 4] = [0.0, 0.086143, 0.163329, 0.234];
    pub const MESSAGE_POSITION_DEFAULT: Vector = Vector::new(-0.51, 0.25, -1.0);
    pub const MESSAGE_POSITION_TRADING: Vector = Vector::new(-0.275, 0.045, -1.0);
    pub const GROUP_BUTTON_SIZE: Vector = Vector::new(0.089, 0.021, 0.0);
    pub const ACCEPT_POSITION: Vector = Vector::new(-0.11, -0.03, 0.0);
    pub const DECLINE_POSITION: Vector = Vector::new(0.12, -0.03, 0.0);
    pub const LEAVE_POSITION: Vector = Vector::new(0.0, -0.1, 0.0);
    pub const COLOR_UNIVERSE: Rgba = Rgba {
        r: 255,
        g: 255,
        b: 255,
        a: 255,
    };
    pub const COLOR_GROUP: Rgba = Rgba {
        r: 255,
        g: 126,
        b: 253,
        a: 255,
    };
    pub const COLOR_INPUT_BACKGROUND: Rgba = Rgba {
        r: 0,
        g: 0,
        b: 128,
        a: 176,
    };
    pub const ASCENDING_COMPARERS: [ChatGroupRowComparer; 4] = [
        Self::compare_name,
        Self::compare_group_id,
        Self::compare_rank,
        Self::compare_system,
    ];
    pub const DESCENDING_COMPARERS: [ChatGroupRowComparer; 4] = [
        Self::compare_name_descending,
        Self::compare_group_id_descending,
        Self::compare_rank_descending,
        Self::compare_system_descending,
    ];
    pub const IDS_TIP_SYSTEM: StringId = StringId(7030);
    pub const IDS_TIP_LOCAL: StringId = StringId(7031);
    pub const IDS_TIP_GROUP: StringId = StringId(7032);
    pub const IDS_TIP_CONSOLE: StringId = StringId(7052);
    pub const IDS_TIP_PRIVATE_LIST: StringId = StringId(7028);
    pub const IDS_TIP_HISTORY: StringId = StringId(7036);
    pub const IDS_TIP_ACCEPT: StringId = StringId(7040);
    pub const IDS_TIP_DECLINE: StringId = StringId(7041);
    pub const IDS_TIP_LEAVE: StringId = StringId(7042);
    pub const IDS_TIP_REQUEST: StringId = StringId(7043);
    pub const COLUMN_COUNT: i32 = 4;
    pub const MESSAGE_WIDTH_DEFAULT: f32 = 1.0;
    pub const MESSAGE_HEIGHT_DEFAULT: f32 = 0.39;
    pub const MESSAGE_WIDTH_TRADING: f32 = 0.56;
    pub const MESSAGE_HEIGHT_TRADING: f32 = 0.39;
    pub const INPUT_WIDTH: f32 = 0.46;
    pub const INPUT_HEIGHT: f32 = 0.065;
    pub const INPUT_X: f32 = -0.23;
    pub const INPUT_Y: f32 = -0.265;
    pub const HISTORY_X: f32 = -0.05;
    pub const HISTORY_Y: f32 = 0.215;
    pub const HISTORY_WIDTH: f32 = 0.46;
    pub const HISTORY_HEIGHT: f32 = 0.335;
    pub const TITLE_HEIGHT: f32 = 0.03;
    pub const LIST_X: f32 = -0.45;
    pub const LIST_WIDTH: f32 = 0.35;
    pub const BROADCAST_Y: f32 = 0.215;
    pub const BROADCAST_HEIGHT: f32 = 0.05;
    pub const PRIVATE_Y: f32 = 0.11000001;
    pub const PRIVATE_HEIGHT: f32 = 0.235;
    pub const BROADCAST_ROWS: i32 = 2;
    pub const PRIVATE_ROWS: i32 = 11;
    pub const REQUEST_X: f32 = -0.23;
    pub const REQUEST_Y: f32 = 0.2;
    pub const REQUEST_WIDTH: f32 = 0.46;
    pub const REQUEST_HEIGHT: f32 = 0.15;
    pub const ATTENTION_TITLE_HEIGHT: f32 = 0.035;
    pub const CHAT_TEXTURE_DIRECTORY: &str = "Interface\\NeuroNet\\Chat\\";
    pub const REQUEST_TIMEOUT_MILLISECONDS: u32 = 20000;
    pub const IDS_NEW_PLAYER: StringId = StringId(393298);
    pub const IDS_DEPARTING_PLAYER: StringId = StringId(393299);
    pub const IDS_NEW_AFFILIATION: StringId = StringId(393295);
    pub const IDS_LOST_AFFILIATION: StringId = StringId(393296);
    pub const IDS_SYSTEM_CHANNEL: StringId = StringId(393277);
    pub const IDS_GROUP_CHANNEL: StringId = StringId(393270);
    pub const IDS_CONSOLE_CHANNEL: StringId = StringId(393269);
    pub const MAX_MESSAGE_LENGTH: i32 = 80;
    pub const PLAYER_COLUMN: u32 = 0;
    pub const GROUP_COLUMN: u32 = 1;
    pub const RANK_COLUMN: u32 = 2;
    pub const SYSTEM_COLUMN: u32 = 3;
    pub fn chat_log() -> Option<Rc<ChatChatLog>> {
        CHAT_CHAT_LOG.with(current)
    }
    pub fn system_names() -> Option<Rc<ChatNameCache<SystemId>>> {
        CHAT_SYSTEM_NAMES.with(current)
    }
    pub fn group_members() -> Option<Rc<ChatGroupMembers>> {
        CHAT_GROUP_MEMBERS.with(current)
    }
    pub fn message_window() -> Option<Rc<MessageWindow>> {
        CHAT_MESSAGE_WINDOW.with(current)
    }
    pub fn group_control() -> Option<Rc<NeuroNetGroupControl>> {
        CHAT_GROUP_CONTROL.with(current)
    }
    pub fn clear_group_control() {
        CHAT_GROUP_CONTROL.with(|cell| *cell.borrow_mut() = None);
    }
    pub fn message_window_shown() -> bool {
        CHAT_MESSAGE_WINDOW_SHOWN.with(Cell::get)
    }
    pub fn message_of_the_day_version() -> i32 {
        CHAT_MESSAGE_OF_THE_DAY_VERSION.with(Cell::get)
    }
    pub fn chat_target() -> ChatId {
        CHAT_CHAT_TARGET.with(Cell::get)
    }
    pub fn message_of_the_day() -> Rc<dyn RenderDisplayList> {
        CHAT_MESSAGE_OF_THE_DAY.with(Rc::clone)
    }
    pub fn prefixes() -> Rc<ChatChatPrefixes> {
        CHAT_PREFIXES.with(Rc::clone)
    }
    pub fn required_members() -> Rc<ChatGroupMembers> {
        Self::group_members().expect("The chat is not set up.")
    }
    fn rebuild_chat_log() {
        if let Some(log) = Self::chat_log() {
            log.rebuild();
        }
    }
    pub fn remove_member(player: ClientId, announce: bool) {
        let id = ChatId::new_client(player);
        let Some(members) = Self::group_members() else {
            return;
        };
        let Some(name) = members.find_name(id) else {
            return;
        };
        if announce {
            let line = Self::new_log_line();
            add_node(&line, reference_node(&Self::prefixes().departing_player));
            Self::append_nodes(&line, &name);
            Self::rebuild_chat_log();
        }
        members.remove(id);
    }
    pub fn get_message_of_the_day() -> Rc<dyn RenderDisplayList> {
        Self::message_of_the_day()
    }
    pub fn set_message_of_the_day(text: &str) {
        let message_of_the_day = Self::message_of_the_day();
        message_of_the_day
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_text(text, utf16_length(text), &message_of_the_day, false);
        CHAT_MESSAGE_OF_THE_DAY_VERSION.with(|version| version.set(version.get() + 1));
    }
    pub fn reset() {
        if GameMode::is_single_player() {
            return;
        }
        if let Some(control) = Self::group_control() {
            control.reset();
        }
        if let Some(members) = Self::group_members() {
            members.remove_players();
        }
        CHAT_MESSAGE_WINDOW_SHOWN.with(|shown| shown.set(false));
        if let Some(window) = Self::message_window() {
            window.hide();
        }
        Self::set_input_open(false);
        if let Some(log) = Self::chat_log() {
            log.clear();
        }
        Self::set_chat_target(ChatId::system());
    }
    pub fn get_member_name(client: ChatId) -> Option<Rc<dyn RenderDisplayList>> {
        Self::group_members()?.find_name(client)
    }
    pub fn set_message_window_layout(trading: bool) {
        let Some(window) = Self::message_window() else {
            return;
        };
        if trading {
            window.move_to(Self::MESSAGE_POSITION_TRADING);
            window.set_size(Self::MESSAGE_WIDTH_TRADING, Self::MESSAGE_HEIGHT_TRADING);
        } else {
            window.move_to(Self::MESSAGE_POSITION_DEFAULT);
            window.set_size(Self::MESSAGE_WIDTH_DEFAULT, Self::MESSAGE_HEIGHT_DEFAULT);
        }
    }
    pub fn add_trade_request(ship: ObjectId) {
        if let Some(control) = Self::group_control() {
            control.add_trade_request(ship);
        }
    }
    pub fn remove_trade_request(ship: ObjectId) {
        let Some(control) = Self::group_control() else {
            return;
        };
        let index = control
            .requests
            .borrow()
            .iter()
            .position(|request| request.from(ship));
        if let Some(index) = index {
            control.requests.borrow_mut().remove(index);
            control.show_first_request();
        }
    }
    pub fn create_message_window() {
        if Self::message_window().is_some() {
            return;
        }
        let Some(log) = Self::chat_log() else {
            return;
        };
        let Some(window) = create_window::<MessageWindow>("MsgWin", "MsgWin", None, None) else {
            return;
        };
        CHAT_MESSAGE_WINDOW.with(|cell| *cell.borrow_mut() = Some(window.clone()));
        window.move_to(Self::MESSAGE_POSITION_DEFAULT);
        window.set_size(Self::MESSAGE_WIDTH_DEFAULT, Self::MESSAGE_HEIGHT_DEFAULT);
        window.set_text(Some(log.recent_lines.clone()));
        window.show();
        window.base_rich_text_window_base().outline.set(false);
        window.set_vertical_align(RichTextAlignment::Bottom);
        window.set_auto_scroll_bar(false);
    }
    pub fn destroy_message_window() {
        if let Some(window) = Self::message_window() {
            WindowManager::destroy(Some(&window.window3_d_rc()));
            CHAT_MESSAGE_WINDOW.with(|cell| *cell.borrow_mut() = None);
        }
    }
    pub fn get_system_name(system: SystemId) -> Rc<dyn RenderDisplayList> {
        Self::system_names()
            .expect("The chat is not set up.")
            .get(system)
    }
    pub fn get_ship_name(ship: ArchetypeId) -> Rc<dyn RenderDisplayList> {
        CHAT_SHIP_NAMES
            .with(current)
            .expect("The chat is not set up.")
            .get(ship)
    }
    pub fn get_base_name(base: BaseId) -> Rc<dyn RenderDisplayList> {
        CHAT_BASE_NAMES
            .with(current)
            .expect("The chat is not set up.")
            .get(base)
    }
    pub fn send_group_message(r#type: GroupMessageType, player: ClientId) {
        if let Some(server) = ClientMain::with_chat_server(current) {
            let bytes = GroupMessage {
                r#type,
                client: player,
            }
            .to_bytes();
            server.submit_chat(
                ChatId::new_client(Player::client_id()),
                bytes.len() as u32,
                Some(bytes),
                ChatId::group_control(),
                None,
            );
        }
    }
    pub fn new_log_line() -> Rc<dyn RenderDisplayList> {
        match Self::chat_log() {
            Some(log) => log.new_line(),
            None => CHAT_LOG_FALLBACK_LINE.with(Rc::clone),
        }
    }
    pub fn rebuild_log() {
        Self::rebuild_chat_log();
    }
    pub fn register_styles() {
        for style in Self::CHAT_STYLES {
            StyleCollection::set_style_attributes(
                style.id,
                &TextRenderAttributes::new_new_flags_new_color(style.font, style.color),
            );
        }
        let attributes = TextRenderAttributes::new_new_flags_new_color(0x00, 0);
        let set_color = |color: Rgba| {
            attributes.set_r(color.r);
            attributes.set_g(color.g);
            attributes.set_b(color.b);
        };
        set_color(InterfaceColors::light_blue_alpha());
        StyleCollection::set_style_attributes(TextStyle::Text, &attributes);
        StyleCollection::set_style_attributes(TextStyle::Body, &attributes);
        attributes.set_flags(0x28);
        StyleCollection::set_style_attributes(TextStyle::LargeText, &attributes);
        attributes.set_flags(0x01);
        StyleCollection::set_style_attributes(TextStyle::Heading, &attributes);
        attributes.set_flags(0x00);
        set_color(InterfaceColors::yellow());
        StyleCollection::set_style_attributes(TextStyle::Highlight, &attributes);

        let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        let heading = TextRenderAttributes::new_new_flags_new_color(0x08, 0xE0C387);
        add_node(
            &list,
            TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                &heading, 0xFFFFFFFF, 0,
            ),
        );
        add_node(&list, justify_node(TextJustify::Center));
        StyleCollection::set_style(TextStyle::CenteredHeading, &list);
    }
    pub fn startup() {
        CHAT_SYSTEM_NAMES.with(|cell| {
            *cell.borrow_mut() = Some(ChatNameCache::new(Self::try_get_system_name_ids))
        });
        CHAT_SHIP_NAMES.with(|cell| {
            *cell.borrow_mut() = Some(ChatNameCache::new(Self::try_get_ship_name_ids))
        });
        CHAT_BASE_NAMES.with(|cell| {
            *cell.borrow_mut() = Some(ChatNameCache::new(Self::try_get_base_name_ids))
        });
        CHAT_CHAT_LOG.with(|cell| *cell.borrow_mut() = Some(ChatChatLog::new(32, 32, 10000)));
        CHAT_CHAT_TARGET.with(|cell| cell.set(ChatId::system()));

        let prefixes = Self::prefixes();
        Self::read_text(
            &prefixes.new_player,
            TextStyle::Notice,
            Self::IDS_NEW_PLAYER,
            "DEBUG - New player:",
        );
        Self::read_text(
            &prefixes.departing_player,
            TextStyle::Notice,
            Self::IDS_DEPARTING_PLAYER,
            "DEBUG - Departing player:",
        );
        Self::read_text(
            &prefixes.new_affiliation,
            TextStyle::Notice,
            Self::IDS_NEW_AFFILIATION,
            "DEBUG - New affiliation:",
        );
        Self::read_text(
            &prefixes.lost_affiliation,
            TextStyle::Notice,
            Self::IDS_LOST_AFFILIATION,
            "DEBUG - Lost affiliation:",
        );

        let members = ChatGroupMembers::new();
        CHAT_GROUP_MEMBERS.with(|cell| *cell.borrow_mut() = Some(members.clone()));
        members.add_name(ChatId::system(), Self::IDS_SYSTEM_CHANNEL);
        members.add_name(ChatId::group(), Self::IDS_GROUP_CHANNEL);
        members.add_name(ChatId::console(), Self::IDS_CONSOLE_CHANNEL);
        let control =
            create_window::<NeuroNetGroupControl>("NN_GroupControl", "NN_GroupControl", None, None);
        CHAT_GROUP_CONTROL.with(|cell| *cell.borrow_mut() = control.clone());
        if let Some(control) = control {
            control.move_to(Vector::new(0.0, 0.0, -1.0));
            control.hide();
        }
    }
    pub fn shutdown() {
        if let Some(control) = Self::group_control() {
            WindowManager::destroy(Some(&control.window3_d_rc()));
            Self::clear_group_control();
        }
        Self::destroy_message_window();
        CHAT_GROUP_MEMBERS.with(|cell| *cell.borrow_mut() = None);
        if let Some(log) = Self::chat_log() {
            log.delete();
        }
        CHAT_CHAT_LOG.with(|cell| *cell.borrow_mut() = None);
        CHAT_SYSTEM_NAMES.with(|cell| *cell.borrow_mut() = None);
        CHAT_SHIP_NAMES.with(|cell| *cell.borrow_mut() = None);
        CHAT_BASE_NAMES.with(|cell| *cell.borrow_mut() = None);
    }
    pub fn send(line: &Rc<dyn RenderDisplayList>, recipient: ChatId) {
        let mut buffer = vec![0u8; 1024];
        let size = buffer.len() as u32;
        let mut written = 0;
        if BinaryRdlWriter::new().write_buffer(line, &mut buffer, size, &mut written)
            && let Some(server) = ClientMain::with_chat_server(current)
        {
            server.submit_chat(
                ChatId::new_client(Player::client_id()),
                written,
                Some(buffer),
                recipient,
                None,
            );
        }
    }
    pub fn send_text(text: &str, recipient: ChatId) {
        let line: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        add_node(&line, text_node(text));
        Self::send(&line, recipient);
    }
    pub fn receive(from: ChatId, rdl: &[u8], size: u32) {
        if from == ChatId::group_control() {
            if let Some(control) = Self::group_control() {
                control.receive(rdl, size);
            }
            return;
        }
        let line = Self::new_log_line();
        if !BinaryRdlReader::new().read_buffer(&line, rdl, size) {
            Self::drop_log_line(&line);
            Log::notice("Failed to decode a chat message!");
            return;
        }
        Self::rebuild_chat_log();
    }
    pub fn show_message_window(show: bool) {
        CHAT_MESSAGE_WINDOW_SHOWN.with(|shown| shown.set(show));
        if let Some(window) = Self::message_window() {
            if show {
                window.show();
            } else {
                window.hide();
            }
        }
    }
    pub fn add_member(name: Option<&str>, player: ClientId, announce: bool) {
        let name_node = || text_node(name.expect("The player has no name."));
        if let Some(members) = Self::group_members() {
            let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
            add_node(&list, name_node());
            members.add(ChatId::new_client(player), &list);
        }
        if announce {
            let line = Self::new_log_line();
            add_node(&line, reference_node(&Self::prefixes().new_player));
            add_node(&line, name_node());
            Self::rebuild_chat_log();
        }
    }
    fn change_member(client: ClientId, change: impl FnOnce(&ChatGroupMember)) {
        if let Some(members) = Self::group_members()
            && let Some(member) = members.find(ChatId::new_client(client))
        {
            change(&member);
            members.count_change();
        }
    }
    pub fn set_member_group_id(client: ClientId, group_id: u32) {
        Self::change_member(client, |member| member.group_id.set(group_id as i32));
    }
    pub fn set_member_rank(client: ClientId, rank: u32) {
        Self::change_member(client, |member| member.rank.set(rank as i32));
    }
    pub fn set_member_system(client: ClientId, system: SystemId) {
        Self::change_member(client, |member| member.system.set(system));
    }
    pub fn chat_time() -> u32 {
        liberty_platform::clock::tick_count() / 1000 * 1000
    }
    pub fn append_nodes(list: &Rc<dyn RenderDisplayList>, other: &Rc<dyn RenderDisplayList>) {
        for node in current(&other.render_display_list_base().nodes) {
            let copy = RdlEntry::duplicate(&node);
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(copy);
        }
    }
    pub fn read_text(
        list: &Rc<dyn RenderDisplayList>,
        style: TextStyle,
        infocard_ids: StringId,
        fallback: &str,
    ) {
        if style != TextStyle::None {
            append_style(list, style);
        }
        if RichText::read_infocard(infocard_ids, list) {
            RichText::remove_last_paragraph(list);
        } else {
            add_node(list, justify_node(TextJustify::Center));
            add_node(list, text_node(fallback));
        }
    }
    fn try_get_system_name_ids(id: SystemId) -> Option<StringId> {
        Universe::get_system(id).map(|system| system.get_name())
    }
    fn try_get_ship_name_ids(id: ArchetypeId) -> Option<StringId> {
        Archetype::get_ship(id).map(|ship| ship.archetype_root_base().ids_name.get())
    }
    fn try_get_base_name_ids(id: BaseId) -> Option<StringId> {
        Universe::get_base(id).map(|base| base.get_name())
    }
    pub fn group_has_players() -> bool {
        Self::group_control().is_some_and(|control| !control.group_players.borrow().is_empty())
    }
    pub fn drop_log_line(line: &Rc<dyn RenderDisplayList>) {
        if let Some(log) = Self::chat_log() {
            log.remove(line);
        }
    }
    pub fn set_input_open(open: bool) {
        let input = find_window::<ChatTextInputDisplay>("CTID");
        if open {
            let input = match input {
                Some(input) => input,
                None => {
                    let Some(input) = create_window::<ChatTextInputDisplay>(
                        "CTID",
                        "ChatTextInputDisplay",
                        None,
                        None,
                    ) else {
                        return;
                    };
                    input.move_to(Vector::new(Self::INPUT_X, Self::INPUT_Y, -1.0));
                    input
                }
            };
            input.set_target(Self::chat_target());
            input.focus();
            input.set_max_length(Self::MAX_MESSAGE_LENGTH);
            input.rich_text_window_base().wrap.set(true);
            input.base_rich_text_window_base().follow_end.set(true);
        } else if let Some(input) = input {
            input.clear_text();
            input.unfocus(true);
        }
    }
    pub fn set_chat_target(id: ChatId) {
        CHAT_CHAT_TARGET.with(|cell| cell.set(id));
        if let Some(input) = find_window::<ChatTextInputDisplay>("CTID") {
            input.set_target(id);
            input.rebuild();
        }
    }
    pub fn add_log_line(prefix: &Rc<dyn RenderDisplayList>, text: &str) {
        let line = Self::new_log_line();
        add_node(&line, reference_node(prefix));
        add_node(&line, text_node(text));
        Self::rebuild_chat_log();
    }
    fn compare_name(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        RichTextLayout::compare_text(&left.member.name, &right.member.name, false)
    }
    fn compare_group_id(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        left.member
            .group_id
            .get()
            .wrapping_sub(right.member.group_id.get())
    }
    fn compare_rank(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        left.member.rank.get().wrapping_sub(right.member.rank.get())
    }
    fn compare_system(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        RichTextLayout::compare_text(
            &Self::get_system_name(left.member.system.get()),
            &Self::get_system_name(right.member.system.get()),
            false,
        )
    }
    fn compare_name_descending(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        Self::compare_name(left, right).wrapping_neg()
    }
    fn compare_group_id_descending(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        Self::compare_group_id(right, left)
    }
    fn compare_rank_descending(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        Self::compare_rank(right, left)
    }
    fn compare_system_descending(left: &ChatGroupRow, right: &ChatGroupRow) -> i32 {
        Self::compare_system(left, right).wrapping_neg()
    }
}

#[derive(Clone, Copy)]
pub struct ChatChatStyle {
    pub id: TextStyle,
    pub font: u8,
    pub color: u32,
}

impl ChatChatStyle {
    const fn new(id: TextStyle, font: u8, color: u32) -> Self {
        Self { id, font, color }
    }
}

pub struct ChatChatLine {
    pub text: Rc<dyn RenderDisplayList>,
    pub time: Cell<u32>,
}

impl ChatChatLine {
    pub fn new() -> Rc<Self> {
        Rc::new(Self {
            text: RenderDisplayListBase::new_rc(),
            time: Cell::new(0),
        })
    }
    pub fn reset(&self) {
        self.text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        self.time.set(0);
    }
    pub fn delete(&self) {
        self.text.delete();
    }
}

pub struct ChatChatText {
    pub change_count: Cell<i32>,
    pub list: Rc<dyn RenderDisplayList>,
}

impl ChatChatText {
    pub fn new() -> Rc<Self> {
        Rc::new(Self {
            change_count: Cell::new(0),
            list: RenderDisplayListBase::new_rc(),
        })
    }
    fn count_change(&self) {
        self.change_count.set(self.change_count.get() + 1);
    }
    fn add_line(&self, line: &ChatChatLine) {
        add_node(&self.list, reference_node(&line.text));
        add_node(&self.list, ParagraphNode::new());
    }
    fn clear(&self) {
        self.list
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
    }
    pub fn delete(&self) {
        self.list.delete();
    }
}

pub struct ChatChatLog {
    pub whole_log: Rc<ChatChatText>,
    pub recent_lines: Rc<ChatChatText>,
    pub oldest_recent_time: Cell<u32>,
    pub max_age_milliseconds: u32,
    pub max_lines: i32,
    lines: RefCell<Vec<Rc<ChatChatLine>>>,
    spare: RefCell<Vec<Rc<ChatChatLine>>>,
}

impl ChatChatLog {
    pub fn new(line_count: i32, max_lines: i32, max_age_milliseconds: u32) -> Rc<Self> {
        Rc::new(Self {
            whole_log: ChatChatText::new(),
            recent_lines: ChatChatText::new(),
            oldest_recent_time: Cell::new(0),
            max_age_milliseconds,
            max_lines,
            lines: RefCell::new(Vec::new()),
            spare: RefCell::new((0..line_count).map(|_| ChatChatLine::new()).collect()),
        })
    }
    pub fn new_line(&self) -> Rc<dyn RenderDisplayList> {
        if self.spare.borrow().is_empty() {
            self.drop_oldest();
        }
        let line = self.spare.borrow_mut().remove(0);
        line.reset();
        line.time.set(Chat::chat_time());
        let text = line.text.clone();
        self.lines.borrow_mut().push(line);
        text
    }
    fn retire(&self, index: usize) {
        let line = self.lines.borrow_mut().remove(index);
        line.reset();
        self.spare.borrow_mut().push(line);
    }
    pub fn remove(&self, text: &Rc<dyn RenderDisplayList>) {
        let index = self
            .lines
            .borrow()
            .iter()
            .position(|line| same_object(Some(&line.text), Some(text)));
        if let Some(index) = index {
            self.retire(index);
        }
    }
    pub fn rebuild(&self) {
        self.rebuild_whole_log();
        self.rebuild_recent();
    }
    pub fn rebuild_whole_log(&self) {
        self.whole_log.clear();
        for line in self.lines.borrow().iter() {
            self.whole_log.add_line(line);
        }
        self.whole_log.count_change();
    }
    pub fn rebuild_recent(&self) {
        let now = Chat::chat_time();
        self.oldest_recent_time.set(now);
        let lines = self.lines.borrow();
        let mut count = 0;
        let mut first_recent = lines.len();
        while first_recent > 0 {
            let line = &lines[first_recent - 1];
            if now.wrapping_sub(line.time.get()) > self.max_age_milliseconds
                || count > self.max_lines
            {
                break;
            }
            self.oldest_recent_time.set(line.time.get());
            count += 1;
            first_recent -= 1;
        }
        if count > 0
            || !self
                .recent_lines
                .list
                .render_display_list_base()
                .nodes
                .borrow()
                .is_empty()
        {
            self.recent_lines.clear();
            self.recent_lines.count_change();
        }
        for line in &lines[first_recent..] {
            self.recent_lines.add_line(line);
        }
    }
    pub fn clear(&self) {
        let lines = std::mem::take(&mut *self.lines.borrow_mut());
        for line in &lines {
            line.reset();
        }
        self.spare.borrow_mut().extend(lines);
        self.rebuild();
    }
    fn drop_oldest(&self) {
        if !self.lines.borrow().is_empty() {
            self.retire(0);
            self.rebuild();
        }
    }
    pub fn delete(&self) {
        for line in self.spare.borrow().iter().chain(self.lines.borrow().iter()) {
            line.delete();
        }
        self.recent_lines.delete();
        self.whole_log.delete();
    }
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub struct ChatChatIdGreater(pub ChatId);

impl Ord for ChatChatIdGreater {
    fn cmp(&self, other: &Self) -> Ordering {
        other.0.value().cmp(&self.0.value())
    }
}

impl PartialOrd for ChatChatIdGreater {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub struct ChatChatIdLess(pub ChatId);

impl Ord for ChatChatIdLess {
    fn cmp(&self, other: &Self) -> Ordering {
        self.0.value().cmp(&other.0.value())
    }
}

impl PartialOrd for ChatChatIdLess {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

pub struct ChatGroupMember {
    pub name: Rc<dyn RenderDisplayList>,
    pub group_id: Cell<i32>,
    pub rank: Cell<i32>,
    pub system: Cell<SystemId>,
}

impl ChatGroupMember {
    pub fn new() -> Rc<Self> {
        Rc::new(Self {
            name: RenderDisplayListBase::new_rc(),
            group_id: Cell::new(0),
            rank: Cell::new(0),
            system: Cell::new(SystemId::default()),
        })
    }
}

#[derive(Default)]
pub struct ChatGroupMembers {
    members: RefCell<BTreeMap<ChatChatIdGreater, Rc<ChatGroupMember>>>,
    pub change_count: Cell<i32>,
}

impl ChatGroupMembers {
    pub fn new() -> Rc<Self> {
        Rc::new(Self::default())
    }
    fn count_change(&self) {
        self.change_count.set(self.change_count.get() + 1);
    }
    pub fn entries(&self) -> Vec<(ChatId, Rc<ChatGroupMember>)> {
        self.members
            .borrow()
            .iter()
            .map(|(id, member)| (id.0, member.clone()))
            .collect()
    }
    pub fn add(&self, id: ChatId, name: &Rc<dyn RenderDisplayList>) {
        match self.find(id) {
            None => {
                let member = ChatGroupMember::new();
                self.members
                    .borrow_mut()
                    .insert(ChatChatIdGreater(id), member.clone());
                member.name.copy_from(name);
                self.count_change();
                Log::notice("Channel add successful.");
            }
            Some(member) => {
                Log::notice("Channel add attempted on existing channel. Modifying instead.");
                member.name.copy_from(name);
                member.group_id.set(0);
                member.rank.set(0);
                member.system.set(SystemId::none());
                self.count_change();
            }
        }
    }
    pub fn add_name(&self, id: ChatId, ids_name: StringId) {
        let name: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        if RichText::read_infocard(ids_name, &name) {
            self.add(id, &name);
        }
    }
    pub fn remove(&self, id: ChatId) {
        let removed = self.members.borrow_mut().remove(&ChatChatIdGreater(id));
        if removed.is_some() {
            self.count_change();
        }
    }
    pub fn remove_players(&self) {
        self.members
            .borrow_mut()
            .retain(|id, _| id.0.is_channel || id.0 == ChatId::console());
        self.count_change();
    }
    pub fn has(&self, id: ChatId) -> bool {
        self.members.borrow().contains_key(&ChatChatIdGreater(id))
    }
    pub fn find_name(&self, id: ChatId) -> Option<Rc<dyn RenderDisplayList>> {
        self.find(id).map(|member| member.name.clone())
    }
    pub fn find(&self, id: ChatId) -> Option<Rc<ChatGroupMember>> {
        self.members.borrow().get(&ChatChatIdGreater(id)).cloned()
    }
    pub fn ids(&self) -> Vec<ChatId> {
        self.members.borrow().keys().map(|id| id.0).collect()
    }
}

#[derive(Clone)]
pub struct ChatGroupRow {
    pub id: ChatId,
    pub member: Rc<ChatGroupMember>,
}

pub struct ChatNameCache<TId> {
    lookup: fn(TId) -> Option<StringId>,
    names: RefCell<IndexMap<TId, Rc<dyn RenderDisplayList>>>,
}

impl<TId: Copy + Eq + Hash> ChatNameCache<TId> {
    pub fn new(lookup: fn(TId) -> Option<StringId>) -> Rc<Self> {
        Rc::new(Self {
            lookup,
            names: RefCell::new(IndexMap::new()),
        })
    }
    pub fn get(&self, id: TId) -> Rc<dyn RenderDisplayList> {
        if let Some(entry) = self.names.borrow().get(&id) {
            return entry.clone();
        }
        let entry: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        self.names.borrow_mut().insert(id, entry.clone());
        if !(self.lookup)(id).is_some_and(|ids_name| RichText::read_infocard(ids_name, &entry)) {
            entry.render_display_list_base().nodes.borrow_mut().clear();
            add_node(&entry, TextSpanNode::new("????", -1));
        }
        entry
    }
}

#[derive(Clone, Copy)]
pub struct ChatTradeRequest {
    pub time: u32,
    pub requester: ChatId,
    pub ship: ObjectId,
}

impl ChatTradeRequest {
    pub fn from(&self, id: ObjectId) -> bool {
        self.ship != ObjectId::none() && self.ship == id
    }
}

pub struct ChatChatImage {
    pub name: &'static str,
    pub loaded: Cell<bool>,
    pub library: RefCell<TextureSet>,
    pub texture: RefCell<TextureLease>,
    pub repeat_width: Cell<f32>,
    pub repeat_height: Cell<f32>,
}

impl ChatChatImage {
    pub fn new(name: &'static str) -> Rc<Self> {
        Rc::new(Self {
            name,
            loaded: Cell::new(false),
            library: RefCell::new(TextureSet::none()),
            texture: RefCell::new(TextureLease::none()),
            repeat_width: Cell::new(0.0),
            repeat_height: Cell::new(0.0),
        })
    }
    pub fn delete(&self) {
        self.texture.borrow().dispose();
        self.library.borrow().dispose();
    }
    pub fn load(&self) {
        if *self.library.borrow() == TextureSet::none() {
            let library = ModelLoader::load_texture_library(Some(&format!(
                "{}chat.txm",
                Chat::CHAT_TEXTURE_DIRECTORY
            )));
            *self.library.borrow_mut() = library;
        }
        let texture = RenderHost::textures()
            .borrow_mut()
            .acquire_crc(DacomCrc::compute(self.name.as_bytes()));
        self.loaded.set(texture != TextureLease::none());
        *self.texture.borrow_mut() = texture;
    }
    pub fn draw(&self, transform: Transform, width: f32, height: f32) {
        let (repeat_width, repeat_height) = (self.repeat_width.get(), self.repeat_height.get());
        if repeat_width == 0.0 || repeat_height == 0.0 || !self.loaded.get() {
            return;
        }
        let texture = self.texture.borrow().texture();
        {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            MaterialStates::flat_blend(pipeline.states());
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            pipeline.stage(0).address_u = TextureAddress::Wrap;
            pipeline.stage(0).address_v = TextureAddress::Wrap;
            if texture.frame_count() > 0 {
                pipeline.set_texture(0, &texture.frame(0).texture());
            }
            pipeline.set_model_view_transform(&transform);
        }
        let color = Chat::COLOR_INPUT_BACKGROUND;
        let builder =
            PrimitiveBuilderBase::<PipelineVertex>::new_rc(Some(RenderHost::pipeline()), 128);
        builder.color4ub(color.r, color.g, color.b, color.a);
        builder.begin(PrimitiveMode::Quads);
        builder.tex_coord2f(0.0, height / repeat_height);
        builder.vertex2f(0.0, 0.0);
        builder.tex_coord2f(width / repeat_width, height / repeat_height);
        builder.vertex2f(width, 0.0);
        builder.tex_coord2f(width / repeat_width, 0.0);
        builder.vertex2f(width, -height);
        builder.tex_coord2f(0.0, 0.0);
        builder.vertex2f(0.0, -height);
        builder.end();
        builder.delete();
    }
}

pub struct ChatChatPrefixes {
    pub new_player: Rc<dyn RenderDisplayList>,
    pub departing_player: Rc<dyn RenderDisplayList>,
    pub new_affiliation: Rc<dyn RenderDisplayList>,
    pub lost_affiliation: Rc<dyn RenderDisplayList>,
}

impl ChatChatPrefixes {
    pub fn new() -> Rc<Self> {
        Rc::new(Self {
            new_player: RenderDisplayListBase::new_rc(),
            departing_player: RenderDisplayListBase::new_rc(),
            new_affiliation: RenderDisplayListBase::new_rc(),
            lost_affiliation: RenderDisplayListBase::new_rc(),
        })
    }
}

pub struct ChatChatHandler {
    pub this: Weak<Self>,
}

impl ChatChatHandler {
    pub fn new() -> Rc<Self> {
        let handler = Rc::new_cyclic(|this| Self { this: this.clone() });
        handler.add(UserCommand::Chat);
        handler
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EventIHandler for ChatChatHandler {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::Chat
            && !GameMode::is_single_player()
            && Chat::message_window_shown()
        {
            Chat::set_input_open(true);
            return true;
        }
        false
    }
}
