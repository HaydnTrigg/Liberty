use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::common::FrameTiming;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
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
use crate::interface::ScrollRange;
use crate::interface::StaticControl;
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
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window_control_handle_command;
use crate::interface::window3_d_setup;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::screens::ReputationLevel;
use crate::screens::compare_floats;
use crate::screens::control_world;
use crate::screens::current;
use crate::screens::dim_box;
use crate::screens::draw_model_instance;
use crate::screens::element;
use crate::screens::same_object;
use crate::screens::share_button_sides;
use crate::screens::size_to_model;
use crate::screens::styled_list;
use glam::{Mat3, Vec3};
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::GameMode;
use liberty_game::common::ObjectType;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_game::common::VisitState;
use liberty_game::server::PlayerStats;
use liberty_game::server::RankSource;
use liberty_game::server::SessionSettings;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_PLAYER_INFO_OPEN_WINDOW: RefCell<Option<Rc<NeuroNetPlayerInfo>>> = RefCell::new(Default::default());

}

pub struct NeuroNetPlayerInfo {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub factions: RefCell<Vec<Rc<NeuroNetPlayerInfoPlayerInfoFaction>>>,
    pub faction_count: Cell<i32>,
    pub first_shown_faction: Cell<i32>,
    pub statistics_request_timer: Cell<f32>,
    controls: RefCell<Option<Rc<NeuroNetPlayerInfoControlSet>>>,
}

impl NeuroNetPlayerInfo {
    pub const STATISTIC_RANK: i32 = 0;
    pub const STATISTIC_WORTH: i32 = 1;
    pub const STATISTIC_MONEY_TO_NEXT_RANK: i32 = 2;
    pub const STATISTIC_MISSIONS_COMPLETED: i32 = 3;
    pub const STATISTIC_SYSTEMS_VISITED: i32 = 6;
    pub const STATISTIC_BASES_VISITED: i32 = 7;
    pub const STATISTIC_HOLES_VISITED: i32 = 8;
    pub const STATISTIC_KILLS: i32 = 4;
    pub const STATISTIC_TIME: i32 = 5;
    pub const STATISTIC_KILLED_OTHERS: i32 = 9;
    pub const STATISTIC_KILLED_FREIGHTERS: i32 = 10;
    pub const STATISTIC_KILLED_TRANSPORTS: i32 = 11;
    pub const STATISTIC_KILLED_CAPITALS: i32 = 12;
    pub fn with_open_window<R>(f: impl FnOnce(&RefCell<Option<Rc<NeuroNetPlayerInfo>>>) -> R) -> R {
        NEURO_NET_PLAYER_INFO_OPEN_WINDOW.with(f)
    }
    pub const FACTION_ROWS: i32 = 6;
    pub const STATISTIC_LINES: i32 = 13;
    pub const IDS_PLAYER_INFO_TITLE: StringId = StringId(931);
    pub const IDS_FACTIONS_TITLE: StringId = StringId(1586);
    pub const IDS_STATISTICS_TITLE: StringId = StringId(1600);
    pub const IDS_CLOSE_INFOCARD_TOOL_TIP: StringId = StringId(811);
    pub const IDS_FRIENDLY: StringId = StringId(1588);
    pub const IDS_NEUTRAL: StringId = StringId(1589);
    pub const IDS_HOSTILE: StringId = StringId(1590);
    pub const IDS_UNLIMITED: StringId = StringId(996);
    pub const IDS_NONE: StringId = StringId(1568);
    pub const HEADING_GAP: StringId = StringId(1);
    pub const STATISTIC_HEADING_IDS: [StringId; 15] = [
        StringId(0x61D),
        StringId(0x61E),
        StringId(0x61F),
        Self::HEADING_GAP,
        StringId(0x64B),
        StringId(0x641),
        StringId(0x646),
        StringId(0x647),
        StringId(0x648),
        StringId(0x649),
        Self::HEADING_GAP,
        StringId(0x64A),
        StringId(0x64C),
        StringId(0x64D),
        StringId(0x64E),
    ];
    pub fn new() -> Rc<Self> {
        let base = WindowControlBase::new();
        let liberty_police = Reputation::get_id("li_p_grp");
        Player::set_visited_state(
            liberty_police.value,
            VisitState::Seen | VisitState::Faction,
            true,
        );
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            factions: RefCell::new(Vec::new()),
            faction_count: Cell::new(0),
            first_shown_faction: Cell::new(0),
            statistics_request_timer: Cell::new(0.0),
            controls: RefCell::new(None),
        });
        Self::with_open_window(|cell| cell.replace(Some(window.clone())));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn controls(&self) -> Rc<NeuroNetPlayerInfoControlSet> {
        current(&self.controls).expect("The player information window has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetPlayerInfoControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn write_text(text: &str) {
        NeuroNet::with_text_characters(|cell| {
            NeuroNet::write(&mut cell.borrow_mut(), 0, NeuroNet::BUFFER_SIZE, Some(text))
        });
    }
    fn is_statistic_shown(line_index: i32) -> bool {
        SessionSettings::current().rank_source == RankSource::Story
            || (line_index != Self::STATISTIC_WORTH
                && line_index != Self::STATISTIC_MONEY_TO_NEXT_RANK)
    }
    pub fn sort_factions(&self) {
        let affiliation = Self::get_affiliation();
        let order = |faction: &NeuroNetPlayerInfoPlayerInfoFaction| {
            if faction.faction == affiliation {
                faction.reputation + 10.0
            } else {
                faction.reputation
            }
        };
        self.factions
            .borrow_mut()
            .sort_by(|left, right| compare_floats(order(left), order(right)));
    }
    pub fn set_statistics(&self, statistics: &Rc<PlayerStats>) {
        let controls = self.controls();
        let set_number = |line: i32, value: i32| {
            Self::set_number(&controls.statistic_values[line as usize], value)
        };
        set_number(
            Self::STATISTIC_SYSTEMS_VISITED,
            statistics.systems_visited.get(),
        );
        set_number(
            Self::STATISTIC_BASES_VISITED,
            statistics.bases_visited.get(),
        );
        set_number(
            Self::STATISTIC_HOLES_VISITED,
            statistics.holes_visited.get(),
        );
        let seconds_played = FloatConversion::float_to_int(statistics.time_played.get());
        Self::write_text(&format!(
            "{:02}:{:02}:{:02}",
            seconds_played / 60 / 60,
            seconds_played / 60 % 60,
            seconds_played % 60
        ));
        controls.statistic_values[Self::STATISTIC_TIME as usize]
            .replace_text(Some(&NeuroNet::text()));

        let mut others = 0;
        let mut freighters = 0;
        let mut transports = 0;
        let mut capitals = 0;
        for kill in &current(&statistics.kills) {
            let Some(ship) = Archetype::get_ship(kill.ship_archetype) else {
                continue;
            };
            match ship.archetype_root_base().r#type.get() {
                ObjectType::Freighter => freighters += kill.count,
                ObjectType::Transport => transports += kill.count,
                ObjectType::Cruiser | ObjectType::Capital => capitals += kill.count,
                _ => others += kill.count,
            }
        }
        set_number(Self::STATISTIC_KILLED_OTHERS, others);
        set_number(Self::STATISTIC_KILLED_FREIGHTERS, freighters);
        set_number(Self::STATISTIC_KILLED_TRANSPORTS, transports);
        set_number(Self::STATISTIC_KILLED_CAPITALS, capitals);
        set_number(
            Self::STATISTIC_KILLS,
            capitals + transports + freighters + others,
        );
        set_number(
            Self::STATISTIC_MISSIONS_COMPLETED,
            statistics.missions_completed.get(),
        );
        set_number(Self::STATISTIC_RANK, statistics.rank.get());
        let mut text = String::new();
        NeuroNetInventoryBase::format_number(
            &mut text,
            statistics.worth.get(),
            NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
        );
        Self::write_text(&text);
        controls.statistic_values[Self::STATISTIC_WORTH as usize]
            .replace_text(Some(&NeuroNet::text()));
        let money_to_next_rank = statistics.money_to_next_rank.get();
        if money_to_next_rank == i32::MAX {
            text = ResourceStrings::load(Self::IDS_UNLIMITED, NeuroNet::BUFFER_SIZE);
        } else if money_to_next_rank > 0 {
            NeuroNetInventoryBase::format_number(
                &mut text,
                money_to_next_rank,
                NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
            );
        } else {
            text = ResourceStrings::load(Self::IDS_NONE, NeuroNet::BUFFER_SIZE);
        }
        Self::write_text(&text);
        controls.statistic_values[Self::STATISTIC_MONEY_TO_NEXT_RANK as usize]
            .replace_text(Some(&NeuroNet::text()));

        self.factions.borrow_mut().clear();
        self.faction_count.set(0);
        for feeling in &current(&statistics.feelings) {
            let mut state = VisitState::default();
            if Player::get_visited_state(feeling.group.value, &mut state)
                && state.contains(VisitState::Seen)
                && !Reputation::is_story_faction(feeling.group)
            {
                self.factions
                    .borrow_mut()
                    .push(NeuroNetPlayerInfoPlayerInfoFaction::new(
                        feeling.group,
                        feeling.feeling,
                    ));
                self.faction_count.set(self.faction_count.get() + 1);
            }
        }
        self.sort_factions();
        controls
            .scroll_bar
            .set_scroll_range(0, self.faction_count.get() - 1);
    }
    pub fn show_infocard(&self, index: i32) {
        if self.factions.borrow().is_empty() {
            return;
        }
        let faction = element(&self.factions, index);
        let infocard_id = Reputation::get_info_card(faction.faction);
        if infocard_id == StringId::None {
            return;
        }

        let controls = self.controls();
        controls
            .title
            .replace_text_ids(Reputation::get_name(faction.faction));
        for (value, heading) in controls
            .statistic_values
            .iter()
            .zip(&controls.statistic_headings)
        {
            value.hide();
            heading.hide();
        }
        controls.infocard.window3_d_base().visible.set(true);
        controls.close_infocard_button.show();
        controls.close_infocard_text.show();

        let list = styled_list(TextStyle::Text);
        RichText::read_infocard(infocard_id, &list);
        controls.infocard.clear();
        controls.infocard.append(&list);
        controls.infocard.set_scroll(0, 0);
        list.delete();
    }
    pub fn receive_statistics(statistics: &Rc<PlayerStats>) {
        if let Some(open_window) = Self::with_open_window(current) {
            open_window.set_statistics(statistics);
        } else {
            NeuroNetInventoryBase::set_dealer_reputation(&current(&statistics.feelings));
        }
    }
    pub fn get_affiliation() -> ReputationGroupId {
        let mut affiliation = ReputationGroupId::none();
        if !GameMode::is_single_player() {
            ReputationVibe::get_affiliation(Player::reputation(), &mut affiliation, false);
        }
        affiliation
    }
    pub fn dim_bar(bar: &Rc<StaticControl>, edge: f32, end: f32) {
        dim_box(
            control_world(&**bar),
            edge,
            end,
            bar.base.size.get().y,
            0.001,
        );
        draw_model_instance(&**bar);
    }
    pub fn set_number(control: &Rc<dyn TextControl>, value: i32) {
        Self::write_text(&value.to_string());
        control.replace_text(Some(&NeuroNet::text()));
    }
}

impl LinkTree<dyn Window3D> for NeuroNetPlayerInfo {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetPlayerInfo {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_open_window(|cell| cell.replace(None));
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
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        size_to_model(self);
        self.set_controls(NeuroNetPlayerInfoControlSet::new(&self.rc()));
        self.faction_count.set(0);
        self.controls().scroll_bar.set_scroll_range(0, -1);
        self.set_offset(Vec3::new(0.0, 0.0, 0.0));
        self.move_to(self.window3_d_base().transform.get().translation);
        self.statistics_request_timer.set(1.0);
        window3_d_setup(self, parent, setup)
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
        if command == WindowCommand::Hide {
            let window = self.window3_d_rc();
            WindowManager::set_parent(Some(&window), None);
            WindowManager::destroy(Some(&window));
            return true;
        }
        window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        if !ClientConfig::is_option_on(ConfigOption::Hud) {
            return;
        }

        let controls = self.controls();
        let affiliation = Self::get_affiliation();
        for row_index in 0..Self::FACTION_ROWS {
            let row = row_index as usize;
            let shown = self.first_shown_faction.get() + row_index < self.faction_count.get();
            controls.names[row].set_shown(shown);
            controls.frames[row].set_shown(shown);
            controls.unfriendly_bars[row].set_shown(shown);
            controls.friendly_bars[row].set_shown(shown);
            if !shown {
                continue;
            }

            let faction = element(&self.factions, self.first_shown_faction.get() + row_index);
            controls.names[row].replace_text_ids(Reputation::get_name(faction.faction));
            let mut color = NeuroNet::get_reputation_color(faction.reputation);
            if affiliation == faction.faction {
                color = InterfaceColors::blink_color(color);
            }
            controls.names[row].set_custom_color(color, true);

            let tool_tip_id = match NeuroNet::get_reputation_level(faction.reputation) {
                ReputationLevel::Ally => Self::IDS_FRIENDLY,
                ReputationLevel::Hostile => Self::IDS_HOSTILE,
                _ => Self::IDS_NEUTRAL,
            };
            controls.frames[row].set_tool_tip(tool_tip_id);
        }

        share_button_sides(&controls.frames);
        window_control_draw(self);

        for row_index in 0..Self::FACTION_ROWS {
            if self.first_shown_faction.get() + row_index >= self.faction_count.get() {
                break;
            }
            let faction = element(&self.factions, self.first_shown_faction.get() + row_index);
            if faction.reputation < 0.0 {
                let bar = &controls.unfriendly_bars[row_index as usize];
                let half_width = bar.base.size.get().x;
                let edge = half_width - (half_width + half_width) * -faction.reputation;
                Self::dim_bar(bar, edge, -half_width);
            } else {
                let bar = &controls.friendly_bars[row_index as usize];
                let half_width = bar.base.size.get().x;
                let edge = half_width - (half_width + half_width) * faction.reputation;
                Self::dim_bar(bar, -edge, half_width);
            }
        }

        self.statistics_request_timer
            .set(self.statistics_request_timer.get() + FrameTiming::get_delta() as f32);
        if self.statistics_request_timer.get() > 1.0 {
            self.statistics_request_timer
                .set(self.statistics_request_timer.get() - 1.0);
            ClientMain::server().request_player_stats(Player::client_id());
        }
    }
}

impl WindowControl for NeuroNetPlayerInfo {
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
        match message {
            ControlNotification::ScrollChanged => {
                if same_object(sender, Some(&self.controls().scroll_bar)) {
                    self.first_shown_faction.set(value);
                    return true;
                }
            }

            ControlNotification::Clicked => {
                let controls = self.controls();
                if same_object(sender, Some(&controls.close_button)) {
                    NeuroNet::close_window();
                    return true;
                }
                if same_object(sender, Some(&controls.close_infocard_button)) {
                    controls.infocard.window3_d_base().visible.set(false);
                    controls.close_infocard_button.hide();
                    controls.close_infocard_text.hide();
                    for line_index in 0..Self::STATISTIC_LINES {
                        if Self::is_statistic_shown(line_index) {
                            controls.statistic_values[line_index as usize].show();
                            controls.statistic_headings[line_index as usize].show();
                        }
                    }
                    controls.title.replace_text_ids(Self::IDS_STATISTICS_TITLE);
                    return true;
                }
                for row_index in 0..Self::FACTION_ROWS {
                    if same_object(sender, Some(&controls.frames[row_index as usize])) {
                        self.show_infocard(self.first_shown_faction.get() + row_index);
                        return true;
                    }
                }
            }
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for NeuroNetPlayerInfo {}

#[derive(Default)]
pub struct NeuroNetPlayerInfoPlayerInfoFaction {
    pub this: Weak<Self>,
    pub faction: ReputationGroupId,
    pub reputation: f32,
}

impl NeuroNetPlayerInfoPlayerInfoFaction {
    pub fn new(faction: ReputationGroupId, reputation: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            faction,
            reputation,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetPlayerInfoControlSet {
    pub this: Weak<Self>,
    pub close_button: Rc<dyn ButtonControl>,
    pub title: Rc<dyn TextControl>,
    pub frames: Vec<Rc<dyn WireButtonControl>>,
    pub names: Vec<Rc<dyn TextControl>>,
    pub unfriendly_bars: Vec<Rc<StaticControl>>,
    pub friendly_bars: Vec<Rc<StaticControl>>,
    pub scroll_bar: Rc<dyn UIScroll>,
    pub statistic_values: Vec<Rc<dyn TextControl>>,
    pub statistic_headings: Vec<Rc<dyn TextControl>>,
    pub infocard: Rc<dyn RichTextWindow>,
    pub close_infocard_button: Rc<dyn WireButtonControl>,
    pub close_infocard_text: Rc<dyn TextControl>,
}

impl NeuroNetPlayerInfoControlSet {
    pub fn new(window: &Rc<NeuroNetPlayerInfo>) -> Rc<Self> {
        let mut frames = Vec::new();
        let mut names = Vec::new();
        let mut unfriendly_bars = Vec::new();
        let mut friendly_bars = Vec::new();
        let close_button = window.create_button_control(
            Some("PlayerInfoCloseButton"),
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
        window.create_text(
            Some("PlayerInfoMainTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vec3::new(-0.418, 0.257, 0.0),
                hardpoint: None,
                width: 0.839,
                height: 0.03,
                ids: NeuroNetPlayerInfo::IDS_PLAYER_INFO_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        window.create_text(
            Some("PlayerInfoTitle"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vec3::new(-0.405, 0.21, 0.0),
                hardpoint: None,
                width: 0.35,
                height: 0.03,
                ids: NeuroNetPlayerInfo::IDS_FACTIONS_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let title = window.create_text(
            Some("PlayerStatsTitle"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vec3::new(0.009, 0.21, 0.0),
                hardpoint: None,
                width: 0.355,
                height: 0.03,
                ids: NeuroNetPlayerInfo::IDS_STATISTICS_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let infocard = window.create_rich_text(
            Some("FactionInfoCard"),
            0.384,
            0.34,
            Vec3::new(0.01, 0.172, 0.0),
            true,
        );
        infocard.window3_d_base().visible.set(false);
        let close_infocard_button = window.create_button(
            Some("NavMapCloseInfocardButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vec3::new(0.2, -0.21, 0.0),
                size: Vec3::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetPlayerInfo::IDS_CLOSE_INFOCARD_TOOL_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let close_infocard_text = window.create_text(
            Some("NavMapCloseInfocardText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vec3::new(0.07, -0.19, 0.0),
                hardpoint: None,
                width: 0.262,
                height: 0.03,
                ids: ResourceStrings::IDS_CLOSE_BUTTON,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        close_infocard_button.hide();
        close_infocard_text.hide();
        let mut bar_color = InterfaceColors::light_blue_alpha();
        bar_color.a /= 3;
        for row_index in 0..NeuroNetPlayerInfo::FACTION_ROWS {
            let row_offset = -0.01 - row_index as f32 * 0.068;
            let name = format!("PlayerInfoFactionFrame{row_index}");
            frames.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_item_select"),
                    position: Vec3::new(-0.231, 0.149 + row_offset, 0.0),
                    size: Vec3::new(0.173, 0.034, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let name = format!("PlayerInfoFactionName{row_index}");
            names.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vec3::new(-0.22500001, 0.16 + row_offset, 0.0),
                    hardpoint: None,
                    width: 0.358,
                    height: 0.04,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ));
            let bar_y = 0.134 + row_offset;
            let name = format!("PlayerInfoUnfriendlyBar{row_index}");
            let unfriendly_bar = window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\PSTAT_grandienthate.3db"),
                    position: Vec3::new(-0.292, bar_y, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.061, 0.014, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: true,
                    no_wire_render: false,
                    no_coloring: false,
                    render_to_window: false,
                    force_radius: 0,
                },
            );
            unfriendly_bar.set_colors(bar_color, bar_color);
            unfriendly_bars.push(unfriendly_bar);
            let name = format!("PlayerInfofriendlyBar{row_index}");
            let friendly_bar = window.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\PSTAT_grandientlove.3db"),
                    position: Vec3::new(-0.17040001, bar_y, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.061, 0.014, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: true,
                    no_wire_render: false,
                    no_coloring: false,
                    render_to_window: false,
                    force_radius: 0,
                },
            );
            friendly_bar.set_colors(bar_color, bar_color);
            friendly_bars.push(friendly_bar);
        }
        let scroll_bar = window.create_scroll(
            Some("PlayerInfoScroll"),
            Vec3::new(-0.045, 0.176, 0.0),
            0.019,
            0.412,
            ScrollRange {
                first: 0,
                last: 5,
                page: 6,
            },
            false,
        );
        let mut line = 0;
        let mut used_height = 0.0;
        let mut statistic_headings = Vec::new();
        let mut statistic_values = Vec::new();
        for heading_ids in NeuroNetPlayerInfo::STATISTIC_HEADING_IDS {
            if heading_ids == NeuroNetPlayerInfo::HEADING_GAP {
                used_height += 0.015;
                continue;
            }

            let top = 0.19 - used_height - 0.03;
            let name = format!("PlayerInfoHeading{line}");
            let heading = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vec3::new(0.19, top, 0.0),
                    hardpoint: None,
                    width: 0.358,
                    height: 0.04,
                    ids: heading_ids,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            );
            let name = format!("PlayerInfoStat{line}");
            let value = window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vec3::new(0.38, top, 0.0),
                    hardpoint: None,
                    width: 0.188,
                    height: 0.04,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                false,
            );
            if SessionSettings::current().rank_source == RankSource::Worth
                && (line == NeuroNetPlayerInfo::STATISTIC_WORTH
                    || line == NeuroNetPlayerInfo::STATISTIC_MONEY_TO_NEXT_RANK)
            {
                heading.hide();
                value.hide();
            } else {
                used_height += 0.03;
            }
            statistic_headings.push(heading);
            statistic_values.push(value);
            line += 1;
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            close_button,
            title,
            frames,
            names,
            unfriendly_bars,
            friendly_bars,
            scroll_bar,
            statistic_values,
            statistic_headings,
            infocard,
            close_infocard_button,
            close_infocard_text,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
