use crate::common::ResourceStrings;
use crate::interface::BaseRichTextWindow;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::TableToolTipMode;
use crate::interface::UIFastTable;
use crate::interface::UIFastTableCountedRowData;
use crate::interface::UIFastTableCountedRowDataBase;
use crate::interface::UIFastTableCreate;
use crate::interface::UIFastTableRow;
use crate::interface::UIScrollTable;
use crate::interface::UITableState;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_handle_command;
use crate::interface::window_control_handle_message;
use crate::interface::window_control_on_close;
use crate::interface::window3_d_setup;
use crate::screens::Chat;
use crate::screens::ChatChatIdLess;
use crate::screens::ChatGroupMember;
use crate::screens::ChatGroupMembers;
use crate::screens::ChatGroupRow;
use crate::screens::MessageWindow;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::add_node;
use crate::screens::append_style;
use crate::screens::as_window;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::justify_node;
use crate::screens::reference_node;
use crate::screens::same_object;
use crate::screens::show_node;
use crate::screens::size_to_model;
use crate::screens::text_node;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ImageNode;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::TextJustify;
use liberty_game::common::TextRenderContext;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::TextStyle;
use liberty_game::server::ChatId;
use liberty_platform::ListSort;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ChatControl {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub members_changes: Cell<i32>,
    pub history_title_text: Rc<dyn RenderDisplayList>,
    pub broadcast_title_text: Rc<dyn RenderDisplayList>,
    pub private_title_text: Rc<dyn RenderDisplayList>,
    pub none_text: Rc<dyn RenderDisplayList>,
    pub column_titles: Vec<Rc<dyn RenderDisplayList>>,
    pub group_icon: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub system_icon: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub inactive_icon: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub up_pip: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub down_pip: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub sort_column: Cell<u32>,
    pub ascending: Cell<[bool; 4]>,
    pub members: RefCell<Option<Rc<ChatGroupMembers>>>,
    pub history: RefCell<Option<Rc<MessageWindow>>>,
    pub history_title: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub broadcast_title: RefCell<Option<Rc<dyn RichTextWindow>>>,
    broadcast_list: RefCell<Option<Rc<UIScrollTable>>>,
    private_list: RefCell<Option<Rc<UIScrollTable>>>,
    pub close_button: RefCell<Option<Rc<dyn ButtonControl>>>,
    private_title: RefCell<Option<Rc<dyn RichTextWindow>>>,
}

impl ChatControl {
    pub const IDS_BROADCAST_TITLE: StringId = StringId(393260);
    pub const IDS_HISTORY_TITLE: StringId = StringId(393266);
    pub const IDS_PRIVATE_TITLE: StringId = StringId(393267);
    pub const IDS_NONE: StringId = StringId(393300);
    pub fn new() -> Rc<Self> {
        let list = || -> Rc<dyn RenderDisplayList> { RenderDisplayListBase::new_rc() };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            members_changes: Cell::new(0),
            history_title_text: list(),
            broadcast_title_text: list(),
            private_title_text: list(),
            none_text: list(),
            column_titles: (0..Chat::COLUMN_COUNT).map(|_| list()).collect(),
            group_icon: RefCell::new(None),
            system_icon: RefCell::new(None),
            inactive_icon: RefCell::new(None),
            up_pip: RefCell::new(None),
            down_pip: RefCell::new(None),
            sort_column: Cell::new(Chat::GROUP_COLUMN),
            ascending: Cell::new([false; 4]),
            members: RefCell::new(None),
            history: RefCell::new(None),
            history_title: RefCell::new(None),
            broadcast_title: RefCell::new(None),
            broadcast_list: RefCell::new(None),
            private_list: RefCell::new(None),
            close_button: RefCell::new(None),
            private_title: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn history(&self) -> Rc<MessageWindow> {
        current(&self.history).expect("The chat window has no history.")
    }
    pub fn private_title(&self) -> Rc<dyn RichTextWindow> {
        current(&self.private_title).expect("The chat window has no private title.")
    }

    pub fn broadcast_list(&self) -> Rc<UIScrollTable> {
        current(&self.broadcast_list).expect("The chat window has no broadcast list.")
    }
    pub fn private_list(&self) -> Rc<UIScrollTable> {
        current(&self.private_list).expect("The chat window has no private list.")
    }
    fn cell(table: &Rc<UIScrollTable>, row: u32, column: u32) -> Option<Rc<dyn RenderDisplayList>> {
        let mut cell = None;
        if table.get_cell(row, column, &mut cell) {
            cell
        } else {
            None
        }
    }
    fn start_cell(cell: &Rc<dyn RenderDisplayList>, justify: TextJustify, style: TextStyle) {
        cell.render_display_list_base().nodes.borrow_mut().clear();
        add_node(cell, justify_node(justify));
        append_style(cell, style);
    }
    fn blank_row(table: &Rc<UIScrollTable>, row: u32, line: bool) {
        let row = table.require_row(row);
        row.highlight.set(false);
        row.selectable.set(false);
        row.line.set(line);
    }
    fn create_table(
        &self,
        name: &str,
        y: f32,
        height: f32,
        rows: i32,
        columns: i32,
        fill: fn(&Self, i32, i32),
    ) -> Option<Rc<UIScrollTable>> {
        let create = UIFastTableCreate::new();
        create.base.base.width.set(Chat::LIST_WIDTH);
        create.base.base.height.set(height);
        create.base.rows.set(rows as u32);
        create.base.columns.set(columns as u32);
        let setup: Rc<dyn IWindowSetup> = create;
        let table = create_window::<UIScrollTable>(
            name,
            "UIScrollTable",
            Some(&self.window3_d_rc()),
            Some(&setup),
        )?;
        table.set_position(Vector::new(Chat::LIST_X, y, 0.0));
        table.set_line_color(InterfaceColors::light_blue_alpha());
        let base = table.ui_fast_table_base();
        base.resize_columns.set(false);
        base.single_line.set(true);
        table.set_border(false, false, false, true);
        base.selection_bar.set(false);
        table.base_rich_text_window_base().has_tip.set(true);
        table.set_scroll_distance(table.base_rich_text_window_base().margin.get() * 4.0);
        let this = self.this.clone();
        table.set_callback(Some(Rc::new(move |first_row, count| {
            if let Some(this) = this.upgrade() {
                fill(&this, first_row, count);
            }
        })));
        for row_index in 0..rows {
            if let Some(row) = table.get_row(row_index as u32) {
                let row_data = ChatControlRowData::new(ChatId::system());
                row.data.copy_from(Some(row_data.clone()));
                row_data.release();
            }
        }
        Some(table)
    }
    pub fn refresh(&self) {
        self.update_ranges();
        let private_list = self.private_list();
        self.fill_private(
            private_list.get_first_row(),
            private_list.get_row_count() as i32,
        );
        let broadcast_list = self.broadcast_list();
        self.fill_broadcast(
            broadcast_list.get_first_row(),
            broadcast_list.get_row_count() as i32,
        );
    }
    pub fn open(&self) {
        if let Some(parent) = self.window3_d_base().parent() {
            self.move_to(parent.window3_d_base().transform.get().translation);
        }
        self.refresh();
        self.show();
        let history = self.history();
        history.update();
        history.layout();
        history.scroll_to_end();
        if let Some(window) = Chat::message_window() {
            window.hide();
        }
    }
    pub fn select(&self, table: &Rc<UIScrollTable>) {
        let mut id = ChatId::system();
        let mut row = 0;
        if table.get_selection(&mut row)
            && let Some(row_data) = ChatControlRowData::get(&table.require_row(row))
        {
            id = row_data.id.get();
        }
        if id != Chat::chat_target() {
            Chat::set_chat_target(id);
            self.refresh();
        }
    }
    pub fn fill_broadcast(&self, first_row: i32, count: i32) {
        let Some(members) = current(&self.members) else {
            return;
        };
        let target = Chat::chat_target();
        let rows: Vec<(ChatId, Rc<ChatGroupMember>)> = members
            .entries()
            .into_iter()
            .filter(|(id, _)| id.is_channel)
            .collect();
        let list = self.broadcast_list();
        list.clear_selection();
        let mut row_index = 0;
        while first_row + row_index < rows.len() as i32 && row_index < count {
            let (id, member) = &rows[(first_row + row_index) as usize];
            let id = *id;
            let row_number = row_index as u32;
            row_index += 1;
            let Some(cell) = Self::cell(&list, row_number, 0) else {
                continue;
            };
            let mut enabled = true;
            Self::start_cell(
                &cell,
                TextJustify::Left,
                if id == target {
                    TextStyle::RowSelected
                } else {
                    TextStyle::Private
                },
            );
            if id != target {
                append_style(
                    &cell,
                    if id == ChatId::system() {
                        TextStyle::System
                    } else if id == ChatId::local() {
                        TextStyle::Local
                    } else if id == ChatId::group() {
                        TextStyle::System
                    } else if id == ChatId::console() {
                        TextStyle::Console
                    } else if id == ChatId::universe() {
                        TextStyle::Universe
                    } else {
                        TextStyle::Private
                    },
                );
                if id == ChatId::group() && Chat::group_control().is_some() {
                    enabled = Chat::group_has_players();
                }
            }
            let tip = if id == ChatId::system() {
                Chat::IDS_TIP_SYSTEM
            } else if id == ChatId::local() {
                Chat::IDS_TIP_LOCAL
            } else if id == ChatId::group() {
                Chat::IDS_TIP_GROUP
            } else if id == ChatId::console() {
                Chat::IDS_TIP_CONSOLE
            } else {
                StringId::None
            };
            if let Some(row_tip) = list.get_row_tip(row_number) {
                row_tip.text_id.set(tip);
            }
            if !enabled {
                append_style(&cell, TextStyle::RowInactive);
            }
            add_node(&cell, text_node("  "));
            if !enabled {
                add_node(
                    &cell,
                    ImageNode::new_new_image(current(&self.inactive_icon)),
                );
            } else if id == ChatId::system() {
                add_node(&cell, ImageNode::new_new_image(current(&self.system_icon)));
            } else if id == ChatId::group() {
                add_node(&cell, ImageNode::new_new_image(current(&self.group_icon)));
            }
            add_node(&cell, text_node("  "));
            Chat::append_nodes(&cell, &member.name);
            let row = list.require_row(row_number);
            row.highlight.set(enabled);
            row.selectable.set(enabled);
            row.line.set(true);
            ChatControlRowData::require(&row).id.set(id);
            if id == target {
                list.select(row_number);
            }
            list.update_cell(row_number, 0);
        }
        while row_index < count {
            list.clear_cell(row_index as u32, 0);
            Self::blank_row(&list, row_index as u32, false);
            row_index += 1;
        }
    }
    pub fn fill_player(&self, row: u32, player: &ChatGroupRow, other_player: bool) {
        let list = self.private_list();
        let is_target = player.id == Chat::chat_target();
        if let Some(cell) = Self::cell(&list, row, Chat::PLAYER_COLUMN) {
            Self::start_cell(
                &cell,
                TextJustify::Left,
                if is_target {
                    TextStyle::RowSelected
                } else {
                    TextStyle::Row
                },
            );
            if !other_player {
                append_style(&cell, TextStyle::RowInactive);
            }
            Chat::append_nodes(&cell, &player.member.name);
            list.set_cell_span(row, Chat::PLAYER_COLUMN, true);
            list.update_cell(row, Chat::PLAYER_COLUMN);
        }
        for column in 1..Chat::COLUMN_COUNT as u32 {
            if let Some(cell) = Self::cell(&list, row, column) {
                cell.render_display_list_base().nodes.borrow_mut().clear();
            }
        }
        let first = list.require_row(row);
        first.highlight.set(other_player);
        first.selectable.set(other_player);
        first.line.set(true);
        first.group.set(row as i32);
        ChatControlRowData::require(&first).id.set(player.id);
        if is_target {
            list.select(row);
        }
        let row = row + 1;
        let Some(second) = list.get_row(row) else {
            return;
        };
        let value_style = if is_target {
            TextStyle::SelectedValue
        } else {
            TextStyle::ListValue
        };
        let fill = |column: u32, value: Option<Rc<dyn RdlNode>>| {
            if let Some(cell) = Self::cell(&list, row, column) {
                Self::start_cell(&cell, TextJustify::Center, value_style);
                if let Some(value) = value {
                    add_node(&cell, value);
                }
                list.set_cell_span(row, column, false);
                list.update_cell(row, column);
            }
        };
        let group_id = player.member.group_id.get();
        fill(
            Chat::GROUP_COLUMN,
            Some(if group_id != 0 {
                text_node(&(group_id as u32).to_string())
            } else {
                reference_node(&self.none_text)
            }),
        );
        fill(
            Chat::RANK_COLUMN,
            Some(text_node(&(player.member.rank.get() as u32).to_string())),
        );
        fill(
            Chat::SYSTEM_COLUMN,
            Chat::system_names()
                .map(|names| reference_node(&names.get(player.member.system.get()))),
        );
        second.highlight.set(other_player);
        second.selectable.set(other_player);
        second.line.set(false);
        second.group.set((row - 1) as i32);
        ChatControlRowData::require(&second).id.set(player.id);
    }
    pub fn fill_private(&self, first_row: i32, count: i32) {
        let Some(members) = current(&self.members) else {
            return;
        };
        let own_id = ChatId::new_client(Player::client_id());
        let group_players = Chat::group_control()
            .map(|control| current(&control.group_players))
            .unwrap_or_default();
        let mut own_rows = Vec::new();
        let mut group_rows = Vec::new();
        let mut other_rows = Vec::new();
        for (id, member) in members.entries() {
            if id.is_channel || id == ChatId::console() {
                continue;
            }
            let rows = if id == own_id {
                &mut own_rows
            } else if group_players.contains(&ChatChatIdLess(id)) {
                &mut group_rows
            } else {
                &mut other_rows
            };
            rows.push(ChatGroupRow { id, member });
        }
        let sort_column = self.sort_column.get() as usize;
        let ascending = self.ascending.get();
        let comparer = if ascending[sort_column] {
            Chat::ASCENDING_COMPARERS[sort_column]
        } else {
            Chat::DESCENDING_COMPARERS[sort_column]
        };
        ListSort::sort_as_dotnet(&mut group_rows, &comparer);
        ListSort::sort_as_dotnet(&mut other_rows, comparer);
        let mut rows = own_rows;
        rows.append(&mut group_rows);
        rows.append(&mut other_rows);
        let total = rows.len();

        let list = self.private_list();
        for (column, title) in self.column_titles[..Chat::COLUMN_COUNT as usize]
            .iter()
            .enumerate()
        {
            let Some(cell) = Self::cell(&list, 0, column as u32) else {
                continue;
            };
            let sorted = column == sort_column;
            Self::start_cell(
                &cell,
                TextJustify::Center,
                if sorted {
                    TextStyle::SmallHeaderActive
                } else {
                    TextStyle::SmallHeader
                },
            );
            add_node(&cell, reference_node(title));
            if sorted {
                add_node(
                    &cell,
                    ImageNode::new_new_image(current(if ascending[column] {
                        &self.down_pip
                    } else {
                        &self.up_pip
                    })),
                );
            }
        }
        let header = list.require_row(0);
        header.highlight.set(false);
        header.selectable.set(false);
        list.clear_selection();

        let mut row = 1;
        for player in rows.iter().skip((first_row as u32 >> 1) as usize) {
            if row >= list.get_row_count() {
                break;
            }
            self.fill_player(row, player, player.id != own_id);
            row += 2;
        }
        let mut first = true;
        while row < count as u32 {
            for column in 0..Chat::COLUMN_COUNT as u32 {
                list.clear_cell(row, column);
            }
            Self::blank_row(&list, row, first);
            first = false;
            row += 1;
        }
        let title = self.private_title();
        title.clear();
        show_node(&title, reference_node(&self.private_title_text));
        show_node(&title, text_node(&format!(" ({total})")));
    }
    pub fn update_ranges(&self) {
        let mut player_count = 0;
        let mut channel_count = 0;
        if let Some(members) = current(&self.members) {
            for id in members.ids() {
                if id == ChatId::console() {
                    continue;
                }
                if id.is_channel {
                    channel_count += 1;
                } else {
                    player_count += 1;
                }
            }
        }
        self.private_list().set_range(player_count * 2, 1);
        self.broadcast_list().set_range(channel_count, 0);
    }
}

impl LinkTree<dyn Window3D> for ChatControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ChatControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        for title in self.column_titles.iter().rev() {
            title.delete();
        }
        self.none_text.delete();
        self.private_title_text.delete();
        self.broadcast_title_text.delete();
        self.history_title_text.delete();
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !window3_d_setup(self, parent, None) {
            return false;
        }
        self.base.offset.set(Vector::new(0.0, 0.056, 0.0));
        self.set_model(
            "Interface\\NeuroNet\\Chat\\CHAT_background.cmp".to_string(),
            None,
        );
        Chat::read_text(
            &self.broadcast_title_text,
            TextStyle::WindowTitle,
            Self::IDS_BROADCAST_TITLE,
            "DEBUG - Broadcast Channels",
        );
        Chat::read_text(
            &self.history_title_text,
            TextStyle::WindowTitle,
            Self::IDS_HISTORY_TITLE,
            "DEBUG - Chat History",
        );
        Chat::read_text(
            &self.private_title_text,
            TextStyle::WindowTitle,
            Self::IDS_PRIVATE_TITLE,
            "DEBUG - Private Channels",
        );
        Chat::read_text(
            &self.none_text,
            TextStyle::None,
            Self::IDS_NONE,
            "DEBUG - None",
        );
        for (ids, title) in Chat::COLUMN_TITLES.into_iter().zip(&self.column_titles) {
            if RichText::read_infocard(ids, title) {
                RichText::remove_last_paragraph(title);
            }
        }
        let this = self.window3_d_rc();
        let history = create_window::<MessageWindow>("HistoryDisplay", "MsgWin", Some(&this), None);
        *self.history.borrow_mut() = history.clone();
        if let Some(history) = history {
            history.set_position(Vector::new(Chat::HISTORY_X, Chat::HISTORY_Y, 0.0));
            history.set_size(Chat::HISTORY_WIDTH, Chat::HISTORY_HEIGHT);
            history.set_auto_scroll_bar(true);
            history.set_text(Chat::chat_log().map(|log| log.whole_log.clone()));
            history.set_outline_color(InterfaceColors::light_blue_alpha());
            let base = history.base_rich_text_window_base();
            base.outline.set(false);
            base.follow_end.set(true);
            base.tip.text_id.set(Chat::IDS_TIP_HISTORY);
            base.has_tip.set(true);
        }
        let close_button = self.create_button_control(
            Some("BtnCCClose"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.44, 0.23, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        *self.close_button.borrow_mut() = Some(close_button);

        let broadcast_list = self.create_table(
            "BroadcastList",
            Chat::BROADCAST_Y,
            Chat::BROADCAST_HEIGHT,
            Chat::BROADCAST_ROWS,
            1,
            Self::fill_broadcast,
        );
        *self.broadcast_list.borrow_mut() = broadcast_list.clone();
        if let Some(list) = broadcast_list {
            list.set_tip_mode(TableToolTipMode::Row);
        }
        let private_list = self.create_table(
            "PrivateList",
            Chat::PRIVATE_Y,
            Chat::PRIVATE_HEIGHT,
            Chat::PRIVATE_ROWS,
            Chat::COLUMN_COUNT,
            Self::fill_private,
        );
        *self.private_list.borrow_mut() = private_list.clone();
        if let Some(list) = private_list {
            list.ui_fast_table_base().column_lines.set(false);
            list.set_margins(2, 0);
            list.set_tip_mode(TableToolTipMode::Table);
            list.base_rich_text_window_base()
                .tip
                .text_id
                .set(Chat::IDS_TIP_PRIVATE_LIST);
            let state = UITableState::new();
            list.get_state(&state);
            state.columns.borrow_mut()[..Chat::COLUMN_POSITIONS.len()]
                .copy_from_slice(&Chat::COLUMN_POSITIONS);
            list.set_state(&state);
        }

        let context = self
            .private_list()
            .base_rich_text_window_base()
            .text_context
            .clone();
        *self.up_pip.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\uppip.bmp"));
        *self.down_pip.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\DownPip.bmp"));
        *self.group_icon.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\GroupColor.bmp"));
        *self.system_icon.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\SystemColor.bmp"));
        *self.inactive_icon.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\InactiveColor.bmp"));
        let make_title = |name: &str, x: f32, y: f32, text: &Rc<dyn RenderDisplayList>| {
            let title = self.create_rich_text(
                Some(name),
                Chat::LIST_WIDTH,
                Chat::TITLE_HEIGHT,
                Vector::new(x, Chat::TITLE_HEIGHT + y, 0.0),
                false,
            );
            show_node(&title, reference_node(text));
            Some(title)
        };
        *self.broadcast_title.borrow_mut() = make_title(
            "BroadcastTitle",
            Chat::LIST_X,
            Chat::BROADCAST_Y,
            &self.broadcast_title_text,
        );
        *self.history_title.borrow_mut() = make_title(
            "HistoryTitle",
            Chat::HISTORY_X,
            Chat::HISTORY_Y,
            &self.history_title_text,
        );
        *self.private_title.borrow_mut() = make_title(
            "PrivateTitle",
            Chat::LIST_X,
            Chat::PRIVATE_Y,
            &self.private_title_text,
        );
        if let Some(members) = Chat::group_members() {
            *self.members.borrow_mut() = Some(members);
        }
        self.refresh();
        size_to_model(self);
        true
    }
    fn on_close(&self) {
        let context = self
            .private_list()
            .base_rich_text_window_base()
            .text_context
            .clone();
        for image in [
            &self.up_pip,
            &self.down_pip,
            &self.group_icon,
            &self.system_icon,
            &self.inactive_icon,
        ] {
            context.destroy_image(current(image).as_ref());
        }
        window_control_on_close(self);
    }
    fn update(&self) {
        if let Some(members) = current(&self.members)
            && self.members_changes.get() != members.change_count.get()
        {
            self.refresh();
            self.members_changes.set(members.change_count.get());
        }
        self.update_own();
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
        let private_list = current(&self.private_list);
        let from_private_list = same_object(sender, private_list.as_ref());
        let from_list =
            from_private_list || same_object(sender, current(&self.broadcast_list).as_ref());
        match command {
            WindowCommand::Show => {
                self.open();
                return true;
            }
            WindowCommand::Hide => {
                if self.window3_d_base().parent().is_some() {
                    WindowManager::set_parent(Some(&self.window3_d_rc()), None);
                }
                self.hide();
                if let Some(window) = Chat::message_window() {
                    if Chat::message_window_shown() {
                        window.show();
                    } else {
                        window.hide();
                    }
                }
                return true;
            }
            WindowCommand::TableSelected => {
                if from_list && let Some(table) = sender.and_then(as_window::<UIScrollTable>) {
                    self.select(&table);
                    return true;
                }
            }
            WindowCommand::ItemClicked => {
                if from_list {
                    let column = value & 0xFFFF;
                    if from_private_list
                        && value as u32 & 0xFFFF0000 == 0
                        && column < Chat::COLUMN_COUNT
                    {
                        if column as u32 == self.sort_column.get() {
                            let mut ascending = self.ascending.get();
                            ascending[column as usize] = !ascending[column as usize];
                            self.ascending.set(ascending);
                        } else {
                            self.sort_column.set(column as u32);
                        }
                        self.refresh();
                    }
                    return true;
                }
            }
            WindowCommand::ItemDoubleClicked if from_list => {
                return true;
            }
            _ => {}
        }
        window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for ChatControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked
            && same_object(sender, current(&self.close_button).as_ref())
        {
            NeuroNet::close_window();
            return true;
        }
        window_control_handle_message(self, message, sender, value)
    }
}

impl IDataViewOwner for ChatControl {}

#[derive(Default)]
pub struct ChatControlRowData {
    pub this: Weak<Self>,
    pub base: UIFastTableCountedRowDataBase,
    pub id: Cell<ChatId>,
}

impl ChatControlRowData {
    pub fn new(id: ChatId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIFastTableCountedRowDataBase::new(),
            id: Cell::new(id),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(row: &Rc<UIFastTableRow>) -> Option<Rc<ChatControlRowData>> {
        let data = current(&row.data.target)?;
        Some(
            (data as Rc<dyn Any>)
                .downcast::<ChatControlRowData>()
                .unwrap_or_else(|_| panic!("Unable to cast the row data to RowData.")),
        )
    }
    pub fn require(row: &Rc<UIFastTableRow>) -> Rc<ChatControlRowData> {
        Self::get(row).expect("The row has no chat data.")
    }
}

impl UIFastTableCountedRowData for ChatControlRowData {
    fn ui_fast_table_counted_row_data_base(&self) -> &UIFastTableCountedRowDataBase {
        &self.base
    }
    fn ui_fast_table_counted_row_data_rc(&self) -> Rc<dyn UIFastTableCountedRowData> {
        self.rc()
    }
}
