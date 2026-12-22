use crate::ClientConfig;
use crate::ListServer;
use crate::LoginManager;
use crate::Modal;
use crate::ServerInfo;
use crate::WaitResult;
use crate::common::FrameTiming;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::interface::BaseRichTextWindow;
use crate::interface::CharacterPageButton;
use crate::interface::CharacterPageChoice;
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
use crate::interface::NewCharacter;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::TableSort;
use crate::interface::TableToolTipMode;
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
use crate::screens::Chat;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNetLoadSave;
use liberty_engine::mathematics::Vector;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::common::CharacterId;
use liberty_game::common::JustifyNode;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextLayout;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderContext;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::TextStyle;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_game::server::NewCharacterRequest;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PAGE_CHARACTER_SELECT_CHARACTER_COLUMNS: RefCell<Vec<f32>> = RefCell::new(vec![0.0, 0.22849, 0.316979, 0.413802, 0.640625]);
    static PAGE_CHARACTER_SELECT_CHARACTER_HEADINGS: RefCell<Vec<StringId>> = RefCell::new(vec![StringId(0xAF1), StringId(0x6002F), StringId(0xAF2), StringId(0x6004A), StringId(0x60049)]);
    static PAGE_CHARACTER_SELECT_CHARACTER_TIPS: RefCell<Vec<StringId>> = RefCell::new(vec![StringId(0xAD2), StringId(0x1B64), StringId(0xAD3), StringId(0x1B65), StringId(0x1B66)]);
    static PAGE_CHARACTER_SELECT_CREATE_CHARACTER: Rc<NewCharacter> = PageCharacterSelect::initial_create_character();
}

pub struct PageCharacterSelect {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub character: RefCell<CharacterId>,
    pub loader: Rc<UIPagePageLoader>,
    pub next_state: Cell<IntroState>,
    controls: RefCell<Option<Rc<PageCharacterSelectControlSet>>>,
    pub motd_version: Cell<i32>,
    pub headers: Vec<Rc<dyn RenderDisplayList>>,
    pub title_text: Rc<dyn RenderDisplayList>,
    pub name_heading: Rc<dyn RenderDisplayList>,
    pub description_heading: Rc<dyn RenderDisplayList>,
    pub password_text: Rc<dyn RenderDisplayList>,
    pub no_new_players_text: Rc<dyn RenderDisplayList>,
    pub notes_heading: Rc<dyn RenderDisplayList>,
    pub motd_heading: Rc<dyn RenderDisplayList>,
    pub sort_image: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub sort_image_ascending: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
    pub sort_column: Cell<u32>,
    pub ascending: RefCell<Vec<bool>>,
    pub selected: RefCell<CharacterId>,
    pub loading: Cell<bool>,
    pub first: Cell<i32>,
    pub table_state: Rc<UITableState>,
    pub character_box_position: Cell<Vector>,
    pub motd_box_position: Cell<Vector>,
    pub server_details_box_position: Cell<Vector>,
    pub time: Cell<f64>,
    pub closing: Cell<bool>,
    pub choice: Cell<CharacterPageChoice>,
    pub gone: Cell<bool>,
    pub load_now: Cell<bool>,
}

fn new_list() -> Rc<dyn RenderDisplayList> {
    RenderDisplayListBase::new_rc()
}

fn node(node: Rc<dyn RdlNode>) -> Rc<dyn RdlNode> {
    node
}

fn same_object<A: ?Sized, B: ?Sized>(a: Option<&Rc<A>>, b: Option<&Rc<B>>) -> bool {
    match (a, b) {
        (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
        (None, None) => true,
        _ => false,
    }
}

fn control(button: &Rc<UITextMessageButton>) -> Rc<dyn WindowControl> {
    button.clone()
}

fn no_character() -> CharacterId {
    Intro::with_no_character(|cell| cell.borrow().clone())
}

impl PageCharacterSelect {
    pub const COLUMN_NAME: i32 = 0;
    pub const COLUMN_RANK: i32 = 1;
    pub const COLUMN_MONEY: i32 = 2;
    pub const COLUMN_SHIP: i32 = 3;
    pub const COLUMN_SYSTEM: i32 = 4;
    pub const COLUMN_COUNT: i32 = 5;
    pub fn with_character_columns<R>(f: impl FnOnce(&RefCell<Vec<f32>>) -> R) -> R {
        PAGE_CHARACTER_SELECT_CHARACTER_COLUMNS.with(f)
    }
    pub fn with_character_headings<R>(f: impl FnOnce(&RefCell<Vec<StringId>>) -> R) -> R {
        PAGE_CHARACTER_SELECT_CHARACTER_HEADINGS.with(f)
    }
    pub fn with_character_tips<R>(f: impl FnOnce(&RefCell<Vec<StringId>>) -> R) -> R {
        PAGE_CHARACTER_SELECT_CHARACTER_TIPS.with(f)
    }
    fn initial_create_character() -> Rc<NewCharacter> {
        NewCharacter::new()
    }
    pub fn create_character() -> Rc<NewCharacter> {
        PAGE_CHARACTER_SELECT_CREATE_CHARACTER.with(Clone::clone)
    }
    const IDS_SERVER_NAME: StringId = StringId(1833);
    const IDS_SELECT_CHARACTER: StringId = StringId(393294);
    const IDS_SERVER_NEWS: StringId = StringId(393223);
    const IDS_LOAD_CHARACTER_TIP: StringId = StringId(2773);
    const IDS_NEW_CHARACTER_TIP: StringId = StringId(2774);
    const IDS_DELETE_CHARACTER_TIP: StringId = StringId(2775);
    const IDS_SELECT_SERVER_TIP: StringId = StringId(2772);
    const IDS_SERVER_NEWS_TIP: StringId = StringId(2788);
    pub fn new() -> Rc<Self> {
        let loader = UIPagePageLoader::new();
        let page = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageMasterWindowBase::new(None),
            character: RefCell::new(CharacterId::default()),
            loader,
            next_state: Cell::new(IntroState::default()),
            controls: RefCell::new(None),
            motd_version: Cell::new(0),
            headers: (0..5).map(|_| new_list()).collect(),
            title_text: new_list(),
            name_heading: new_list(),
            description_heading: new_list(),
            password_text: new_list(),
            no_new_players_text: new_list(),
            notes_heading: new_list(),
            motd_heading: new_list(),
            sort_image: RefCell::new(None),
            sort_image_ascending: RefCell::new(None),
            sort_column: Cell::new(0),
            ascending: RefCell::new(vec![false; 5]),
            selected: RefCell::new(CharacterId::default()),
            loading: Cell::new(false),
            first: Cell::new(0),
            table_state: UITableState::new(),
            character_box_position: Cell::new(Vector::default()),
            motd_box_position: Cell::new(Vector::default()),
            server_details_box_position: Cell::new(Vector::default()),
            time: Cell::new(0.0),
            closing: Cell::new(false),
            choice: Cell::new(CharacterPageChoice::default()),
            gone: Cell::new(false),
            load_now: Cell::new(false),
        });
        *page.base.description.borrow_mut() = Some(page.loader.page.clone());
        page.ascending
            .borrow_mut()
            .iter_mut()
            .for_each(|value| *value = false);
        page.first.set(0);
        page.motd_version.set(0);
        *page.character.borrow_mut() = no_character();
        page
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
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
        let columns = controls.table.ui_fast_table_base().columns.borrow().len();
        if columns == Self::COLUMN_COUNT as usize {
            for column in 0..Self::COLUMN_COUNT as u32 {
                self.set_cell(0, column, &self.headers[column as usize], false, false);
            }
            controls.table.require_row(0).highlight.set(false);
        }
    }
    pub fn show_server(&self, server: &Rc<ServerInfo>) {
        let details = self.controls().server_details.clone();
        details.clear();
        details.append_node(&node(JustifyNode::new(TextJustify::Center)));
        details.append_node(&node(StyleNode::new_new_style_id(
            TextStyle::CenteredHeading,
        )));
        details.append_node(&node(RdlReferenceNode::new(self.name_heading.clone())));
        details.append_node(&node(ParagraphNode::new()));
        details.append_node(&node(JustifyNode::new(TextJustify::Left)));
        details.append_node(&node(StyleNode::new_new_style_id(TextStyle::Body)));
        let name = server.name.borrow().clone();
        details.append_node(&node(TextNode::new_new_text_length(&name, -1)));
        details.append_node(&node(ParagraphNode::new()));
        details.append_node(&node(JustifyNode::new(TextJustify::Center)));
        details.append_node(&node(StyleNode::new_new_style_id(
            TextStyle::CenteredHeading,
        )));
        details.append_node(&node(RdlReferenceNode::new(
            self.description_heading.clone(),
        )));
        details.append_node(&node(ParagraphNode::new()));
        details.append_node(&node(JustifyNode::new(TextJustify::Left)));
        details.append_node(&node(StyleNode::new_new_style_id(TextStyle::Body)));
        let description = new_list();
        let text = server.description.borrow().clone();
        RichText::read_text(
            &text,
            text.encode_utf16().count() as u32,
            &description,
            false,
        );
        details.append(&description);
        details.append_node(&node(ParagraphNode::new()));
        let allow_new_players = server.allow_new_players.get();
        let requires_password = server.requires_password.get();
        if !allow_new_players || requires_password {
            details.append_node(&node(JustifyNode::new(TextJustify::Center)));
            details.append_node(&node(StyleNode::new_new_style_id(
                TextStyle::CenteredHeading,
            )));
            details.append_node(&node(RdlReferenceNode::new(self.notes_heading.clone())));
            details.append_node(&node(ParagraphNode::new()));
            details.append_node(&node(StyleNode::new_new_style_id(TextStyle::Body)));
            details.append_node(&node(JustifyNode::new(TextJustify::Left)));
            if !allow_new_players {
                details.append_node(&node(RdlReferenceNode::new(
                    self.no_new_players_text.clone(),
                )));
                details.append_node(&node(ParagraphNode::new()));
            }
            if requires_password {
                details.append_node(&node(RdlReferenceNode::new(self.password_text.clone())));
                details.append_node(&node(ParagraphNode::new()));
            }
        }
    }
    pub fn fill(&self) {
        let controls = self.controls();
        controls.table.clear_selection();
        let login = LoginManager::instance();
        let count = login.get_character_count();
        let rows = controls.table.get_row_count() as i32;
        controls.scroll.set_range(0.0, count as f32);
        let page = rows - 1;
        controls.scroll.set_page(page as f32);
        controls.scroll.set_step(1.0);
        self.first.set(FloatConversion::float_to_int(
            controls.scroll.ui_scroll_base().scroll_position.get(),
        ));
        if count > page {
            controls.scroll.show();
        } else {
            controls.scroll.hide();
        }

        let mut characters: Vec<Rc<CharacterSetCharacterInfo>> =
            Vec::with_capacity(count.max(0) as usize);
        for character_index in 0..count {
            characters.push(login.require_character(character_index));
        }

        if count != 0 {
            let ascending = self.ascending.borrow()[self.sort_column.get() as usize];
            let sort_column = self.sort_column.get() as i32;
            characters.sort_by(|left, right| {
                let mut order = 0;
                match sort_column {
                    Self::COLUMN_NAME => order = Self::compare_character_names(left, right),
                    Self::COLUMN_RANK => {
                        order = Self::compare_character_values(left.rank.get(), right.rank.get())
                    }
                    Self::COLUMN_MONEY => {
                        order = Self::compare_character_values(left.money.get(), right.money.get())
                    }
                    Self::COLUMN_SHIP => order = Self::compare_character_ships(left, right),
                    Self::COLUMN_SYSTEM => order = Self::compare_character_systems(left, right),
                    _ => {}
                }
                let order = if ascending { order } else { -order.signum() };
                order.cmp(&0)
            });
        } else {
            *self.selected.borrow_mut() = no_character();
        }

        let mut row = 1;
        for character_index in self.first.get()..count {
            if row >= rows {
                return;
            }
            let character = characters[character_index as usize].clone();
            self.set_row(row as u32, &character);
            if *character.id.borrow() == *self.selected.borrow() && !character.in_use.get() {
                controls.table.select(row as u32);
            }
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
    pub fn set_row(&self, row: u32, character: &Rc<CharacterSetCharacterInfo>) {
        let active = !character.in_use.get();
        let is_selected = active && *character.id.borrow() == *self.selected.borrow();
        let name = character.name.borrow().clone();
        self.set_text(row, Self::COLUMN_NAME as u32, &name, active, is_selected);
        self.set_text(
            row,
            Self::COLUMN_MONEY as u32,
            &(character.money.get() as i32).to_string(),
            active,
            is_selected,
        );
        self.set_text(
            row,
            Self::COLUMN_RANK as u32,
            &character.rank.get().to_string(),
            active,
            is_selected,
        );
        self.set_cell(
            row,
            Self::COLUMN_SHIP as u32,
            &Chat::get_ship_name(character.ship_archetype.get()),
            active,
            is_selected,
        );
        self.set_cell(
            row,
            Self::COLUMN_SYSTEM as u32,
            &Chat::get_system_name(character.system.get()),
            active,
            is_selected,
        );

        let table_row = self.controls().table.require_row(row);
        table_row.selectable.set(active);
        table_row.highlight.set(active);
        let data = PageCharacterSelectCharacterRowData::new(character.id.borrow().clone());
        table_row
            .data
            .copy_from(Some(data.clone() as Rc<dyn UIFastTableCountedRowData>));
        data.release();
    }
    pub fn row_data(&self, row: u32) -> Option<Rc<PageCharacterSelectCharacterRowData>> {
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
                .downcast::<PageCharacterSelectCharacterRowData>()
                .unwrap_or_else(|_| panic!("Unable to cast the row data to CharacterRowData."))
        })
    }
    pub fn select_row(&self) {
        let old = self.selected.borrow().clone();
        *self.selected.borrow_mut() = no_character();
        let controls = self.controls();
        let mut row = 0;
        if controls.table.get_selection(&mut row)
            && let Some(data) = self.row_data(row)
        {
            *self.selected.borrow_mut() = data.id.clone();
            let selected = data.id.clone();
            let mut new_character: Option<Rc<CharacterSetCharacterInfo>> = None;
            let mut old_character: Option<Rc<CharacterSetCharacterInfo>> = None;
            let login = LoginManager::instance();
            let count = login.get_character_count();
            let mut character_index = 0;
            while character_index < count && (new_character.is_none() || old_character.is_none()) {
                let character = login.require_character(character_index);
                if *character.id.borrow() == selected {
                    new_character = Some(character.clone());
                }
                if *character.id.borrow() == old {
                    old_character = Some(character.clone());
                }
                character_index += 1;
            }
            if let Some(new_character) = new_character {
                self.set_row(row, &new_character);
            }
            if let Some(old_character) = old_character {
                let mut old_row = 1;
                while old_row < controls.table.get_row_count() {
                    let row_data = self.row_data(old_row);
                    if let Some(row_data) = row_data
                        && row_data.id == old
                    {
                        self.set_row(old_row, &old_character);
                        break;
                    }
                    old_row += 1;
                }
            }
        }
        self.update_buttons();
    }
    pub fn hide_tips(&self) {
        let controls = self.controls();
        controls
            .load_character
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .new_character
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .delete_character
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .back
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .main_menu
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .server_details
            .base_rich_text_window_base()
            .has_tip
            .set(false);
        controls
            .motd
            .base_rich_text_window_base()
            .has_tip
            .set(false);
    }
    pub fn show_tips(&self) {
        let controls = self.controls();
        let show = |window: &dyn BaseRichTextWindow, ids: StringId| {
            window.base_rich_text_window_base().has_tip.set(true);
            window.base_rich_text_window_base().tip.text_id.set(ids);
        };
        show(&*controls.load_character, Self::IDS_LOAD_CHARACTER_TIP);
        show(&*controls.new_character, Self::IDS_NEW_CHARACTER_TIP);
        show(&*controls.delete_character, Self::IDS_DELETE_CHARACTER_TIP);
        show(&*controls.back, Self::IDS_SELECT_SERVER_TIP);
        show(
            &*controls.main_menu,
            ResourceStrings::IDS_BACK_TO_MAIN_MENU_TIP,
        );
        show(
            &*controls.server_details,
            ResourceStrings::IDS_SERVER_DESCRIPTION_TIP,
        );
        show(&*controls.motd, Self::IDS_SERVER_NEWS_TIP);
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
    pub fn update_buttons(&self) {
        let controls = self.controls();
        let any = *self.selected.borrow() != no_character();
        controls.load_character.window3_d_base().active.set(any);
        controls.delete_character.window3_d_base().active.set(any);
        controls.load_character.enabled.set(any);
        controls.delete_character.enabled.set(any);

        let room = LoginManager::instance().get_character_count() < 5;
        controls.new_character.window3_d_base().active.set(room);
        controls.new_character.enabled.set(room);
    }
    pub fn slide(&self) {
        let controls = self.controls();
        let time = self.time.get();
        let right = Vector::new(time as f32, 0.0, 0.0);
        let left = Vector::new((-time) as f32, 0.0, 0.0);
        let upward = Vector::new(0.0, time as f32, 0.0);
        Intro::set_offset(&control(&controls.load_character), right);
        Intro::set_offset(&control(&controls.new_character), right);
        Intro::set_offset(&control(&controls.delete_character), right);
        Intro::set_offset(&control(&controls.back), right);
        Intro::set_offset(&control(&controls.main_menu), right);
        controls
            .character_box
            .move_to(self.character_box_position.get() + left * 1.2);
        controls
            .motd_box
            .move_to(self.motd_box_position.get() + upward);
        controls
            .server_details_box
            .move_to(self.server_details_box_position.get() + right * 1.2);
    }
    pub fn update_motd(&self) {
        let version = Chat::message_of_the_day_version();
        if version == self.motd_version.get() {
            return;
        }

        self.motd_version.set(version);
        let motd = self.controls().motd.clone();
        motd.clear();
        motd.append_node(&node(JustifyNode::new(TextJustify::Center)));
        motd.append_node(&node(StyleNode::new_new_style_id(
            TextStyle::CenteredHeading,
        )));
        motd.append_node(&node(RdlReferenceNode::new(self.motd_heading.clone())));
        motd.append_node(&node(ParagraphNode::new()));
        motd.append_node(&node(JustifyNode::new(TextJustify::Left)));
        motd.append_node(&node(StyleNode::new_new_style_id(TextStyle::Body)));
        motd.append(&Chat::get_message_of_the_day());
    }
    pub fn close(&self) {
        let controls = self.controls();
        self.closing.set(true);
        self.time.set(0.0);
        controls.load_character.enabled.set(false);
        controls.new_character.enabled.set(false);
        controls.delete_character.enabled.set(false);
        controls.back.enabled.set(false);
        controls.main_menu.enabled.set(false);
        controls
            .load_character
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls
            .new_character
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls
            .delete_character
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls.back.base_rich_text_window_base().frozen.set(true);
        controls
            .main_menu
            .base_rich_text_window_base()
            .frozen
            .set(true);
        controls.server_details.hide();
        controls.motd.hide();
        controls.title.hide();
        controls.table.hide();
        controls.scroll.hide();
        InterfaceSound::play(InterfaceSoundId::MotionSwish);
        self.hide_tips();
    }
    pub fn controls(&self) -> Rc<PageCharacterSelectControlSet> {
        self.controls
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The page is not set up."))
    }
    pub fn compare_character_names(
        left: &Rc<CharacterSetCharacterInfo>,
        right: &Rc<CharacterSetCharacterInfo>,
    ) -> i32 {
        AsciiLowerCaseComparer::compare(&left.name.borrow(), &right.name.borrow())
    }
    pub fn compare_character_ships(
        left: &Rc<CharacterSetCharacterInfo>,
        right: &Rc<CharacterSetCharacterInfo>,
    ) -> i32 {
        let second = Chat::get_ship_name(right.ship_archetype.get());
        let first = Chat::get_ship_name(left.ship_archetype.get());
        RichTextLayout::compare_text(&first, &second, false)
    }
    pub fn compare_character_systems(
        left: &Rc<CharacterSetCharacterInfo>,
        right: &Rc<CharacterSetCharacterInfo>,
    ) -> i32 {
        let second = Chat::get_system_name(right.system.get());
        let first = Chat::get_system_name(left.system.get());
        RichTextLayout::compare_text(&first, &second, false)
    }
    pub fn compare_character_values(left: u32, right: u32) -> i32 {
        left.wrapping_sub(right) as i32
    }
}

impl LinkTree<dyn Window3D> for PageCharacterSelect {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PageCharacterSelect {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.motd_heading.delete();
        self.notes_heading.delete();
        self.no_new_players_text.delete();
        self.password_text.delete();
        self.description_heading.delete();
        self.name_heading.delete();
        self.title_text.delete();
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
        crate::interface::ui_page_master_window_setup(self, parent, None);
        self.next_state.set(IntroState::None);
        *self.controls.borrow_mut() = Some(PageCharacterSelectControlSet::new(&self.rc()));
        self.loading.set(false);
        EventIHandler::add(self, UserCommand::Cancel);

        let controls = self.controls();
        let table = controls.table.clone();
        table.set_tip_mode(TableToolTipMode::Cell);
        table.base_rich_text_window_base().has_tip.set(true);
        let text_context = table.base_rich_text_window_base().text_context.clone();
        *self.sort_image.borrow_mut() =
            text_context.create_image(Some("interface\\intro\\images\\uppip.bmp"));
        *self.sort_image_ascending.borrow_mut() =
            text_context.create_image(Some("interface\\intro\\images\\DownPip.bmp"));
        let headings = Self::with_character_headings(|cell| cell.borrow().clone());
        let tips = Self::with_character_tips(|cell| cell.borrow().clone());
        for column in 0..Self::COLUMN_COUNT as usize {
            self.headers[column]
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();
            Intro::read_infocard(headings[column], &self.headers[column]);
            self.ascending.borrow_mut()[column] = true;
            if let Some(tip) = table.get_cell_tip(0, column as u32) {
                tip.text_id.set(tips[column]);
            }
        }
        self.name_heading
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(Self::IDS_SERVER_NAME, &self.name_heading);
        self.description_heading
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        RichText::read_infocard(
            ResourceStrings::IDS_SERVER_DESCRIPTION,
            &self.description_heading,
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
        self.title_text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        Intro::read_infocard(Self::IDS_SELECT_CHARACTER, &self.title_text);
        self.motd_heading
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        Intro::read_infocard(Self::IDS_SERVER_NEWS, &self.motd_heading);
        self.notes_heading
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        Intro::read_infocard(ResourceStrings::IDS_OTHER_INFORMATION, &self.notes_heading);

        table.set_line_color(InterfaceColors::light_blue_alpha());
        table.ui_fast_table_base().resize_columns.set(true);
        table.ui_fast_table_base().single_line.set(true);
        table.set_header_rows(1);
        table.set_border(false, false, false, true);
        table.ui_fast_table_base().selection_bar.set(false);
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
            .set_range(0.0, (table.get_row_count().wrapping_sub(1)) as f32);
        controls
            .scroll
            .set_page((table.get_row_count().wrapping_sub(1)) as f32);
        controls.scroll.set_step(1.0);
        controls.scroll.set_scroll_value(0.0);
        controls.server_details.set_auto_scroll_bar(true);
        controls.motd.set_auto_scroll_bar(true);
        self.motd_version.set(0);
        self.update_motd();

        if !Intro::load_table_state(&self.table_state, Some("CharacterTable")) {
            table.get_state(&self.table_state);
            let columns = Self::with_character_columns(|cell| cell.borrow().clone());
            let count = Self::COLUMN_COUNT as usize;
            self.table_state.columns.borrow_mut()[..count].copy_from_slice(&columns[..count]);
        }
        table.set_state(&self.table_state);

        controls.title.clear();
        controls
            .title
            .append_node(&node(StyleNode::new_new_style_id(TextStyle::Title)));
        controls
            .title
            .append_node(&node(RdlReferenceNode::new(self.title_text.clone())));

        *self.selected.borrow_mut() = no_character();
        self.show_headings();

        let login = LoginManager::instance();
        self.show_server(&login.get_server());

        login.load_new_characters();
        let this = self.rc();
        Modal::run(async move {
            if login.request_characters().await == WaitResult::Received {
                this.fill();
            }
            controls.new_character.show();
            controls.load_character.show();
            controls.delete_character.show();
            this.update_buttons();

            this.time.set(-1.0);
            this.closing.set(false);
            this.choice.set(CharacterPageChoice::Back);
            controls
                .load_character
                .base_rich_text_window_base()
                .frozen
                .set(true);
            controls
                .new_character
                .base_rich_text_window_base()
                .frozen
                .set(true);
            controls
                .delete_character
                .base_rich_text_window_base()
                .frozen
                .set(true);
            controls.back.base_rich_text_window_base().frozen.set(true);
            controls
                .main_menu
                .base_rich_text_window_base()
                .frozen
                .set(true);
            controls.server_details.hide();
            controls.motd.hide();
            controls.title.hide();
            table.hide();
            controls.scroll.hide();
            this.character_box_position.set(
                controls
                    .character_box
                    .window3_d_base()
                    .transform
                    .get()
                    .translation,
            );
            this.motd_box_position.set(
                controls
                    .motd_box
                    .window3_d_base()
                    .transform
                    .get()
                    .translation,
            );
            this.server_details_box_position.set(
                controls
                    .server_details_box
                    .window3_d_base()
                    .transform
                    .get()
                    .translation,
            );
        });
        true
    }
    fn on_close(&self) {
        EventIHandler::remove(self, UserCommand::Cancel);
        if self.controls.borrow().is_some() {
            let controls = self.controls();
            controls.table.get_state(&self.table_state);
            Intro::save_table_state(&self.table_state, Some("CharacterTable"));
            let text_context = controls
                .table
                .base_rich_text_window_base()
                .text_context
                .clone();
            let sort_image = self.sort_image.borrow().clone();
            text_context.destroy_image(sort_image.as_ref());
            let sort_image_ascending = self.sort_image_ascending.borrow().clone();
            text_context.destroy_image(sort_image_ascending.as_ref());
        }
        crate::interface::ui_page_master_window_on_close(self);
        *self.controls.borrow_mut() = None;
    }
    fn update(&self) {
        self.update_motd();
        self.update_own();

        let controls = self.controls();
        if self.time.get() < 1.0 && !self.closing.get() {
            let mut time = self.time.get();
            Intro::slide_in(&mut time, 1.3);
            self.time.set(time);
            if self.time.get() < 0.0 {
                self.slide();
            } else if self.time.get() > 0.0 {
                let none = Vector::new(0.0, 0.0, 0.0);
                Intro::set_offset(&control(&controls.load_character), none);
                Intro::set_offset(&control(&controls.new_character), none);
                Intro::set_offset(&control(&controls.delete_character), none);
                Intro::set_offset(&control(&controls.back), none);
                Intro::set_offset(&control(&controls.main_menu), none);
                controls
                    .character_box
                    .move_to(self.character_box_position.get());
                controls.motd_box.move_to(self.motd_box_position.get());
                controls
                    .server_details_box
                    .move_to(self.server_details_box_position.get());
                controls
                    .load_character
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                controls
                    .new_character
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                controls
                    .delete_character
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                controls.back.base_rich_text_window_base().frozen.set(false);
                controls
                    .main_menu
                    .base_rich_text_window_base()
                    .frozen
                    .set(false);
                controls.server_details.show();
                controls.motd.show();
                controls.title.show();
                controls.table.show();
                if LoginManager::instance().get_character_count()
                    > controls.table.get_row_count().wrapping_sub(1) as i32
                {
                    controls.scroll.show();
                } else {
                    controls.scroll.hide();
                }
                self.show_tips();
                self.time.set(2.0);
            }
            if self.time.get() > -0.5 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        } else if self.closing.get() {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            if self.time.get() > -0.9 {
                self.slide();
            } else {
                controls.load_character.hide();
                controls.new_character.hide();
                controls.delete_character.hide();
                controls.back.hide();
                controls.main_menu.hide();
                controls.server_details.hide();
                controls.motd.hide();
                controls.title.hide();
                controls.character_box.hide();
                controls.motd_box.hide();
                controls.server_details_box.hide();
                self.closing.set(false);
                match self.choice.get() {
                    CharacterPageChoice::MainMenu => {
                        ListServer::disconnect();
                        self.next_state.set(IntroState::Menu);
                    }
                    CharacterPageChoice::NewCharacter => {
                        let create_character = Self::create_character();
                        *create_character.request.borrow_mut() = NewCharacterRequest::new();
                        let from =
                            LoginManager::instance().new_character_factions.borrow()[0].clone();
                        let request = create_character.request.borrow().clone();
                        request.nickname.set(from.id.get());
                        request
                            .base_2
                            .set(from.bases.borrow().first().copied().unwrap_or_default());
                        request
                            .package
                            .set(from.packages.borrow().first().copied().unwrap_or_default());
                        request
                            .pilot
                            .set(from.pilots.borrow().first().copied().unwrap_or_default());
                        self.next_state.set(IntroState::NewCharacter);
                    }
                    CharacterPageChoice::Load => {
                        self.gone.set(true);
                    }
                    _ => {
                        ListServer::disconnect();
                        self.next_state.set(IntroState::Multiplayer);
                    }
                }
            }
        }

        if self.load_now.get() {
            self.load_now.set(false);
            self.gone.set(false);
            if !self.loading.get() {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                let mut row = 0;
                if controls.table.get_selection(&mut row)
                    && let Some(data) = self.row_data(row)
                {
                    self.loading.set(true);
                    *self.selected.borrow_mut() = data.id.clone();
                    self.next_state.set(IntroState::StartingGame);
                    if *self.selected.borrow() != *self.character.borrow() {
                        Chat::reset();
                    }
                    let selected = self.selected.borrow().clone();
                    *self.character.borrow_mut() = selected;
                }
            }
        }
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            match CharacterPageButton(value) {
                CharacterPageButton::MainMenu => {
                    self.close();
                    self.choice.set(CharacterPageChoice::MainMenu);
                    return true;
                }
                CharacterPageButton::Back => {
                    self.close();
                    self.choice.set(CharacterPageChoice::Back);
                    return true;
                }
                CharacterPageButton::New => {
                    self.close();
                    self.choice.set(CharacterPageChoice::NewCharacter);
                    return true;
                }
                CharacterPageButton::Load => {
                    self.close();
                    self.choice.set(CharacterPageChoice::Load);
                    return true;
                }
                CharacterPageButton::Delete => {
                    let mut row = 0;
                    if self.controls().table.get_selection(&mut row)
                        && let Some(data) = self.row_data(row)
                    {
                        let name = LoginManager::instance()
                            .require_character_id(&data.id)
                            .name
                            .borrow()
                            .clone();
                        NeuroNetLoadSave::confirm_delete(Some(&self.window3_d_rc()), &name, None);
                    }
                    return true;
                }
                _ => {}
            }
            return false;
        }

        let table = self
            .controls
            .borrow()
            .as_ref()
            .map(|controls| controls.table.clone());
        match command {
            WindowCommand::TableSelected => {
                if !same_object(sender, table.as_ref()) {
                    return false;
                }
                self.select_row();
                return true;
            }
            WindowCommand::ConfirmDeclined => {
                self.handle_command(
                    WindowCommand::TextMessageButtonClicked,
                    None,
                    CharacterPageButton::Cancelled.0,
                );
                return true;
            }
            WindowCommand::ConfirmAccepted => {
                let controls = self.controls();
                let mut row = 0;
                if !controls.table.get_selection(&mut row) {
                    return true;
                }
                let this = self.rc();
                Modal::run(async move {
                    let id = Required::require(this.row_data(row).as_ref()).id.clone();
                    let login = LoginManager::instance();
                    let mut result = login.destroy_character(&id).await;
                    if result == WaitResult::Received {
                        controls.table.clear_selection();
                        *this.selected.borrow_mut() = no_character();
                    } else if result == WaitResult::Cancelled {
                        this.next_state.set(IntroState::Servers);
                    } else {
                        GeneralDialogs::show_error(
                            ResourceStrings::IDS_CHARACTER_DESTROY_FAILED,
                            false,
                        )
                        .await;
                        login.load_new_characters();
                        result = login.request_characters().await;
                        if result != WaitResult::Received {
                            if result != WaitResult::Cancelled {
                                GeneralDialogs::show_error(
                                    ResourceStrings::IDS_CHARACTER_LIST_FAILED,
                                    false,
                                )
                                .await;
                            }
                            this.next_state.set(IntroState::Servers);
                        }
                    }
                    this.fill();
                    this.update_buttons();
                });
                return true;
            }
            WindowCommand::ItemClicked => {
                if same_object(sender, table.as_ref()) {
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
            WindowCommand::ScrollMoved => {
                self.fill();
                return true;
            }
            WindowCommand::ItemDoubleClicked if same_object(sender, table.as_ref()) => {
                self.close();
                self.choice.set(CharacterPageChoice::Load);
                return true;
            }
            _ => {}
        }
        false
    }
}

impl UIPageMasterWindow for PageCharacterSelect {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PageCharacterSelect {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PageCharacterSelect {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return crate::interface::ui_page_master_window_handle(self, event);
        }

        if !self.closing.get() {
            ListServer::disconnect();
            let ini_file = ClientConfig::current().ini_file.borrow().clone();
            let this = self.rc();
            Modal::run(async move {
                if !ListServer::join(&ini_file).await {
                    LoginManager::instance().reset();
                    this.next_state.set(IntroState::Multiplayer);
                } else {
                    this.next_state.set(IntroState::Servers);
                }
            });
        }
        true
    }
}

#[derive(Default)]
pub struct PageCharacterSelectCharacterRowData {
    pub this: Weak<Self>,
    pub base: UIFastTableCountedRowDataBase,
    pub id: CharacterId,
}

impl PageCharacterSelectCharacterRowData {
    pub fn new(id: CharacterId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIFastTableCountedRowDataBase::new(),
            id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIFastTableCountedRowData for PageCharacterSelectCharacterRowData {
    fn ui_fast_table_counted_row_data_base(&self) -> &UIFastTableCountedRowDataBase {
        &self.base
    }
    fn ui_fast_table_counted_row_data_rc(&self) -> Rc<dyn UIFastTableCountedRowData> {
        self.rc()
    }
}

pub struct PageCharacterSelectControlSet {
    pub this: Weak<Self>,
    pub table: Rc<dyn UIFastTable>,
    pub scroll: Rc<dyn UIScroll>,
    pub load_character: Rc<UITextMessageButton>,
    pub new_character: Rc<UITextMessageButton>,
    pub delete_character: Rc<UITextMessageButton>,
    pub back: Rc<UITextMessageButton>,
    pub main_menu: Rc<UITextMessageButton>,
    pub character_box: Rc<dyn Window3D>,
    pub motd_box: Rc<dyn Window3D>,
    pub server_details_box: Rc<dyn Window3D>,
    pub title: Rc<dyn RichTextWindow>,
    pub server_details: Rc<dyn RichTextWindow>,
    pub motd: Rc<dyn RichTextWindow>,
}

impl PageCharacterSelectControlSet {
    pub fn new(page: &Rc<PageCharacterSelect>) -> Rc<Self> {
        let table = page.require_window::<dyn UIFastTable>("CharacterTable");
        let scroll = page.require_window::<dyn UIScroll>("CharacterScroll");
        let load_character = page.require_window::<UITextMessageButton>("LoadCharacter");
        let new_character = page.require_window::<UITextMessageButton>("NewCharacter");
        let delete_character = page.require_window::<UITextMessageButton>("DeleteCharacter");
        let back = page.require_window::<UITextMessageButton>("Back");
        let main_menu = page.require_window::<UITextMessageButton>("MainMenu");
        let character_box = page.require_window::<dyn Window3D>("CharacterBox");
        let motd_box = page.require_window::<dyn Window3D>("MOTDBox");
        let server_details_box = page.require_window::<dyn Window3D>("ServerDetailsBox");
        let title = page.require_window::<dyn RichTextWindow>("Title");
        let server_details = page.require_window::<dyn RichTextWindow>("ServerDetails");
        let motd = page.require_window::<dyn RichTextWindow>("MOTD");
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            table,
            scroll,
            load_character,
            new_character,
            delete_character,
            back,
            main_menu,
            character_box,
            motd_box,
            server_details_box,
            title,
            server_details,
            motd,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
