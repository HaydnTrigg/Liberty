use crate::ClientMain;
use crate::LoginManager;
use crate::Modal;
use crate::WaitResult;
use crate::common::Font;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::ScreenFade;
use crate::common::TextAlignment;
use crate::common::utf16_length;
use crate::common::utf16_prefix;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ListBox;
use crate::interface::ListBoxBase;
use crate::interface::RichTextEditWindow;
use crate::interface::ScrollRange;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3d_setup;
use crate::interface::window3d_update;
use crate::screens::GeneralDialogs;
use crate::screens::LoadSaveMode;
use crate::screens::LoadSaveSetup;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetConfirmConfirmSetup;
use crate::screens::NeuroNetPause;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use glam::{Mat3, Vec3};
use liberty_files::file_systems::FileSystem;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CharacterId;
use liberty_game::common::StringId;
use liberty_game::common::TextConversions;
use liberty_game::common::Universe;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_game::server::players::PlayerFiles;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetLoadSave {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    mouse_shown_before_pause: Cell<bool>,
    mode: Cell<LoadSaveMode>,
    question: Cell<NeuroNetLoadSaveLoadSaveQuestion>,
    exit_requested: Cell<bool>,
    enter_saves: Cell<bool>,
    save_idle: Cell<bool>,
    entries: RefCell<Vec<Rc<NeuroNetLoadSaveLoadSaveEntry>>>,
    default_save_name: RefCell<String>,
    default_save_name_length: Cell<i32>,
    next_save_number: Cell<i32>,
    overwritten_save_id: RefCell<CharacterId>,
    save_description: RefCell<String>,
    description_list: Rc<dyn ListBox>,
    description_list_offset: Cell<Vec3>,
    time_list: Rc<dyn ListBox>,
    time_list_offset: Cell<Vec3>,
    visible_line_count: Cell<i32>,
    controls: RefCell<Option<Rc<NeuroNetLoadSaveControlSet>>>,
}

impl NeuroNetLoadSave {
    const INFORMATION_TITLE_NAMES: [&str; 4] = [
        "LoadSave_InfoLocationTitle",
        "LoadSave_InfoCreditsTitle",
        "LoadSave_InfoRankTitle",
        "LoadSave_InfoShipTitle",
    ];
    const INFORMATION_VALUE_NAMES: [&str; 4] = [
        "LoadSave_InfoLocationData",
        "LoadSave_InfoCreditsData",
        "LoadSave_InfoRankData",
        "LoadSave_InfoShipData",
    ];
    const INFORMATION_TITLE_IDS: [StringId; 4] = [
        ResourceStrings::IDS_LOCATION_LABEL,
        ResourceStrings::IDS_CREDITS_LABEL,
        ResourceStrings::IDS_LEVEL_LABEL,
        ResourceStrings::IDS_SHIP_LABEL,
    ];
    pub const IDS_LOAD_SAVE_TITLE: StringId = StringId(1414);
    pub const IDS_SAVE_GAME: StringId = StringId(1415);
    pub const IDS_LOAD_GAME: StringId = StringId(1416);
    pub const IDS_DELETE: StringId = StringId(1417);
    pub const IDS_MAIN_MENU: StringId = StringId(1418);
    pub const IDS_DESCRIPTION: StringId = StringId(1426);
    pub const IDS_NO_SELECTION: StringId = StringId(1429);
    pub const IDS_LOAD_FAILED: StringId = StringId(1485);
    pub const IDS_SAVE_GAME_NAME: StringId = StringId(1629);
    pub const IDS_OVERWRITE: StringId = StringId(1798);
    pub const IDS_ASK_DELETE: StringId = StringId(1884);
    pub const TIP_SAVE_GAME: StringId = StringId(1420);
    pub const TIP_LOAD_GAME: StringId = StringId(1421);
    pub const TIP_DELETE: StringId = StringId(1422);
    pub const TIP_MAIN_MENU: StringId = StringId(1423);
    pub const TIP_RESUME_GAME: StringId = StringId(1424);
    pub const TIP_DESCRIPTION: StringId = StringId(1430);
    pub const TIP_DOWNLOAD: StringId = StringId(2499);
    pub const MAX_DESCRIPTION_LENGTH: i32 = 30;
    const MAX_SAVED_DESCRIPTION_LENGTH: i32 = 31;
    pub const LOCATION_FIELD: i32 = 0;
    pub const CREDITS_FIELD: i32 = 1;
    pub const RANK_FIELD: i32 = 2;
    pub const SHIP_FIELD: i32 = 3;
    pub const INFORMATION_FIELD_COUNT: i32 = 4;
    pub const OFFERS_DOWNLOADS: bool = cfg!(target_arch = "wasm32");
    const DOWNLOAD_COLUMN_WIDTH: f32 = 0.035;
    const DESCRIPTION_GAP: f32 = 0.008;
    const FRAME_DEPTH: f32 = -1.05;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown_before_pause: Cell::new(false),
            mode: Cell::new(LoadSaveMode::None),
            question: Cell::new(NeuroNetLoadSaveLoadSaveQuestion::QuestionNone),
            exit_requested: Cell::new(false),
            enter_saves: Cell::new(true),
            save_idle: Cell::new(true),
            entries: RefCell::new(Vec::new()),
            default_save_name: RefCell::new(String::new()),
            default_save_name_length: Cell::new(0),
            next_save_number: Cell::new(1),
            overwritten_save_id: RefCell::new(CharacterId::new()),
            save_description: RefCell::new(String::new()),
            description_list: ListBoxBase::new_rc(),
            description_list_offset: Cell::new(Vec3::default()),
            time_list: ListBoxBase::new_rc(),
            time_list_offset: Cell::new(Vec3::default()),
            visible_line_count: Cell::new(0),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn close(&self) {
        NeuroNetPause::resume(self.mouse_shown_before_pause.get());
        self.description_list.on_close();
        self.time_list.on_close();
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3d_rc()));
    }
    fn get_button_text(
        &self,
        button: Option<&Rc<dyn WindowControl>>,
    ) -> Option<Rc<dyn TextControl>> {
        self.controls()
            .buttons
            .iter()
            .find(|candidate| same_object(Some(&candidate.button), button))
            .map(|candidate| candidate.text.clone())
    }
    fn ask(&self, question: NeuroNetLoadSaveLoadSaveQuestion, text: &str, lock_lists: bool) {
        self.question.set(question);
        self.unfocus_description();
        if lock_lists {
            self.description_list.list_box_base().selectable.set(false);
            self.time_list.list_box_base().selectable.set(false);
        }
        Self::confirm(Some(&self.window3d_rc()), text.to_string(), None);
    }
    fn clear_lists(&self) {
        self.entries.borrow_mut().clear();
        for list in [&self.description_list, &self.time_list] {
            list.list_box_base().count.set(0);
            list.list_box_base().selected.set(-1);
        }
        self.show_entry(-1);
    }
    fn controls(&self) -> Rc<NeuroNetLoadSaveControlSet> {
        current(&self.controls).expect("The load and save window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetLoadSaveControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn unfocus_description(&self) {
        if let Some(description_edit) = &self.controls().description_edit {
            description_edit.unfocus(false);
        }
    }
    fn select_line(&self, value: i32) -> i32 {
        self.description_list.set_selected(value);
        let line = self.description_list.list_box_base().selected.get();
        self.time_list.set_selected(line);
        self.show_entry(line);
        line
    }
    async fn answer_question(&self, accepted: bool) {
        let question = self.question.get();
        match question {
            NeuroNetLoadSaveLoadSaveQuestion::QuestionDelete => {
                if accepted && self.description_list.list_box_base().selected.get() != -1 {
                    self.delete_selected().await;
                }
            }
            NeuroNetLoadSaveLoadSaveQuestion::QuestionMainMenu => {
                if accepted {
                    self.exit_requested.set(true);
                }
            }
            NeuroNetLoadSaveLoadSaveQuestion::QuestionError => {}
            NeuroNetLoadSaveLoadSaveQuestion::QuestionOverwrite => {
                if accepted {
                    self.write_save().await;
                }
            }
            NeuroNetLoadSaveLoadSaveQuestion::QuestionNone => {
                Log::error(&format!("Invalid confirmation mode {}", question as i32))
            }
        }
        self.question
            .set(NeuroNetLoadSaveLoadSaveQuestion::QuestionNone);
        if let Some(description_edit) = &self.controls().description_edit {
            description_edit.focus();
        }
        self.description_list.list_box_base().selectable.set(true);
        self.time_list.list_box_base().selectable.set(true);
    }
    fn save(&self) {
        let mut entry = None;
        self.overwritten_save_id.borrow_mut().invalidate();
        let selected = self.description_list.list_box_base().selected.get();
        if selected != -1 {
            let selected_entry = element(&self.entries, selected);
            *self.overwritten_save_id.borrow_mut() = current(&selected_entry.character.id);
            entry = Some(selected_entry);
        }
        let mut description = String::new();
        if let Some(description_edit) = &self.controls().description_edit {
            description_edit.get_text(&mut description, Self::MAX_DESCRIPTION_LENGTH + 1);
        }
        if entry.is_some_and(|entry| entry.description != description) {
            self.overwritten_save_id.borrow_mut().invalidate();
        }
        if description.is_empty() {
            description = format!(
                "{}{}",
                self.default_save_name.borrow(),
                self.next_save_number.get()
            );
            if utf16_length(&description) > Self::MAX_SAVED_DESCRIPTION_LENGTH as u32 {
                description =
                    utf16_prefix(&description, Self::MAX_SAVED_DESCRIPTION_LENGTH as usize);
            }
        }
        *self.save_description.borrow_mut() = description;
        if current(&self.overwritten_save_id).is_valid() {
            let text = ResourceStrings::load(Self::IDS_OVERWRITE, 1024);
            self.ask(
                NeuroNetLoadSaveLoadSaveQuestion::QuestionOverwrite,
                &text,
                true,
            );
            return;
        }
        let this = self.rc();
        Modal::run(async move { this.write_save().await });
    }
    async fn write_save(&self) {
        let id = current(&self.overwritten_save_id);
        self.clear_lists();
        self.enter_saves.set(false);
        self.save_idle.set(false);
        if ClientMain::has_server() {
            ClientMain::server().save_game(
                id,
                Some(&current(&self.save_description)),
                Player::client_id(),
            );
        } else {
            Log::error("No server, cannot save");
        }
        self.reload_save_games().await;
        self.save_idle.set(true);
    }
    async fn delete_selected(&self) {
        let entry = element(
            &self.entries,
            self.description_list.list_box_base().selected.get(),
        );
        let id = current(&entry.character.id);
        self.clear_lists();
        if LoginManager::instance().destroy_character(&id).await != WaitResult::Received {
            Log::error("Failed to delete character");
        }
        self.reload_save_games().await;
    }
    async fn reload_save_games(&self) {
        self.entries.borrow_mut().clear();
        if LoginManager::instance().request_characters().await == WaitResult::Received {
            let login = LoginManager::instance();
            for character_index in 0..login.get_character_count() {
                let character = login.require_character(character_index);
                if !character.is_restart.get() {
                    self.entries
                        .borrow_mut()
                        .push(NeuroNetLoadSaveLoadSaveEntry::new(character));
                }
            }
            if login.failed_saves.get() != 0 {
                self.question
                    .set(NeuroNetLoadSaveLoadSaveQuestion::QuestionError);
                self.unfocus_description();
                GeneralDialogs::open_error(Self::IDS_LOAD_FAILED, Some(&self.window3d_rc()));
            }
        } else {
            Log::error("Failed to retrieve available save games");
        }

        let entries = current(&self.entries);
        let default_save_name = current(&self.default_save_name);
        let mut highest_save_number = 0;
        for entry in &entries {
            if let Some(number_text) = entry.description.strip_prefix(&default_save_name)
                && let Ok(number) = number_text
                    .trim_start_matches([' ', '\t', '\n', '\x0B', '\x0C', '\r'])
                    .parse::<i32>()
                && number <= 1000000000
                && number > highest_save_number
            {
                highest_save_number = number;
            }
        }
        self.next_save_number.set(highest_save_number + 1);

        let shown_count = (entries.len() as i32).min(ListBoxBase::MAX_ITEMS);
        self.description_list.list_box_base().count.set(shown_count);
        self.time_list.list_box_base().count.set(shown_count);
        for line in 0..shown_count {
            self.description_list
                .set_text(line, Some(&entries[line as usize].description));
            self.time_list
                .set_text(line, Some(&entries[line as usize].time));
        }
        let controls = self.controls();
        if shown_count - self.visible_line_count.get() < 1 {
            controls.scroll.set_range(0.0, 1.0);
            controls.scroll.hide();
        } else {
            controls.scroll.set_range(0.0, shown_count as f32);
            controls.scroll.show();
        }
    }
    fn show_entry(&self, index: i32) {
        let controls = self.controls();
        let enable = |save: bool, load: bool, delete: bool| {
            controls.save.set_enabled(save);
            controls.load.set_enabled(load);
            controls.delete.set_enabled(delete);
            controls.main_menu.set_enabled(true);
            controls.resume.set_enabled(true);
        };
        if index == -1 {
            for value_text in &controls.information_values {
                value_text.replace_text_ids(Self::IDS_NO_SELECTION);
            }
            if let Some(description_edit) = &controls.description_edit {
                description_edit.clear_text();
            }
            enable(true, false, false);
            return;
        }
        let entry = usize::try_from(index)
            .ok()
            .and_then(|index| self.entries.borrow().get(index).cloned());
        let Some(entry) = entry else {
            Log::error(&format!("Invalid index {index} for savegame"));
            return;
        };
        let character = &entry.character;
        let show_ids = |field: i32, ids: Option<StringId>| {
            let value = &controls.information_values[field as usize];
            match ids {
                Some(ids) => value.replace_text_ids(ids),
                None => value.replace_text(Some("")),
            }
        };
        show_ids(
            Self::LOCATION_FIELD,
            Universe::get_system(character.system.get()).map(|system| system.get_name()),
        );
        controls.information_values[Self::CREDITS_FIELD as usize]
            .replace_text(Some(&(character.money.get() as i32).to_string()));
        controls.information_values[Self::RANK_FIELD as usize]
            .replace_text(Some(&(character.rank.get() as i32).to_string()));
        let ship = if character.ship_archetype.get() != ArchetypeId::none() {
            Archetype::get_ship(character.ship_archetype.get())
        } else {
            None
        };
        show_ids(
            Self::SHIP_FIELD,
            ship.map(|ship| ship.archetype_root_base().ids_name.get()),
        );
        if let Some(description_edit) = &controls.description_edit {
            description_edit.reset_text(&Self::get_description(character));
        }
        let is_restart_or_auto_save = character.is_restart.get() || character.is_auto_save.get();
        enable(!is_restart_or_auto_save, true, !is_restart_or_auto_save);
    }
    fn load(&self, index: i32) {
        let entry = usize::try_from(index)
            .ok()
            .and_then(|index| self.entries.borrow().get(index).cloned());
        if let Some(entry) = entry {
            ClientMain::set_character(
                current(&entry.character.id),
                entry.character.is_auto_save.get(),
            );
            self.close();
            ScreenFade::fade_in(true);
            return;
        }
        Log::error(&format!("Invalid index {index} for savegame"));
    }
    pub fn download(character: &CharacterSetCharacterInfo) {
        let file = current(&character.id).file_name();
        let account =
            PlayerFiles::get_account_path(&LoginManager::instance().account_name.borrow());
        let path = PlayerFiles::make_path(Some(&account), Some(&file), None);
        match FileSystem::read_all_bytes(&path) {
            Ok(bytes) => offer_download(&file, &bytes),
            Err(error) => Log::error(&format!("Failed to read {path}: {error}")),
        }
    }
    pub fn create_downloads(parent: &Rc<dyn Window3D>, count: i32) -> Vec<Rc<dyn ButtonControl>> {
        if !Self::OFFERS_DOWNLOADS {
            return Vec::new();
        }
        (0..count)
            .map(|_| {
                let button = WindowManager::require_new_window::<ButtonControlBase>(
                    Some("LoadSave_Download"),
                    "ButtonControl",
                    Some(parent),
                    None,
                );
                button.initialize(
                    ButtonSpec {
                        model: Some("interface\\multiplayer\\trade\\TRADE_down_arrow.3db"),
                        toggled_model: None,
                        sound: None,
                        event_name: None,
                        offset: Vec3::ZERO,
                        hardpoint: None,
                        size: Vec3::new(0.012, 0.009, 0.0),
                        no_mesh_render: false,
                        no_color_change: false,
                        tool_tip: Self::TIP_DOWNLOAD,
                        toggled_tool_tip: StringId::None,
                    },
                    UserCommand::None,
                );
                button as Rc<dyn ButtonControl>
            })
            .collect()
    }
    fn at_depth(width: f32, depth: f32) -> f32 {
        width * depth / Self::FRAME_DEPTH
    }
    pub fn make_download_column(
        descriptions: &dyn ListBox,
        times: &dyn ListBox,
        depth: f32,
    ) -> f32 {
        let column_width = Self::at_depth(Self::DOWNLOAD_COLUMN_WIDTH, depth);
        let descriptions = descriptions.list_box_base();
        descriptions
            .width
            .set(descriptions.width.get() - column_width);
        descriptions
            .text_margin
            .set(Self::at_depth(Self::DESCRIPTION_GAP, depth));
        let times = times.list_box_base();
        times.width.set(times.width.get() + column_width);
        times.text_margin.set(column_width);
        column_width
    }
    pub fn place_downloads(times: &dyn ListBox, downloads: &[Rc<dyn ButtonControl>]) {
        let origin = times.window3d_base().transform.get().translation;
        let column_width = Self::at_depth(Self::DOWNLOAD_COLUMN_WIDTH, origin.z);
        let list = times.list_box_base();
        let line_height = times.required_list_font().get_height() as f32
            / Font::size_to_screen(0.0, 1.0, origin.z).y.abs();
        for (line, button) in (0..).zip(downloads) {
            button.set_shown(
                times.window3d_base().visible.get() && list.top.get() + line < list.count.get(),
            );
            let parent = button
                .window3d_base()
                .parent()
                .map_or(Vec3::ZERO, |parent| {
                    parent.window3d_base().transform.get().translation
                });
            let center = origin
                + Vec3::new(
                    list.width.get() - column_width / 2.0,
                    -(line as f32 + 0.5) * line_height,
                    0.0,
                );
            button.set_offset(center * (Self::FRAME_DEPTH / origin.z) - parent);
        }
    }
    pub fn open(mode: LoadSaveMode) {
        if WindowManager::find_by_type(Some("NN_LoadSave")).is_none() {
            let setup: Rc<dyn IWindowSetup> = LoadSaveSetup::new(mode);
            if let Some(window) = WindowManager::create_window(
                Some("NN_LoadSave".to_string()),
                Some("NN_LoadSave".to_string()),
                None,
                Some(&setup),
            ) {
                show_and_capture(&window);
            }
        }
    }
    pub fn confirm(parent: Option<&Rc<dyn Window3D>>, text: String, style: Option<&str>) {
        let setup: Rc<dyn IWindowSetup> =
            NeuroNetConfirmConfirmSetup::new(text, style.unwrap_or("ConfirmText"));
        if WindowManager::find_by_type(Some("NN_Confirm")).is_some() {
            return;
        }
        if let Some(dialog) = WindowManager::create_window(
            Some("NN_Confirm".to_string()),
            Some("NN_Confirm".to_string()),
            parent,
            Some(&setup),
        ) {
            show_and_capture(&dialog);
        }
    }
    pub fn confirm_delete(parent: Option<&Rc<dyn Window3D>>, name: &str, style: Option<&str>) {
        let format = ResourceStrings::load(Self::IDS_ASK_DELETE, 1024);
        Self::confirm(
            parent,
            ResourceFormat::format_wide(&format, &[name.into()]),
            Some(style.unwrap_or("ConfirmPlayerText")),
        );
    }
    pub fn get_description(character: &Rc<CharacterSetCharacterInfo>) -> String {
        let description_ids = character.description_ids.get();
        if description_ids != StringId::None {
            let description = ResourceStrings::load(description_ids, 256);
            if description.is_empty() {
                Log::error(&format!(
                    "Failed to find string resource {}",
                    description_ids.0
                ));
            }
            return description;
        }
        current(&character.description)
    }
}

impl LinkTree<dyn Window3D> for NeuroNetLoadSave {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetLoadSave {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.time_list.delete();
        self.description_list.delete();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vec3) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vec3) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Mat3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.mode
            .set(Window3DBase::require_setup::<LoadSaveSetup>(setup).mode);
        self.set_controls(NeuroNetLoadSaveControlSet::new(&self.rc()));
        let controls = self.controls();

        let name = ResourceStrings::load(Self::IDS_SAVE_GAME_NAME, 256);
        if name.is_empty() {
            Log::error(&format!(
                "Failed to find string resource {}",
                Self::IDS_SAVE_GAME_NAME.0
            ));
        }
        self.default_save_name_length
            .set(utf16_length(&name) as i32);
        *self.default_save_name.borrow_mut() = name;
        self.next_save_number.set(1);

        match self.mode.get() {
            LoadSaveMode::Load => {
                controls.title.replace_text_ids(Self::IDS_LOAD_GAME);
                controls.save.hide();
                controls.load.show();
            }
            LoadSaveMode::Save => {
                controls.title.replace_text_ids(Self::IDS_SAVE_GAME);
                controls.save.show();
                controls.load.hide();
            }
            LoadSaveMode::StoryLoad => {
                controls.title.replace_text_ids(Self::IDS_LOAD_GAME);
                controls.save.hide();
                controls.load.show();
                controls.delete.hide();
                controls.resume.hide();
                controls.close_button.hide();
            }
            LoadSaveMode::None => Log::error(&format!(
                "Invalid load/save mode {}",
                self.mode.get() as i32
            )),
        }
        self.window3d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3d_base().layer.set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown_before_pause.set(NeuroNetPause::suspend());
        self.add(UserCommand::Cancel);
        let this = self.rc();
        Modal::run(async move {
            this.reload_save_games().await;
            this.show_entry(-1);
        });
        window3d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3d_update(self);
        if Self::OFFERS_DOWNLOADS {
            Self::place_downloads(self.time_list.as_ref(), &self.controls().downloads);
        }
        let description_list = self.description_list.list_box_base();
        let time_list = self.time_list.list_box_base();
        if self.question.get() != NeuroNetLoadSaveLoadSaveQuestion::QuestionMainMenu {
            let mut line = -1;
            if description_list.mouse_over.get() != -1 {
                line = description_list.mouse_over.get();
            }
            if time_list.mouse_over.get() != -1 {
                line = time_list.mouse_over.get();
            }
            self.description_list.set_blink_line(line);
            self.time_list.set_blink_line(line);
        }
        if self.exit_requested.get() {
            self.exit_requested.set(false);
            KeyMap::send_event(UserCommand::ExitGame, false);
            self.close();
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match command {
            WindowCommand::ConfirmAccepted | WindowCommand::ConfirmDeclined => {
                let this = self.rc();
                Modal::run(async move {
                    this.answer_question(command == WindowCommand::ConfirmAccepted)
                        .await
                });
            }
            WindowCommand::ItemClicked => {
                self.select_line(value);
            }
            WindowCommand::ItemDoubleClicked => {
                if self.mode.get() == LoadSaveMode::Load
                    || self.mode.get() == LoadSaveMode::StoryLoad
                {
                    let line = self.select_line(value);
                    if line != -1 {
                        self.load(line);
                    }
                }
            }
            WindowCommand::EditCancelled => {
                self.handle(UserCommand::Cancel);
            }
            WindowCommand::EditEntered
                if self.enter_saves.get() && self.mode.get() == LoadSaveMode::Save =>
            {
                self.save();
            }
            _ => {}
        }
        false
    }
    fn draw(&self) {
        if !Mouse::is_enabled() {
            Mouse::set_is_enabled(true);
        }
        NeuroNet::flush_controls();
        window_control_draw(self);
        if self.save_idle.get() {
            self.enter_saves.set(true);
        }
    }
}

impl WindowControl for NeuroNetLoadSave {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vec3) {
        self.set_offset(offset);
        self.move_to(self.window3d_base().transform.get().translation);
        self.description_list.move_to(
            self.window3d_base().transform.get().translation + self.description_list_offset.get(),
        );
        self.time_list.move_to(
            self.window3d_base().transform.get().translation + self.time_list_offset.get(),
        );
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::Clicked => {
                let controls = self.controls();
                let selected = self.description_list.list_box_base().selected.get();
                if same_object(sender, Some(&controls.save.button)) {
                    if controls.save.enabled() {
                        self.save();
                    }
                } else if same_object(sender, Some(&controls.load.button)) {
                    if controls.load.enabled() && selected != -1 {
                        self.load(selected);
                    }
                } else if same_object(sender, Some(&controls.delete.button)) {
                    if controls.delete.enabled() && selected != -1 {
                        let name = element(&self.entries, selected).description.clone();
                        self.question
                            .set(NeuroNetLoadSaveLoadSaveQuestion::QuestionDelete);
                        self.unfocus_description();
                        Self::confirm_delete(Some(&self.window3d_rc()), &name, None);
                    }
                } else if same_object(sender, Some(&controls.main_menu.button)) {
                    if controls.main_menu.enabled() {
                        let text =
                            ResourceStrings::load(ResourceStrings::IDS_QUIT_TO_MAIN_MENU, 1024);
                        self.ask(
                            NeuroNetLoadSaveLoadSaveQuestion::QuestionMainMenu,
                            &text,
                            true,
                        );
                    }
                } else if same_object(sender, Some(&controls.resume.button)) {
                    if controls.resume.enabled() {
                        self.close();
                    }
                } else if let Some(line) = controls
                    .downloads
                    .iter()
                    .position(|button| same_object(sender, Some(button)))
                {
                    Self::download(
                        &element(
                            &self.entries,
                            self.description_list.list_box_base().top.get() + line as i32,
                        )
                        .character,
                    );
                } else if !same_object(sender, controls.description_button.as_ref()) {
                    if same_object(sender, Some(&controls.close_button)) {
                        self.close();
                    } else {
                        Log::error("Unknown button");
                    }
                }
            }

            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                if let Some(text) = self.get_button_text(sender)
                    && text.window3d_base().active.get()
                {
                    let entered = message == ControlNotification::MouseEnter;
                    text.set_blink(entered);
                    if !entered {
                        text.set_custom_color(InterfaceColors::light_blue_alpha(), false);
                    }
                }
            }

            ControlNotification::ScrollChanged => {
                self.description_list.list_box_base().top.set(value);
                self.time_list.list_box_base().top.set(value);
            }
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for NeuroNetLoadSave {}

impl EventIHandler for NeuroNetLoadSave {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return false;
        }
        if self.mode.get() != LoadSaveMode::StoryLoad {
            self.close();
        }
        true
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NeuroNetLoadSaveLoadSaveQuestion {
    #[default]
    QuestionNone = 0,
    QuestionDelete = 1,
    QuestionMainMenu = 2,
    QuestionError = 3,
    QuestionOverwrite = 4,
}

#[cfg(target_arch = "wasm32")]
fn offer_download(name: &str, bytes: &[u8]) {
    liberty_platform::web::download(name, bytes);
}

#[cfg(not(target_arch = "wasm32"))]
fn offer_download(_name: &str, _bytes: &[u8]) {}

fn show_and_capture(window: &Rc<dyn Window3D>) {
    let control = window.as_control().expect("Specified cast is not valid.");
    control.show_at(Vec3::new(0.0, 0.0, 0.0));
    control.capture_mouse();
}

pub struct NeuroNetLoadSaveLoadSaveEntry {
    pub this: Weak<Self>,
    pub character: Rc<CharacterSetCharacterInfo>,
    pub time: String,
    pub description: String,
}

impl NeuroNetLoadSaveLoadSaveEntry {
    pub fn new(character: Rc<CharacterSetCharacterInfo>) -> Rc<Self> {
        let file_time = ((character.file_time_high.get() as u64) << 32
            | character.file_time_low.get() as u64) as i64;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            description: NeuroNetLoadSave::get_description(&character),
            time: TextConversions::file_time_to_text(file_time),
            character,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetLoadSaveLabeledButton {
    pub this: Weak<Self>,
    pub button: Rc<dyn ButtonControl>,
    pub text: Rc<dyn TextControl>,
    pub enabled: Cell<bool>,
}

impl NeuroNetLoadSaveLabeledButton {
    pub fn new(button: &Rc<dyn ButtonControl>, text: &Rc<dyn TextControl>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            button: button.clone(),
            text: text.clone(),
            enabled: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn enabled(&self) -> bool {
        self.enabled.get()
    }
    pub fn set_enabled(&self, value: bool) {
        self.enabled.set(value);
        self.text.window3d_base().active.set(value);
    }
    pub fn show(&self) {
        self.button.show();
        self.text.show();
    }
    pub fn hide(&self) {
        self.button.hide();
        self.text.hide();
    }
}

pub struct NeuroNetLoadSaveControlSet {
    pub this: Weak<Self>,
    pub title: Rc<dyn TextControl>,
    pub save: Rc<NeuroNetLoadSaveLabeledButton>,
    pub load: Rc<NeuroNetLoadSaveLabeledButton>,
    pub delete: Rc<NeuroNetLoadSaveLabeledButton>,
    pub main_menu: Rc<NeuroNetLoadSaveLabeledButton>,
    pub resume: Rc<NeuroNetLoadSaveLabeledButton>,
    pub buttons: Vec<Rc<NeuroNetLoadSaveLabeledButton>>,
    pub scroll: Rc<dyn UIScroll>,
    pub downloads: Vec<Rc<dyn ButtonControl>>,
    pub description_button: Option<Rc<dyn ButtonControl>>,
    pub description_edit: Option<Rc<dyn RichTextEditWindow>>,
    pub information_titles: Vec<Rc<dyn TextControl>>,
    pub information_values: Vec<Rc<dyn TextControl>>,
    pub close_button: Rc<dyn ButtonControl>,
}

impl NeuroNetLoadSaveControlSet {
    pub fn new(window: &Rc<NeuroNetLoadSave>) -> Rc<Self> {
        let mut information_titles = Vec::new();
        let mut information_values = Vec::new();
        let zero = Vec3::new(0.0, 0.0, 0.0);
        window.create_static(
            Some("LoadSave_BlackPlane"),
            StaticSpec {
                model: Some(WindowManager::BLACK_PLANE),
                position: Vec3::new(0.0, 0.0, -1.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let frame_position = Vec3::new(0.14, 0.0, NeuroNetLoadSave::FRAME_DEPTH);
        window.create_static(
            Some("LoadSave_Frame"),
            StaticSpec {
                model: Some("Interface\\LoadSave\\LS_background.cmp"),
                position: frame_position,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let title = window.create_text(
            Some("LoadSave_Title"),
            TextSpec {
                font: Some("PageHeader"),
                position: frame_position + Vec3::new(0.005, 0.25, 0.0),
                hardpoint: None,
                width: 0.27,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        title.replace_text_ids(NeuroNetLoadSave::IDS_LOAD_SAVE_TITLE);
        let button_position = frame_position + Vec3::new(-0.47, 0.27, 0.0);
        let button_size = Vec3::new(0.089, 0.021, 0.0);
        let save_button = window.create_button_control(
            Some("LoadSave_SaveGame"),
            ButtonSpec {
                model: Some("Interface\\LoadSave\\FRONT_button.cmp"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: button_position,
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: true,
                tool_tip: NeuroNetLoadSave::TIP_SAVE_GAME,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let load_button = window.create_button_control(
            Some("LoadSave_LoadGame"),
            ButtonSpec {
                model: Some("Interface\\LoadSave\\FRONT_button.cmp"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: button_position,
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: true,
                tool_tip: NeuroNetLoadSave::TIP_LOAD_GAME,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let delete_button = window.create_button_control(
            Some("LoadSave_Delete"),
            ButtonSpec {
                model: Some("Interface\\LoadSave\\FRONT_button.cmp"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: button_position - Vec3::new(0.0, 0.0916, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: true,
                tool_tip: NeuroNetLoadSave::TIP_DELETE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let main_menu_button = window.create_button_control(
            Some("LoadSave_MainMenu"),
            ButtonSpec {
                model: Some("Interface\\LoadSave\\FRONT_button.cmp"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: button_position - Vec3::new(0.0, 0.1832, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: true,
                tool_tip: NeuroNetLoadSave::TIP_MAIN_MENU,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let resume_button = window.create_button_control(
            Some("LoadSave_ResumeGame"),
            ButtonSpec {
                model: Some("Interface\\LoadSave\\FRONT_button.cmp"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: button_position - Vec3::new(0.0, 0.2748, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: true,
                tool_tip: NeuroNetLoadSave::TIP_RESUME_GAME,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let save = NeuroNetLoadSaveLabeledButton::new(
            &save_button,
            &window.create_text(
                Some("LoadSave_SaveGameText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: button_position + Vec3::new(0.0, 0.0018, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ),
        );
        let load = NeuroNetLoadSaveLabeledButton::new(
            &load_button,
            &window.create_text(
                Some("LoadSave_LoadGameText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: button_position + Vec3::new(0.0, 0.0018, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ),
        );
        let delete = NeuroNetLoadSaveLabeledButton::new(
            &delete_button,
            &window.create_text(
                Some("LoadSave_DeleteText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: button_position - Vec3::new(0.0, 0.0898, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ),
        );
        let main_menu = NeuroNetLoadSaveLabeledButton::new(
            &main_menu_button,
            &window.create_text(
                Some("LoadSave_MainMenuText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: button_position - Vec3::new(0.0, 0.1814, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ),
        );
        let resume = NeuroNetLoadSaveLabeledButton::new(
            &resume_button,
            &window.create_text(
                Some("LoadSave_ResumeGameText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: button_position - Vec3::new(0.0, 0.273, 0.0),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ),
        );
        save.text.replace_text_ids(NeuroNetLoadSave::IDS_SAVE_GAME);
        load.text.replace_text_ids(NeuroNetLoadSave::IDS_LOAD_GAME);
        delete.text.replace_text_ids(NeuroNetLoadSave::IDS_DELETE);
        main_menu
            .text
            .replace_text_ids(NeuroNetLoadSave::IDS_MAIN_MENU);
        resume
            .text
            .replace_text_ids(ResourceStrings::IDS_RETURN_TO_GAME);
        let buttons = vec![
            save.clone(),
            load.clone(),
            delete.clone(),
            main_menu.clone(),
            resume.clone(),
        ];
        for button in &buttons {
            button
                .text
                .text_control_base()
                .blink_on_color
                .set(InterfaceColors::light_blue_alpha());
            button
                .text
                .text_control_base()
                .blink_off_color
                .set(InterfaceColors::yellow());
        }
        window.create_static(
            Some("LoadSave_InfoFrame"),
            StaticSpec {
                model: Some("Interface\\LoadSave\\FRONT_infowindow.cmp"),
                position: frame_position + Vec3::new(-0.47, -0.2, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let information_position = frame_position + Vec3::new(-0.46, -0.125, 0.0);
        for field_index in 0..NeuroNetLoadSave::INFORMATION_FIELD_COUNT {
            let field_offset = field_index as f32 * 0.0425;
            information_titles.push(window.create_text(
                Some(NeuroNetLoadSave::INFORMATION_TITLE_NAMES[field_index as usize]),
                TextSpec {
                    font: Some("Normal"),
                    position: information_position - Vec3::new(0.0, field_offset, 0.0),
                    hardpoint: None,
                    width: 0.25,
                    height: 0.02,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            ));
            information_values.push(window.create_text(
                Some(NeuroNetLoadSave::INFORMATION_VALUE_NAMES[field_index as usize]),
                TextSpec {
                    font: Some("Normal"),
                    position: information_position - Vec3::new(0.0, field_offset + 0.02, 0.0),
                    hardpoint: None,
                    width: 0.25,
                    height: 0.02,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            ));
        }
        for (information_title, ids) in information_titles
            .iter()
            .zip(NeuroNetLoadSave::INFORMATION_TITLE_IDS)
        {
            information_title.replace_text_ids(ids);
        }
        for information_value in &information_values {
            information_value.replace_text(Some(""));
        }

        let saving = window.mode.get() == LoadSaveMode::Save;
        window.visible_line_count.set(if saving { 16 } else { 20 });
        let height = window.visible_line_count.get() as f32 * 0.032538;
        let list_y = if saving { 0.11 } else { 0.21 };
        let parent: Rc<dyn Window3D> = window.clone();
        for (list, width) in [(&window.description_list, 0.4), (&window.time_list, 0.14)] {
            list.setup(Some(&parent), None);
            let list = list.list_box_base();
            list.height.set(height);
            list.lines.set(window.visible_line_count.get());
            list.frame.set(false);
            list.grid.set(true);
            list.width.set(width);
        }
        window
            .description_list_offset
            .set(frame_position + Vec3::new(-0.282, list_y, 0.0));
        window
            .time_list_offset
            .set(frame_position + Vec3::new(0.118, list_y, 0.0));
        if NeuroNetLoadSave::OFFERS_DOWNLOADS {
            let column_width = NeuroNetLoadSave::make_download_column(
                window.description_list.as_ref(),
                window.time_list.as_ref(),
                NeuroNetLoadSave::FRAME_DEPTH,
            );
            window
                .time_list_offset
                .set(window.time_list_offset.get() - Vec3::new(column_width, 0.0, 0.0));
        }
        let downloads =
            NeuroNetLoadSave::create_downloads(&parent, window.visible_line_count.get());

        let mut description_edit: Option<Rc<dyn RichTextEditWindow>> = None;
        let mut description_button = None;
        if saving {
            let edit_position = frame_position + Vec3::new(-0.015, 0.158, 0.0);
            let edit = window.create_text_edit(
                Some("LoadSave_Edit2"),
                edit_position + Vec3::new(-0.26, 0.015, 0.0),
                0.52,
                0.03,
                String::new(),
            );
            edit.set_max_length(NeuroNetLoadSave::MAX_DESCRIPTION_LENGTH);
            edit.focus();
            description_edit = Some(edit);
            let button = window.create_button_control(
                Some("LoadSave_DescripButton"),
                ButtonSpec {
                    model: Some("Interface\\LoadSave\\LS_bottomframe.3db"),
                    toggled_model: None,
                    sound: None,
                    event_name: None,
                    offset: edit_position,
                    hardpoint: None,
                    size: Vec3::new(0.27, 0.029, 0.0),
                    no_mesh_render: false,
                    no_color_change: true,
                    tool_tip: NeuroNetLoadSave::TIP_DESCRIPTION,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            );
            button.button_control_base().no_mesh_render.set(true);
            description_button = Some(button);
            let description_title = window.create_text(
                Some("LoadSave_DescripText"),
                TextSpec {
                    font: Some("ListText"),
                    position: Vec3::new(-0.009, 0.204, -1.05),
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            );
            description_title.replace_text_ids(NeuroNetLoadSave::IDS_DESCRIPTION);
        }

        let (scroll_position, scroll_height) = if saving {
            (frame_position + Vec3::new(0.266, 0.107, 0.0), 0.37)
        } else {
            (frame_position + Vec3::new(0.266, 0.21, 0.0), 0.465)
        };
        let scroll = window.create_scroll(
            Some("LoadSave_Scroll"),
            scroll_position,
            0.02,
            scroll_height,
            ScrollRange {
                first: 0,
                last: 100,
                page: window.visible_line_count.get(),
            },
            false,
        );
        let close_button = window.create_button_control(
            Some("LoadSave_Close"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: None,
                event_name: None,
                offset: frame_position + Vec3::new(0.275, 0.26, 0.0),
                hardpoint: None,
                size: Vec3::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            title,
            save,
            load,
            delete,
            main_menu,
            resume,
            buttons,
            scroll,
            downloads,
            description_button,
            description_edit,
            information_titles,
            information_values,
            close_button,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
