use crate::ClientMain;
use crate::ListServer;
use crate::LoginManager;
use crate::Modal;
use crate::WaitResult;
use crate::bases::NavBar;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::flight::HudContactList;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::Intro;
use crate::interface::IntroReturnMode;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::set_window_size;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::KnowledgeMap;
use crate::screens::LoadSaveMode;
use crate::screens::MissionObjectiveWindow;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetLoadSave;
use crate::screens::NeuroNetMainButton;
use crate::screens::NeuroNetNavMap;
use crate::screens::NeuroNetPause;
use crate::screens::Player;
use crate::screens::append_style;
use crate::screens::read_rich_text;
use crate::screens::same_object;
use crate::screens::styled_list;
use glam::{Mat3, Vec3};
use liberty_files::ini::Numbers;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterId;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::TextStyle;
use liberty_game::common::Universe;
use liberty_game::content::mission_scripts::MissionBaseBase;
use liberty_game::server::Death;
use liberty_game::server::MissionLogChange;
use liberty_game::server::MissionLogData;
use liberty_game::server::MissionMessageType;
use liberty_game::server::ObjectiveState;
use liberty_game::server::Pause;
use liberty_game::server::Saves;
use liberty_game::server::SessionSettings;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_STORY_STAR_STAR_ON_BAR: Cell<Vec3> = const { Cell::new(Vec3::new(0.40800002, 0.459, -1.25)) };
    static NEURO_NET_STORY_STAR_STAR_IN_CORNER: Cell<Vec3> = const { Cell::new(Vec3::new(0.0, 0.29, -1.25)) };
    static NEURO_NET_STORY_STAR_MISSION_LOG: RefCell<Option<Vec<Rc<FormattedText>>>> = RefCell::new(Default::default());
    static NEURO_NET_STORY_STAR_OBJECTIVES: RefCell<Option<Vec<Rc<FormattedText>>>> = RefCell::new(Default::default());
    static NEURO_NET_STORY_STAR_LAST_OBJECTIVE: RefCell<Option<Rc<FormattedText>>> = RefCell::new(Default::default());
    static NEURO_NET_STORY_STAR_LAST_OBJECTIVE_KEPT: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_STORY_STAR_OBJECTIVE_SHOWN_QUEUED: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_STORY_STAR_QUIET_TIME: Cell<f32> = Cell::new(Default::default());
    static NEURO_NET_STORY_STAR_NEW_RANK: Cell<u32> = Cell::new(Default::default());
    static NEURO_NET_STORY_STAR_OPEN_WINDOW: RefCell<Option<Rc<NeuroNetStoryStar>>> = RefCell::new(Default::default());
}

pub struct NeuroNetStoryStar {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub close_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub text_view: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub shown_entry_count: Cell<i32>,
    pub reload_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub load_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub quit_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub respawn_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub new_player_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub new_server_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub tabs: RefCell<Option<Rc<NeuroNetStoryStarViewTabs>>>,
    pub showing_missions: Cell<bool>,
    pub mouse_shown: Cell<bool>,
    pub mission_scroll: Cell<i32>,
    pub log_scroll: Cell<i32>,
    pub pending_scroll: Cell<i32>,
    pub suspended: Cell<bool>,
}

impl NeuroNetStoryStar {
    pub const IDS_AWAITING_OBJECTIVE: StringId = StringId(21660);
    pub const IDS_LEVEL_UP: StringId = StringId(979);
    pub const IDS_NO_MISSION_INFORMATION: StringId = StringId(1039);
    pub const IDS_HEADING_FAILURE: StringId = StringId(987);
    pub const IDS_HEADING_OBJECTIVE: StringId = StringId(1574);
    pub const IDS_HEADING_PERSONAL: StringId = StringId(1596);
    pub const IDS_TITLE_SINGLE_PLAYER: StringId = StringId(1552);
    pub const IDS_TITLE: StringId = StringId(1583);
    pub const IDS_TIP_LOAD_AUTOSAVE: StringId = StringId(800);
    pub const IDS_TIP_LOAD_GAME: StringId = StringId(801);
    pub const IDS_TIP_MAIN_MENU: StringId = StringId(802);
    pub const IDS_TIP_MISSION: StringId = StringId(803);
    pub const IDS_TIP_LOG: StringId = StringId(804);
    pub const IDS_TIP_RESPAWN: StringId = StringId(1488);
    pub const IDS_TIP_NEW_PLAYER: StringId = StringId(1489);
    pub const IDS_TIP_NEW_SERVER: StringId = StringId(1490);
    pub const IDS_LOAD_AUTOSAVE: StringId = StringId(1618);
    pub const IDS_LOAD_GAME: StringId = StringId(1619);
    pub const IDS_MAIN_MENU: StringId = StringId(1621);
    pub const IDS_RESPAWN: StringId = StringId(1873);
    pub const IDS_NEW_PLAYER: StringId = StringId(1486);
    pub const IDS_NEW_SERVER: StringId = StringId(1487);
    pub const IDS_MISSION: StringId = StringId(1576);
    pub const IDS_LOG: StringId = StringId(1577);
    pub fn star_on_bar() -> Vec3 {
        NEURO_NET_STORY_STAR_STAR_ON_BAR.with(Cell::get)
    }
    pub fn set_star_on_bar(value: Vec3) {
        NEURO_NET_STORY_STAR_STAR_ON_BAR.with(|cell| cell.set(value));
    }
    pub fn star_in_corner() -> Vec3 {
        NEURO_NET_STORY_STAR_STAR_IN_CORNER.with(Cell::get)
    }
    pub fn set_star_in_corner(value: Vec3) {
        NEURO_NET_STORY_STAR_STAR_IN_CORNER.with(|cell| cell.set(value));
    }
    pub fn with_static_mission_log<R>(
        f: impl FnOnce(&RefCell<Option<Vec<Rc<FormattedText>>>>) -> R,
    ) -> R {
        NEURO_NET_STORY_STAR_MISSION_LOG.with(f)
    }
    pub fn with_static_objectives<R>(
        f: impl FnOnce(&RefCell<Option<Vec<Rc<FormattedText>>>>) -> R,
    ) -> R {
        NEURO_NET_STORY_STAR_OBJECTIVES.with(f)
    }
    pub fn with_static_last_objective<R>(
        f: impl FnOnce(&RefCell<Option<Rc<FormattedText>>>) -> R,
    ) -> R {
        NEURO_NET_STORY_STAR_LAST_OBJECTIVE.with(f)
    }
    pub fn last_objective_kept() -> bool {
        NEURO_NET_STORY_STAR_LAST_OBJECTIVE_KEPT.with(Cell::get)
    }
    pub fn set_last_objective_kept(value: bool) {
        NEURO_NET_STORY_STAR_LAST_OBJECTIVE_KEPT.with(|cell| cell.set(value));
    }
    pub fn objective_shown_queued() -> bool {
        NEURO_NET_STORY_STAR_OBJECTIVE_SHOWN_QUEUED.with(Cell::get)
    }
    pub fn set_objective_shown_queued(value: bool) {
        NEURO_NET_STORY_STAR_OBJECTIVE_SHOWN_QUEUED.with(|cell| cell.set(value));
    }
    pub fn quiet_time() -> f32 {
        NEURO_NET_STORY_STAR_QUIET_TIME.with(Cell::get)
    }
    pub fn set_quiet_time(value: f32) {
        NEURO_NET_STORY_STAR_QUIET_TIME.with(|cell| cell.set(value));
    }
    pub fn static_new_rank() -> u32 {
        NEURO_NET_STORY_STAR_NEW_RANK.with(Cell::get)
    }
    pub fn set_static_new_rank(value: u32) {
        NEURO_NET_STORY_STAR_NEW_RANK.with(|cell| cell.set(value));
    }
    pub fn with_open_window<R>(f: impl FnOnce(&RefCell<Option<Rc<NeuroNetStoryStar>>>) -> R) -> R {
        NEURO_NET_STORY_STAR_OPEN_WINDOW.with(f)
    }
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            close_button: RefCell::new(None),
            text_view: RefCell::new(None),
            shown_entry_count: Cell::new(0),
            reload_button: RefCell::new(None),
            load_button: RefCell::new(None),
            quit_button: RefCell::new(None),
            respawn_button: RefCell::new(None),
            new_player_button: RefCell::new(None),
            new_server_button: RefCell::new(None),
            tabs: RefCell::new(None),
            showing_missions: Cell::new(true),
            mouse_shown: Cell::new(false),
            mission_scroll: Cell::new(0),
            log_scroll: Cell::new(0),
            pending_scroll: Cell::new(-1),
            suspended: Cell::new(false),
        });
        Self::with_open_window(|open| open.replace(Some(window.clone())));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn text_view(&self) -> Rc<dyn RichTextWindow> {
        self.text_view
            .borrow()
            .clone()
            .expect("The log window has no text.")
    }
    fn set_text_view(&self, value: Rc<dyn RichTextWindow>) {
        *self.text_view.borrow_mut() = Some(value);
    }
    fn select(&self, missions: bool) {
        let mut horizontal_scroll = 0;
        let mut vertical_scroll = 0;
        self.text_view()
            .get_scroll(&mut horizontal_scroll, &mut vertical_scroll);
        if self.showing_missions.get() {
            self.mission_scroll.set(vertical_scroll);
        } else {
            self.log_scroll.set(vertical_scroll);
        }
        self.showing_missions.set(missions);
        self.pending_scroll.set(if missions {
            self.mission_scroll.get()
        } else {
            self.log_scroll.get()
        });
        let tabs = self.tabs.borrow().clone();
        if let Some(tabs) = tabs {
            tabs.mission_button.set_selected(missions);
            tabs.mission_text.set_selected(missions);
            tabs.log_button.set_selected(!missions);
            tabs.log_text.set_selected(!missions);
        }
        self.update_log();
    }
    fn update_log(&self) {
        const ASTERISK: u16 = b'*' as u16;
        let text_view = self.text_view();
        text_view.clear();
        let list = styled_list(TextStyle::Text);
        let log = Self::mission_log();
        self.shown_entry_count.set(log.len() as i32);
        if self.shown_entry_count.get() == 0 {
            RichText::read_infocard(Self::IDS_NO_MISSION_INFORMATION, &list);
        } else {
            let mut story_text = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
            let mut story_buffer = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
            let mut not_first = false;
            let mut current_objective_found = false;
            for entry in &log {
                Self::format_text(entry, &mut story_text, 0, NeuroNet::BUFFER_SIZE, true);
                let is_personal = story_text[0] == ASTERISK;
                let full_text = Self::text_of(&story_text, 0);
                let mut line = full_text.as_str();
                if self.showing_missions.get() {
                    if is_personal {
                        continue;
                    }

                    let mut is_current_objective = false;
                    if !current_objective_found {
                        let half = NeuroNet::BUFFER_SIZE / 2;
                        let count = Player::get_objective_count();
                        for objective_index in 0..count {
                            let Some(objective) = Player::get_objective(objective_index) else {
                                continue;
                            };

                            let objective_text = FormattedText::duplicate(&objective.text);
                            Self::resolve_text(&objective_text);
                            Self::format_text(&objective_text, &mut story_buffer, 0, half, false);
                            Self::format_text(entry, &mut story_buffer, half, half, false);
                            if Self::text_of(&story_buffer, half) == Self::text_of(&story_buffer, 0)
                            {
                                current_objective_found = true;
                                is_current_objective = true;
                                break;
                            }
                        }
                    }
                    append_style(
                        &list,
                        if is_current_objective {
                            TextStyle::Highlight
                        } else {
                            TextStyle::Text
                        },
                    );
                } else {
                    if !is_personal {
                        continue;
                    }
                    line = &line[1..];
                }

                if not_first {
                    read_rich_text(&list, "\n\n");
                }

                let is_death_message = entry.string_id.get() == ResourceStrings::IDS_YOU_ARE_DEAD;
                if is_death_message {
                    append_style(&list, TextStyle::Highlight);
                }

                if !full_text.contains(':') && !is_death_message {
                    let mut heading = Self::IDS_HEADING_PERSONAL;
                    if self.showing_missions.get() {
                        let first =
                            NeuroNetMainButton::required().story_pending.get() && !not_first;
                        heading = if first {
                            Self::IDS_HEADING_FAILURE
                        } else {
                            Self::IDS_HEADING_OBJECTIVE
                        };
                    }
                    let mut headed = ResourceStrings::load(heading, NeuroNet::BUFFER_SIZE);
                    headed.push_str(line);
                    read_rich_text(&list, &headed);
                } else {
                    read_rich_text(&list, line);
                }
                not_first = true;
            }
        }
        text_view.append(&list);
        list.delete();
    }
    fn reload(&self) {
        if SessionSettings::current().death == Death::RespawnAtBase {
            Intro::set_return_mode(IntroReturnMode::Respawn);
            KeyMap::send_event(UserCommand::ExitGame, false);
            return;
        }

        Modal::run(async move {
            let mut id = CharacterId::new();
            if LoginManager::instance().request_characters().await == WaitResult::Received {
                let count = LoginManager::instance().get_character_count();
                for character_index in 0..count {
                    let character = LoginManager::instance().require_character(character_index);
                    if character.is_auto_save.get() {
                        id = character.id.borrow().clone();
                        break;
                    }
                }
            } else {
                Log::error("Failed to retrieve available save games");
            }

            if id.is_valid() {
                ClientMain::set_character(id, true);
                return;
            }

            Log::error("Failed to find character to reload");
            NeuroNetLoadSave::open(LoadSaveMode::StoryLoad);
        });
    }
    pub fn set_new_rank(rank: u32) {
        Self::set_static_new_rank(rank);
    }
    pub fn forget_last_objective() {
        Self::set_last_objective_kept(false);
    }
    pub fn requeue_last_objective() {
        if Self::last_objective_kept()
            && Self::objectives().is_empty()
            && WindowManager::find(Some("MissionObjectiveWindow")).is_none()
        {
            let last = FormattedText::duplicate(&Self::last_objective());
            Self::change_objectives(|objectives| objectives.push(last));
        }
    }
    pub fn clear_objectives() {
        if !NeuroNet::keep_story_objectives() {
            Self::change_objectives(Vec::clear);
            Self::set_objective_shown_queued(false);
            Self::set_last_objective_kept(false);
        }

        Self::close_objective_window();
    }
    pub fn set_mission_message(message: &Rc<FormattedText>, kind: MissionMessageType) {
        #[cfg(feature = "testing")]
        crate::test::TestDriver::mission_message(kind, message);
        match kind {
            MissionMessageType::Start => {
                Self::cut_mission_log();
                return;
            }
            MissionMessageType::Failed
            | MissionMessageType::Succeeded
            | MissionMessageType::Failure
            | MissionMessageType::Success => {
                let text = FormattedText::new();
                match kind {
                    MissionMessageType::Failed => {
                        text.begin_mad_lib(
                            if message.string_id.get() == FormattedStringIds::IDS_SPACE {
                                MissionBaseBase::IDS_MISSION_FAILED
                            } else {
                                message.string_id.get()
                            },
                        );
                    }
                    MissionMessageType::Succeeded => {
                        text.begin_mad_lib(
                            if message.string_id.get() == FormattedStringIds::IDS_SPACE {
                                MissionBaseBase::IDS_MISSION_SUCCEEDED
                            } else {
                                message.string_id.get()
                            },
                        );
                    }
                    MissionMessageType::Failure => Self::clear_objectives(),
                    _ => {
                        Self::clear_objectives();
                        text.begin_mad_lib(MissionBaseBase::IDS_MISSION_SUCCEEDED);
                    }
                }

                if text.string_id.get() != StringId::None {
                    Self::queue_objective(&text);
                    if kind == MissionMessageType::Failure || kind == MissionMessageType::Success {
                        Self::log_objective(message);
                    }
                    Self::log_objective(&text);
                } else {
                    Self::queue_objective(message);
                    Self::log_objective(message);
                }
            }
            MissionMessageType::ShipLost => Self::log_objective(message),
            _ => {
                if kind == MissionMessageType::Objective
                    || kind == MissionMessageType::ObjectiveHistory
                {
                    Self::queue_objective(message);
                }
                if kind == MissionMessageType::History
                    || kind == MissionMessageType::ObjectiveHistory
                {
                    Self::log_objective(message);
                }
                return;
            }
        }

        if kind != MissionMessageType::Failed && kind != MissionMessageType::ShipLost {
            return;
        }

        if SessionSettings::current().pause == Pause::Never && WindowManager::has_capture() {
            NeuroNetMainButton::required().story_pending.set(true);
            Mouse::set_is_enabled(true);
            return;
        }

        Letterbox::set(0.0, 3.0);
        Mouse::set_is_enabled(true);
        Mouse::set_cursor(Some("Arrow"), false);
        let open_window = Self::with_open_window(|open| open.borrow().clone());
        if let Some(open_window) = open_window {
            let open_window = open_window.window3_d_rc();
            WindowManager::set_parent(Some(&open_window), None);
            WindowManager::destroy(Some(&open_window));
            NeuroNetMainButton::required().close();
        }
        NeuroNetMainButton::required().story_pending.set(true);
        WindowManager::set_neuro_net_dialog_open(false);
        KeyMap::send_event(UserCommand::StoryStar, false);
        WindowManager::set_neuro_net_dialog_open(true);
    }
    pub fn set_mission_log(log: &Rc<MissionLogData>) {
        let entries: Vec<Rc<FormattedText>> = log
            .entries
            .borrow()
            .iter()
            .map(|entry| FormattedText::duplicate(entry))
            .collect();
        Self::change_mission_log(|mission_log| *mission_log = entries);
        if !NeuroNet::keep_story_objectives() {
            Self::change_objectives(Vec::clear);
            Self::set_objective_shown_queued(false);
            Self::set_last_objective_kept(false);
        }
    }
    pub fn show_next_objective() {
        let arrival_text = NeuroNetArrivalText::with_window(|window| window.borrow().clone());
        if arrival_text.is_some_and(|window| window.is_shown())
            || MissionObjectiveWindow::with_instance(|instance| instance.borrow().is_some())
        {
            Self::set_quiet_time(0.0);
            return;
        }

        if Self::objectives().is_empty() && Self::static_new_rank() == 0 {
            Self::set_quiet_time((Self::quiet_time() as f64 + FrameTiming::get_delta()) as f32);
            return;
        }

        if NeuroNet::is_window_open()
            || NavBar::is_vendor_open()
            || !Mouse::is_enabled()
            || WindowManager::neuro_net_dialog_open()
            || FrameTiming::is_game_suspended()
        {
            return;
        }
        if WindowManager::find(Some("NeuroNetMissionMessage")).is_some()
            || WindowManager::find(Some("NN_Trade")).is_some()
            || WindowManager::find(Some("NN_Scanner")).is_some()
            || WindowManager::find(Some("NN_CommodityByBase")).is_some()
        {
            return;
        }

        if Self::static_new_rank() != 0 {
            let text = FormattedText::new();
            text.begin_mad_lib(Self::IDS_LEVEL_UP);
            text.append_int(Self::static_new_rank());
            Self::set_static_new_rank(0);
            let queued = FormattedText::duplicate(&text);
            Self::change_objectives(|objectives| objectives.insert(0, queued.clone()));
            Self::resolve_text(&queued);
            InterfaceSound::play_or_restart(InterfaceSoundId::GainLevel);
        }

        let window = WindowManager::create_window(
            Some("MissionObjectiveWindow".to_string()),
            Some("MissionObjectiveWindow".to_string()),
            None,
            None,
        );
        Self::set_quiet_time(0.0);
        if let Some(window) = window {
            MissionObjectiveWindow::cast_window(&window)
                .expect("Specified cast is not valid.")
                .show_objective();
        }
    }
    pub fn show_changed_objectives() {
        NeuroNetNavMap::set_objectives_changed(true);
        HudContactList::set_objectives_changed(true);
        if Player::with_mission_objectives_by_id(|objectives| objectives.borrow().is_empty()) {
            return;
        }

        Player::clear_waypoints();
        let count = Player::get_objective_count();
        for objective_index in 0..count {
            if let Some(objective) = Player::get_objective(objective_index) {
                if objective.state.get().queue_reset {
                    Self::clear_objectives();
                }
                if objective.state.get().logged {
                    Self::log_objective(&objective.text);
                }
                if objective.state.get().queued {
                    Self::queue_objective(&objective.text);
                }
                objective.state.set(ObjectiveState {
                    kind: objective.state.get().kind,
                    ..Default::default()
                });
            }
        }
    }
    pub fn change_mission_log<R>(change: impl FnOnce(&mut Vec<Rc<FormattedText>>) -> R) -> R {
        Self::with_static_mission_log(|log| change(log.borrow_mut().get_or_insert_with(Vec::new)))
    }
    pub fn change_objectives<R>(change: impl FnOnce(&mut Vec<Rc<FormattedText>>) -> R) -> R {
        Self::with_static_objectives(|objectives| {
            change(objectives.borrow_mut().get_or_insert_with(Vec::new))
        })
    }
    fn close_objective_window() {
        let window = MissionObjectiveWindow::with_instance(|instance| instance.borrow().clone());
        if let Some(window) = window {
            let window = window.window3_d_rc();
            WindowManager::set_parent(Some(&window), None);
            WindowManager::destroy(Some(&window));
        }
    }
    pub fn mission_log() -> Vec<Rc<FormattedText>> {
        Self::change_mission_log(|log| log.clone())
    }
    pub fn objectives() -> Vec<Rc<FormattedText>> {
        Self::change_objectives(|objectives| objectives.clone())
    }
    pub fn last_objective() -> Rc<FormattedText> {
        Self::with_static_last_objective(|last| {
            last.borrow_mut()
                .get_or_insert_with(FormattedText::new)
                .clone()
        })
    }
    pub fn resolve_text(text: &Rc<FormattedText>) {
        let mut next = text.arguments.borrow().clone();
        while let Some(format_value) = next {
            let number = format_value.number.get();
            match format_value.r#type.get() {
                FormattedArgumentType::System => {
                    format_value.set_string_id(
                        Universe::get_system(SystemId::new(number))
                            .map_or(StringId::None, |system| system.get_name()),
                    );
                }
                FormattedArgumentType::Base => {
                    format_value.set_string_id(
                        Universe::get_base(BaseId::new(number))
                            .map_or(StringId::None, |base| base.get_name()),
                    );
                }
                FormattedArgumentType::Good => {
                    format_value.set_string_id(
                        GoodList::find_by_id(GoodId::new(number))
                            .map_or(StringId::None, |good| good.ids_name.get()),
                    );
                }
                FormattedArgumentType::NavigationMarker => {
                    let marker = format_value.marker.borrow().clone();
                    if let Some(marker) = marker {
                        format_value.set_string_id(marker.ids_name.get());
                        format_value
                            .r#type
                            .set(FormattedArgumentType::NavigationMarkerName);
                    }
                }
                FormattedArgumentType::ReputationInstance => {
                    let first = FormattedText::new();
                    let last = FormattedText::new();
                    let mut name = None;
                    let has_name =
                        ReputationVibe::get_name(number as i32, &first, &last, &mut name);
                    format_value.set_string_id(if !has_name {
                        first.string_id.get()
                    } else {
                        StringId::None
                    });
                }
                FormattedArgumentType::ReputationGroup => {
                    let name = Reputation::get_name(ReputationGroupId::new(number));
                    format_value.set_string_id(if name == StringId::Invalid {
                        StringId::None
                    } else {
                        name
                    });
                }
                FormattedArgumentType::Zone => {
                    if let Some(zone) = Universe::get_zone(number) {
                        format_value.set_string_id(zone.get_name());
                    }
                }
                FormattedArgumentType::Text => Self::resolve_text(&format_value.required_text()),
                _ => {}
            }
            next = format_value.next.borrow().clone();
        }
    }
    pub fn format_text(
        text: &Rc<FormattedText>,
        chars: &mut [u16],
        position: i32,
        size: i32,
        include_marker_names: bool,
    ) -> i32 {
        let start = position;
        let end = position + size;
        let mut position = position;
        chars[position as usize] = 0;
        if text.string_id.get() == StringId::None {
            return 0;
        }

        let format: Vec<u16> = ResourceStrings::load(text.string_id.get(), 4096)
            .encode_utf16()
            .collect();
        let format_character_at = |index: usize| format.get(index).copied().unwrap_or(0);
        let is_digit = |character: u16| (b'0' as u16..=b'9' as u16).contains(&character);

        let mut after_percent = false;
        let mut format_index = 0usize;
        while format_character_at(format_index) != 0 {
            let character = format_character_at(format_index);
            format_index += 1;
            if character == b'%' as u16 {
                after_percent = true;
                continue;
            }

            if !after_percent {
                if end - position < 2 {
                    break;
                }
                chars[position as usize] = character;
                position += 1;
                chars[position as usize] = 0;
                continue;
            }

            after_percent = false;

            let digits_start = format_index;
            while is_digit(format_character_at(format_index)) && format_index - digits_start < 64 {
                format_index += 1;
            }
            let argument_index = Numbers::parse_clamped_int(&String::from_utf16_lossy(
                &format[digits_start..format_index],
            )) as u8;

            let mut variant = -1;
            if format_character_at(format_index) == b'v' as u16 {
                let variant_digit = format_character_at(format_index + 1) as i8;
                if (b'0' as i8..=b'9' as i8).contains(&variant_digit) {
                    format_index += 2;
                    variant = variant_digit as i32 - b'0' as i32;
                }
            }

            let kind = FormattedArgumentType(character);
            let Some(format_value) = text.find_argument(argument_index, kind) else {
                continue;
            };

            let value = format_value.number.get();
            let string_id = format_value.string_id();
            match kind {
                FormattedArgumentType::NavigationMarkerName => {
                    if include_marker_names && string_id != FormattedStringIds::IDS_NONE {
                        ResourceStrings::append(chars, &mut position, end, string_id);
                    }
                }
                FormattedArgumentType::String
                | FormattedArgumentType::System
                | FormattedArgumentType::Base
                | FormattedArgumentType::Good
                | FormattedArgumentType::ReputationInstance => {
                    if string_id != FormattedStringIds::IDS_NONE {
                        ResourceStrings::append(chars, &mut position, end, string_id);
                    }
                }
                FormattedArgumentType::ReputationGroup => {
                    if variant < 0 {
                        ResourceStrings::append(chars, &mut position, end, string_id);
                    } else {
                        let offset = FormattedStringIds::FACTION_COUNT
                            .wrapping_mul(variant as u32)
                            .wrapping_add(
                                string_id
                                    .0
                                    .wrapping_sub(FormattedStringIds::IDS_FACTION_FIRST.0),
                            );
                        ResourceStrings::append(
                            chars,
                            &mut position,
                            end,
                            StringId(
                                FormattedStringIds::IDS_FACTION_VARIANTS
                                    .0
                                    .wrapping_add(offset),
                            ),
                        );
                    }
                }
                FormattedArgumentType::Int => {
                    let mut number = String::new();
                    NeuroNetInventoryBase::format_number(
                        &mut number,
                        value as i32,
                        FormattedStringIds::IDS_NUMBER_PREFIX,
                    );
                    let number: Vec<u16> = number.encode_utf16().collect();
                    let length = number.len() as i32;
                    if position + length < end {
                        chars[position as usize..(position + length) as usize]
                            .copy_from_slice(&number);
                        chars[(position + length) as usize] = 0;
                        position += length;
                    }
                }
                FormattedArgumentType::Zone => {
                    if value >= FormattedStringIds::MAP_GRID_CELLS {
                        if variant < 0 {
                            ResourceStrings::append(chars, &mut position, end, string_id);
                        } else {
                            let offset = 200u32.wrapping_mul(variant as u32).wrapping_add(
                                string_id
                                    .0
                                    .wrapping_sub(FormattedStringIds::IDS_ZONE_FIRST.0),
                            );
                            ResourceStrings::append(
                                chars,
                                &mut position,
                                end,
                                StringId(
                                    FormattedStringIds::IDS_ZONE_VARIANTS.0.wrapping_add(offset),
                                ),
                            );
                        }
                    } else {
                        let row =
                            StringId(FormattedStringIds::IDS_GRID_LETTERS.0 + ((value >> 3) & 7));
                        let column = StringId(FormattedStringIds::IDS_DIGITS.0 + (value & 7));
                        let sector = if variant < 0 {
                            FormattedStringIds::IDS_SECTOR
                        } else {
                            StringId(
                                FormattedStringIds::IDS_SECTOR_VARIANTS.0 + 200 * variant as u32,
                            )
                        };
                        ResourceStrings::append(chars, &mut position, end, sector);
                        ResourceStrings::append(
                            chars,
                            &mut position,
                            end,
                            FormattedStringIds::IDS_SPACE,
                        );
                        ResourceStrings::append(chars, &mut position, end, column);
                        ResourceStrings::append(chars, &mut position, end, row);
                    }
                }
                FormattedArgumentType::Installation => {
                    let offset = (FormattedStringIds::DESCRIPTION_COUNT * variant.max(0) as u32)
                        .wrapping_add(value);
                    ResourceStrings::append(
                        chars,
                        &mut position,
                        end,
                        StringId(offset.wrapping_add(FormattedStringIds::IDS_INSTALLATIONS.0)),
                    );
                }
                FormattedArgumentType::Loot => {
                    let offset = (FormattedStringIds::DESCRIPTION_COUNT * variant.max(0) as u32)
                        .wrapping_add(value);
                    ResourceStrings::append(
                        chars,
                        &mut position,
                        end,
                        StringId(offset.wrapping_add(FormattedStringIds::IDS_LOOT.0)),
                    );
                }
                FormattedArgumentType::Text => {
                    position += Self::format_text(
                        &format_value.required_text(),
                        chars,
                        position,
                        end - position,
                        include_marker_names,
                    );
                }
                _ => {}
            }
        }

        if position == end {
            position -= 1;
            chars[position as usize] = 0;
        }

        position - start
    }
    pub fn text_of(chars: &[u16], start: i32) -> String {
        let chars = &chars[start as usize..];
        let end = chars
            .iter()
            .position(|&character| character == 0)
            .unwrap_or(chars.len());
        String::from_utf16_lossy(&chars[..end])
    }
    pub fn same_text(left: &Rc<FormattedText>, right: &Rc<FormattedText>) -> bool {
        let mut left_text = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        let mut right_text = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        Self::format_text(left, &mut left_text, 0, NeuroNet::BUFFER_SIZE, true);
        Self::format_text(right, &mut right_text, 0, NeuroNet::BUFFER_SIZE, true);
        Self::text_of(&left_text, 0) == Self::text_of(&right_text, 0)
    }
    pub fn send_log_entry(entry: Option<&Rc<FormattedText>>) {
        let log = MissionLogData::new();
        if let Some(entry) = entry {
            log.change.set(MissionLogChange::Prepend);
            log.entries
                .borrow_mut()
                .push(FormattedText::duplicate(entry));
        }
        ClientMain::server().set_mission_log(Player::client_id(), &log);
    }
    pub fn queue_objective(next: &Rc<FormattedText>) {
        if next.string_id.get() == Self::IDS_AWAITING_OBJECTIVE {
            Self::last_objective().copy_from(next);
            Self::set_last_objective_kept(true);
            return;
        }

        if Letterbox::is_on() {
            Self::change_objectives(Vec::clear);
            Self::set_objective_shown_queued(false);
        }
        let last = Self::change_objectives(|objectives| objectives.last().cloned());
        let text = FormattedText::duplicate(next);
        Self::change_objectives(|objectives| objectives.push(text.clone()));
        KnowledgeMap::learn_text(next);
        Self::resolve_text(&text);
        if last.is_some_and(|last| Self::same_text(&text, &last)) {
            Self::change_objectives(|objectives| objectives.pop());
        }
    }
    pub fn log_objective(objective: &Rc<FormattedText>) {
        Self::change_mission_log(|log| {
            if log
                .first()
                .is_some_and(|first| first.string_id.get() == Self::IDS_AWAITING_OBJECTIVE)
            {
                log.remove(0);
            }
        });

        let mut buffer = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        let last = Self::mission_log().into_iter().find(|entry| {
            Self::format_text(entry, &mut buffer, 0, NeuroNet::BUFFER_SIZE, true);
            buffer[0] != b'*' as u16
        });

        let text = FormattedText::duplicate(objective);
        Self::change_mission_log(|log| log.insert(0, text.clone()));
        Self::resolve_text(&text);
        if last.is_some_and(|last| Self::same_text(&text, &last)) {
            Self::change_mission_log(|log| log.remove(0));
            return;
        }

        if SessionSettings::current().saves == Saves::Slots {
            Self::send_log_entry(Some(&text));
        }
    }
    pub fn cut_mission_log() {
        if SessionSettings::current().saves == Saves::Slots {
            Self::send_log_entry(None);
        }

        let mut text = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        let mut log = Self::mission_log();
        log.retain(|entry| {
            Self::format_text(entry, &mut text, 0, NeuroNet::BUFFER_SIZE, true);
            text[0] == b'*' as u16
        });
        Self::change_mission_log(|mission_log| *mission_log = log.clone());

        if SessionSettings::current().saves == Saves::Slots {
            for entry in log.iter().rev() {
                Self::send_log_entry(Some(entry));
            }
        }

        if Self::objectives()
            .first()
            .is_some_and(|first| first.string_id.get() != Self::IDS_LEVEL_UP)
        {
            Self::close_objective_window();
        }
        Self::change_objectives(Vec::clear);
        Self::set_objective_shown_queued(false);
    }
}

impl LinkTree<dyn Window3D> for NeuroNetStoryStar {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetStoryStar {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_open_window(|open| open.replace(None));
        NeuroNet::set_interface_moving(false);
        if self.suspended.get() {
            NeuroNetPause::resume(self.mouse_shown.get());
            self.suspended.set(false);
            WindowManager::set_neuro_net_dialog_open(false);
        }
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
        NavBar::resume_pending_entry(true);
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        set_window_size(&self.base.size, &self.base.object);
        let died = NeuroNetMainButton::required().story_pending.get();
        if !died {
            let close_button = self.create_button_control(
                Some("StoryStarCloseButton"),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: Vec3::new(0.405, 0.239, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.018, 0.018, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: ResourceStrings::IDS_CLOSE,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            );
            *self.close_button.borrow_mut() = Some(close_button);
        } else {
            WindowManager::set_neuro_net_dialog_open(true);
            self.mouse_shown.set(NeuroNetPause::suspend());
            self.suspended.set(true);
        }

        let story = SessionSettings::current().story;
        let reload = SessionSettings::current().death == Death::ReloadCheckpoint;
        let title = if story {
            Self::IDS_TITLE_SINGLE_PLAYER
        } else {
            Self::IDS_TITLE
        };
        self.create_text(
            Some("StoryStarTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vec3::new(-0.42, 0.251, 0.0),
                hardpoint: None,
                width: 0.851,
                height: 0.03,
                ids: title,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let height = if died && !reload { 0.309 } else { 0.368 };
        self.set_text_view(self.create_rich_text(
            Some("StoryStarHistoryText"),
            0.77,
            height,
            Vec3::new(-0.39, 0.2, 0.0),
            true,
        ));
        self.mission_scroll.set(0);
        self.log_scroll.set(0);
        self.pending_scroll.set(-1);

        if died {
            NeuroNet::set_interface_moving(true);
            let button_size = Vec3::new(0.133, 0.026, 0.0);
            if reload {
                let reload_button = self.create_button(
                    Some("LoadAutosaveButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vec3::new(-0.278, -0.21, 0.0),
                        size: button_size,
                        white: false,
                        tool_tip: NeuroNetStoryStar::IDS_TIP_LOAD_AUTOSAVE,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                let load_button = self.create_button(
                    Some("LoadSavegameButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vec3::new(0.274, -0.21, 0.0),
                        size: button_size,
                        white: false,
                        tool_tip: NeuroNetStoryStar::IDS_TIP_LOAD_GAME,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                *self.reload_button.borrow_mut() = Some(reload_button);
                *self.load_button.borrow_mut() = Some(load_button);
            }
            let quit_button = self.create_button(
                Some("MainMenuButton"),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vec3::new(-0.001, -0.21, 0.0),
                    size: button_size,
                    white: false,
                    tool_tip: NeuroNetStoryStar::IDS_TIP_MAIN_MENU,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            *self.quit_button.borrow_mut() = Some(quit_button);
            if !reload {
                let respawn_button = self.create_button(
                    Some("RespawnButtonButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vec3::new(-0.278, -0.148, 0.0),
                        size: button_size,
                        white: false,
                        tool_tip: NeuroNetStoryStar::IDS_TIP_RESPAWN,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                let new_player_button = self.create_button(
                    Some("NewPlayerButtonButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vec3::new(-0.001, -0.148, 0.0),
                        size: button_size,
                        white: false,
                        tool_tip: NeuroNetStoryStar::IDS_TIP_NEW_PLAYER,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                let new_server_button = self.create_button(
                    Some("NewServerButtonButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vec3::new(0.274, -0.148, 0.0),
                        size: button_size,
                        white: false,
                        tool_tip: NeuroNetStoryStar::IDS_TIP_NEW_SERVER,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                *self.respawn_button.borrow_mut() = Some(respawn_button);
                *self.new_player_button.borrow_mut() = Some(new_player_button);
                *self.new_server_button.borrow_mut() = Some(new_server_button);
            }

            if reload {
                self.create_text(
                    Some("LoadAutosaveText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vec3::new(-0.409, -0.19, 0.0),
                        hardpoint: None,
                        width: 0.262,
                        height: 0.03,
                        ids: NeuroNetStoryStar::IDS_LOAD_AUTOSAVE,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                self.create_text(
                    Some("LoadSavegameText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vec3::new(0.143, -0.19, 0.0),
                        hardpoint: None,
                        width: 0.262,
                        height: 0.03,
                        ids: NeuroNetStoryStar::IDS_LOAD_GAME,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
            }
            self.create_text(
                Some("MainMenuText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: Vec3::new(-0.13, -0.19, 0.0),
                    hardpoint: None,
                    width: 0.262,
                    height: 0.03,
                    ids: NeuroNetStoryStar::IDS_MAIN_MENU,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            if !reload {
                self.create_text(
                    Some("RespawnTextText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vec3::new(-0.409, -0.128, 0.0),
                        hardpoint: None,
                        width: 0.262,
                        height: 0.03,
                        ids: NeuroNetStoryStar::IDS_RESPAWN,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                self.create_text(
                    Some("NewPlayerTextText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vec3::new(-0.13, -0.128, 0.0),
                        hardpoint: None,
                        width: 0.262,
                        height: 0.03,
                        ids: NeuroNetStoryStar::IDS_NEW_PLAYER,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                self.create_text(
                    Some("NewServerTextText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vec3::new(0.143, -0.128, 0.0),
                        hardpoint: None,
                        width: 0.262,
                        height: 0.03,
                        ids: NeuroNetStoryStar::IDS_NEW_SERVER,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
            }
        } else if story {
            let tabs = NeuroNetStoryStarViewTabs::new(&self.rc());
            *self.tabs.borrow_mut() = Some(tabs);
        }

        if Player::with_mission_objectives_by_id(|objectives| objectives.borrow().is_empty())
            && !NeuroNetMainButton::required().story_pending.get()
            && SessionSettings::current().story
        {
            self.showing_missions.set(false);
            self.select(false);
        } else {
            self.select(true);
        }

        self.set_offset(Vec3::new(0.0, 0.0, 0.0));
        self.hide();
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        self.update_own();
        if self.shown_entry_count.get() != Self::mission_log().len() as i32 {
            self.update_log();
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if command == WindowCommand::Show {
            if let Some(parent) = self.window3_d_base().parent() {
                self.move_to(parent.window3_d_base().transform.get().translation);
            }
            self.show();
            return true;
        }

        if command == WindowCommand::Hide {
            let window = self.window3_d_rc();
            WindowManager::set_parent(Some(&window), None);
            WindowManager::destroy(Some(&window));
            return true;
        }

        false
    }
    fn draw(&self) {
        window_control_draw(self);
        if self.pending_scroll.get() >= 0 {
            self.text_view().set_scroll(0, self.pending_scroll.get());
            self.pending_scroll.set(-1);
        }
    }
}

impl WindowControl for NeuroNetStoryStar {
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
        _value: i32,
    ) -> bool {
        if message != ControlNotification::Clicked {
            return false;
        }

        let is_sender = |control: &RefCell<Option<Rc<dyn WindowControl>>>| {
            same_object(sender, control.borrow().as_ref())
        };
        let close_window = || {
            NeuroNet::close_window();
            NavBar::resume_pending_entry(true);
        };
        let tabs = self.tabs.borrow().clone();

        if is_sender(&self.close_button) {
            close_window();
            return true;
        }

        if same_object(sender, tabs.as_ref().map(|tabs| &tabs.mission_button)) {
            self.select(true);
            return true;
        }

        if same_object(sender, tabs.as_ref().map(|tabs| &tabs.log_button)) {
            self.select(false);
            return true;
        }

        if is_sender(&self.reload_button) {
            close_window();
            self.reload();
            return true;
        }

        if is_sender(&self.load_button) {
            close_window();
            NeuroNetLoadSave::open(LoadSaveMode::StoryLoad);
            return true;
        }

        if is_sender(&self.quit_button) {
            close_window();
            ClientMain::request_return_to_intro();
            return true;
        }

        if is_sender(&self.respawn_button) {
            close_window();
            NeuroNet::set_keep_story_objectives(true);
            Intro::set_return_mode(IntroReturnMode::Respawn);
            KeyMap::send_event(UserCommand::ExitGame, false);
            return true;
        }

        if is_sender(&self.new_player_button) {
            close_window();
            Intro::set_return_mode(IntroReturnMode::Characters);
            KeyMap::send_event(UserCommand::ExitGame, false);
            return true;
        }

        if is_sender(&self.new_server_button) {
            close_window();
            ListServer::disconnect();
            Intro::set_return_mode(IntroReturnMode::ServerList);
            KeyMap::send_event(UserCommand::ExitGame, false);
            return true;
        }

        false
    }
}

impl IDataViewOwner for NeuroNetStoryStar {}

pub struct NeuroNetStoryStarViewTabs {
    pub this: Weak<Self>,
    pub mission_button: Rc<dyn WireButtonControl>,
    pub mission_text: Rc<dyn TextControl>,
    pub log_button: Rc<dyn WireButtonControl>,
    pub log_text: Rc<dyn TextControl>,
}

impl NeuroNetStoryStarViewTabs {
    pub fn new(window: &Rc<NeuroNetStoryStar>) -> Rc<Self> {
        let mission_button = window.create_button(
            Some("MissionButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vec3::new(-0.203, -0.21, 0.0),
                size: Vec3::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetStoryStar::IDS_TIP_MISSION,
                command: UserCommand::None,
                sides: None,
            },
        );
        let mission_text = window.create_text(
            Some("MissionText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vec3::new(-0.334, -0.188, 0.0),
                hardpoint: None,
                width: 0.266,
                height: 0.03,
                ids: NeuroNetStoryStar::IDS_MISSION,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let log_button = window.create_button(
            Some("LogButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vec3::new(0.201, -0.21, 0.0),
                size: Vec3::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetStoryStar::IDS_TIP_LOG,
                command: UserCommand::None,
                sides: None,
            },
        );
        let log_text = window.create_text(
            Some("LogText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vec3::new(0.068, -0.188, 0.0),
                hardpoint: None,
                width: 0.268,
                height: 0.03,
                ids: NeuroNetStoryStar::IDS_LOG,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mission_button,
            mission_text,
            log_button,
            log_text,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
