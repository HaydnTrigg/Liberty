use crate::bases::BaseSupport;
use crate::bases::CharacterObject;
use crate::bases::CharacterVendor;
use crate::bases::LocationController;
use crate::bases::NavBarEntry;
use crate::bases::ScriptBinding;
use crate::bases::ScriptSequenceController;
use crate::bases::SequenceDoneCallback;
use crate::bases::ShipObject;
use crate::bases::SupportObject;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ScreenFade;
use crate::flight::NameValue;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonMoverState;
use crate::interface::ButtonScalerState;
use crate::interface::ControlNotification;
use crate::interface::IButtonMover;
use crate::interface::IButtonScaler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextButtonControl;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::ToggleButtonControl;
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
use crate::interface::window3_d_setup;
use crate::screens::DealerKind;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetDealer;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetRepair;
use crate::screens::NeuroNetShipTrader;
use crate::screens::Player;
use crate::screens::Rollover;
use crate::screens::ToolTip;
use glam::{Affine3, Mat3, Vec3};
use indexmap::IndexMap;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseData;
use liberty_game::common::GoodId;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::RoomId;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::StringId;
use liberty_game::common::VisitState;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NAV_BAR_REPAIR_PANEL: Rc<NavBarVendorPanel> = NavBar::initial_repair_panel();
    static NAV_BAR_SHIP_DEALER_PANEL: Rc<NavBarVendorPanel> = NavBar::initial_ship_dealer_panel();
    static NAV_BAR_NEWS_PANEL: Rc<NavBarVendorPanel> = NavBar::initial_news_panel();
    static NAV_BAR_HOTSPOT_NAMES: RefCell<Vec<Rc<NameValue<StringId>>>> = RefCell::new(NavBar::initial_hotspot_names());
}

pub struct NavBar {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub virtual_room: RefCell<String>,
    pub entries: RefCell<Vec<Rc<NavBarEntry>>>,
    pub button_models: RefCell<IndexMap<String, String>>,
    pub default_button_model: String,
    pub free_room_controls: RefCell<VecDeque<String>>,
    pub free_button_controls: RefCell<VecDeque<String>>,
    pub chosen: RefCell<Option<Rc<NavBarEntry>>>,
    pub fading_out: Cell<bool>,
    pub fade_elapsed: Cell<f32>,
    pub fading_in: Cell<bool>,
    pub desk_pending: Cell<bool>,
    pub desk_room: Cell<RoomId>,
    pub script_playing: Cell<bool>,
    pub button_wait_time: Cell<f32>,
    pub repair_pending: Cell<bool>,
    pub return_to_front_desk: Cell<bool>,
    pub maneuver_frame: RefCell<Option<Rc<StaticControl>>>,
    pub maneuver_tab: RefCell<Option<Rc<StaticControl>>>,
    pub dealer_character: RefCell<Option<Rc<CharacterObject>>>,
    pub dealer_click_pending: Cell<bool>,
    pub panel_background: RefCell<Option<Rc<StaticControl>>>,
    pub panel_entry: RefCell<Option<Rc<NavBarEntry>>>,
    pub waiting_panel: RefCell<Option<Rc<NavBarEntry>>>,
    pub waiting_lower: RefCell<Option<Rc<NavBarEntry>>>,
    pub button_mover_state: Rc<ButtonMoverState>,
    pub button_scaler_state: Rc<ButtonScalerState>,
}

impl NavBar {
    const TAB_MODELS: [&str; 3] = [
        "Interface\\Baseside\\CITY_maneuvertab1.cmp",
        "Interface\\Baseside\\CITY_maneuvertab2.cmp",
        "Interface\\Baseside\\CITY_maneuvertab3.cmp",
    ];
    const TAB_OFFSETS: [&[f32]; 3] = [&[0.0], &[-0.018, 0.018], &[-0.037, 0.0, 0.037]];
    const BUTTON_OFFSETS: [&[f32]; 5] = [
        &[0.0],
        &[0.0325, -0.0325],
        &[0.065, 0.0, -0.065],
        &[0.0975, 0.0325, -0.0325, -0.0975],
        &[0.13, 0.065, 0.0, -0.065, -0.13],
    ];
    const FRAME_MODELS: [&str; 5] = [
        "Interface\\HUD\\HUD_maneuverbox2.cmp",
        "Interface\\HUD\\HUD_maneuverbox3.cmp",
        "Interface\\HUD\\HUD_maneuverbox4.cmp",
        "Interface\\HUD\\HUD_maneuverbox5.cmp",
        "Interface\\HUD\\HUD_maneuverbox6.cmp",
    ];
    pub const ANIMATION_TIME: f32 = 0.3;
    pub const TAB_WAIT_TIME: f32 = 0.25;
    fn initial_hotspot_names() -> Vec<Rc<NameValue<StringId>>> {
        [
            ("IDS_HOTSPOT_EXIT", StringId(0x1965)),
            ("IDS_HOTSPOT_BAR", StringId(0x196A)),
            ("IDS_HOTSPOT_COMMODITYTRADER", StringId(0x1969)),
            (
                "IDS_HOTSPOT_EQUIPMENTDEALER",
                Self::IDS_HOTSPOT_EQUIPMENT_DEALER,
            ),
            ("IDS_HOTSPOT_SHIPDEALER", Self::IDS_HOTSPOT_SHIP_DEALER),
            ("IDS_HOTSPOT_PLANETSCAPE", StringId(0x1976)),
            ("IDS_HOTSPOT_DECK", StringId(0x1977)),
            ("IDS_HOTSPOT_LAUNCH", StringId(0x196C)),
            ("IDS_NN_REPAIR_YOUR_SHIP", StringId(0x475)),
            ("IDS_HOTSPOT_NEWSVENDOR", StringId(0x1966)),
            ("IDS_HOTSPOT_MISSIONVENDOR", StringId(0x1967)),
            (
                "IDS_COMMODITYTRADER_NAME",
                NeuroNetDealer::IDS_COMMODITY_TRADER,
            ),
            ("IDS_DEALER_FRONT_DESK", StringId(0x196E)),
            (
                "IDS_EQUIPMENTDEALER_NAME",
                NeuroNetDealer::IDS_EQUIPMENT_DEALER,
            ),
            ("IDS_SHIPDEALER_NAME", NeuroNetShipTrader::IDS_SHIP_DEALER),
            ("IDS_EQUIPMENT_ROOM_RIGHT", StringId(0x40E)),
            ("IDS_HOTSPOT_COMMODITYTRADER_ROOM", StringId(0x527)),
            ("IDS_HOTSPOT_EQUIPMENTDEALER_ROOM", StringId(0x528)),
            ("IDS_HOTSPOT_SHIPDEALER_ROOM", StringId(0x529)),
        ]
        .into_iter()
        .map(|(name, value)| {
            Rc::new_cyclic(|this| NameValue {
                this: this.clone(),
                name: Some(name.to_string()),
                value,
            })
        })
        .collect()
    }
    fn initial_repair_panel() -> Rc<NavBarVendorPanel> {
        NavBarVendorPanel::new(
            Vec3::new(0.0, -0.35, 0.0),
            0.08,
            "Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp",
            Vec3::new(0.0, 0.0, -1.1),
        )
    }
    fn repair_panel() -> Rc<NavBarVendorPanel> {
        NAV_BAR_REPAIR_PANEL.with(Clone::clone)
    }
    fn initial_ship_dealer_panel() -> Rc<NavBarVendorPanel> {
        NavBarVendorPanel::new(
            Vec3::new(0.0, -0.35, 0.0),
            0.05,
            "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp",
            Vec3::new(0.0, -0.086, -1.288),
        )
    }
    fn ship_dealer_panel() -> Rc<NavBarVendorPanel> {
        NAV_BAR_SHIP_DEALER_PANEL.with(Clone::clone)
    }
    fn initial_news_panel() -> Rc<NavBarVendorPanel> {
        NavBarVendorPanel::new(
            Vec3::new(0.0, -0.4, 0.0),
            0.08,
            "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp",
            Vec3::new(0.0, -0.1, -1.498),
        )
    }
    fn news_panel() -> Rc<NavBarVendorPanel> {
        NAV_BAR_NEWS_PANEL.with(Clone::clone)
    }
    pub fn with_hotspot_names<R>(f: impl FnOnce(&RefCell<Vec<Rc<NameValue<StringId>>>>) -> R) -> R {
        NAV_BAR_HOTSPOT_NAMES.with(f)
    }
    pub const IDS_HOTSPOT_EQUIPMENT_DEALER: StringId = StringId(6504);
    pub const IDS_HOTSPOT_SHIP_DEALER: StringId = StringId(6507);
    pub const IDS_MUST_HAVE_ENGINE: StringId = StringId(1181);
    pub const IDS_MUST_HAVE_POWER_PLANT: StringId = StringId(1182);
    pub const IDS_MUST_HAVE_SCANNER: StringId = StringId(1183);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let base = WindowControlBase::new();
            Self {
                this: this.clone(),
                base,
                virtual_room: RefCell::new(String::new()),
                entries: RefCell::new(Vec::new()),
                button_models: RefCell::new(IndexMap::new()),
                default_button_model: "interface\\baseside\\unknown.3db".to_string(),
                free_room_controls: RefCell::new(VecDeque::new()),
                free_button_controls: RefCell::new(VecDeque::new()),
                chosen: RefCell::new(None),
                fading_out: Cell::new(false),
                fade_elapsed: Cell::new(0.0),
                fading_in: Cell::new(false),
                desk_pending: Cell::new(false),
                desk_room: Cell::new(RoomId::default()),
                script_playing: Cell::new(false),
                button_wait_time: Cell::new(0.0),
                repair_pending: Cell::new(false),
                return_to_front_desk: Cell::new(false),
                maneuver_frame: RefCell::new(None),
                maneuver_tab: RefCell::new(None),
                dealer_character: RefCell::new(None),
                dealer_click_pending: Cell::new(false),
                panel_background: RefCell::new(None),
                panel_entry: RefCell::new(None),
                waiting_panel: RefCell::new(None),
                waiting_lower: RefCell::new(None),
                button_mover_state: ButtonMoverState::new(),
                button_scaler_state: ButtonScalerState::new(),
            }
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn chosen(&self) -> Rc<NavBarEntry> {
        self.chosen.borrow().clone().expect("No entry is chosen.")
    }
    fn entry_list(&self) -> Vec<Rc<NavBarEntry>> {
        self.entries.borrow().clone()
    }
    fn is_mover_active(&self) -> bool {
        IButtonMover::is_active(self)
    }
    fn is_scaler_active(&self) -> bool {
        IButtonScaler::is_active(self)
    }
    fn has_virtual_room(&self) -> bool {
        !self.virtual_room.borrow().is_empty()
    }
    fn is_virtual_room(&self, name: &str) -> bool {
        eq_ignore_case(&self.virtual_room.borrow(), name)
    }
    fn set_active(entry: &Rc<NavBarEntry>, active: bool) {
        entry.button.window3_d_base().active.set(active);
    }
    fn button_offset(entry: &Rc<NavBarEntry>) -> Vec3 {
        entry.button.window_control_base().offset.get()
    }
    fn is_button_selected(button: &Rc<dyn WindowControl>) -> bool {
        let button: Rc<dyn Any> = button.clone();
        if let Some(button) = button.downcast_ref::<ButtonControlBase>() {
            return button.selected.get();
        }
        if let Some(button) = button.downcast_ref::<ToggleButtonControl>() {
            return button.button_control_base().selected.get();
        }
        button
            .downcast_ref::<RichTextButtonControl>()
            .expect("The window is not a button.")
            .button_control_base()
            .selected
            .get()
    }
    fn camera_done_callback(&self) -> Option<SequenceDoneCallback> {
        let nav_bar = self.rc();
        Some(Rc::new(move |aborted| {
            NavBar::camera_done(&nav_bar, aborted)
        }))
    }
    fn find_window() -> Option<Rc<NavBar>> {
        WindowManager::find(Some("NavBar")).map(|window| {
            (window as Rc<dyn Any>)
                .downcast::<NavBar>()
                .expect("The window is not a navigation bar.")
        })
    }
    pub fn destroy_background(&self) {
        let background = self.panel_background.borrow().clone();
        if let Some(background) = background {
            WindowManager::destroy(Some(&background.window3_d_rc()));
            *self.panel_background.borrow_mut() = None;
        }
    }
    pub fn usable(&self) -> bool {
        Mouse::is_enabled()
            && !self.fading_out.get()
            && !self.fading_in.get()
            && !WindowManager::neuro_net_dialog_open()
    }
    pub fn tab_count(&self) -> i32 {
        self.entries
            .borrow()
            .iter()
            .filter(|entry| !entry.is_room.get() && !entry.disabled.get())
            .count() as i32
    }
    pub fn first_entry(&self) -> Option<Rc<NavBarEntry>> {
        self.entry_list().into_iter().find(|entry| {
            entry
                .target
                .borrow()
                .as_ref()
                .is_some_and(|target| target.state_read.get() == 1)
        })
    }
    pub fn choose(&self, entry: Rc<NavBarEntry>) {
        let moves = entry
            .target
            .borrow()
            .as_ref()
            .is_some_and(|target| target.state_read.get() != 0);
        if moves {
            if self.chosen.borrow().is_none() {
                *self.chosen.borrow_mut() = Some(entry.clone());
            }
            let chosen = self.chosen.borrow().clone();
            self.move_to_entry(chosen.as_ref(), entry);
        } else {
            self.open_entry(&entry);
        }
    }
    pub fn maneuver_frame(&self) -> Rc<StaticControl> {
        self.maneuver_frame
            .borrow()
            .clone()
            .expect("The navigation bar is not set up.")
    }
    pub fn set_maneuver_frame(&self, value: Rc<StaticControl>) {
        *self.maneuver_frame.borrow_mut() = Some(value);
    }
    pub fn maneuver_tab(&self) -> Rc<StaticControl> {
        self.maneuver_tab
            .borrow()
            .clone()
            .expect("The navigation bar is not set up.")
    }
    pub fn set_maneuver_tab(&self, value: Rc<StaticControl>) {
        *self.maneuver_tab.borrow_mut() = Some(value);
    }
    pub fn place_player(name: Option<&str>) {
        let controller = LocationController::instance();
        let setpoints = controller
            .require_room(controller.current_room.get())
            .room_data
            .setpoints
            .clone();
        for setpoint_index in 0..setpoints.count() {
            let setpoint = setpoints.get(setpoint_index);
            let same = match (setpoint.name.borrow().as_deref(), name) {
                (Some(setpoint_name), Some(name)) => eq_ignore_case(setpoint_name, name),
                (None, None) => true,
                _ => false,
            };
            if !same {
                continue;
            }

            if let Some(player) = controller.required_current_room().find_player_character() {
                let deformable = player.model.deformable.borrow().clone();
                if let Some(deformable) = deformable {
                    deformable.set_position(setpoint.csys.position.get());
                    deformable.set_orientation(setpoint.csys.orientation.get());
                }
                player.set_floor_height(setpoint.csys.position.get().y);
            }
            break;
        }
    }
    pub fn open() {
        let window = WindowManager::find(Some("NavBar")).or_else(|| {
            WindowManager::create_window(
                Some("NavBar".to_string()),
                Some("NavBar".to_string()),
                None,
                None,
            )
        });
        if let Some(control) = window.and_then(|window| window.as_control()) {
            (control as Rc<dyn Any>)
                .downcast::<NavBar>()
                .expect("The window is not a navigation bar.")
                .open_in_room();
        }
    }
    pub fn close() {
        if let Some(nav_bar) = Self::find_window() {
            nav_bar.destroy_background();
            Self::delete_room_controls();
            nav_bar.on_close();
            nav_bar.delete();
        }
    }
    pub fn show_inventory_item(item: i32) {
        if let Some(nav_bar) = Self::find_open() {
            IButtonMover::finish(&*nav_bar);
            nav_bar.swap_dealer_entries(true);
            nav_bar.return_to_front_desk.set(true);
            NeuroNetInventoryBase::open_ship_dealer(item as u32);
        }
    }
    pub fn select_entry_of_behavior(behavior: HotspotBehavior) {
        let Some(nav_bar) = Self::find_open() else {
            return;
        };
        if nav_bar.repair_pending.get() {
            return;
        }
        if nav_bar.is_mover_active() {
            IButtonMover::finish(&*nav_bar);
        }
        if let Some(entry) = nav_bar
            .entry_list()
            .into_iter()
            .find(|entry| entry.behavior.get() == behavior)
        {
            nav_bar.choose(entry);
        }
    }
    pub fn click_entry(found: impl Fn(&NavBarEntry) -> bool) -> bool {
        let Some(nav_bar) = Self::find_open() else {
            return false;
        };
        let Some(entry) = nav_bar.entry_list().into_iter().find(|entry| found(entry)) else {
            return false;
        };
        nav_bar.handle_message(ControlNotification::Clicked, Some(&entry.button), 0)
    }
    pub fn resume_pending_entry(notify_vendors: bool) {
        let Some(nav_bar) = Self::find_open() else {
            return;
        };
        if notify_vendors {
            nav_bar.close_vendors();
        }
        nav_bar.reopen_panel();
    }
    pub fn is_vendor_open() -> bool {
        if Self::find_open().is_none() {
            return false;
        }
        ["NN_Repair", "NN_ShipTrader", "NN_News", "NN_MissionVendor"]
            .into_iter()
            .any(|name| WindowManager::find(Some(name)).is_some())
    }
    pub fn is_animating() -> bool {
        Self::find_window()
            .is_some_and(|nav_bar| nav_bar.is_mover_active() || nav_bar.is_scaler_active())
    }
    pub fn set_repair_disabled(disable: bool) {
        if let Some(nav_bar) = Self::find_open() {
            nav_bar.update_repair_entry(disable);
        }
    }
    pub fn open_dealer_for(character: Option<&Rc<CharacterObject>>, kind: CharacterVendor) -> bool {
        Self::find_open().is_some_and(|nav_bar| nav_bar.open_dealer_entry(character, kind))
    }
    pub fn restore_entries() {
        if let Some(nav_bar) = Self::find_open() {
            nav_bar.swap_dealer_entries(false);
        }
    }
    pub fn panel(behavior: HotspotBehavior) -> Option<Rc<NavBarVendorPanel>> {
        match behavior {
            HotspotBehavior::Repair => Some(Self::repair_panel()),
            HotspotBehavior::StartShipDealer => Some(Self::ship_dealer_panel()),
            HotspotBehavior::NewsVendor | HotspotBehavior::MissionVendor => {
                Some(Self::news_panel())
            }
            _ => None,
        }
    }
    pub fn set_base_visited(visit: VisitState) {
        let base = LocationController::instance().base_object.get();
        if base != ObjectId::none() {
            let mut state = VisitState::default();
            Player::get_visited_state(base.value, &mut state);
            Player::set_visited_state(base.value, state | visit, true);
        }
    }
    pub fn close_vendor(name: Option<&str>) {
        if let Some(control) = WindowManager::find(name).and_then(|window| window.as_control()) {
            control.close_vendor_window();
        }
    }
    pub fn is_window_shown(name: Option<&str>) -> bool {
        WindowManager::find(name).is_some_and(|window| {
            window.window3_d_base().visible.get()
                && window.window3_d_base().base.parent.borrow().is_some()
        })
    }
    pub fn delete_room_controls() {
        for control_number in 1..10 {
            for name in [
                format!("RoomControl{control_number}"),
                format!("ButtonControl{control_number}"),
            ] {
                if let Some(control) =
                    WindowManager::find(Some(&name)).and_then(|window| window.as_control())
                {
                    control.delete();
                }
            }
        }
    }
    pub fn say_missing(line: Option<&str>, tool_tip_id: StringId) {
        Messaging::say(NicknameId::create(line));
        Rollover::show_ids(tool_tip_id, 8.0);
    }
    pub fn can_launch() -> bool {
        let mut engine = false;
        let mut power = false;
        let mut scanner = false;
        let items = Player::equipment().equip.borrow().clone();
        for item in items {
            if !item.is_equipped() {
                continue;
            }
            let Some(equipment) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            match equipment.get_class_type() {
                ArchetypeClassType::Engine => engine = true,
                ArchetypeClassType::Power => power = true,
                ArchetypeClassType::Scanner => scanner = true,
                _ => {}
            }
        }
        if !engine {
            Self::say_missing(
                Some("must_have_mounted_engine_to_launch"),
                Self::IDS_MUST_HAVE_ENGINE,
            );
            return false;
        }
        if !power {
            Self::say_missing(
                Some("must_have_mounted_power_plant_to_launch"),
                Self::IDS_MUST_HAVE_POWER_PLANT,
            );
            return false;
        }
        if !scanner {
            Self::say_missing(
                Some("must_have_mounted_scanner_to_launch"),
                Self::IDS_MUST_HAVE_SCANNER,
            );
            return false;
        }
        true
    }
    pub fn room_named(room: Option<&str>) -> RoomId {
        BaseData::make_location_id(
            LocationController::instance()
                .required_current_base_data()
                .get_base_id(),
            room,
        )
    }
    pub fn camera_done(nav_bar: &Rc<NavBar>, _aborted: bool) {
        nav_bar.script_playing.set(false);
        Mouse::set_is_enabled(true);
        let chosen = nav_bar.chosen.borrow().clone();
        if let Some(chosen) = chosen {
            nav_bar.open_entry(&chosen);
        }
    }
    pub fn find_open() -> Option<Rc<NavBar>> {
        WindowManager::find(Some("NavBar"))
            .and_then(|window| window.as_control())
            .map(|control| {
                (control as Rc<dyn Any>)
                    .downcast::<NavBar>()
                    .expect("The window is not a navigation bar.")
            })
    }
    pub fn open_in_room(&self) {
        self.return_to_front_desk.set(false);
        let controller = LocationController::instance();
        if controller.get_current_room().is_none() || controller.get_current_base_data().is_none() {
            return;
        }
        self.build_entries();
        let first = self.first_entry();
        *self.chosen.borrow_mut() = first;
        self.mark_entries();
    }
    pub fn mark_entries(&self) {
        let room = LocationController::instance().current_room.get();
        for entry in self.entry_list() {
            if entry.is_room.get() {
                let selected = if !self.has_virtual_room() {
                    entry.location.get() == room
                } else {
                    entry.required_target().room_switch.borrow().as_deref()
                        == Some(self.virtual_room.borrow().as_str())
                };
                entry.button.set_selected(selected);
            } else if entry.behavior.get() == HotspotBehavior::FrontDesk {
                entry.disabled.set(true);
                Self::set_active(&entry, false);
            } else if entry.behavior.get() == HotspotBehavior::Repair {
                let repair = NeuroNetRepair::is_needed();
                Self::set_active(&entry, repair);
                entry.disabled.set(!repair);
            } else {
                Self::set_active(&entry, true);
            }
        }
        self.place_buttons();
        self.layout_tab(true);
    }
    pub fn layout_tab(&self, slide: bool) {
        let entries = self.entry_list();
        let mut selected: Option<Rc<NavBarEntry>> = None;
        let mut shift = 0.0f32;
        let mut first = true;
        let mut last: Option<Rc<NavBarEntry>> = None;
        for entry in &entries {
            if !entry.is_room.get() {
                continue;
            }
            shift = 0.0;
            if Self::is_button_selected(&entry.button) {
                selected = Some(entry.clone());
                if first {
                    shift = -0.01;
                    break;
                }
            }
            last = Some(entry.clone());
            first = false;
        }
        let Some(selected) = selected else {
            return;
        };
        if last.is_some_and(|last| Rc::ptr_eq(&last, &selected)) {
            shift = 0.01;
        }

        let mut position = Self::button_offset(&selected);
        let mut count = self.tab_count();
        if count <= 0 || count >= 4 {
            return;
        }
        count -= 1;
        if count > 0 {
            position.x += shift;
        }
        let maneuver_tab = self.maneuver_tab();
        maneuver_tab.set_model(Self::TAB_MODELS[count as usize].to_string(), None);
        maneuver_tab.set_model_offset(Vec3::new(position.x, 0.295, -1.0));

        let offset = Self::TAB_OFFSETS[count as usize];
        let mut offset_index = 0;
        IButtonMover::begin(self, Self::ANIMATION_TIME);
        self.button_wait_time.set(Self::TAB_WAIT_TIME);
        let mut front_desk: Option<Rc<NavBarEntry>> = None;
        let mut dealer: Option<Rc<NavBarEntry>> = None;
        for entry in &entries {
            if entry.is_room.get() {
                continue;
            }
            if !entry.disabled.get() {
                let destination = Vec3::new(
                    offset[offset_index] + position.x,
                    position.y - 0.065,
                    position.z,
                );
                offset_index += 1;
                if slide {
                    entry.button.set_model_offset(position);
                    IButtonMover::add(self, &entry.button, position, destination);
                } else {
                    entry.button.set_model_offset(destination);
                }
                entry.offset.set(destination);
            }
            if entry.behavior.get() == HotspotBehavior::FrontDesk {
                front_desk = Some(entry.clone());
            }
            if matches!(
                entry.behavior.get(),
                HotspotBehavior::StartDealer
                    | HotspotBehavior::StartShipDealer
                    | HotspotBehavior::StartEquipDealer
            ) {
                dealer = Some(entry.clone());
            }
        }
        if slide && let (Some(front_desk), Some(dealer)) = (front_desk, dealer) {
            front_desk.button.set_model_offset(dealer.offset.get());
        }
    }
    pub fn place_buttons(&self) {
        let entries = self.entry_list();
        let mut count = entries.iter().filter(|entry| entry.is_room.get()).count() as i32;
        if count > 5 {
            count = 5;
        }
        count -= 1;
        if count < 0 {
            return;
        }
        let offset = Self::BUTTON_OFFSETS[count as usize];
        let mut offset_index = 0;
        for entry in &entries {
            if entry.is_room.get() {
                if offset_index >= offset.len() {
                    continue;
                }
                let position = Vec3::new(offset[offset_index], 0.007, 0.0);
                offset_index += 1;
                entry.button.set_model_offset(position);
            }
        }
        self.maneuver_frame()
            .set_model(Self::FRAME_MODELS[count as usize].to_string(), None);
    }
    pub fn update_repair_entry(&self, disable: bool) {
        for entry in self.entry_list() {
            if !entry.is_room.get() && entry.behavior.get() == HotspotBehavior::Repair {
                let repair = NeuroNetRepair::is_needed();
                let disabled = !repair || disable;
                Self::set_active(&entry, !disabled);
                let was_disabled = entry.disabled.get();
                entry.disabled.set(disabled);
                if was_disabled != entry.disabled.get() {
                    self.layout_tab(false);
                }
                break;
            }
        }
    }
    pub fn close_vendors(&self) {
        Self::close_vendor(Some("NN_Repair"));
        Self::close_vendor(Some("NN_ShipTrader"));
        Self::close_vendor(Some("NN_News"));
        Self::close_vendor(Some("NN_MissionVendor"));
    }
    pub fn keep_model(&self, entry_name: &str, model: String) {
        self.button_models
            .borrow_mut()
            .insert(entry_name.to_string(), model);
    }
    pub fn build_entries(&self) {
        self.entries.borrow_mut().clear();
        for control_number in 1..10 {
            self.free_room_controls
                .borrow_mut()
                .push_back(format!("RoomControl{control_number}"));
            self.free_button_controls
                .borrow_mut()
                .push_back(format!("ButtonControl{control_number}"));
        }

        let room_data = LocationController::instance()
            .required_current_room()
            .room_data();
        for hotspot_index in 0..room_data.hotspots.count() {
            let hotspot = room_data.hotspots.get(hotspot_index);
            let hotspot_room = hotspot.virtual_room.borrow().clone();
            if let Some(hotspot_room) = hotspot_room
                && *self.virtual_room.borrow() != hotspot_room
            {
                if !eq_ignore_case(&hotspot_room, "Deck")
                    && !eq_ignore_case(&hotspot_room, "Planetscape")
                {
                    continue;
                }
                if self.has_virtual_room() {
                    continue;
                }
            }
            if hotspot.behavior.get() == HotspotBehavior::NewsVendor {
                let base = LocationController::instance()
                    .required_current_room()
                    .base_2
                    .get();
                if LocationController::instance()
                    .require_base_state(base)
                    .news
                    .count()
                    == 0
                {
                    continue;
                }
            }

            let name = hotspot.name.borrow().clone();
            let room_switch = hotspot.room_switch.borrow().clone();
            let set_virtual_room = hotspot.set_virtual_room.borrow().clone();
            let entry = match (&room_switch, set_virtual_room) {
                (Some(room), Some(set_virtual_room)) => self.add_entry(
                    HotspotBehavior::None,
                    Self::room_named(Some(room)),
                    true,
                    Some(set_virtual_room),
                    name,
                ),
                (Some(room), None) => self.add_entry(
                    HotspotBehavior::None,
                    Self::room_named(Some(room)),
                    true,
                    Some(room.clone()),
                    name,
                ),
                (None, _) => self.add_entry(
                    hotspot.behavior.get(),
                    RoomId::none(),
                    false,
                    name.clone(),
                    name,
                ),
            };
            if let Some(entry) = entry {
                *entry.target.borrow_mut() = Some(hotspot);
                if room_switch.is_some_and(|room| *self.virtual_room.borrow() == room) {
                    *self.chosen.borrow_mut() = Some(entry);
                }
            }
        }

        let launches = matches!(
            room_data.nickname.borrow().as_deref(),
            Some("Cityscape" | "Deck" | "Planetscape")
        ) && matches!(
            self.virtual_room.borrow().as_str(),
            "" | "Deck" | "Planetscape"
        );
        if launches && Player::ship_archetype() != ArchetypeId::none() {
            self.add_entry(
                HotspotBehavior::Launch,
                RoomId::none(),
                false,
                Some("IDS_HOTSPOT_LAUNCH".to_string()),
                Some("IDS_HOTSPOT_LAUNCH".to_string()),
            );
        }

        for pool in [&self.free_button_controls, &self.free_room_controls] {
            let names = pool.borrow().clone();
            for name in names {
                if let Some(window) = self.find_child(Some(&name)) {
                    window.set_model(self.default_button_model.clone(), None);
                    window.set_tool_tip(StringId::None);
                    window.hide();
                    window.window3_d_base().active.set(false);
                }
            }
            pool.borrow_mut().clear();
        }
    }
    pub fn add_entry(
        &self,
        behavior: HotspotBehavior,
        location: RoomId,
        room_button: bool,
        entry_name: Option<String>,
        hotspot: Option<String>,
    ) -> Option<Rc<NavBarEntry>> {
        let mut location = location;
        let room_button = room_button
            || matches!(
                entry_name.as_deref(),
                Some(
                    "Cityscape"
                        | "Deck"
                        | "Planetscape"
                        | "IDS_HOTSPOT_DECK"
                        | "IDS_HOTSPOT_PLANETSCAPE"
                )
            );

        let pool = if room_button {
            &self.free_button_controls
        } else {
            &self.free_room_controls
        };
        let window = pool.borrow_mut().pop_front()?;

        if behavior == HotspotBehavior::None && location == RoomId::none() {
            location = Self::room_named(entry_name.as_deref());
        }
        let button = self.find_child(Some(&window))?;

        let entry = NavBarEntry::new(button.clone());
        self.entries.borrow_mut().insert(0, entry.clone());
        *entry.hotspot_name.borrow_mut() = hotspot.clone();
        entry.set_name(entry_name);
        entry.behavior.set(behavior);
        entry.location.set(location);
        entry.is_room.set(room_button);

        let mut tool_tip_id = StringId::None;
        if !Self::with_hotspot_names(|names| {
            NameValue::find(&names.borrow(), hotspot.as_deref(), &mut tool_tip_id)
        }) {
            Log::warning(&format!(
                "unknown HotspotName = '{}'",
                hotspot.unwrap_or_default()
            ));
        }
        button.show();
        button.set_tool_tip(tool_tip_id);
        if tool_tip_id == Self::IDS_HOTSPOT_SHIP_DEALER
            && behavior == HotspotBehavior::StartEquipDealer
        {
            button.set_tool_tip(Self::IDS_HOTSPOT_EQUIPMENT_DEALER);
        }
        if !room_button {
            button.set_rotate(true);
        }

        let name = entry.name();
        let kept = self.button_models.borrow().get(&name).cloned();
        if let Some(kept) = kept {
            button.set_model(kept, None);
        } else {
            button.set_model(self.default_button_model.clone(), None);
            let model = button.window_control_base().model_file.borrow().clone();
            self.keep_model(&name, model);
        }
        Some(entry)
    }
    pub fn select_entry(&self, entry: Rc<NavBarEntry>) {
        let room_switch = entry.required_target().room_switch.borrow().clone();
        if room_switch.as_deref() == Some(self.virtual_room.borrow().as_str()) {
            return;
        }

        if entry.target_shown.get() {
            entry.target_shown.set(false);
            *self.virtual_room.borrow_mut() = room_switch.unwrap_or_default();
            *self.chosen.borrow_mut() = None;
            self.build_entries();
            self.mark_entries();
        } else {
            entry.target_shown.set(true);
            *self.chosen.borrow_mut() = Some(entry);
            ScreenFade::fade(1.0, (1.0 / ScreenFade::duration() as f64) as f32);
            self.fading_out.set(true);
            self.fade_elapsed.set(0.0);
            LocationController::instance()
                .required_current_room()
                .stop_camera();
            Mouse::set_is_enabled(false);
            self.close_vendors();
        }
    }
    pub fn place_camera(&self) {
        let entry = self.chosen();
        let room = LocationController::instance().required_current_room();
        let room_switch = entry
            .target
            .borrow()
            .as_ref()
            .and_then(|target| target.room_switch.borrow().clone());
        match room_switch {
            None => room.set_camera(Some("Camera_0")),
            Some(room_switch) if eq_ignore_case(&room_switch, "Trader") => {
                room.set_camera(Some("Camera_Trader_Desk"));
                Self::place_player(Some("Player_Trader"));
            }
            Some(room_switch) if eq_ignore_case(&room_switch, "Equipment") => {
                room.set_camera(Some("Camera_Equip_Desk"));
                Self::place_player(Some("Player_Equip"));
            }
            Some(room_switch) if eq_ignore_case(&room_switch, "ShipDealer") => {
                room.set_camera(Some("Camera_Ship_Desk"));
                Self::place_player(Some("Player_Ship"));
            }
            Some(room_switch)
                if eq_ignore_case(&room_switch, "Planetscape")
                    || eq_ignore_case(&room_switch, "Deck") =>
            {
                room.set_camera(Some("Camera_0"))
            }
            Some(_) => {}
        }
        ScreenFade::fade(0.0, (1.0 / ScreenFade::duration() as f64) as f32);
        self.fading_in.set(true);
        self.fade_elapsed.set(0.0);
    }
    pub fn lower_entry(&self, entry: Rc<NavBarEntry>) {
        if self.is_mover_active() || self.is_scaler_active() {
            *self.waiting_lower.borrow_mut() = Some(entry);
            return;
        }
        NeuroNet::close_window();
        InterfaceSound::play_or_restart(InterfaceSoundId::MotionSwish);

        let Some(panel) = Self::panel(entry.behavior.get()) else {
            return;
        };
        if entry.behavior.get() == HotspotBehavior::Repair {
            self.return_to_front_desk.set(true);
        }
        entry.lowered.set(true);
        entry.offset.set(Self::button_offset(&entry));
        IButtonMover::begin(self, Self::ANIMATION_TIME);
        IButtonMover::add(self, &entry.button, entry.offset.get(), panel.lowered);
    }
    pub fn open_panel(&self, entry: Rc<NavBarEntry>) {
        if self.is_mover_active() || self.is_scaler_active() {
            *self.waiting_panel.borrow_mut() = Some(entry);
            return;
        }
        *self.panel_entry.borrow_mut() = Some(entry.clone());
        InterfaceSound::play_or_restart(InterfaceSoundId::MotionSwish);
        self.show_background(entry.behavior.get(), 1.0);
        let scale = Self::panel_scale(entry.behavior.get());
        self.scale_background(1.0, scale);
    }
    pub fn panel_scale(behavior: HotspotBehavior) -> f32 {
        Self::panel(behavior).map_or(1.0, |panel| panel.scale)
    }
    pub fn show_background(&self, behavior: HotspotBehavior, scale: f32) {
        if let Some(panel) = Self::panel(behavior) {
            self.create_background(scale, Some(&panel.background), panel.background_position);
        }
    }
    pub fn open_entry(&self, entry: &Rc<NavBarEntry>) {
        self.repair_pending.set(false);
        let target = entry.target.borrow().clone();
        if target
            .as_ref()
            .is_some_and(|target| target.behavior.get() == HotspotBehavior::VirtualRoom)
        {
            self.select_entry(entry.clone());
            return;
        }
        if entry.location.get() != RoomId::none()
            && entry.location.get() == LocationController::instance().current_room.get()
        {
            if !self.has_virtual_room() {
                return;
            }
            self.virtual_room.borrow_mut().clear();
            self.select_entry(entry.clone());
            return;
        }
        if entry.is_room.get()
            && entry.location.get() != RoomId::none()
            && let Some(target) = target
        {
            let set_virtual_room = target.set_virtual_room.borrow().clone();
            if let Some(set_virtual_room) = set_virtual_room {
                *self.virtual_room.borrow_mut() = set_virtual_room;
                self.desk_pending.set(true);
                self.desk_room
                    .set(LocationController::instance().current_room.get());
            } else {
                self.virtual_room.borrow_mut().clear();
            }
            LocationController::instance()
                .required_current_room()
                .activate_buttons(entry.location.get());
            self.close_vendors();
            return;
        }

        match entry.behavior.get() {
            HotspotBehavior::Repair => self.open_repair(entry),
            HotspotBehavior::Launch => {
                if !Self::can_launch() || Player::ship_archetype() == ArchetypeId::none() {
                    return;
                }
                if let Some(ship) = ShipObject::get_player() {
                    ship.launch();
                } else {
                    BaseSupport::end_in_spaceflight();
                }
                Self::close();
            }
            HotspotBehavior::StartDealer => {
                Self::set_base_visited(VisitState::Commodities);
                NeuroNetInventoryBase::open_dealer(DealerKind::Commodities, GoodId::none());
            }
            HotspotBehavior::StartShipDealer => {
                if !entry.lowered.get() {
                    self.lower_entry(entry.clone());
                    return;
                }
                Self::close_vendor(Some("NN_ShipTrader"));
                self.open_panel(entry.clone());
            }
            HotspotBehavior::StartEquipDealer => {
                Self::set_base_visited(VisitState::Equipment);
                NeuroNetInventoryBase::open_dealer(DealerKind::Equipment, GoodId::none());
            }
            HotspotBehavior::MissionVendor | HotspotBehavior::NewsVendor => {
                if !entry.lowered.get() {
                    self.close_vendors();
                    self.reopen_panel();
                    self.lower_entry(entry.clone());
                    return;
                }
                Self::close_vendor(Some(
                    if entry.behavior.get() == HotspotBehavior::MissionVendor {
                        "NN_MissionVendor"
                    } else {
                        "NN_News"
                    },
                ));
                self.open_panel(entry.clone());
            }
            HotspotBehavior::FrontDesk | HotspotBehavior::MoveRight | HotspotBehavior::MoveLeft => {
            }
            _ => {
                if Self::is_window_shown(Some("NN_Inventory")) {
                    KeyMap::send_event(UserCommand::InventoryClose, false);
                }
                let room = LocationController::instance().required_current_room();
                if entry.behavior.get() == HotspotBehavior::None {
                    room.activate_buttons(entry.location.get());
                } else {
                    room.activate_buttons_behavior(entry.behavior.get());
                }
            }
        }
    }
    fn scale_background(&self, from: f32, target: f32) {
        let background = self
            .panel_background
            .borrow()
            .clone()
            .map(|background| background.window_control_rc());
        IButtonScaler::begin(self, Self::ANIMATION_TIME);
        IButtonScaler::add(self, background.as_ref(), from, target);
    }
    fn open_repair(&self, entry: &Rc<NavBarEntry>) {
        if entry.lowered.get() {
            Self::close_vendor(Some("NN_Repair"));
            self.open_panel(entry.clone());
            return;
        }

        NeuroNet::close_window();
        let equipment = Self::room_named(Some("Equipment"));
        if !self.has_virtual_room() && equipment != RoomId::none() {
            if LocationController::instance().current_room.get() == equipment {
                self.lower_entry(entry.clone());
                return;
            }
            if let Some(other) = self
                .entry_list()
                .into_iter()
                .find(|other| other.is_room.get() && other.location.get() == equipment)
            {
                self.open_entry(&other);
                self.repair_pending.set(true);
                return;
            }
            self.open_equipment_desk();
            return;
        }
        if self.is_virtual_room("Equipment") {
            self.lower_entry(entry.clone());
            return;
        }
        if let Some(other) = self.entry_list().into_iter().find(|other| {
            other.is_room.get()
                && other.required_target().room_switch.borrow().as_deref() == Some("Equipment")
        }) {
            self.select_entry(other);
            self.repair_pending.set(true);
            return;
        }
        self.open_equipment_desk();
    }
    fn open_equipment_desk(&self) {
        if let Some(other) = self.entry_list().into_iter().find(|other| {
            other.is_room.get()
                && other.required_target().set_virtual_room.borrow().as_deref() == Some("Equipment")
        }) {
            self.button_wait_time.set(Self::TAB_WAIT_TIME);
            self.open_entry(&other);
            self.repair_pending.set(true);
        }
    }
    pub fn move_to_entry(&self, from: Option<&Rc<NavBarEntry>>, destination: Rc<NavBarEntry>) {
        ToolTip::hide_window();
        *self.chosen.borrow_mut() = Some(destination.clone());
        let target = destination.target.borrow().clone();
        if let Some(target) = target {
            let number = format!("{},", target.state_read.get());
            let from_target = from.and_then(|from| from.target.borrow().clone());
            if let Some(from_target) = from_target {
                let transitions = from_target.state_transitions.borrow().clone();
                for transition in transitions.iter().take(4).flatten() {
                    if let Some(script) = transition.strip_prefix(&number) {
                        self.play_script(Some(script), false, false);
                        return;
                    }
                }
            }

            let room = LocationController::instance().required_current_room();
            match target.behavior.get() {
                HotspotBehavior::StartEquipDealer => {
                    NeuroNet::close_window();
                    self.close_vendors();
                    room.skippable_move.set(true);
                    if room.move_camera(Some("Camera_Track_1"), self.camera_done_callback()) {
                        Mouse::set_is_enabled(false);
                        self.swap_dealer_entries(true);
                        self.return_to_front_desk.set(true);
                        return;
                    }
                    self.swap_dealer_entries(true);
                    self.return_to_front_desk.set(true);
                }
                HotspotBehavior::StartDealer | HotspotBehavior::StartShipDealer => {
                    let ship_dealer = target.behavior.get() == HotspotBehavior::StartShipDealer;
                    if !ship_dealer {
                        NeuroNet::close_window();
                    }
                    let camera = if self.has_virtual_room() && !ship_dealer {
                        "Camera_Trader_Wide"
                    } else {
                        "Camera_Wide"
                    };
                    room.skippable_move.set(true);
                    if room.move_camera(Some(camera), self.camera_done_callback()) {
                        Mouse::set_is_enabled(false);
                        self.return_to_front_desk.set(true);
                        if ship_dealer {
                            return;
                        }
                        self.swap_dealer_entries(true);
                        return;
                    }
                }
                HotspotBehavior::FrontDesk => {
                    let camera = if self.is_virtual_room("Trader") {
                        "Camera_Trader_Desk"
                    } else if self.is_virtual_room("Equipment") {
                        "Camera_Equip_Desk"
                    } else if self.is_virtual_room("ShipDealer") {
                        "Camera_Ship_Desk"
                    } else {
                        "Camera_0"
                    };
                    if Self::is_window_shown(Some("NN_Dealer"))
                        && Self::is_window_shown(Some("NN_Inventory"))
                    {
                        KeyMap::send_event(UserCommand::InventoryClose, false);
                    }
                    Self::close_vendor(Some("NN_ShipTrader"));
                    room.skippable_move.set(true);
                    room.stop_camera();
                    if room.move_camera(Some(camera), self.camera_done_callback()) {
                        Mouse::set_is_enabled(false);
                        self.swap_dealer_entries(false);
                        self.return_to_front_desk.set(false);
                        return;
                    }
                }
                HotspotBehavior::MoveRight | HotspotBehavior::MoveLeft => {
                    room.skippable_move.set(false);
                    if room.next_camera_track(false, self.camera_done_callback(), true) {
                        return;
                    }
                }
                _ => {}
            }
        }
        self.open_entry(&self.chosen());
    }
    pub fn swap_dealer_entries(&self, vendor: bool) {
        let mut front_desk: Option<Rc<NavBarEntry>> = None;
        let mut dealer: Option<Rc<NavBarEntry>> = None;
        for entry in self.entry_list() {
            if entry.is_room.get() {
                continue;
            }
            match entry.behavior.get() {
                HotspotBehavior::FrontDesk => front_desk = Some(entry),
                HotspotBehavior::StartDealer
                | HotspotBehavior::StartShipDealer
                | HotspotBehavior::StartEquipDealer => dealer = Some(entry),
                _ => {}
            }
        }
        let (Some(front_desk), Some(dealer)) = (front_desk, dealer) else {
            return;
        };

        if vendor {
            if dealer.lowered.get() {
                dealer.lowered.set(false);
                dealer.button.set_model_offset(dealer.offset.get());
            }
            front_desk.disabled.set(false);
            Self::set_active(&front_desk, true);
            front_desk
                .button
                .set_model_offset(Self::button_offset(&dealer));
            dealer.disabled.set(true);
            Self::set_active(&dealer, false);
        } else {
            dealer.disabled.set(false);
            Self::set_active(&dealer, true);
            dealer
                .button
                .set_model_offset(Self::button_offset(&front_desk));
            front_desk.disabled.set(true);
            Self::set_active(&front_desk, false);
        }
    }
    pub fn play_script(&self, script: Option<&str>, fade_out: bool, letterbox: bool) {
        if self.script_playing.get() {
            return;
        }
        self.script_playing.set(true);
        let sequence = ScriptSequenceController::instance().create(
            &LocationController::instance().required_current_room(),
            false,
        );
        sequence.add_script(script, SequenceScriptType::Next);
        sequence.binding_method.set(ScriptBinding::None);
        sequence.uses_letterbox.set(letterbox);
        sequence.fade_out.set(fade_out);
        sequence.place_entities.set(true);
        sequence.restore_camera.set(false);
        sequence.camera_priority.set(1);
        *sequence.callback.borrow_mut() = self.camera_done_callback();
        sequence.start();
        Mouse::set_is_enabled(false);
    }
    pub fn open_dealer(
        &self,
        dealer: Option<&str>,
        character: Option<Rc<CharacterObject>>,
    ) -> bool {
        if dealer.is_some_and(|dealer| self.is_virtual_room(dealer)) {
            return false;
        }
        for entry in self.entry_list() {
            let room_switch = entry
                .target
                .borrow()
                .as_ref()
                .and_then(|target| target.room_switch.borrow().clone());
            if entry.is_room.get() && room_switch.is_some() && room_switch.as_deref() == dealer {
                *self.dealer_character.borrow_mut() = character;
                self.dealer_click_pending.set(true);
                self.choose(entry);
                return true;
            }
        }
        false
    }
    pub fn open_dealer_entry(
        &self,
        character: Option<&Rc<CharacterObject>>,
        kind: CharacterVendor,
    ) -> bool {
        if self.dealer_click_pending.get() {
            return false;
        }
        if Self::is_window_shown(Some("NN_Dealer")) {
            return true;
        }
        match kind {
            CharacterVendor::EquipmentDealer => {
                self.open_dealer(Some("Equipment"), character.cloned())
            }
            CharacterVendor::Trader => self.open_dealer(Some("Trader"), character.cloned()),
            CharacterVendor::ShipDealer => self.open_dealer(Some("ShipDealer"), character.cloned()),
            _ => false,
        }
    }
    pub fn reopen_panel(&self) {
        if let Some(entry) = self
            .entry_list()
            .into_iter()
            .find(|entry| !entry.is_room.get() && entry.lowered.get())
            && matches!(
                entry.behavior.get(),
                HotspotBehavior::NewsVendor
                    | HotspotBehavior::MissionVendor
                    | HotspotBehavior::StartShipDealer
                    | HotspotBehavior::Repair
            )
        {
            self.open_panel(entry);
        }
    }
    pub fn create_background(&self, scale: f32, file: Option<&str>, position: Vec3) {
        self.destroy_background();
        let background = self.create_static(
            Some("ScaledBackground"),
            StaticSpec {
                model: file,
                position,
                hardpoint: None,
                size: Vec3::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        *self.panel_background.borrow_mut() = Some(background.clone());
        let instance = background
            .window_control_base()
            .object
            .base
            .instance
            .borrow()
            .clone();
        if let Some(instance) = instance {
            let mut transform = Affine3::IDENTITY;
            transform.translation = instance.transform().translation;
            transform.matrix3 *= scale;
            instance.set_transform(transform);
            instance.update_joints();
        }
    }
}

impl LinkTree<dyn Window3D> for NavBar {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NavBar {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.destroy_background();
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
        self.set_maneuver_frame(self.create_static(
            Some("ManeuverFrame"),
            StaticSpec {
                model: Some("Interface\\HUD\\HUD_maneuverbox6.cmp"),
                position: Vec3::new(0.0, 0.176, -0.5),
                hardpoint: None,
                size: Vec3::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        self.set_maneuver_tab(self.create_static(
            Some("ManeuverTab"),
            StaticSpec {
                model: Some("Interface\\Baseside\\CITY_maneuvertab3.cmp"),
                position: Vec3::new(0.0, 0.282, -1.0),
                hardpoint: None,
                size: Vec3::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        self.maneuver_tab().hide();
        if !window3_d_setup(self, parent, setup) {
            WindowManager::destroy(Some(&self.maneuver_frame().window3_d_rc()));
            WindowManager::destroy(Some(&self.maneuver_tab().window3_d_rc()));
            return false;
        }

        let path = DataFolder::path("interface\\baseside\\navbar.ini");
        self.read_ini(&path);
        let mut ini = IniReader::new();
        if ini.open(&path) && ini.find_header("NavBar") {
            while ini.read_value() {
                let model = ini.value();
                let entry_name = ini.name().to_string();
                self.keep_model(&entry_name, model);
            }
        }
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        self.update_own();

        let visible = self.usable();
        self.maneuver_frame().set_shown(visible);
        let count = self.tab_count();
        self.maneuver_tab().set_shown(visible && count != 0);
        for entry in self.entry_list() {
            entry.button.set_shown(visible);
            if entry.disabled.get() {
                Self::set_active(&entry, false);
            }
        }

        if self.usable() {
            let mut repair = false;
            if self.return_to_front_desk.get() {
                repair = self.entry_list().iter().any(|entry| {
                    !entry.is_room.get()
                        && entry.lowered.get()
                        && entry.behavior.get() == HotspotBehavior::Repair
                });
            }
            if self.return_to_front_desk.get()
                && (repair || (!self.is_mover_active() && !self.is_scaler_active()))
                && WindowManager::find(Some("NN_Dealer")).is_none()
                && WindowManager::find(Some("NN_ShipTrader")).is_none()
            {
                self.return_to_front_desk.set(false);
                if let Some(entry) = self.entry_list().into_iter().find(|entry| {
                    !entry.is_room.get() && entry.behavior.get() == HotspotBehavior::FrontDesk
                }) {
                    let chosen = self.chosen.borrow().clone();
                    self.move_to_entry(chosen.as_ref(), entry);
                }
            }
            if self.button_wait_time.get() > 0.0 {
                self.button_wait_time
                    .set((self.button_wait_time.get() as f64 - FrameTiming::get_delta()) as f32);
            } else {
                self.update_moves();
                self.update_scales();
            }
        }

        if self.fading_out.get() || self.fading_in.get() {
            self.fade_elapsed
                .set((self.fade_elapsed.get() as f64 + FrameTiming::get_delta()) as f32);
            if self.fade_elapsed.get() >= ScreenFade::duration() {
                if self.fading_out.get() {
                    self.fading_out.set(false);
                    self.place_camera();
                } else if self.fading_in.get() {
                    self.fading_in.set(false);
                    Mouse::set_is_enabled(true);
                    self.select_entry(self.chosen());
                }
            }
        }

        if self.desk_pending.get()
            && self.desk_room.get() != LocationController::instance().current_room.get()
        {
            self.desk_pending.set(false);
            if self.has_virtual_room() {
                for (room, camera, player) in [
                    ("Trader", "Camera_Trader_Desk", "Player_Trader"),
                    ("Equipment", "Camera_Equip_Desk", "Player_Equip"),
                    ("ShipDealer", "Camera_Ship_Desk", "Player_Ship"),
                ] {
                    if self.is_virtual_room(room) {
                        LocationController::instance()
                            .required_current_room()
                            .set_camera(Some(camera));
                        Self::place_player(Some(player));
                    }
                }
            }
        }

        if self.repair_pending.get()
            && !self.fading_out.get()
            && !self.fading_in.get()
            && self.button_wait_time.get() <= 0.0
            && !self.is_mover_active()
            && !self.is_scaler_active()
            && self.usable()
        {
            let equipment = if self.has_virtual_room() {
                self.is_virtual_room("Equipment")
            } else {
                LocationController::instance().current_room.get()
                    == Self::room_named(Some("Equipment"))
            };
            if equipment {
                self.repair_pending.set(false);
                if let Some(entry) = self.entry_list().into_iter().find(|entry| {
                    !entry.is_room.get() && entry.behavior.get() == HotspotBehavior::Repair
                }) {
                    self.lower_entry(entry);
                }
            }
        }

        if self.dealer_click_pending.get()
            && !self.fading_out.get()
            && !self.fading_in.get()
            && self.usable()
        {
            IButtonMover::finish(self);
            let character = self.dealer_character.borrow().clone();
            if let Some(character) = character {
                character.on_hotspot_click();
                *self.dealer_character.borrow_mut() = None;
                self.dealer_click_pending.set(false);
            }
        }

        let waiting_panel = self.waiting_panel.borrow().clone();
        if !self.is_mover_active()
            && !self.is_scaler_active()
            && let Some(waiting_panel) = waiting_panel
        {
            self.close_vendors();
            self.open_panel(waiting_panel);
            *self.waiting_panel.borrow_mut() = None;
            return;
        }
        let waiting_lower = self.waiting_lower.borrow().clone();
        if !self.is_mover_active()
            && !self.is_scaler_active()
            && let Some(waiting_lower) = waiting_lower
        {
            self.lower_entry(waiting_lower);
            *self.waiting_lower.borrow_mut() = None;
        }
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
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        if Mouse::is_enabled()
            && !self.fading_out.get()
            && !self.fading_in.get()
            && !NeuroNet::is_unavailable()
        {
            window_control_draw(self);
        }
    }
}

impl WindowControl for NavBar {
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
        if message != ControlNotification::Clicked || WindowManager::neuro_net_dialog_open() {
            return false;
        }
        if self.is_mover_active() || self.is_scaler_active() {
            return true;
        }
        if LocationController::instance()
            .get_current_room()
            .is_some_and(|room| room.camera_moving.get())
        {
            return true;
        }
        let Some(sender) = sender else {
            return false;
        };
        let Some(entry) = self
            .entry_list()
            .into_iter()
            .find(|entry| Rc::ptr_eq(&entry.button, sender))
        else {
            return false;
        };
        if !entry.is_room.get() {
            let dealer = match entry.behavior.get() {
                HotspotBehavior::StartDealer => CharacterVendor::Trader,
                HotspotBehavior::StartShipDealer => CharacterVendor::ShipDealer,
                HotspotBehavior::StartEquipDealer => CharacterVendor::EquipmentDealer,
                _ => CharacterVendor::None,
            };
            if dealer != CharacterVendor::None
                && let Some(character) = LocationController::instance()
                    .required_current_room()
                    .find_character_by_type(dealer)
            {
                character.on_hotspot_click();
                return true;
            }
        }
        self.choose(entry);
        true
    }
}

impl IDataViewOwner for NavBar {}

impl IButtonMover for NavBar {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        self.button_mover_state.clone()
    }
    fn move_done(&self) {
        let panel_entry = self.panel_entry.borrow().clone();
        if let Some(panel_entry) = panel_entry {
            if panel_entry.behavior.get() == HotspotBehavior::StartShipDealer {
                self.swap_dealer_entries(false);
            }
            *self.panel_entry.borrow_mut() = None;
            self.update_repair_entry(false);
            return;
        }

        self.destroy_background();
        if let Some(entry) = self
            .entry_list()
            .into_iter()
            .find(|entry| !entry.is_room.get() && entry.lowered.get())
        {
            let scale = Self::panel_scale(entry.behavior.get());
            self.show_background(entry.behavior.get(), scale);
            self.scale_background(scale, 1.0);
            entry.disabled.set(true);
            Self::set_active(&entry, false);
        }
    }
}

impl IButtonScaler for NavBar {
    fn button_scaler_state(&self) -> Rc<ButtonScalerState> {
        self.button_scaler_state.clone()
    }
    fn scale_done(&self) {
        self.destroy_background();
        let panel_entry = self.panel_entry.borrow().clone();
        if let Some(panel_entry) = panel_entry {
            let Some(panel) = Self::panel(panel_entry.behavior.get()) else {
                return;
            };
            IButtonMover::begin(self, Self::ANIMATION_TIME);
            panel_entry.lowered.set(false);
            IButtonMover::add(
                self,
                &panel_entry.button,
                panel.lowered,
                panel_entry.offset.get(),
            );
            panel_entry.disabled.set(false);
            Self::set_active(&panel_entry, true);
            return;
        }

        let Some(entry) = self
            .entry_list()
            .into_iter()
            .find(|entry| !entry.is_room.get() && entry.lowered.get())
        else {
            return;
        };
        match entry.behavior.get() {
            HotspotBehavior::NewsVendor | HotspotBehavior::MissionVendor => {
                NeuroNet::close_window();
                if let Some(room) = LocationController::get_room() {
                    room.activate_buttons_behavior(entry.behavior.get());
                }
            }
            HotspotBehavior::Repair => {
                if let Some(window) = WindowManager::create_window(
                    Some("NN_Repair".to_string()),
                    Some("NN_Repair".to_string()),
                    None,
                    None,
                ) {
                    window
                        .as_control()
                        .expect("The window is not a control.")
                        .show_at(Vec3::new(0.0, 0.0, -1.1));
                }
            }
            HotspotBehavior::StartShipDealer => {
                Self::set_base_visited(VisitState::Ships);
                WindowManager::create_window(
                    Some("NN_ShipTrader".to_string()),
                    Some("NN_ShipTrader".to_string()),
                    None,
                    None,
                );
                self.swap_dealer_entries(true);
            }
            _ => {}
        }
    }
}

#[derive(Default)]
pub struct NavBarVendorPanel {
    pub this: Weak<Self>,
    pub lowered: Vec3,
    pub scale: f32,
    pub background: String,
    pub background_position: Vec3,
}

impl NavBarVendorPanel {
    pub fn new(lowered: Vec3, scale: f32, background: &str, background_position: Vec3) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lowered,
            scale,
            background: background.to_string(),
            background_position,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equality_contract(&self) -> TypeId {
        TypeId::of::<Self>()
    }
    pub fn lowered(&self) -> Vec3 {
        self.lowered
    }
    pub fn scale(&self) -> f32 {
        self.scale
    }
    pub fn background(&self) -> String {
        self.background.clone()
    }
    pub fn background_position(&self) -> Vec3 {
        self.background_position
    }
}
