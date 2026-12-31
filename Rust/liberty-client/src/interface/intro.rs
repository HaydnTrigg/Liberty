use crate::ClientConfig;
use crate::ClientMain;
use crate::ListServer;
use crate::LoginManager;
use crate::ServerLocation;
use crate::bases::GameEnvironment;
use crate::common::FrameTiming;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::common::registry_store::RegistryStore;
use crate::interface::CharacterPageButton;
use crate::interface::Image;
use crate::interface::ImageBase;
use crate::interface::IntroFocus;
use crate::interface::IntroReturnMode;
use crate::interface::IntroState;
use crate::interface::MouseRay;
use crate::interface::PageAccountSelect;
use crate::interface::PageCharacterSelect;
use crate::interface::PageCharacterSelectSingle;
use crate::interface::PageOptions;
use crate::interface::PagePilotSelect;
use crate::interface::PageServerSelect;
use crate::interface::PilotPageButton;
use crate::interface::RegistryKeyStack;
use crate::interface::RichText;
use crate::interface::TypeSelect;
use crate::interface::UIFastTable;
use crate::interface::UIPageMasterWindow;
use crate::interface::UIPageMasterWindowBase;
use crate::interface::UIPagePageLoader;
use crate::interface::UITableState;
use crate::interface::Window3D;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::same_window;
use crate::screens::Chat;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetPreferences;
use crate::screens::Player;
use glam::Vec3;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::CharacterId;
use liberty_game::common::ImageNode;
use liberty_game::common::JustifyNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::TextStyle;
use liberty_platform::interop::Point;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::thread::LocalKey;

thread_local! {
    static INTRO_CHOSEN_SCENE: Cell<i32> = const { Cell::new(-1) };
    static INTRO_DRAW_SCRIPTS: Cell<bool> = const { Cell::new(true) };
    static INTRO_INTRO_FOCUS: RefCell<Option<Rc<IntroFocus>>> = RefCell::new(Default::default());
    static INTRO_PAGE_ACCOUNT_SELECT: RefCell<Option<Rc<PageAccountSelect>>> = RefCell::new(Default::default());
    static INTRO_PAGE_CHARACTER_SELECT: RefCell<Option<Rc<PageCharacterSelect>>> = RefCell::new(Default::default());
    static INTRO_PAGE_CHARACTER_SELECT_SINGLE: RefCell<Option<Rc<PageCharacterSelectSingle>>> = RefCell::new(Default::default());
    static INTRO_PAGE_OPTIONS: RefCell<Option<Rc<PageOptions>>> = RefCell::new(Default::default());
    static INTRO_PAGE_PILOT_SELECT: RefCell<Option<Rc<PagePilotSelect>>> = RefCell::new(Default::default());
    static INTRO_PAGE_SERVER_SELECT: RefCell<Option<Rc<PageServerSelect>>> = RefCell::new(Default::default());
    static INTRO_TYPE_SELECT: RefCell<Option<Rc<TypeSelect>>> = RefCell::new(Default::default());
    static INTRO_INTRO_SCENE: Cell<i32> = Cell::new(Default::default());
    static INTRO_NO_CHARACTER: RefCell<CharacterId> = RefCell::new(Default::default());
    static INTRO_RETURN_MODE: Cell<IntroReturnMode> = Cell::new(Default::default());
    static INTRO_SCREEN_LOGO: RefCell<String> = RefCell::new("".to_string());
    static INTRO_IN_SERVER_SELECT: Cell<bool> = Cell::new(Default::default());
}

#[derive(Clone, Copy)]
pub struct TableSort<'a> {
    pub column: u32,
    pub ascending: bool,
    pub image: Option<&'a Rc<dyn TextRenderContextImage>>,
    pub image_ascending: Option<&'a Rc<dyn TextRenderContextImage>>,
}

pub struct Intro;

impl Intro {
    pub fn chosen_scene() -> i32 {
        INTRO_CHOSEN_SCENE.with(Cell::get)
    }
    pub fn set_chosen_scene(value: i32) {
        INTRO_CHOSEN_SCENE.with(|cell| cell.set(value));
    }
    pub fn draw_scripts() -> bool {
        INTRO_DRAW_SCRIPTS.with(Cell::get)
    }
    pub fn set_draw_scripts(value: bool) {
        INTRO_DRAW_SCRIPTS.with(|cell| cell.set(value));
    }
    pub fn with_intro_focus<R>(f: impl FnOnce(&RefCell<Option<Rc<IntroFocus>>>) -> R) -> R {
        INTRO_INTRO_FOCUS.with(f)
    }
    pub fn with_page_account_select<R>(
        f: impl FnOnce(&RefCell<Option<Rc<PageAccountSelect>>>) -> R,
    ) -> R {
        INTRO_PAGE_ACCOUNT_SELECT.with(f)
    }
    pub fn with_page_character_select<R>(
        f: impl FnOnce(&RefCell<Option<Rc<PageCharacterSelect>>>) -> R,
    ) -> R {
        INTRO_PAGE_CHARACTER_SELECT.with(f)
    }
    pub fn with_page_character_select_single<R>(
        f: impl FnOnce(&RefCell<Option<Rc<PageCharacterSelectSingle>>>) -> R,
    ) -> R {
        INTRO_PAGE_CHARACTER_SELECT_SINGLE.with(f)
    }
    pub fn with_page_options<R>(f: impl FnOnce(&RefCell<Option<Rc<PageOptions>>>) -> R) -> R {
        INTRO_PAGE_OPTIONS.with(f)
    }
    pub fn with_page_pilot_select<R>(
        f: impl FnOnce(&RefCell<Option<Rc<PagePilotSelect>>>) -> R,
    ) -> R {
        INTRO_PAGE_PILOT_SELECT.with(f)
    }
    pub fn with_page_server_select<R>(
        f: impl FnOnce(&RefCell<Option<Rc<PageServerSelect>>>) -> R,
    ) -> R {
        INTRO_PAGE_SERVER_SELECT.with(f)
    }
    pub fn with_type_select<R>(f: impl FnOnce(&RefCell<Option<Rc<TypeSelect>>>) -> R) -> R {
        INTRO_TYPE_SELECT.with(f)
    }
    pub fn intro_scene() -> i32 {
        INTRO_INTRO_SCENE.with(Cell::get)
    }
    pub fn set_intro_scene(value: i32) {
        INTRO_INTRO_SCENE.with(|cell| cell.set(value));
    }
    pub fn with_no_character<R>(f: impl FnOnce(&RefCell<CharacterId>) -> R) -> R {
        INTRO_NO_CHARACTER.with(f)
    }
    pub fn static_return_mode() -> IntroReturnMode {
        INTRO_RETURN_MODE.with(Cell::get)
    }
    pub fn set_static_return_mode(value: IntroReturnMode) {
        INTRO_RETURN_MODE.with(|cell| cell.set(value));
    }
    pub fn with_screen_logo<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        INTRO_SCREEN_LOGO.with(f)
    }
    fn get_or_create<T>(
        key: &'static LocalKey<RefCell<Option<Rc<T>>>>,
        make: impl FnOnce() -> Rc<T>,
    ) -> Rc<T> {
        if let Some(existing) = key.with(|cell| cell.borrow().clone()) {
            return existing;
        }
        let made = make();
        key.with(|cell| *cell.borrow_mut() = Some(made.clone()));
        made
    }
    fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
        list.render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&node));
    }
    pub fn close_children(window: &Rc<dyn Window3D>) {
        let mut next;
        let mut child = window.window3d_base().child();
        while let Some(current) = child {
            next = current.window3d_base().next();
            let r#type = current.window3d_base().r#type.borrow().clone();
            current.on_close();
            if r#type.as_deref() == Some("StaticControl") {
                current.delete();
            }
            child = next;
        }
    }
    pub fn get_intro_focus() -> Rc<IntroFocus> {
        Self::get_or_create(&INTRO_INTRO_FOCUS, IntroFocus::new)
    }
    pub fn get_page_account_select() -> Rc<PageAccountSelect> {
        Self::get_or_create(&INTRO_PAGE_ACCOUNT_SELECT, PageAccountSelect::new)
    }
    pub fn get_page_character_select() -> Rc<PageCharacterSelect> {
        Self::get_or_create(&INTRO_PAGE_CHARACTER_SELECT, PageCharacterSelect::new)
    }
    pub fn get_page_character_select_single() -> Rc<PageCharacterSelectSingle> {
        Self::get_or_create(
            &INTRO_PAGE_CHARACTER_SELECT_SINGLE,
            PageCharacterSelectSingle::new,
        )
    }
    pub fn get_page_options() -> Rc<PageOptions> {
        Self::get_or_create(&INTRO_PAGE_OPTIONS, PageOptions::new)
    }
    pub fn get_page_pilot_select() -> Rc<PagePilotSelect> {
        Self::get_or_create(&INTRO_PAGE_PILOT_SELECT, || {
            PagePilotSelect::new(PageCharacterSelect::create_character())
        })
    }
    pub fn get_page_server_select() -> Rc<PageServerSelect> {
        Self::get_or_create(&INTRO_PAGE_SERVER_SELECT, PageServerSelect::new)
    }
    pub fn get_type_select() -> Rc<TypeSelect> {
        Self::get_or_create(&INTRO_TYPE_SELECT, TypeSelect::new)
    }
    pub fn read_ini(file: Option<&str>) {
        let path = file.map(DataFolder::path).unwrap_or_default();

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Images") {
                continue;
            }

            while ini.read_value() {
                if ini.is_value("TgaPath") {
                    let value = ini.value();
                    Image::with_tga_path(|cell| *cell.borrow_mut() = value);
                } else if ini.is_value("ScreenType")
                    || ini.is_value("ScreenExit")
                    || ini.is_value("ScreenReset")
                    || ini.is_value("Screen1")
                    || ini.is_value("Screen2")
                    || ini.is_value("Screen3")
                    || ini.is_value("Screen4")
                {
                } else if ini.is_value("bDrawScripts") {
                    Self::set_draw_scripts(ini.get_bool(0));
                }
            }
        }
        Self::with_screen_logo(|cell| *cell.borrow_mut() = "FRONT_freelancerlogo.tga".to_string());
        Self::set_intro_scene(GameRandom::next(3));
        if Self::chosen_scene() != -1 {
            Self::set_intro_scene(Self::chosen_scene());
        }
    }
    pub fn load_table_state(state: &Rc<UITableState>, name: Option<&str>) -> bool {
        let mut result = false;
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        if keys.open(registry_key.as_deref()).is_some() && keys.open(name).is_some() {
            result = state.load(&keys);
            keys.close_top();
        }
        keys.close_top();
        keys.dispose();
        result
    }
    pub fn read_infocard(ids: StringId, list: &Rc<dyn RenderDisplayList>) {
        if RichText::read_infocard(ids, list) {
            RichText::remove_last_paragraph(list);
        }
    }
    pub fn save_table_state(state: &Rc<UITableState>, name: Option<&str>) {
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        if keys.create(registry_key.as_deref()).is_some() && keys.create(name).is_some() {
            state.save(&keys);
            keys.close_top();
        }
        keys.dispose();
    }
    pub fn set_offset(control: &Rc<dyn WindowControl>, offset: Vec3) {
        control.set_model_offset(offset);
    }
    pub fn set_table_cell(
        table: &Rc<dyn UIFastTable>,
        row: u32,
        column: u32,
        list: &Rc<dyn RenderDisplayList>,
        active: bool,
        selected: bool,
        sort: TableSort<'_>,
    ) {
        let TableSort {
            column: sort_column,
            ascending,
            image: sort_image,
            image_ascending: sort_image_ascending,
        } = sort;
        let mut cell = None;
        if !table.get_cell(row, column, &mut cell) {
            return;
        }
        let cell = cell.expect("The table returned no cell.");

        cell.render_display_list_base().nodes.borrow_mut().clear();
        let mut sorted = false;
        if row == 0 {
            if column == sort_column {
                Self::add_node(&cell, StyleNode::new_new_style_id(TextStyle::ColumnSorted));
                sorted = true;
            } else {
                Self::add_node(&cell, StyleNode::new_new_style_id(TextStyle::Column));
            }
            Self::add_node(&cell, JustifyNode::new(TextJustify::Center));
        } else {
            if !active {
                Self::add_node(&cell, StyleNode::new_new_style_id(TextStyle::RowInactive));
            } else if selected {
                Self::add_node(&cell, StyleNode::new_new_style_id(TextStyle::RowSelected));
            } else {
                Self::add_node(&cell, StyleNode::new_new_style_id(TextStyle::Row));
            }
            Self::add_node(
                &cell,
                JustifyNode::new(if column == 0 {
                    TextJustify::Left
                } else {
                    TextJustify::Center
                }),
            );
        }

        let nodes = list.render_display_list_base().nodes.borrow().clone();
        for node in nodes.iter() {
            let copy = RdlEntry::duplicate(node);
            cell.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(copy);
        }

        if sorted {
            let image = if ascending {
                sort_image_ascending.cloned()
            } else {
                sort_image.cloned()
            };
            Self::add_node(&cell, ImageNode::new_new_image(image));
        }
        table.update_cell(row, column);
    }
    pub fn slide_in(time: &mut f64, speed: f64) {
        let mut delta_time = FrameTiming::get_delta();
        if delta_time > 0.5 {
            delta_time = 0.5;
        }
        *time += delta_time * speed;
    }
    pub fn text_list(text: &str) -> Rc<dyn RenderDisplayList> {
        let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        Self::add_node(&list, TextNode::new_new_text_length(text, -1));
        list
    }
    pub fn in_server_select() -> bool {
        INTRO_IN_SERVER_SELECT.with(Cell::get)
    }
    pub fn set_in_server_select(value: bool) {
        INTRO_IN_SERVER_SELECT.with(|cell| cell.set(value));
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.intro"));
        let _scope = CensusScope::new(census.clone(), "intro");
        let tga_path = Image::with_tga_path(|cell| cell.borrow().clone());
        census.text(Some("tga_path"), Some(&tga_path));
        let screen_logo = Self::with_screen_logo(|cell| cell.borrow().clone());
        census.text(Some("screen_logo"), Some(&screen_logo));
        census.flag(Some("draw_scripts"), Self::draw_scripts());
    }
    pub fn begin_multiplayer() {
        ListServer::disconnect();
        Player::clear_group_mission();
        LoginManager::instance().reset();
        ListServer::set_location(ServerLocation::Remote);
        Self::get_intro_focus().multiplayer.set(true);
        Chat::create_message_window();
    }
    pub fn choose_menu_button(state: IntroState) {
        Self::get_type_select().handle_command(
            WindowCommand::TextMessageButtonClicked,
            None,
            state.0,
        );
    }
    pub fn choose_new_game(state: IntroState) {
        Self::choose_menu_button(IntroState::NewGame);
        NeuroNetExit::click_new_game(state);
    }
    pub fn choose_scene(scene: i32) {
        Self::set_chosen_scene(scene);
    }
    pub fn clear_screen(color: Rgba) {
        OpenGl::set_viewport_to_camera(None);
        OpenGl::clear_color(
            color.r as f32 / 255.0,
            color.g as f32 / 255.0,
            color.b as f32 / 255.0,
            color.a as f32 / 255.0,
        );
        OpenGl::clear(true, true);
    }
    pub fn click_character_select(button: CharacterPageButton) {
        Self::get_page_character_select().handle_command(
            WindowCommand::TextMessageButtonClicked,
            None,
            button.0,
        );
    }
    pub fn click_pilot_select(button: PilotPageButton) {
        Self::get_page_pilot_select().handle_command(
            WindowCommand::TextMessageButtonClicked,
            None,
            button.0,
        );
    }
    pub fn close_page() {
        let intro = Self::get_intro_focus();
        intro.close_window();
        intro.state.set(IntroState::CharacterMade);
    }
    pub fn create_image() -> Option<Rc<dyn ImageBase>> {
        Some(Image::new())
    }
    pub fn get() -> Rc<dyn GameEnvironment> {
        Self::get_intro_focus()
    }
    pub fn get_menu_button_center(state: IntroState, center: &mut Point) -> bool {
        let menu = Self::get_type_select();
        for button in menu.buttons.iter() {
            if button.message.get() == state.0 {
                let corner = button.window3d_base().transform.get().translation;
                return MouseRay::world_to_pixel(
                    corner
                        + Vec3::new(
                            button.base.width.get() * 0.5,
                            -button.base.height.get() * 0.5,
                            0.0,
                        ),
                    center,
                );
            }
        }
        false
    }
    pub fn get_options() -> Option<Rc<NeuroNetPreferences>> {
        Self::get_page_options().preferences.borrow().clone()
    }
    pub fn get_pilot_select() -> Option<Rc<PagePilotSelect>> {
        let intro = Self::get_intro_focus();
        let page = Self::get_page_pilot_select();
        let page_window: Rc<dyn Window3D> = page.clone();
        let open_page = intro.open_page.borrow().clone();
        let shown = intro.state.get() == IntroState::NewCharacter
            && intro.previous_state.get() == IntroState::NewCharacter
            && same_window(open_page.as_ref(), Some(&page_window))
            && !page.closing.get()
            && page.time.get() >= 2.0;
        if shown { Some(page) } else { None }
    }
    pub fn is_character_select_idle() -> bool {
        let intro = Self::get_intro_focus();
        let page = Self::get_page_character_select();
        let page_window: Rc<dyn Window3D> = page.clone();
        let open_page = intro.open_page.borrow().clone();
        Self::is_current_environment(&intro)
            && intro.state.get() == IntroState::Characters
            && intro.previous_state.get() == IntroState::Characters
            && same_window(open_page.as_ref(), Some(&page_window))
            && !page.closing.get()
            && page.time.get() >= 2.0
    }
    pub fn is_menu_idle() -> bool {
        let intro = Self::get_intro_focus();
        let menu = Self::get_type_select();
        Self::is_current_environment(&intro)
            && intro.state.get() == IntroState::Menu
            && intro.previous_state.get() == IntroState::Menu
            && menu.selection.get() == IntroState::None
            && !menu.closing.get()
            && menu.time.get() > 1.0
    }
    fn is_current_environment(intro: &Rc<IntroFocus>) -> bool {
        ClientMain::with_current_environment(|cell| {
            cell.borrow().as_ref().is_some_and(|environment| {
                std::ptr::addr_eq(Rc::as_ptr(environment), Rc::as_ptr(intro))
            })
        })
    }
    pub fn is_return_pending() -> bool {
        Self::static_return_mode() != IntroReturnMode::None
    }
    pub fn load_ini(file: Option<&str>) {
        Self::read_ini(file);
    }
    pub fn open_page(file: &str) -> Option<Rc<dyn UIPageMasterWindow>> {
        let loader = UIPagePageLoader::new();
        if !loader.load(Some(file)) {
            return None;
        }
        let page = UIPageMasterWindowBase::new_rc(Some(loader.page.clone()));
        let intro = Self::get_intro_focus();
        intro.close_window();
        intro.open_window(page.clone());
        Some(page)
    }
    pub fn set_return_mode(mode: IntroReturnMode) {
        Self::set_static_return_mode(mode);
    }
    pub fn show_characters() {
        Self::get_intro_focus().state.set(IntroState::Characters);
    }
    pub fn start_game(id: CharacterId) {
        let intro = Self::get_intro_focus();
        *intro.character.borrow_mut() = id;
        intro.character_set.set(true);
        intro.state.set(IntroState::StartingGame);
    }
}
