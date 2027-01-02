use crate::ClientConfig;
use crate::ClientMain;
use crate::ListServer;
use crate::LoginManager;
use crate::Modal;
use crate::ServerInfo;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::BaseRichTextWindow;
use crate::interface::ControlBounds;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::LoadingScreen;
use crate::interface::PageChoice;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::ServerCompare;
use crate::interface::ServerFilter;
use crate::interface::ServerFilterBase;
use crate::interface::ServerPageButton;
use crate::interface::TableSort;
use crate::interface::TableToolTipMode;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::TextSpec;
use crate::interface::UIFastTable;
use crate::interface::UIFastTableCountedRowData;
use crate::interface::UIFastTableCountedRowDataBase;
use crate::interface::UIPageIUIPage;
use crate::interface::UIPageMasterWindow;
use crate::interface::UIPageMasterWindowBase;
use crate::interface::UIPagePageLoader;
use crate::interface::UIScroll;
use crate::interface::UITableState;
use crate::interface::UITextMessageButton;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::GeneralDialogs;
use glam::Vec3;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::FormatArgument;
use liberty_game::ResourceFormat;
use liberty_game::common::ImageNode;
use liberty_game::common::JustifyNode;
use liberty_game::common::ParagraphNode;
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
use liberty_game::common::TextRenderContext;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::TextStyle;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::user32;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PAGE_SERVER_SELECT_SERVER_COLUMNS: RefCell<Vec<f32>> = RefCell::new(vec![0.0, 0.371596, 0.553895, 0.664526, 0.756824, 0.875789, 0.992122, 1.06442]);
    static PAGE_SERVER_SELECT_SERVER_GREATER: RefCell<Vec<ServerCompare>> = RefCell::new(PageServerSelect::initial_server_greater());
    static PAGE_SERVER_SELECT_SERVER_HEADINGS: RefCell<Vec<StringId>> = RefCell::new([1863, 1861, 1862, 1864, 1865, 1866, 1867, 1868].into_iter().map(StringId).collect());
    static PAGE_SERVER_SELECT_SERVER_LESS: RefCell<Vec<ServerCompare>> = RefCell::new(PageServerSelect::initial_server_less());
    static PAGE_SERVER_SELECT_SERVER_TIPS: RefCell<Vec<StringId>> = RefCell::new([2752, 2750, 2751, 2753, 2754, 2755, 2756, 2757].into_iter().map(StringId).collect());
}

fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

fn rdl_node(node: Rc<dyn RdlNode>) -> Rc<dyn RdlNode> {
    node
}

fn new_list() -> Rc<dyn RenderDisplayList> {
    RenderDisplayListBase::new_rc()
}

fn ordinal_compare(left: &str, right: &str) -> std::cmp::Ordering {
    left.encode_utf16().cmp(right.encode_utf16())
}

pub struct PageServerSelect {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub loader: Rc<UIPagePageLoader>,
    pub next_state: Cell<IntroState>,
    controls: RefCell<Option<Rc<PageServerSelectControlSet>>>,
    pub server_info_box_position: Cell<Vec3>,
    pub server_select_box_position: Cell<Vec3>,
    pub time: Cell<f64>,
    pub closing: Cell<bool>,
    pub choice: Cell<PageChoice>,
    pub first: Cell<i32>,
    pub headers: Vec<Rc<dyn RenderDisplayList>>,
    pub details_heading: Rc<dyn RenderDisplayList>,
    pub notes_heading: Rc<dyn RenderDisplayList>,
    pub ping_not_asked: Rc<dyn RenderDisplayList>,
    pub ping_no_answer: Rc<dyn RenderDisplayList>,
    pub yes_text: Rc<dyn RenderDisplayList>,
    pub no_text: Rc<dyn RenderDisplayList>,
    pub password_text: Rc<dyn RenderDisplayList>,
    pub no_new_players_text: Rc<dyn RenderDisplayList>,
    pub title_text: Rc<dyn RenderDisplayList>,
    pub subtitle_text: Rc<dyn RenderDisplayList>,
    pub legend_skull_text: Rc<dyn RenderDisplayList>,
    pub legend_locked_text: Rc<dyn RenderDisplayList>,
    pub internet_text: Rc<dyn RenderDisplayList>,
    pub sort_image: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub sort_image_ascending: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub locked: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub skull: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub gray_locked: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub gray_skull: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub blue_locked: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub blue_skull: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub sort_column: Cell<u32>,
    pub ascending: RefCell<Vec<bool>>,
    pub filter: Rc<ServerFilter>,
    pub selected: Cell<u32>,
    pub table_state: Rc<UITableState>,
}

impl PageServerSelect {
    pub const COLUMN_NAME: i32 = 0;
    pub const COLUMN_ADDRESS: i32 = 1;
    pub const COLUMN_LOGIN: i32 = 2;
    pub const COLUMN_PING: i32 = 3;
    pub const COLUMN_PLAYERS: i32 = 4;
    pub const COLUMN_VERSION: i32 = 5;
    pub const COLUMN_LAN: i32 = 6;
    pub const COLUMN_MARKS: i32 = 7;
    pub const COLUMN_COUNT: i32 = 8;
    pub const NO_SERVER: u32 = 4294967295;
    pub fn with_server_columns<R>(f: impl FnOnce(&RefCell<Vec<f32>>) -> R) -> R {
        PAGE_SERVER_SELECT_SERVER_COLUMNS.with(f)
    }
    pub fn with_server_greater<R>(f: impl FnOnce(&RefCell<Vec<ServerCompare>>) -> R) -> R {
        PAGE_SERVER_SELECT_SERVER_GREATER.with(f)
    }
    pub fn with_server_headings<R>(f: impl FnOnce(&RefCell<Vec<StringId>>) -> R) -> R {
        PAGE_SERVER_SELECT_SERVER_HEADINGS.with(f)
    }
    pub fn with_server_less<R>(f: impl FnOnce(&RefCell<Vec<ServerCompare>>) -> R) -> R {
        PAGE_SERVER_SELECT_SERVER_LESS.with(f)
    }
    pub fn with_server_tips<R>(f: impl FnOnce(&RefCell<Vec<StringId>>) -> R) -> R {
        PAGE_SERVER_SELECT_SERVER_TIPS.with(f)
    }
    const IDS_CONNECT_TIP: StringId = StringId(2759);
    const IDS_FILTER_TIP: StringId = StringId(2800);
    const IDS_REFRESH_TIP: StringId = StringId(2761);
    const IDS_SELECT_SERVER: StringId = StringId(393341);
    const IDS_SERVERS_TITLE: StringId = StringId(393330);
    const IDS_SKULL_LEGEND: StringId = StringId(393339);
    const IDS_LOCKED_LEGEND: StringId = StringId(393338);
    const IDS_INTERNET_AND_LAN: StringId = StringId(393710);
    const IDS_PASSWORD_PROMPT: StringId = StringId(393329);
    const IDS_ACCOUNT_ID: StringId = StringId(393712);
    const IDS_ACCOUNT_ID_TIP: StringId = StringId(2493);
    const ACCOUNT_ID_BOUNDS: ControlBounds = ControlBounds {
        x: 0.28777084,
        y: 0.3875,
        width: 0.3125,
        height: 0.065104164,
    };
    pub fn add_controls(&self) {
        self.loader.add_button(
            "AccountID",
            Self::ACCOUNT_ID_BOUNDS,
            ServerPageButton::Account.0,
            Self::IDS_ACCOUNT_ID,
        );
    }
    fn initial_server_greater() -> Vec<ServerCompare> {
        vec![
            Rc::new(Self::server_greater_name),
            Rc::new(Self::server_greater_address),
            Rc::new(Self::server_greater_login),
            Rc::new(Self::server_greater_ping),
            Rc::new(Self::server_greater_players),
            Rc::new(Self::server_greater_version),
            Rc::new(Self::server_greater_lan),
            Rc::new(Self::server_greater_password),
        ]
    }
    fn initial_server_less() -> Vec<ServerCompare> {
        vec![
            Rc::new(Self::server_less_name),
            Rc::new(Self::server_less_address),
            Rc::new(Self::server_less_login),
            Rc::new(Self::server_less_ping),
            Rc::new(Self::server_less_players),
            Rc::new(Self::server_less_version),
            Rc::new(Self::server_less_lan),
            Rc::new(Self::server_less_password),
        ]
    }
    pub fn new() -> Rc<Self> {
        let loader = UIPagePageLoader::new();
        let base = UIPageMasterWindowBase::new(None);
        *base.description.borrow_mut() = Some(loader.page.clone());
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            loader,
            next_state: Cell::new(IntroState::None),
            controls: RefCell::new(None),
            server_info_box_position: Cell::new(Vec3::default()),
            server_select_box_position: Cell::new(Vec3::default()),
            time: Cell::new(0.0),
            closing: Cell::new(false),
            choice: Cell::new(PageChoice::None),
            first: Cell::new(0),
            headers: (0..8).map(|_| new_list()).collect(),
            details_heading: new_list(),
            notes_heading: new_list(),
            ping_not_asked: new_list(),
            ping_no_answer: new_list(),
            yes_text: new_list(),
            no_text: new_list(),
            password_text: new_list(),
            no_new_players_text: new_list(),
            title_text: new_list(),
            subtitle_text: new_list(),
            legend_skull_text: new_list(),
            legend_locked_text: new_list(),
            internet_text: new_list(),
            sort_image: RefCell::new(None),
            sort_image_ascending: RefCell::new(None),
            locked: RefCell::new(None),
            skull: RefCell::new(None),
            gray_locked: RefCell::new(None),
            gray_skull: RefCell::new(None),
            blue_locked: RefCell::new(None),
            blue_skull: RefCell::new(None),
            sort_column: Cell::new(Self::COLUMN_LOGIN as u32),
            ascending: RefCell::new(vec![true; Self::COLUMN_COUNT as usize]),
            filter: ServerFilter::new(),
            selected: Cell::new(Self::NO_SERVER),
            table_state: UITableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn images(&self) -> [Option<Rc<dyn TextRenderContextImage>>; 8] {
        [
            self.sort_image.borrow().clone(),
            self.sort_image_ascending.borrow().clone(),
            self.locked.borrow().clone(),
            self.skull.borrow().clone(),
            self.gray_locked.borrow().clone(),
            self.gray_skull.borrow().clone(),
            self.blue_locked.borrow().clone(),
            self.blue_skull.borrow().clone(),
        ]
    }
    fn controls_table_address(&self) -> Option<*const ()> {
        self.controls
            .borrow()
            .as_ref()
            .map(|controls| Rc::as_ptr(&controls.table) as *const ())
    }
    fn sender_address(sender: Option<&Rc<dyn WindowControl>>) -> Option<*const ()> {
        sender.map(|sender| Rc::as_ptr(sender) as *const ())
    }
    pub fn read_text(list: &Rc<dyn RenderDisplayList>, ids: StringId, style: TextStyle) {
        list.render_display_list_base().nodes.borrow_mut().clear();
        if style != TextStyle::None {
            add_node(list, StyleNode::new_new_style_id(style));
        }
        Intro::read_infocard(ids, list);
    }
    pub fn set_cell(
        &self,
        row: u32,
        column: u32,
        list: &Rc<dyn RenderDisplayList>,
        active: bool,
        is_selected: bool,
    ) {
        let ascending = self.ascending.borrow()[column as usize];
        let sort_image = self.sort_image.borrow().clone();
        let sort_image_ascending = self.sort_image_ascending.borrow().clone();
        Intro::set_table_cell(
            &self.controls().table,
            row,
            column,
            list,
            active,
            is_selected,
            TableSort {
                column: self.sort_column.get(),
                ascending,
                image: sort_image.as_ref(),
                image_ascending: sort_image_ascending.as_ref(),
            },
        );
    }
    pub fn show_headings(&self) {
        let controls = self.controls();
        if controls.table.ui_fast_table_base().columns.borrow().len() == Self::COLUMN_COUNT as usize
        {
            for column in 0..Self::COLUMN_COUNT as u32 {
                self.set_cell(0, column, &self.headers[column as usize], false, false);
            }
            controls.table.require_row(0).highlight.set(false);
        }
    }
    pub fn freeze_buttons(&self, frozen: bool) {
        let controls = self.controls();
        controls
            .connect
            .base_rich_text_window_base()
            .frozen
            .set(frozen);
        controls
            .main_menu
            .base_rich_text_window_base()
            .frozen
            .set(frozen);
        controls
            .set_filter
            .base_rich_text_window_base()
            .frozen
            .set(frozen);
        controls
            .refresh
            .base_rich_text_window_base()
            .frozen
            .set(frozen);
        controls
            .account
            .base_rich_text_window_base()
            .frozen
            .set(frozen);
    }
    pub fn hide_windows(&self) {
        let controls = self.controls();
        controls.table.hide();
        controls.scroll.hide();
        controls.legend.hide();
        controls.server_details.hide();
        controls.title.hide();
        controls.subtitle.hide();
        controls.list_server_status.hide();
    }
    pub fn clear_rows(&self) {
        let controls = self.controls();
        let rows = controls.table.get_row_count() as i32;
        for row in 1..rows {
            self.clear_row(row as u32);
            controls.table.require_row(row as u32).selectable.set(false);
            controls.table.require_row(row as u32).highlight.set(false);
        }
        self.clear_details();
    }
    pub fn clear_details(&self) {
        let details = self.controls().server_details.clone();
        details.clear();
        details.append_node(&rdl_node(StyleNode::new_new_style_id(
            TextStyle::CenteredHeading,
        )));
        details.append_node(&rdl_node(RdlReferenceNode::new(
            self.details_heading.clone(),
        )));
        details.append_node(&rdl_node(ParagraphNode::new()));
    }
    pub fn slide(&self) {
        let controls = self.controls();
        let time = self.time.get();
        let right = Vec3::new(time as f32, 0.0, 0.0);
        let left = Vec3::new((-time) as f32, 0.0, 0.0);
        Intro::set_offset(&controls.main_menu.window_control_rc(), right);
        Intro::set_offset(&controls.set_filter.window_control_rc(), right);
        Intro::set_offset(&controls.connect.window_control_rc(), left);
        Intro::set_offset(&controls.refresh.window_control_rc(), left);
        Intro::set_offset(&controls.account.window_control_rc(), left);
        controls
            .server_info_box
            .move_to(self.server_info_box_position.get() + left);
        controls
            .server_select_box
            .move_to(self.server_select_box_position.get() + right);
    }
    pub fn fill(&self) {
        let controls = self.controls();
        let mut servers: Vec<Rc<ServerInfo>> = Vec::new();
        let sort_column = self.sort_column.get() as usize;
        let compare = if self.ascending.borrow()[sort_column] {
            Self::with_server_less(|cell| cell.borrow()[sort_column].clone())
        } else {
            Self::with_server_greater(|cell| cell.borrow()[sort_column].clone())
        };
        let filter: Rc<dyn ServerFilterBase> = self.filter.clone();
        LoginManager::instance().get_server_list(
            &mut servers,
            &mut |left, right| compare(left, right),
            &filter,
        );
        controls.table.clear_selection();
        let count = servers.len() as i32;
        let rows = controls.table.get_row_count() as i32;
        controls.scroll.set_range(0.0, count as f32);
        let page = rows - 1;
        controls.scroll.set_page(page as f32);
        controls.scroll.set_step(1.0);
        self.first.set(FloatConversion::float_to_int(
            controls.scroll.ui_scroll_base().scroll_position.get(),
        ));
        if count > page && !self.closing.get() {
            controls.scroll.show();
        } else {
            controls.scroll.hide();
        }

        let mut row = 1;
        let mut server_index = self.first.get();
        while server_index < count && row < rows {
            let server = servers[server_index as usize].clone();
            self.set_row(row as u32, &server);
            if server.id.get() == self.selected.get() {
                controls.table.select(row as u32);
            }
            server_index += 1;
            row += 1;
        }
        while row < rows {
            self.clear_row(row as u32);
            controls.table.require_row(row as u32).selectable.set(false);
            controls.table.require_row(row as u32).highlight.set(false);
            row += 1;
        }
    }
    pub fn set_text(&self, row: u32, column: u32, text: &str, active: bool, is_selected: bool) {
        let list = Intro::text_list(text);
        self.set_cell(row, column, &list, active, is_selected);
    }
    pub fn set_reference(
        &self,
        row: u32,
        column: u32,
        text: &Rc<dyn RenderDisplayList>,
        active: bool,
        is_selected: bool,
    ) {
        let list = new_list();
        add_node(&list, RdlReferenceNode::new(text.clone()));
        self.set_cell(row, column, &list, active, is_selected);
    }
    pub fn set_row(&self, row: u32, server: &Rc<ServerInfo>) {
        let active = ClientMain::is_compatible(server.version.get());
        let is_selected = server.id.get() == self.selected.get();
        let address = server.address.borrow().clone();
        self.set_text(
            row,
            Self::COLUMN_ADDRESS as u32,
            &address,
            active,
            is_selected,
        );

        if server.ping.get() == ServerInfo::PING_NOT_ASKED {
            self.set_reference(
                row,
                Self::COLUMN_PING as u32,
                &self.ping_not_asked,
                active,
                is_selected,
            );
        } else if server.ping.get() == ServerInfo::PING_NO_ANSWER {
            self.set_reference(
                row,
                Self::COLUMN_PING as u32,
                &self.ping_no_answer,
                active,
                is_selected,
            );
        } else {
            self.set_text(
                row,
                Self::COLUMN_PING as u32,
                &server.ping.get().to_string(),
                active,
                is_selected,
            );
        }

        let login = if LoginManager::instance().has_login(Some(server)) {
            &self.yes_text
        } else {
            &self.no_text
        };
        self.set_cell(row, Self::COLUMN_LOGIN as u32, login, active, is_selected);
        let name = server.name.borrow().clone();
        self.set_text(row, Self::COLUMN_NAME as u32, &name, active, is_selected);
        {
            self.set_text(
                row,
                Self::COLUMN_PLAYERS as u32,
                &format!("{}/{}", server.players.get(), server.max_players.get()),
                active,
                is_selected,
            );
        }

        {
            let version = server.version.get();
            let text = if server.experimental.get() {
                "EXP".to_string()
            } else {
                (version & 0xFFFF).to_string()
            };
            let list = new_list();
            if !ClientMain::is_compatible(version) {
                let red = TextRenderAttributes::new_bool_bool_bool_u8_u32(
                    false, false, false, 0, 0x1D1DBF,
                );
                add_node(
                    &list,
                    TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                        &red, 0xFFFFFF00, 0,
                    ),
                );
            }
            add_node(&list, TextNode::new_new_text_length(&text, -1));
            self.set_cell(row, Self::COLUMN_VERSION as u32, &list, active, is_selected);
        }

        let lan = if server.lan.get() {
            &self.yes_text
        } else {
            &self.no_text
        };
        self.set_cell(row, Self::COLUMN_LAN as u32, lan, active, is_selected);

        {
            let marks = new_list();
            if server.requires_password.get() {
                let image = if is_selected {
                    self.locked.borrow().clone()
                } else if active {
                    self.blue_locked.borrow().clone()
                } else {
                    self.gray_locked.borrow().clone()
                };
                add_node(&marks, ImageNode::new_new_image(image));
            }
            if server.allow_pvp.get() {
                let image = if is_selected {
                    self.skull.borrow().clone()
                } else if active {
                    self.blue_skull.borrow().clone()
                } else {
                    self.gray_skull.borrow().clone()
                };
                add_node(&marks, ImageNode::new_new_image(image));
            }
            self.set_cell(row, Self::COLUMN_MARKS as u32, &marks, active, is_selected);
        }

        let table_row = self.controls().table.require_row(row);
        table_row.selectable.set(active);
        table_row.highlight.set(active);
        let data = PageServerSelectServerRowData::new(server);
        table_row
            .data
            .copy_from(Some(data.clone() as Rc<dyn UIFastTableCountedRowData>));
        data.release();
    }
    pub fn row_data(&self, row: u32) -> Option<Rc<PageServerSelectServerRowData>> {
        let target = self
            .controls()
            .table
            .require_row(row)
            .data
            .target
            .borrow()
            .clone();
        target.map(|target| {
            (target as Rc<dyn Any>)
                .downcast::<PageServerSelectServerRowData>()
                .unwrap_or_else(|_| panic!("Unable to cast the row data to ServerRowData."))
        })
    }
    pub fn refresh_servers(&self) {
        let controls = self.controls();
        let rows = controls.table.get_row_count() as i32;
        for row in 1..rows {
            self.clear_row(row as u32);
            controls.table.require_row(row as u32).selectable.set(false);
            controls.table.require_row(row as u32).highlight.set(false);
        }
        self.clear_details();
        controls.server_details.set_scroll(0, 0);
        LoginManager::instance().refresh_server_lists();
    }
    fn start_connecting(&self) {
        let this = self.rc();
        Modal::run(async move {
            let mut connected = false;
            if this.connect_selected(&mut connected).await && connected {
                this.close();
                this.choice.set(PageChoice::Next);
            }
        });
    }
    pub async fn connect_selected(&self, connected: &mut bool) -> bool {
        let mut row = 0;
        if self.controls().table.get_selection(&mut row) {
            let Some(data) = self.row_data(row) else {
                return false;
            };
            *connected = self.connect_to(&data.server).await;
            return true;
        }
        if self.selected.get() == Self::NO_SERVER {
            return false;
        }
        let Some(server) = LoginManager::instance().find_server(self.selected.get()) else {
            return false;
        };
        *connected = self.connect_to(&server).await;
        true
    }
    pub fn refresh_row(&self, id: u32) {
        let mut row = 1;
        while row < self.controls().table.get_row_count() {
            let data = self.row_data(row);
            if let Some(data) = data
                && data.server.id.get() == id
            {
                self.set_row(row, &data.server);
                break;
            }
            row += 1;
        }
    }
    pub fn clear_row(&self, row: u32) {
        let controls = self.controls();
        let mut column = 0;
        while column < controls.table.get_column_count() {
            controls.table.clear_cell(row, column);
            column += 1;
        }
        if let Some(table_row) = controls.table.get_row(row) {
            table_row.data.copy_from(None);
        }
    }
    pub fn show_details(&self, server: &Rc<ServerInfo>, changed: bool) {
        let details = self.controls().server_details.clone();
        details.clear();
        if changed {
            let mut scroll_x = 0;
            let mut scroll_y = 0;
            details.get_scroll(&mut scroll_x, &mut scroll_y);
            details.set_scroll(scroll_x, 0);
        }
        details.append_node(&rdl_node(StyleNode::new_new_style_id(
            TextStyle::CenteredHeading,
        )));
        details.append_node(&rdl_node(RdlReferenceNode::new(
            self.details_heading.clone(),
        )));
        details.append_node(&rdl_node(ParagraphNode::new()));
        details.append_node(&rdl_node(StyleNode::new_new_style_id(TextStyle::Body)));
        let description = new_list();
        let text = server.description.borrow().clone();
        RichText::read_text(
            &text,
            text.encode_utf16().count() as u32,
            &description,
            false,
        );
        details.append(&description);
        details.append_node(&rdl_node(ParagraphNode::new()));
        if !server.allow_new_players.get() || server.requires_password.get() {
            details.append_node(&rdl_node(StyleNode::new_new_style_id(
                TextStyle::CenteredHeading,
            )));
            details.append_node(&rdl_node(RdlReferenceNode::new(self.notes_heading.clone())));
            details.append_node(&rdl_node(ParagraphNode::new()));
            details.append_node(&rdl_node(StyleNode::new_new_style_id(TextStyle::Body)));
            if !server.allow_new_players.get() {
                details.append_node(&rdl_node(RdlReferenceNode::new(
                    self.no_new_players_text.clone(),
                )));
                details.append_node(&rdl_node(ParagraphNode::new()));
            }
            if server.requires_password.get() {
                details.append_node(&rdl_node(RdlReferenceNode::new(self.password_text.clone())));
                details.append_node(&rdl_node(ParagraphNode::new()));
            }
        }
    }
    pub fn update_list(&self) {
        if LoginManager::instance().update_server_lists() {
            self.fill();
        }
        let controls = self.controls();
        let mut row = 0;
        let any = controls.table.get_selection(&mut row) || self.selected.get() != Self::NO_SERVER;
        controls.connect.window3d_base().active.set(any);
        controls.connect.enabled.set(any);
    }
    pub fn set_tips(&self, value: bool) {
        let controls = self.controls();
        controls
            .table
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .connect
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .main_menu
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .set_filter
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .server_details
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .legend
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .refresh
            .base_rich_text_window_base()
            .has_tip
            .set(value);
        controls
            .account
            .base_rich_text_window_base()
            .has_tip
            .set(value);
    }
    pub fn close(&self) {
        self.closing.set(true);
        self.time.set(0.0);
        self.hide_windows();
        let controls = self.controls();
        controls.version.hide();
        controls.connect.enabled.set(false);
        controls.main_menu.enabled.set(false);
        controls.set_filter.enabled.set(false);
        controls.refresh.enabled.set(false);
        controls.account.enabled.set(false);
        self.freeze_buttons(true);
        InterfaceSound::play(InterfaceSoundId::MotionSwish);
        self.set_tips(false);
    }
    pub async fn connect_to(&self, server: &Rc<ServerInfo>) -> bool {
        if !LoginManager::instance().set_server(Some(server)) {
            Log::error("Internal error: invalid server data.");
            return false;
        }

        let mut password = String::new();
        if server.requires_password.get()
            && !GeneralDialogs::ask_text(Self::IDS_PASSWORD_PROMPT, &mut password).await
        {
            Log::notice("Password cancelled.");
            return false;
        }
        *LoginManager::instance().server_password.borrow_mut() = password;
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if ListServer::join(&ini_file).await {
            return true;
        }
        Log::notice("Failed to connect to the server.");
        false
    }
    pub fn controls(&self) -> Rc<PageServerSelectControlSet> {
        self.controls
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not set up."))
    }
    pub fn server_greater_address(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        LoginManager::compare_addresses(&left.address.borrow(), &right.address.borrow()) > 0
    }
    pub fn server_greater_lan(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.lan.get() != right.lan.get() {
            return right.lan.get();
        }
        left.creation_order > right.creation_order
    }
    pub fn server_greater_login(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        let manager = LoginManager::instance();
        let left_logged_in = manager.has_login(Some(left));
        let right_logged_in = manager.has_login(Some(right));
        if left_logged_in != right_logged_in {
            return right_logged_in;
        }
        if left_logged_in {
            return (manager.get_login_time(Some(left)) as u32)
                < (manager.get_login_time(Some(right)) as u32);
        }
        ordinal_compare(&left.name.borrow(), &right.name.borrow()) == std::cmp::Ordering::Greater
    }
    pub fn server_greater_name(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        AsciiLowerCaseComparer::compare(&left.name.borrow(), &right.name.borrow()) > 0
    }
    pub fn server_greater_password(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.requires_password.get() != right.requires_password.get() {
            return right.requires_password.get();
        }
        if left.allow_pvp.get() != right.allow_pvp.get() {
            return right.allow_pvp.get();
        }
        left.creation_order > right.creation_order
    }
    pub fn server_greater_ping(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        left.ping.get() > right.ping.get()
    }
    pub fn server_greater_players(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.players.get() == right.players.get() {
            return left.max_players.get() > right.max_players.get();
        }
        left.players.get() > right.players.get()
    }
    pub fn server_greater_version(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        left.version.get() > right.version.get()
    }
    pub fn server_less_address(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        LoginManager::compare_addresses(&left.address.borrow(), &right.address.borrow()) < 0
    }
    pub fn server_less_lan(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.lan.get() != right.lan.get() {
            return left.lan.get();
        }
        left.creation_order < right.creation_order
    }
    pub fn server_less_login(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        let manager = LoginManager::instance();
        let left_logged_in = manager.has_login(Some(left));
        let right_logged_in = manager.has_login(Some(right));
        if left_logged_in != right_logged_in {
            return left_logged_in;
        }
        if left_logged_in {
            return (manager.get_login_time(Some(left)) as u32)
                > (manager.get_login_time(Some(right)) as u32);
        }
        ordinal_compare(&left.name.borrow(), &right.name.borrow()) == std::cmp::Ordering::Less
    }
    pub fn server_less_name(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        AsciiLowerCaseComparer::compare(&left.name.borrow(), &right.name.borrow()) < 0
    }
    pub fn server_less_password(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.requires_password.get() != right.requires_password.get() {
            return left.requires_password.get();
        }
        if left.allow_pvp.get() != right.allow_pvp.get() {
            return left.allow_pvp.get();
        }
        left.creation_order < right.creation_order
    }
    pub fn server_less_ping(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        left.ping.get() < right.ping.get()
    }
    pub fn server_less_players(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        if left.players.get() == right.players.get() {
            return left.max_players.get() < right.max_players.get();
        }
        left.players.get() < right.players.get()
    }
    pub fn server_less_version(left: &Rc<ServerInfo>, right: &Rc<ServerInfo>) -> bool {
        left.version.get() < right.version.get()
    }
}

impl LinkTree<dyn Window3D> for PageServerSelect {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PageServerSelect {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.internet_text.delete();
        self.legend_locked_text.delete();
        self.legend_skull_text.delete();
        self.subtitle_text.delete();
        self.title_text.delete();
        self.no_new_players_text.delete();
        self.password_text.delete();
        self.no_text.delete();
        self.yes_text.delete();
        self.ping_no_answer.delete();
        self.ping_not_asked.delete();
        self.notes_heading.delete();
        self.details_heading.delete();
        for column in (0..Self::COLUMN_COUNT as usize).rev() {
            self.headers[column].delete();
        }
        self.loader.delete();
        crate::interface::ui_page_master_window_delete(self);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !crate::interface::ui_page_master_window_setup(self, parent, None) {
            return false;
        }
        self.selected.set(Self::NO_SERVER);
        self.next_state.set(IntroState::None);
        *self.controls.borrow_mut() = Some(PageServerSelectControlSet::new(&self.rc()));
        let controls = self.controls();

        let height = (Font::require_font("Normal").get_height() as u32) as f32 * 0.002;
        controls.version.initialize(
            TextSpec {
                font: Some("Normal"),
                position: Vec3::new(0.32, -0.35, -1.0),
                hardpoint: None,
                width: 0.25,
                height,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let format = ResourceStrings::load(ResourceStrings::IDS_VERSION_FORMAT, 256);
        let version = ClientMain::client_version();
        let text =
            ResourceFormat::format_wide(&format, &[FormatArgument::I32((version & 0xFFFF) as i32)]);
        controls.version.replace_text(Some(&text));
        controls.version.hide();
        EventIHandler::add(self, UserCommand::Cancel);

        let context = controls
            .table
            .base_rich_text_window_base()
            .text_context
            .clone();
        *self.sort_image.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\uppip.bmp"));
        *self.sort_image_ascending.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\DownPip.bmp"));
        *self.locked.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\Locked.bmp"));
        *self.skull.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\Skull.bmp"));
        *self.gray_locked.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\GrayLocked.bmp"));
        *self.gray_skull.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\GraySkull.bmp"));
        *self.blue_locked.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\BlueLocked.bmp"));
        *self.blue_skull.borrow_mut() =
            context.create_image(Some("interface\\intro\\images\\BlueSkull.bmp"));
        controls
            .connect
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_CONNECT_TIP);
        controls
            .main_menu
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(ResourceStrings::IDS_BACK_TO_MAIN_MENU_TIP);
        controls
            .set_filter
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_FILTER_TIP);
        controls
            .account
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_ACCOUNT_ID_TIP);
        controls
            .server_details
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(ResourceStrings::IDS_SERVER_DESCRIPTION_TIP);
        controls
            .refresh
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(Self::IDS_REFRESH_TIP);
        controls.table.set_tip_mode(TableToolTipMode::Cell);

        self.yes_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(ResourceStrings::IDS_YES_ANSWER, &self.yes_text);
        self.no_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(ResourceStrings::IDS_NO_ANSWER, &self.no_text);
        self.ping_not_asked.copy_from(&Intro::text_list("????"));
        self.ping_no_answer.copy_from(&Intro::text_list("--"));
        self.details_heading
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(
            ResourceStrings::IDS_SERVER_DESCRIPTION,
            &self.details_heading,
        );
        self.password_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(ResourceStrings::IDS_PASSWORD_REQUIRED, &self.password_text);
        self.no_new_players_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(
            ResourceStrings::IDS_NO_NEW_ACCOUNTS,
            &self.no_new_players_text,
        );
        Self::read_text(
            &self.notes_heading,
            ResourceStrings::IDS_OTHER_INFORMATION,
            TextStyle::None,
        );
        Self::read_text(
            &self.subtitle_text,
            Self::IDS_SELECT_SERVER,
            TextStyle::Subtitle,
        );
        Self::read_text(&self.title_text, Self::IDS_SERVERS_TITLE, TextStyle::Title);
        Self::read_text(
            &self.legend_skull_text,
            Self::IDS_SKULL_LEGEND,
            TextStyle::None,
        );
        Self::read_text(
            &self.legend_locked_text,
            Self::IDS_LOCKED_LEGEND,
            TextStyle::None,
        );
        Self::read_text(
            &self.internet_text,
            Self::IDS_INTERNET_AND_LAN,
            TextStyle::DialogSmall,
        );

        let headings = Self::with_server_headings(|cell| cell.borrow().clone());
        let tips = Self::with_server_tips(|cell| cell.borrow().clone());
        for column in 0..Self::COLUMN_COUNT as usize {
            self.headers[column]
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();
            RichText::read_infocard(headings[column], &self.headers[column]);
            if let Some(tip) = controls.table.get_cell_tip(0, column as u32) {
                tip.text_id.set(tips[column]);
            }
        }
        controls
            .table
            .set_line_color(InterfaceColors::light_blue_alpha());
        controls.table.ui_fast_table_base().resize_columns.set(true);
        controls.table.ui_fast_table_base().single_line.set(true);
        controls.table.set_header_rows(1);
        controls.table.set_border(false, false, false, true);
        controls.table.ui_fast_table_base().selection_bar.set(false);
        controls.table.set_margins(2, 2);
        controls.scroll.set_colors(
            InterfaceColors::light_blue_alpha(),
            InterfaceColors::light_blue_alpha(),
        );
        controls.scroll.set_hot_colors(
            InterfaceColors::light_blue_alpha(),
            InterfaceColors::light_blue_alpha(),
        );
        controls
            .scroll
            .set_range(0.0, controls.table.get_row_count().wrapping_sub(1) as f32);
        controls
            .scroll
            .set_page(controls.table.get_row_count().wrapping_sub(1) as f32);
        controls.scroll.set_step(1.0);
        controls.scroll.set_scroll_value(0.0);
        controls.scroll.hide();
        controls.server_details.set_auto_scroll_bar(true);

        if !Intro::load_table_state(&self.table_state, Some("ServerTable")) {
            controls.table.get_state(&self.table_state);
            let server_columns = Self::with_server_columns(|cell| cell.borrow().clone());
            let mut columns = self.table_state.columns.borrow_mut();
            for column in 0..Self::COLUMN_COUNT as usize {
                columns[column] = server_columns[column];
            }
        }
        controls.table.set_state(&self.table_state);
        self.filter.load();
        self.show_headings();

        controls.title.clear();
        controls
            .title
            .append_node(&rdl_node(JustifyNode::new(TextJustify::Center)));
        controls
            .title
            .append_node(&rdl_node(RdlReferenceNode::new(self.title_text.clone())));
        controls.subtitle.clear();
        controls
            .subtitle
            .append_node(&rdl_node(JustifyNode::new(TextJustify::Left)));
        controls
            .subtitle
            .append_node(&rdl_node(RdlReferenceNode::new(self.subtitle_text.clone())));
        controls
            .subtitle
            .append_node(&rdl_node(ParagraphNode::new()));
        controls.subtitle.append(&self.internet_text);
        controls.refresh.enabled.set(true);
        self.clear_rows();

        controls.legend.clear();
        controls
            .legend
            .append_node(&rdl_node(StyleNode::new_new_style_id(TextStyle::Body)));
        controls
            .legend
            .append_node(&rdl_node(JustifyNode::new(TextJustify::Center)));
        controls
            .legend
            .append_node(&rdl_node(ImageNode::new_new_image(
                self.blue_locked.borrow().clone(),
            )));
        controls.legend.append_node(&rdl_node(RdlReferenceNode::new(
            self.legend_locked_text.clone(),
        )));
        controls
            .legend
            .append_node(&rdl_node(TextNode::new_new_text_length(
                "                ",
                -1,
            )));
        controls
            .legend
            .append_node(&rdl_node(ImageNode::new_new_image(
                self.blue_skull.borrow().clone(),
            )));
        controls.legend.append_node(&rdl_node(RdlReferenceNode::new(
            self.legend_skull_text.clone(),
        )));

        self.time.set(-1.5);
        self.closing.set(false);
        self.choice.set(PageChoice::None);
        self.hide_windows();
        self.freeze_buttons(true);
        self.server_info_box_position.set(
            controls
                .server_info_box
                .window3d_base()
                .transform
                .get()
                .translation,
        );
        self.server_select_box_position.set(
            controls
                .server_select_box
                .window3d_base()
                .transform
                .get()
                .translation,
        );
        self.clear_details();
        true
    }
    fn on_close(&self) {
        EventIHandler::remove(self, UserCommand::Cancel);
        let controls = self.controls.borrow().clone();
        if let Some(controls) = controls {
            controls.table.get_state(&self.table_state);
            Intro::save_table_state(&self.table_state, Some("ServerTable"));
            let context = controls
                .table
                .base_rich_text_window_base()
                .text_context
                .clone();
            for image in self.images() {
                context.destroy_image(image.as_ref());
            }
        }
        crate::interface::ui_page_master_window_on_close(self);
        let controls = self.controls.borrow().clone();
        if let Some(controls) = controls {
            controls.version.delete();
        }
        *self.controls.borrow_mut() = None;
        Mouse::set_cursor(Some("Arrow"), true);
    }
    fn update(&self) {
        if !(self.time.get() <= 1.0 && !self.closing.get())
            && !(self.closing.get() && self.choice.get() != PageChoice::None)
        {
            self.update_list();
        }

        if self.time.get() <= 1.0 && !self.closing.get() {
            let mut time = self.time.get();
            Intro::slide_in(&mut time, 1.5);
            self.time.set(time);
            if self.time.get() <= 0.0 {
                self.slide();
            } else {
                let controls = self.controls();
                let none = Vec3::new(0.0, 0.0, 0.0);
                Intro::set_offset(&controls.main_menu.window_control_rc(), none);
                Intro::set_offset(&controls.set_filter.window_control_rc(), none);
                Intro::set_offset(&controls.connect.window_control_rc(), none);
                Intro::set_offset(&controls.refresh.window_control_rc(), none);
                Intro::set_offset(&controls.account.window_control_rc(), none);
                controls
                    .server_info_box
                    .move_to(self.server_info_box_position.get());
                controls
                    .server_select_box
                    .move_to(self.server_select_box_position.get());
                controls.table.show();
                controls.legend.show();
                controls.server_details.show();
                controls.title.show();
                controls.subtitle.show();
                controls.version.show();
                self.freeze_buttons(false);
                self.set_tips(true);
                self.time.set(2.0);
            }
            if self.time.get() > -0.8 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        }
        if self.closing.get() && self.choice.get() != PageChoice::None {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            self.slide();
            if self.time.get() <= -1.5 {
                let controls = self.controls();
                controls.main_menu.hide();
                controls.set_filter.hide();
                controls.connect.hide();
                controls.refresh.hide();
                controls.account.hide();
                controls.server_info_box.hide();
                controls.server_select_box.hide();
                controls.version.hide();
                if self.choice.get() == PageChoice::Back {
                    self.next_state.set(IntroState::Menu);
                } else if self.choice.get() == PageChoice::Next {
                    self.next_state.set(IntroState::Login);
                    LoadingScreen::show();
                } else if self.choice.get() == PageChoice::Account {
                    self.next_state.set(IntroState::Account);
                }
                self.closing.set(false);
            }
        }

        self.update_own();
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            match ServerPageButton(value) {
                ServerPageButton::Filter => {
                    self.set_tips(false);
                    let this = self.rc();
                    Modal::run(async move {
                        if !ServerFilter::run_dialog(Some(&this.window3d_rc()), Some(&this.filter))
                            .await
                        {
                            user32::post_quit_message(0);
                            return;
                        }
                        this.filter.save();
                        this.set_tips(true);
                        this.fill();
                    });
                    return false;
                }
                ServerPageButton::Back => {
                    self.close();
                    self.choice.set(PageChoice::Back);
                    return false;
                }
                ServerPageButton::Refresh => {
                    self.refresh_servers();
                    return false;
                }
                ServerPageButton::Account => {
                    self.close();
                    self.choice.set(PageChoice::Account);
                    return false;
                }
                ServerPageButton::Connect => {
                    self.start_connecting();
                    return true;
                }
                _ => {}
            }
            return false;
        }

        match command {
            WindowCommand::ItemClicked => {
                if Self::sender_address(sender) == self.controls_table_address() {
                    let column = (value & 0xFFFF) as u32;
                    if (value as u32 & 0xFFFF0000) == 0 && column < Self::COLUMN_COUNT as u32 {
                        if column == self.sort_column.get() {
                            let sort_column = self.sort_column.get() as usize;
                            let mut ascending = self.ascending.borrow_mut();
                            ascending[sort_column] = !ascending[sort_column];
                        } else {
                            self.sort_column.set(column);
                        }
                        for column_index in 0..Self::COLUMN_COUNT as u32 {
                            self.set_cell(
                                0,
                                column_index,
                                &self.headers[column_index as usize],
                                false,
                                false,
                            );
                        }
                        self.controls().table.require_row(0).highlight.set(false);
                        self.fill();
                        return true;
                    }
                }
            }
            WindowCommand::TableSelected => {
                if Self::sender_address(sender) == self.controls_table_address() {
                    self.clear_details();
                    let old = self.selected.get();
                    self.selected.set(Self::NO_SERVER);
                    let mut row = 0;
                    if self.controls().table.get_selection(&mut row)
                        && let Some(data) = self.row_data(row)
                    {
                        self.show_details(&data.server, data.server.id.get() != old);
                        self.selected.set(data.server.id.get());
                        self.set_row(row, &data.server);
                        self.refresh_row(old);
                    }
                    return true;
                }
            }
            WindowCommand::ItemDoubleClicked => {
                if Self::sender_address(sender) == self.controls_table_address() {
                    self.start_connecting();
                    return true;
                }
            }
            WindowCommand::EditCancelled => {
                self.next_state.set(IntroState::Menu);
                Mouse::set_cursor(Some("Arrow"), true);
                return true;
            }
            WindowCommand::ScrollMoved => {
                self.fill();
                return true;
            }
            _ => {}
        }
        false
    }
}

impl UIPageMasterWindow for PageServerSelect {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PageServerSelect {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PageServerSelect {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return crate::interface::ui_page_master_window_handle(self, event);
        }
        if !self.closing.get() {
            self.next_state.set(IntroState::Menu);
            Mouse::set_cursor(Some("Arrow"), true);
        }
        true
    }
}

pub struct PageServerSelectServerRowData {
    pub this: Weak<Self>,
    pub base: UIFastTableCountedRowDataBase,
    pub server: Rc<ServerInfo>,
}

impl PageServerSelectServerRowData {
    pub fn new(server: &Rc<ServerInfo>) -> Rc<Self> {
        let _initial = ServerInfo::new();
        let server = ServerInfo::duplicate(server);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIFastTableCountedRowDataBase::new(),
            server,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIFastTableCountedRowData for PageServerSelectServerRowData {
    fn ui_fast_table_counted_row_data_base(&self) -> &UIFastTableCountedRowDataBase {
        &self.base
    }
    fn ui_fast_table_counted_row_data_rc(&self) -> Rc<dyn UIFastTableCountedRowData> {
        self.rc()
    }
}

pub struct PageServerSelectControlSet {
    pub this: Weak<Self>,
    pub connect: Rc<UITextMessageButton>,
    pub main_menu: Rc<UITextMessageButton>,
    pub set_filter: Rc<UITextMessageButton>,
    pub table: Rc<dyn UIFastTable>,
    pub scroll: Rc<dyn UIScroll>,
    pub server_details: Rc<dyn RichTextWindow>,
    pub list_server_status: Rc<dyn RichTextWindow>,
    pub refresh: Rc<UITextMessageButton>,
    pub account: Rc<UITextMessageButton>,
    pub title: Rc<dyn RichTextWindow>,
    pub server_info_box: Rc<dyn Window3D>,
    pub server_select_box: Rc<dyn Window3D>,
    pub subtitle: Rc<dyn RichTextWindow>,
    pub legend: Rc<dyn RichTextWindow>,
    pub version: Rc<dyn TextControl>,
}

impl PageServerSelectControlSet {
    pub fn new(page: &Rc<PageServerSelect>) -> Rc<Self> {
        let connect = page.require_window::<UITextMessageButton>("Connect");
        let main_menu = page.require_window::<UITextMessageButton>("MainMenu");
        let set_filter = page.require_window::<UITextMessageButton>("SetFilter");
        let table = page.require_window::<dyn UIFastTable>("ServerTable");
        let scroll = page.require_window::<dyn UIScroll>("ServerScroll");
        let server_details = page.require_window::<dyn RichTextWindow>("ServerDetails");
        let list_server_status = page.require_window::<dyn RichTextWindow>("ListServerStatus");
        let refresh = page.require_window::<UITextMessageButton>("Refresh");
        let account = page.require_window::<UITextMessageButton>("AccountID");
        let title = page.require_window::<dyn RichTextWindow>("Title");
        let server_info_box = page.require_window::<dyn Window3D>("ServerInfoBox");
        let server_select_box = page.require_window::<dyn Window3D>("ServerSelectBox");
        let subtitle = page.require_window::<dyn RichTextWindow>("SubTitle");
        let legend = page.require_window::<dyn RichTextWindow>("Legend");
        let version: Rc<dyn TextControl> = WindowManager::require_new_window::<TextControlBase>(
            Some("Version"),
            "TextControl",
            Some(&page.window3d_rc()),
            None,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            connect,
            main_menu,
            set_filter,
            table,
            scroll,
            server_details,
            list_server_status,
            refresh,
            account,
            title,
            server_info_box,
            server_select_box,
            subtitle,
            legend,
            version,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
