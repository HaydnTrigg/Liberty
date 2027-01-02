use crate::ClientConfig;
use crate::ClientMain;
use crate::PerformanceOptions;
use crate::PerformanceOptionsCallbackClass;
use crate::PerformanceOptionsEnumOptionType;
use crate::bases::BaseSupport;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::InterfaceWidth;
use crate::common::PerformanceMetrics;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::Sound;
use crate::common::TextAlignment;
use crate::flight::CameraSpeed;
use crate::interface::BaseRichTextWindow;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::FrameSides;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyBinding;
use crate::interface::KeyMap;
use crate::interface::KeyModifiers;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::RichText;
use crate::interface::ScrollRange;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::ToggleButtonControl;
use crate::interface::UICycle;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowKey;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::WireStaticControl;
use crate::interface::window3d_setup;
use crate::interface::window3d_update;
use crate::screens::BoundKeys;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetPause;
use crate::screens::Player;
use crate::screens::PreferenceKey;
use crate::screens::PreferenceOption;
use crate::screens::PreferenceResolution;
use crate::screens::PreferencesButton;
use crate::screens::PreferencesSetup;
use crate::screens::Rollover;
use crate::screens::ToolTipInfo;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use crate::screens::show_node;
use glam::{Mat3, Vec3};
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::ClientId;
use liberty_game::common::NetworkQuality;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::Timing;
use liberty_game::server::SessionSettings;
use liberty_graphics::AntiAliasing;
use liberty_platform::FloatConversion;
use liberty_platform::Keyboard;
use liberty_platform::Log;
use liberty_platform::VirtualKey;
use liberty_platform::WindowMode;
use liberty_platform::interop::Point;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

fn sent_by<T: ?Sized>(sender: Option<&Rc<dyn WindowControl>>, control: &Rc<T>) -> bool {
    same_object(sender, Some(control))
}

fn set_shown<T: Window3D + ?Sized>(window: &Rc<T>, shown: bool) {
    if shown {
        window.show();
    } else {
        window.hide();
    }
}

fn set_color(text: &Rc<dyn TextControl>, color: Rgba) {
    text.text_control_base().color.set(color);
}

fn set_enabled(button: &Rc<dyn WireButtonControl>, enabled: bool) {
    button.wire_button_control_base().enabled.set(enabled);
}

fn is_listed(ids: StringId) -> bool {
    ids != StringId::None && ids != StringId::Invalid
}

fn applied_value(option: &Rc<dyn PerformanceOptionsCallbackClass>) -> f32 {
    option
        .performance_options_callback_class_base()
        .applied
        .get()
}

pub struct NeuroNetPreferences {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub closed: Cell<bool>,
    pub in_game: Cell<bool>,
    pub apply_options_when_read: Cell<bool>,
    pub chosen_size: Cell<(u32, u32)>,
    pub chosen_is32_bit: Cell<bool>,
    pub chosen_window_mode: Cell<WindowMode>,
    pub chosen_anti_aliasing: Cell<AntiAliasing>,
    pub interface_options: RefCell<Vec<Rc<PreferenceOption>>>,
    pub audio_options: RefCell<Vec<Rc<PreferenceOption>>>,
    pub video_options: RefCell<Vec<Rc<PreferenceOption>>>,
    pub option_values_when_shown: RefCell<Vec<f32>>,
    pub first_shown_option: Cell<i32>,
    pub shown_page: Cell<PreferencesButton>,
    pub pressed_button: Cell<PreferencesButton>,
    pub key_groups: RefCell<Vec<Vec<Rc<PreferenceKey>>>>,
    pub shown_group: Cell<i32>,
    pub tab_slide: Cell<f64>,
    pub page_changed: Cell<bool>,
    pub setting_up: Cell<bool>,
    pub question_shown: Cell<bool>,
    pub mouse_shown_before_pause: Cell<bool>,
    pub awaiting_key: Cell<bool>,
    pub confirming_display: Cell<bool>,
    pub awaited_key_row: Rc<PreferenceKey>,
    pub awaiting_second_key: Cell<bool>,
    pub found_second_key: Cell<bool>,
    pub key_found: Cell<bool>,
    pub found_row: Cell<i32>,
    pub found_group: Cell<i32>,
    pub found_command: Cell<UserCommand>,
    pub model_turn_degrees: Cell<f64>,
    pub page_chosen: Cell<bool>,
    pub turned_over: Cell<bool>,
    pub sliding_out: Cell<bool>,
    pub credits_scroll_position: Cell<f64>,
    pub display_size: Cell<(u32, u32)>,
    pub display_is32_bit: Cell<bool>,
    pub display_window_mode: Cell<WindowMode>,
    pub display_anti_aliasing: Cell<AntiAliasing>,
    pub mouse_sensitivity: RefCell<Option<Rc<PreferenceOption>>>,
    pub mouse_sensitivity_shown: Cell<i32>,
    pub confirm_seconds_left: Cell<f64>,
    pub spreading_detail: Cell<bool>,
    pub resolutions: RefCell<Vec<PreferenceResolution>>,
    controls: RefCell<Option<Rc<NeuroNetPreferencesControlSet>>>,
}

impl NeuroNetPreferences {
    const RESERVED_KEYS: [VirtualKey; 8] = [
        VirtualKey::Shift,
        VirtualKey::Control,
        VirtualKey::Menu,
        VirtualKey::Escape,
        VirtualKey::F1,
        KeyMap::KEY_BUTTON0,
        VirtualKey::LeftWindows,
        VirtualKey::RightWindows,
    ];
    const DIFFICULTY_IDS: [StringId; 4] = [
        StringId(0x702),
        StringId(0x703),
        StringId(0x704),
        StringId(0x705),
    ];
    pub const CONFIRM_DURATION: f64 = 10.0;
    pub const TURN_DEGREES_PER_SECOND: f64 = 360.0;
    pub const CREDITS_SCROLL_SPEED: f64 = 20.0;
    pub const IDS_OPTION_GAMMA: StringId = StringId(1332);
    pub const IDS_OPTION_MOUSE_SENSITIVITY: StringId = StringId(1501);
    pub const IDS_OPTION_RESOLUTION: StringId = StringId(1334);
    pub const IDS_OPTION_SOUND_EFFECTS_VOLUME: StringId = StringId(1336);
    pub const IDS_OPTION_MUSIC_VOLUME: StringId = StringId(1337);
    pub const IDS_OPTION_ASTEROIDS: StringId = StringId(1404);
    pub const IDS_OPTION_NEBULA: StringId = StringId(1405);
    pub const IDS_OPTION_APPLY_DISPLAY: StringId = StringId(1406);
    pub const IDS_OPTION_DIFFICULTY: StringId = StringId(1407);
    pub const IDS_OPTION_VOICE_VOLUME: StringId = StringId(1409);
    pub const IDS_OPTION_MASTER_VOLUME: StringId = StringId(1410);
    pub const IDS_OPTION_MASTER_VOLUME_TIP: StringId = StringId(2458);
    pub const IDS_OPTION_WINDOW_MODE: StringId = StringId(2459);
    pub const IDS_OPTION_WINDOW_MODE_TIP: StringId = StringId(2460);
    pub const IDS_WINDOW_MODES: [StringId; 3] = [StringId(2461), StringId(2462), StringId(2463)];
    pub const IDS_OPTION_ANTI_ALIASING: StringId = StringId(2464);
    pub const IDS_OPTION_ANTI_ALIASING_TIP: StringId = StringId(2465);
    pub const IDS_OPTION_INTERFACE_WIDTH: StringId = StringId(2472);
    pub const IDS_OPTION_INTERFACE_WIDTH_TIP: StringId = StringId(2473);
    pub const IDS_OPTION_CONFINE_TARGET_MARKERS: StringId = StringId(2479);
    pub const IDS_OPTION_CONFINE_TARGET_MARKERS_TIP: StringId = StringId(2480);
    pub const IDS_OPTION_INTRO_MOVIES: StringId = StringId(2481);
    pub const IDS_OPTION_INTRO_MOVIES_TIP: StringId = StringId(2482);
    pub const IDS_OPTION_NETWORK_QUALITY: StringId = StringId(2483);
    pub const IDS_OPTION_NETWORK_QUALITY_TIP: StringId = StringId(2484);
    pub const IDS_OPTION_CAMERA_SPEED: StringId = StringId(2491);
    pub const IDS_OPTION_CAMERA_SPEED_TIP: StringId = StringId(2492);
    pub const IDS_NETWORK_QUALITY: [StringId; 3] = [StringId(2485), StringId(2486), StringId(2487)];
    pub const IDS_OPTION_PERFORMANCE_METRICS: StringId = StringId(2474);
    pub const IDS_OPTION_PERFORMANCE_METRICS_TIP: StringId = StringId(2475);
    pub const IDS_PERFORMANCE_METRICS: [StringId; 3] =
        [StringId(2476), StringId(2477), StringId(2478)];
    pub const IDS_ANTI_ALIASING: [StringId; 6] = [
        StringId(2466),
        StringId(2467),
        StringId(2468),
        StringId(2469),
        StringId(2470),
        StringId(2471),
    ];
    pub const VOLUME_DEFAULT_PERCENT: i32 = 50;
    pub const IDS_OPTION_INTERFACE_VOLUME: StringId = StringId(1411);
    pub const IDS_OPTION_AMBIENT_VOLUME: StringId = StringId(1412);
    pub const IDS_OPTION_SUN_EFFECT: StringId = StringId(1482);
    pub const IDS_OPTION_ENVIRONMENT_MAPS: StringId = StringId(1623);
    pub const IDS_OPTION_DITHER: StringId = StringId(1663);
    pub const IDS_OPTION_GRAPHICS_DETAIL: StringId = StringId(1895);
    pub const OPTIONS_FILE: &str = "interface/optlist.ini";
    pub const KEYS_FILE: &str = "interface/keylist.ini";
    pub const PERF_OPTIONS_FILE: &str = "PerfOptions.ini";
    pub const OPTION_ROW_COUNT: i32 = 14;
    const REMOVED_OPTIONS: [StringId; 3] = [StringId(1671), StringId(1914), StringId(1915)];
    const CHOICE_OPTIONS: [StringId; 5] = [
        Self::IDS_OPTION_RESOLUTION,
        Self::IDS_OPTION_WINDOW_MODE,
        Self::IDS_OPTION_ANTI_ALIASING,
        Self::IDS_OPTION_PERFORMANCE_METRICS,
        Self::IDS_OPTION_NETWORK_QUALITY,
    ];
    pub const SCROLLED_ROW_SHIFT: f32 = -0.025;
    pub const KEY_ROW_COUNT: i32 = 12;
    pub const IDS_OPTIONS: StringId = StringId(1272);
    pub const IDS_GENERAL: StringId = StringId(1326);
    pub const IDS_CONTROLS: StringId = StringId(1327);
    pub const IDS_PERFORMANCE: StringId = StringId(1506);
    pub const IDS_AUDIO: StringId = StringId(1507);
    pub const IDS_CREDITS: StringId = StringId(1330);
    pub const IDS_ACCOUNT_ID: StringId = StringId(2493);
    pub const IDS_MAIN_MENU: StringId = StringId(1331);
    pub const IDS_CONTROL_OPTIONS: StringId = StringId(1681);
    pub const IDS_GENERAL_OPTIONS: StringId = StringId(1678);
    pub const IDS_PERFORMANCE_OPTIONS: StringId = StringId(1677);
    pub const IDS_AUDIO_OPTIONS: StringId = StringId(1679);
    pub const IDS_ENABLED: StringId = StringId(1631);
    pub const IDS_DISABLED: StringId = StringId(1658);
    pub const IDS_DEFAULT: StringId = StringId(1508);
    pub const IDS_REPLAY: StringId = StringId(1893);
    pub const IDS_APPLY: StringId = StringId(1547);

    pub const IDS_SHIP_CONTROLS: StringId = StringId(1902);
    pub const IDS_USER_INTERFACE: StringId = StringId(1903);
    pub const IDS_MULTIPLAYER: StringId = StringId(1904);
    pub const IDS_PRIMARY: StringId = StringId(1891);
    pub const IDS_SECONDARY: StringId = StringId(1892);
    pub const IDS_KEY_ASSIGNMENT_TIP: StringId = StringId(1676);
    pub const IDS_SELECT_MOVE: StringId = StringId(3118);
    pub const IDS_SELECT_MOVE_INFO: StringId = StringId(3319);
    pub const IDS_PRESS_NEW_KEY_FOR: StringId = StringId(1510);
    pub const IDS_ALREADY_MAPPED_TO: StringId = StringId(1515);
    pub const IDS_CONTINUE: StringId = StringId(1512);
    pub const IDS_CLEAR: StringId = StringId(1688);
    pub const IDS_KEEP_SETTINGS: StringId = StringId(1912);
    pub const IDS_REVERTING_IN: StringId = StringId(1913);
    pub const IDS_CREDITS_FIRST: StringId = StringId(393279);
    pub const IDS_CREDITS_LAST: StringId = StringId(393288);

    pub const KEY_GROUP_COUNT: i32 = 3;
    pub const TAB_TEXT_COUNT: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            closed: Cell::new(false),
            in_game: Cell::new(false),
            apply_options_when_read: Cell::new(false),
            chosen_size: Cell::new((0, 0)),
            chosen_is32_bit: Cell::new(false),
            chosen_window_mode: Cell::new(WindowMode::default()),
            chosen_anti_aliasing: Cell::new(AntiAliasing::default()),
            interface_options: RefCell::new(Vec::new()),
            audio_options: RefCell::new(Vec::new()),
            video_options: RefCell::new(Vec::new()),
            option_values_when_shown: RefCell::new(Vec::new()),
            first_shown_option: Cell::new(0),
            shown_page: Cell::new(PreferencesButton::Keys),
            pressed_button: Cell::new(PreferencesButton::Keys),
            key_groups: RefCell::new(vec![Vec::new(); Self::KEY_GROUP_COUNT as usize]),
            shown_group: Cell::new(0),
            tab_slide: Cell::new(0.0),
            page_changed: Cell::new(false),
            setting_up: Cell::new(false),
            question_shown: Cell::new(false),
            mouse_shown_before_pause: Cell::new(false),
            awaiting_key: Cell::new(false),
            confirming_display: Cell::new(false),
            awaited_key_row: PreferenceKey::new(),
            awaiting_second_key: Cell::new(false),
            found_second_key: Cell::new(false),
            key_found: Cell::new(false),
            found_row: Cell::new(0),
            found_group: Cell::new(0),
            found_command: Cell::new(UserCommand::None),
            model_turn_degrees: Cell::new(0.0),
            page_chosen: Cell::new(false),
            turned_over: Cell::new(false),
            sliding_out: Cell::new(false),
            credits_scroll_position: Cell::new(0.0),
            display_size: Cell::new((0, 0)),
            display_is32_bit: Cell::new(false),
            display_window_mode: Cell::new(WindowMode::default()),
            display_anti_aliasing: Cell::new(AntiAliasing::default()),
            mouse_sensitivity: RefCell::new(None),
            mouse_sensitivity_shown: Cell::new(0),
            confirm_seconds_left: Cell::new(0.0),
            spreading_detail: Cell::new(false),
            resolutions: RefCell::new(Vec::new()),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn controls(&self) -> Rc<NeuroNetPreferencesControlSet> {
        current(&self.controls).expect("The preferences window has no controls.")
    }
    fn show_page_frame(controls: &NeuroNetPreferencesControlSet, shown: bool) {
        set_shown(&controls.cancel_button, shown);
        set_shown(&controls.cancel_text, shown);
        set_shown(&controls.defaults_button, shown);
        set_shown(&controls.defaults_text, shown);
        set_shown(&controls.screen_title, shown);
    }
    fn choose_page(&self, page: PreferencesButton) -> bool {
        if self.page_chosen.get() {
            return true;
        }
        if self.shown_page.get() != page {
            self.shown_page.set(page);
            self.page_chosen.set(true);
            let controls = self.controls();
            let text = if page == PreferencesButton::Credits {
                controls.credits_text()
            } else {
                controls.tab_texts[page.0 as usize].clone()
            };
            set_color(&text, InterfaceColors::yellow());
        }
        false
    }
    fn show_option_page(&self, title: StringId) {
        self.scroll_options(0);
        self.read_row_values();
        self.set_changed(false);
        let controls = self.controls();
        Self::show_page_frame(&controls, true);
        if self.shown_page.get() == PreferencesButton::Video {
            controls.option_static_bar.show();
        }
        Self::set_text_resource(&controls.screen_title, title);
        self.hide_rows(false);
    }
    fn hide_option_page(&self, page: PreferencesButton) {
        let controls = self.controls();
        for row_index in 0..Self::OPTION_ROW_COUNT as usize {
            controls.option_title_texts[row_index].hide();
            controls.option_texts[row_index].hide();
            controls.hide_option_row(row_index);
        }
        controls.options_scroll.hide();
        Self::show_page_frame(&controls, false);
        set_color(
            &controls.tab_texts[page.0 as usize],
            InterfaceColors::light_blue(),
        );
    }
    fn page_change_pending(&self) -> bool {
        if self.page_changed.get() {
            self.show_question(true);
            return true;
        }
        false
    }
    fn slide_tabs(&self) {
        let tabs = &self.controls().sliding_tabs;
        for (tab_index, (button, text)) in tabs.iter().enumerate() {
            let offset_x = (tabs.len() - tab_index) as f64 * 0.1 + self.tab_slide.get();
            let position = Vec3::new(if offset_x > 0.0 { 0.0 } else { offset_x as f32 }, 0.0, 0.0);
            button.move_to(position);
            text.move_to(position);
        }
    }
    fn end_display_confirmation(&self) {
        self.confirming_display.set(false);
        Self::hide_prompt(&self.rc());
        self.hide_rows(false);
        for text in &self.controls().option_texts {
            text.set_clickable(true);
        }
    }
    fn reload_keys(&self) {
        self.read_key_groups(Self::KEYS_FILE);
        self.fill_key_rows(self.controls().keymap_scroll.get_scroll_position());
    }
    fn load_user_keys() {
        if KeyMap::load_user(KeyMap::get_user_path().as_deref()) == 0 {
            KeyMap::load_user(Some(KeyMap::DEFAULT_FILE));
        }
    }
    fn click_key_page(&self, sender: Option<&Rc<dyn WindowControl>>) {
        let controls = self.controls();
        for group_index in 0..Self::KEY_GROUP_COUNT {
            if sent_by(sender, &controls.group_buttons[group_index as usize]) {
                self.choose_key_group(group_index);
            }
        }
        if sent_by(sender, &controls.defaults_button) {
            KeyMap::load_user(Some(KeyMap::DEFAULT_FILE));
            self.set_changed(true);
            self.reload_keys();
            if let Some(option) = current(&self.mouse_sensitivity) {
                self.set_mouse_sensitivity(option.default_percent.get());
            }
        } else if sent_by(sender, &controls.cancel_button) {
            Self::load_user_keys();
            self.set_changed(false);
            self.reload_keys();
            self.set_mouse_sensitivity(self.mouse_sensitivity_shown.get());
        } else {
            for row_index in 0..Self::KEY_ROW_COUNT {
                if sent_by(sender, &controls.key_buttons[row_index as usize]) {
                    self.await_key(
                        controls.keymap_scroll.get_scroll_position() + row_index,
                        false,
                    );
                } else if sent_by(sender, &controls.second_key_buttons[row_index as usize]) {
                    self.await_key(
                        controls.keymap_scroll.get_scroll_position() + row_index,
                        true,
                    );
                }
            }
        }
    }
    fn set_page_defaults(&self) {
        for option in self.page_options().unwrap_or_default() {
            if option.name_only.get() || option.default_percent.get() == -1 {
                continue;
            }
            if option.is_slider.get() {
                self.set_slider_option(option.ids.get(), option.default_percent.get(), -1);
            } else {
                self.set_check_option(option.ids.get(), option.default_percent.get(), -1);
            }
        }
        let detail = PerformanceOptions::require_callback("default_graphics");
        self.set_slider_option(
            Self::IDS_OPTION_GRAPHICS_DETAIL,
            FloatConversion::float_to_int(applied_value(&detail) * 100.0),
            -1,
        );
        self.layout_rows(StringId::Invalid);
        if self.shown_page.get() == PreferencesButton::Interface {
            let size = DisplayManager::native_size();
            self.chosen_size.set(size);
            let row = Self::find_interface_row(&self.rc(), Self::IDS_OPTION_RESOLUTION);
            if row >= 0 {
                self.set_slider_option(
                    Self::IDS_OPTION_RESOLUTION,
                    self.resolution_position(size, true).unwrap_or(0),
                    row,
                );
            }
            let row = Self::find_interface_row(&self.rc(), Self::IDS_OPTION_WINDOW_MODE);
            self.set_slider_option(
                Self::IDS_OPTION_WINDOW_MODE,
                Self::window_mode_position(WindowMode::default()),
                row,
            );
            let row = Self::find_interface_row(&self.rc(), Self::IDS_OPTION_ANTI_ALIASING);
            self.set_slider_option(
                Self::IDS_OPTION_ANTI_ALIASING,
                Self::anti_aliasing_position(AntiAliasing::default()),
                row,
            );
        }
        self.update_changed(StringId::Invalid, -1.0);
    }
    fn click_option_page(&self, sender: Option<&Rc<dyn WindowControl>>) {
        let controls = self.controls();
        if sent_by(sender, &controls.cancel_button) {
            self.restore_row_values();
            self.set_changed(false);
        } else if sent_by(sender, &controls.defaults_button) {
            self.set_page_defaults();
        } else {
            for row_index in 0..Self::OPTION_ROW_COUNT {
                let toggle = &controls.option_toggles[row_index as usize];
                if sent_by(sender, toggle) {
                    self.set_check_option(
                        Self::get_page_option(&self.rc(), row_index).ids.get(),
                        toggle.state.get() as i32,
                        row_index,
                    );
                } else if self.shown_page.get() == PreferencesButton::Interface
                    && sent_by(sender, &controls.option_small_buttons[row_index as usize])
                {
                    self.set_check_option(
                        Self::get_page_option(&self.rc(), row_index).ids.get(),
                        0,
                        row_index,
                    );
                }
            }
        }
    }
    fn click(&self, sender: Option<&Rc<dyn WindowControl>>) {
        let controls = self.controls();
        match self.shown_page.get() {
            PreferencesButton::Keys => self.click_key_page(sender),
            PreferencesButton::Interface | PreferencesButton::Audio | PreferencesButton::Video => {
                self.click_option_page(sender)
            }
            PreferencesButton::Credits if sent_by(sender, &controls.defaults_button) => {
                self.credits_scroll_position.set(0.0);
            }
            _ => {}
        }
        let window = self.rc();
        if sent_by(sender, &controls.keymap_button) {
            Self::press(&window, PreferencesButton::Keys);
        } else if sent_by(sender, &controls.interface_button) {
            Self::press(&window, PreferencesButton::Interface);
        } else if sent_by(sender, &controls.audio_button) {
            Self::press(&window, PreferencesButton::Audio);
        } else if sent_by(sender, &controls.video_button) {
            Self::press(&window, PreferencesButton::Video);
        } else if same_object(sender, controls.credits_button.as_ref()) {
            Self::press(&window, PreferencesButton::Credits);
        } else if same_object(sender, controls.account_button.as_ref()) {
            Self::press(&window, PreferencesButton::Account);
        }
        if same_object(sender, controls.close_button.as_ref())
            || sent_by(sender, &controls.main_menu_button)
        {
            Self::press(&window, PreferencesButton::Accept);
        }
    }
    fn answer_question(&self, sender: Option<&Rc<dyn WindowControl>>) -> bool {
        let controls = self.controls();
        if sent_by(sender, &controls.set_key_overwrite_button) {
            if self.shown_page.get() == PreferencesButton::Keys {
                KeyMap::save_user(KeyMap::get_user_path().as_deref());
            } else {
                if self.confirming_display.get() {
                    self.confirming_display.set(false);
                    self.keep_display();
                    self.layout_rows(Self::IDS_OPTION_RESOLUTION);
                }
                self.read_row_values();
            }
            self.set_changed(false);
            self.show_question(false);
            Self::hide_shown_page(&self.rc());
            if !self.page_changed.get() {
                self.press_button();
            }
            PerformanceOptions::save(Self::PERF_OPTIONS_FILE);
            return true;
        }
        if sent_by(sender, &controls.set_key_cancel_button) {
            self.cancel();
            return true;
        }
        false
    }
    fn keep_display(&self) {
        self.display_size.set(self.chosen_size.get());
        self.display_is32_bit.set(self.chosen_is32_bit.get());
        self.display_window_mode.set(self.chosen_window_mode.get());
        self.display_anti_aliasing
            .set(self.chosen_anti_aliasing.get());
    }
    fn revert_display(&self) {
        self.chosen_size.set(self.display_size.get());
        self.chosen_is32_bit.set(self.display_is32_bit.get());
        self.chosen_window_mode.set(self.display_window_mode.get());
        self.chosen_anti_aliasing
            .set(self.display_anti_aliasing.get());
    }
    fn display_unchanged(&self) -> bool {
        self.chosen_size.get() == self.display_size.get()
            && self.chosen_is32_bit.get() == self.display_is32_bit.get()
            && self.chosen_window_mode.get() == self.display_window_mode.get()
            && self.chosen_anti_aliasing.get() == self.display_anti_aliasing.get()
    }
    fn window_mode_position(mode: WindowMode) -> i32 {
        WindowMode::OFFERED
            .iter()
            .position(|&offered| offered == mode.offered())
            .unwrap_or(0) as i32
    }
    fn window_mode_name(mode: WindowMode) -> String {
        ResourceStrings::load(Self::IDS_WINDOW_MODES[mode as usize], 64)
    }
    fn offered_anti_aliasing() -> Vec<AntiAliasing> {
        let pipeline = RenderHost::pipeline();
        let pipeline = pipeline.borrow();
        AntiAliasing::ALL
            .into_iter()
            .filter(|&anti_aliasing| pipeline.supports_anti_aliasing(anti_aliasing))
            .collect()
    }
    fn anti_aliasing_position(anti_aliasing: AntiAliasing) -> i32 {
        Self::offered_anti_aliasing()
            .iter()
            .position(|&offered| offered == anti_aliasing)
            .unwrap_or(0) as i32
    }
    fn anti_aliasing_name(anti_aliasing: AntiAliasing) -> String {
        ResourceStrings::load(Self::IDS_ANTI_ALIASING[anti_aliasing as usize], 64)
    }
    fn performance_metrics_name(metrics: PerformanceMetrics) -> String {
        ResourceStrings::load(Self::IDS_PERFORMANCE_METRICS[metrics.index()], 64)
    }
    fn network_quality_name(quality: NetworkQuality) -> String {
        ResourceStrings::load(Self::IDS_NETWORK_QUALITY[quality.index()], 64)
    }
    fn apply_chosen_display(&self) -> bool {
        let display = ClientConfig::current().display.clone();
        self.display_size
            .set((display.width.get(), display.height.get()));
        self.display_is32_bit.set(display.color_bpp.get() == 32);
        self.display_window_mode.set(display.window_mode.get());
        self.display_anti_aliasing.set(display.anti_aliasing.get());
        self.set_resolution(
            self.chosen_size.get(),
            self.chosen_is32_bit.get(),
            self.chosen_window_mode.get(),
            self.chosen_anti_aliasing.get(),
        )
    }
    fn apply_shown_display(&self) -> bool {
        self.set_resolution(
            self.display_size.get(),
            self.display_is32_bit.get(),
            self.display_window_mode.get(),
            self.display_anti_aliasing.get(),
        )
    }
    fn resolution_position(&self, size: (u32, u32), is32_bit: bool) -> Option<i32> {
        let bits_per_pixel = if is32_bit { 32 } else { 16 };
        let found = self.resolutions.borrow().iter().position(|resolution| {
            (resolution.width, resolution.height) == size
                && resolution.bits_per_pixel == bits_per_pixel
        });
        found.map(|position| position as i32)
    }
    fn answer_display(&self, sender: Option<&Rc<dyn WindowControl>>) -> bool {
        let controls = self.controls();
        if sent_by(sender, &controls.set_key_overwrite_button) {
            self.end_display_confirmation();
            self.keep_display();
        } else if sent_by(sender, &controls.set_key_cancel_button) {
            self.apply_shown_display();
            self.end_display_confirmation();
            self.revert_display();
        } else {
            return false;
        }
        self.layout_rows(Self::IDS_OPTION_RESOLUTION);
        self.update_changed(StringId::Invalid, -1.0);
        true
    }
    fn replaced_key(&self) -> Rc<KeyBinding> {
        if self.awaiting_second_key.get() {
            self.awaited_key_row.second_key.clone()
        } else {
            self.awaited_key_row.first_key.clone()
        }
    }
    fn answer_key_wait(&self, sender: Option<&Rc<dyn WindowControl>>) -> bool {
        let controls = self.controls();
        let none = KeyModifiers::default();
        if sent_by(sender, &controls.set_key_overwrite_button) {
            let replaced = self.replaced_key();
            let command = self.awaited_key_row.command_id.get();
            if self.key_found.get() {
                let other = self.get_group_keys(self.found_group.get())
                    [self.found_row.get() as usize]
                    .clone();
                let taken = if self.found_second_key.get() {
                    &other.second_key
                } else {
                    &other.first_key
                };
                KeyMap::set_key(
                    command,
                    taken.key.get(),
                    taken.modifiers.get(),
                    replaced.key.get(),
                    replaced.modifiers.get(),
                );
                KeyMap::set_key(
                    self.found_command.get(),
                    VirtualKey::None,
                    none,
                    taken.key.get(),
                    taken.modifiers.get(),
                );
                Self::end_key_wait(&self.rc());
                self.set_changed(true);
                self.reload_keys();
                self.key_found.set(false);
                return true;
            }
            KeyMap::set_key(
                command,
                VirtualKey::None,
                none,
                replaced.key.get(),
                replaced.modifiers.get(),
            );
            self.set_changed(true);
            self.reload_keys();
            Self::end_key_wait(&self.rc());
            return true;
        }
        if sent_by(sender, &controls.set_key_cancel_button) {
            Self::end_key_wait(&self.rc());
            return true;
        }
        false
    }
    fn show_control_tip(&self, sender: Option<&Rc<dyn WindowControl>>) {
        let controls = self.controls();
        if self.shown_page.get() == PreferencesButton::Keys {
            for row_index in 0..Self::KEY_ROW_COUNT {
                let row = row_index as usize;
                if sent_by(sender, &controls.key_texts[row])
                    || sent_by(sender, &controls.second_key_texts[row])
                {
                    Rollover::show_at(Self::IDS_KEY_ASSIGNMENT_TIP, 0.0, 0.2);
                } else if sent_by(sender, &controls.command_texts[row]) {
                    self.show_row_tip(row_index);
                }
            }
            return;
        }
        for row_index in 0..Self::OPTION_ROW_COUNT {
            let row = row_index as usize;
            let from_row = sent_by(sender, &controls.option_texts[row])
                || sent_by(sender, &controls.option_toggles[row])
                || sent_by(sender, &controls.option_toggle_texts[row])
                || sent_by(sender, &controls.option_scrolls[row])
                || sent_by(sender, &controls.option_small_texts[row])
                || sent_by(sender, &controls.option_small_buttons[row])
                || sent_by(sender, &controls.option_small_button_texts[row])
                || sent_by(sender, &controls.option_choices[row].cycle)
                || sent_by(sender, &controls.option_choices[row].text);
            if from_row {
                self.show_row_tip(row_index);
            }
        }
    }
    fn stop_released_test(&self, sender: Option<&Rc<dyn WindowControl>>) {
        if self.shown_page.get() != PreferencesButton::Audio {
            return;
        }
        for (row_index, scroll) in self.controls().option_scrolls.iter().enumerate() {
            if sent_by(sender, scroll) {
                match Self::get_page_option(&self.rc(), row_index as i32)
                    .ids
                    .get()
                {
                    Self::IDS_OPTION_VOICE_VOLUME => {
                        InterfaceSound::stop(InterfaceSoundId::VoiceTest)
                    }
                    Self::IDS_OPTION_SOUND_EFFECTS_VOLUME | Self::IDS_OPTION_MASTER_VOLUME => {
                        InterfaceSound::stop(InterfaceSoundId::EffectsTest)
                    }
                    Self::IDS_OPTION_MUSIC_VOLUME => {
                        InterfaceSound::stop(InterfaceSoundId::MusicTest)
                    }
                    _ => {}
                }
            }
        }
    }
    fn scroll(&self, sender: Option<&Rc<dyn WindowControl>>, value: i32) {
        let controls = self.controls();
        if sent_by(sender, &controls.options_scroll) {
            if value != self.first_shown_option.get() {
                self.scroll_options(value);
            }
            return;
        }
        match self.shown_page.get() {
            PreferencesButton::Keys => {
                if sent_by(sender, &controls.keymap_scroll) {
                    self.fill_key_rows(value);
                } else if sent_by(sender, &controls.mouse_sensitivity_scroll) {
                    self.set_slider_option(Self::IDS_OPTION_MOUSE_SENSITIVITY, value, -1);
                    self.set_changed(true);
                }
            }
            PreferencesButton::Interface | PreferencesButton::Audio | PreferencesButton::Video => {
                for (row_index, (scroll, choice)) in controls
                    .option_scrolls
                    .iter()
                    .zip(&controls.option_choices)
                    .enumerate()
                {
                    if sent_by(sender, scroll) || sent_by(sender, &choice.cycle) {
                        self.set_slider_option(
                            Self::get_page_option(&self.rc(), row_index as i32)
                                .ids
                                .get(),
                            value,
                            row_index as i32,
                        );
                    }
                }
            }
            _ => {}
        }
    }
    pub fn hide_rows(&self, hide: bool) {
        let controls = self.controls();
        let page = self.shown_page.get();
        if page == PreferencesButton::Keys {
            for row in 0..Self::KEY_ROW_COUNT as usize {
                set_shown(&controls.key_buttons[row], !hide);
                set_shown(&controls.second_key_buttons[row], !hide);
                set_shown(&controls.command_texts[row], !hide);
                set_shown(&controls.key_texts[row], !hide);
                set_shown(&controls.second_key_texts[row], !hide);
                set_shown(&controls.row_frames[row], !hide);
                controls.key_texts[row].set_clickable(!hide);
                controls.second_key_texts[row].set_clickable(!hide);
            }
            set_shown(&controls.keymap_scroll, !hide);
            set_shown(&controls.row_frames[Self::KEY_ROW_COUNT as usize], !hide);
            set_shown(&controls.mouse_sensitivity_text, !hide);
            set_shown(&controls.mouse_sensitivity_scroll, !hide);
        } else if page == PreferencesButton::Interface
            || page == PreferencesButton::Audio
            || page == PreferencesButton::Video
        {
            for row in 0..Self::OPTION_ROW_COUNT as usize {
                if hide {
                    controls.option_toggles[row].hide();
                    controls.option_scrolls[row].hide();
                    controls.option_small_buttons[row].hide();
                    controls.option_small_button_texts[row].hide();
                }
                controls.option_texts[row].set_clickable(!hide);
            }
            if !hide {
                self.scroll_options(self.first_shown_option.get());
                return;
            }
            controls.options_scroll.hide();
        }
        if hide {
            controls.credits_message.hide();
        }
    }
    pub fn show_prompt(&self) {
        let controls = self.controls();
        Self::set_text_resource(&controls.set_key_overwrite_text, Self::IDS_CONTINUE);
        Self::set_text_resource(&controls.set_key_cancel_text, ResourceStrings::IDS_CANCEL);
        controls.set_key_frame.show();
        self.hide_rows(true);
        controls.set_key_overwrite_button.show();
        controls.set_key_cancel_button.show();
        controls.set_key_overwrite_text.show();
        controls.set_key_cancel_text.show();
        controls.set_key_top_text.show();
        if self.confirming_display.get() || self.awaiting_key.get() {
            controls.set_key_middle_text.show();
            controls.set_key_bottom_text.show();
        }
    }
    pub fn take_key(&self, key: VirtualKey, modifiers: KeyModifiers) -> bool {
        if Self::RESERVED_KEYS.contains(&key) {
            return false;
        }
        self.found_row.set(-1);
        self.found_second_key.set(false);
        'groups: for group_index in 0..4 {
            for (key_index, bound) in self.get_group_keys(group_index).iter().enumerate() {
                let matches = |binding: &Rc<KeyBinding>| {
                    key == binding.key.get() && binding.modifiers.get() == modifiers
                };
                let first = matches(&bound.first_key);
                if first || matches(&bound.second_key) {
                    self.found_row.set(key_index as i32);
                    self.found_group.set(group_index);
                    self.found_command.set(bound.command_id.get());
                    self.found_second_key.set(!first);
                    self.key_found.set(true);
                    break 'groups;
                }
            }
        }
        if self.found_row.get() < 0 {
            let replaced = self.replaced_key();
            KeyMap::set_key(
                self.awaited_key_row.command_id.get(),
                key,
                modifiers,
                replaced.key.get(),
                replaced.modifiers.get(),
            );
            self.set_changed(true);
            self.reload_keys();
            Self::end_key_wait(&self.rc());
            return true;
        }
        let controls = self.controls();
        for row in 0..Self::KEY_ROW_COUNT as usize {
            controls.key_buttons[row].hide();
            controls.second_key_buttons[row].hide();
            controls.row_frames[row].hide();
        }
        let mut name = String::new();
        let other =
            self.get_group_keys(self.found_group.get())[self.found_row.get() as usize].clone();
        KeyMap::get_key_name(
            if self.found_second_key.get() {
                &other.second_key
            } else {
                &other.first_key
            },
            &mut name,
            256,
        );
        controls.set_key_top_text.set_text(Some(&name));
        Self::set_text_resource(&controls.set_key_middle_text, Self::IDS_ALREADY_MAPPED_TO);
        Self::set_text_resource(&controls.set_key_bottom_text, other.name_ids.get());
        Self::set_text_resource(&controls.set_key_overwrite_text, Self::IDS_CONTINUE);
        self.show_prompt();
        true
    }
    pub fn get_group_keys(&self, group: i32) -> Vec<Rc<PreferenceKey>> {
        if (0..Self::KEY_GROUP_COUNT).contains(&group) {
            element(&self.key_groups, group)
        } else {
            Vec::new()
        }
    }
    pub fn get_shown_group_keys(&self) -> Vec<Rc<PreferenceKey>> {
        self.get_group_keys(self.shown_group.get())
    }
    pub fn choose_key_group(&self, index: i32) {
        self.shown_group.set(index);
        let controls = self.controls();
        let count = self.get_shown_group_keys().len() as i32;
        controls.keymap_scroll.set_scroll_position(0);
        controls.keymap_scroll.set_scroll_range(0, count - 1);
        for row_index in 0..Self::KEY_ROW_COUNT {
            let row = row_index as usize;
            let used = row_index < count;
            set_enabled(&controls.key_buttons[row], used);
            set_enabled(&controls.second_key_buttons[row], used);
            set_shown(&controls.command_texts[row], used);
            set_shown(&controls.key_texts[row], used);
            set_shown(&controls.second_key_texts[row], used);
        }
        self.fill_key_rows(0);
        set_shown(&controls.keymap_scroll, count > Self::KEY_ROW_COUNT);
        for text in &controls.group_texts {
            set_color(text, InterfaceColors::light_blue());
        }
        set_color(
            &controls.group_texts[index as usize],
            InterfaceColors::yellow(),
        );
    }
    pub fn show_key_map_page(&self) {
        if !self.choose_page(PreferencesButton::Keys) {
            return;
        }
        self.choose_key_group(0);
        let controls = self.controls();
        for row in 0..Self::KEY_ROW_COUNT as usize {
            controls.command_texts[row].show();
            controls.key_texts[row].show();
            controls.key_buttons[row].show();
            controls.second_key_texts[row].show();
            controls.second_key_buttons[row].show();
        }
        for frame in &controls.row_frames {
            frame.show();
        }
        for (text, button) in controls.group_texts.iter().zip(&controls.group_buttons) {
            text.show();
            button.show();
        }
        controls.keymap_primary_heading.show();
        controls.keymap_secondary_heading.show();
        let sensitivity = FloatConversion::float_to_int(
            applied_value(&PerformanceOptions::require_callback_ids_name(
                Self::IDS_OPTION_MOUSE_SENSITIVITY,
            )) * 100.0,
        );
        self.mouse_sensitivity_shown.set(sensitivity);
        controls
            .mouse_sensitivity_scroll
            .set_scroll_position(sensitivity);
        controls.mouse_sensitivity_text.show();
        controls.mouse_sensitivity_scroll.show();
        Self::show_page_frame(&controls, true);
        Self::set_text_resource(&controls.screen_title, Self::IDS_CONTROL_OPTIONS);
        self.hide_rows(false);
        controls.credits_message.hide();
    }
    pub fn show_interface_page(&self) {
        if self.choose_page(PreferencesButton::Interface) {
            self.show_option_page(Self::IDS_GENERAL_OPTIONS);
            self.find_resolutions();
        }
    }
    pub fn show_video_page(&self) {
        if self.choose_page(PreferencesButton::Video) {
            self.show_option_page(Self::IDS_PERFORMANCE_OPTIONS);
        }
    }
    pub fn show_audio_page(&self) {
        if self.choose_page(PreferencesButton::Audio) {
            self.show_option_page(Self::IDS_AUDIO_OPTIONS);
        }
    }
    pub fn show_credits_page(&self) {
        if !self.choose_page(PreferencesButton::Credits) {
            return;
        }
        let controls = self.controls();
        Self::set_text_resource(&controls.defaults_text, Self::IDS_REPLAY);
        self.credits_scroll_position.set(0.0);
        controls.credits_message.show();
        controls.defaults_button.show();
        controls.defaults_text.show();
        controls.screen_title.show();
        Self::set_text_resource(&controls.screen_title, Self::IDS_CREDITS);
        self.hide_rows(false);
    }
    pub fn hide_key_map_page(&self) {
        if self.page_change_pending() {
            return;
        }
        let controls = self.controls();
        for row in 0..Self::KEY_ROW_COUNT as usize {
            controls.command_texts[row].hide();
            controls.key_texts[row].hide();
            controls.second_key_texts[row].hide();
            controls.key_buttons[row].hide();
            controls.second_key_buttons[row].hide();
        }
        for frame in &controls.row_frames {
            frame.hide();
        }
        for (text, button) in controls.group_texts.iter().zip(&controls.group_buttons) {
            text.hide();
            button.hide();
        }
        controls.keymap_primary_heading.hide();
        controls.keymap_secondary_heading.hide();
        controls.keymap_scroll.hide();
        controls.mouse_sensitivity_text.hide();
        controls.mouse_sensitivity_scroll.hide();
        Self::show_page_frame(&controls, false);
        set_color(
            &controls.tab_texts[PreferencesButton::Keys.0 as usize],
            InterfaceColors::light_blue(),
        );
    }
    pub fn hide_interface_page(&self) {
        if self.page_change_pending() {
            return;
        }
        self.hide_option_page(PreferencesButton::Interface);
        let controls = self.controls();
        for toggle in &controls.option_toggles {
            toggle.button_control_base().enabled.set(true);
        }
    }
    pub fn hide_video_page(&self) {
        if self.page_change_pending() {
            return;
        }
        self.hide_option_page(PreferencesButton::Video);
        self.controls().option_static_bar.hide();
    }
    pub fn hide_audio_page(&self) {
        if self.page_change_pending() {
            return;
        }
        self.hide_option_page(PreferencesButton::Audio);
    }
    pub fn tab_center(&self, tab: i32, center: &mut Point) -> bool {
        let controls = self.controls();
        let buttons = [
            &controls.keymap_button,
            &controls.interface_button,
            &controls.video_button,
            &controls.audio_button,
        ];
        if tab < 0 || tab >= buttons.len() as i32 {
            return false;
        }
        MouseRay::world_to_pixel(
            buttons[tab as usize].mouse_area_transform().translation,
            center,
        )
    }
    pub fn press_button(&self) {
        let button = self.pressed_button.get();
        if !matches!(
            button,
            PreferencesButton::Accept | PreferencesButton::Close | PreferencesButton::Account
        ) {
            InterfaceSound::play_or_restart(InterfaceSoundId::WindowOpen);
            InterfaceSound::play_or_restart(InterfaceSoundId::NavMapExpand);
        }
        match button {
            PreferencesButton::Keys => self.show_key_map_page(),
            PreferencesButton::Interface => self.show_interface_page(),
            PreferencesButton::Video => self.show_video_page(),
            PreferencesButton::Audio => self.show_audio_page(),
            PreferencesButton::Credits => self.show_credits_page(),
            PreferencesButton::Accept | PreferencesButton::Account => {
                if !self.in_game.get() {
                    self.sliding_out.set(true);
                    self.tab_slide.set(0.0);
                    let controls = self.controls();
                    for button in [
                        &controls.keymap_button,
                        &controls.interface_button,
                        &controls.video_button,
                        &controls.audio_button,
                        &controls.main_menu_button,
                    ] {
                        button.button_control_base().enabled.set(false);
                    }
                    Self::hide_shown_page(&self.rc());
                    PerformanceOptions::save(Self::PERF_OPTIONS_FILE);
                    return;
                }
                self.closed.set(true);
                NeuroNetPause::resume(self.mouse_shown_before_pause.get());
                WindowManager::set_neuro_net_dialog_open(false);
                PerformanceOptions::save(Self::PERF_OPTIONS_FILE);
                WindowManager::destroy(Some(&self.window3d_rc()));
            }
            PreferencesButton::Close => {
                self.closed.set(true);
                WindowManager::set_neuro_net_dialog_open(false);
                if self.in_game.get() {
                    NeuroNetPause::resume(self.mouse_shown_before_pause.get());
                    PerformanceOptions::save(Self::PERF_OPTIONS_FILE);
                    WindowManager::destroy(Some(&self.window3d_rc()));
                }
            }
            _ => {}
        }
    }
    pub fn read_key_groups(&self, file: &str) {
        for keys in self.key_groups.borrow_mut().iter_mut() {
            keys.clear();
        }
        let mut ini = IniReader::new();
        if !ini.open(&DataFolder::path(file)) {
            Log::error(&format!("Could not open {file}"));
            return;
        }
        let mut group = -1;
        while ini.read_header() {
            if ini.is_header("Group") {
                group = -1;
                while ini.read_value() {
                    if ini.is_value("group_num") {
                        group = ini.get_int(0);
                    }
                }
                if group == 1 {
                    let key = PreferenceKey::new();
                    key.first_key.key.set(KeyMap::KEY_BUTTON0);
                    key.bound_keys.set(BoundKeys::FirstKeyOnly);
                    key.name_ids.set(Self::IDS_SELECT_MOVE);
                    key.description_ids.set(Self::IDS_SELECT_MOVE_INFO);
                    self.key_groups.borrow_mut()[1].push(key);
                }
            }
            if ini.is_header("Key") {
                let mut command_id = UserCommand::Blank;
                while ini.read_value() {
                    if ini.is_value("id") {
                        let name = ini.value();
                        if Numbers::parse_clamped_int(&name) != -1 {
                            if let Some(command) = KeyMap::find_command_name(Some(&name)) {
                                command_id = command.id.get();
                            }
                        } else {
                            command_id = UserCommand::Blank;
                        }
                    }
                }
                self.add_key_row(command_id, group);
            }
        }
        ini.close();
    }
    pub fn add_key_row(&self, command_id: UserCommand, group: i32) {
        if !(0..=3).contains(&group) {
            return;
        }
        let key = PreferenceKey::new();
        let mut name_ids = StringId::Invalid;
        let mut description_ids = StringId::Invalid;
        key.changeable.set(true);
        if command_id.0 >= 0 {
            key.bound_keys
                .set(if !KeyMap::get_key(command_id, &key.first_key) {
                    BoundKeys::None
                } else if KeyMap::get_alt_key(command_id, &key.second_key) {
                    BoundKeys::Both
                } else {
                    BoundKeys::FirstKeyOnly
                });
            if let Some(command) = KeyMap::find_command(command_id) {
                if command.ids_name.get() != StringId::None {
                    name_ids = command.ids_name.get();
                    if command_id == UserCommand::Pause {
                        key.changeable.set(false);
                    }
                }
                if command.ids_info.get() != StringId::None {
                    description_ids = command.ids_info.get();
                }
            }
            key.command_id.set(command_id);
        } else {
            key.bound_keys.set(BoundKeys::NoCommand);
            key.command_id.set(UserCommand::None);
        }
        key.name_ids.set(name_ids);
        key.description_ids.set(description_ids);
        if group < Self::KEY_GROUP_COUNT {
            self.key_groups.borrow_mut()[group as usize].push(key);
        }
    }
    pub fn fill_key_rows(&self, first_key: i32) {
        let keys = self.get_shown_group_keys();
        if first_key as u32 as u64 > (keys.len() as u64).wrapping_sub(Self::KEY_ROW_COUNT as u64) {
            return;
        }
        let controls = self.controls();
        for row_index in 0..Self::KEY_ROW_COUNT {
            let Some(key) = keys.get(first_key.wrapping_add(row_index) as u32 as usize) else {
                continue;
            };
            let row = row_index as usize;
            let (first_text, second_text) =
                (&controls.key_texts[row], &controls.second_key_texts[row]);
            set_color(&controls.command_texts[row], InterfaceColors::light_blue());
            controls.key_buttons[row]
                .wire_static_control_base()
                .sides
                .set(FrameSides::left_and_right());
            let color = if key.changeable.get() {
                InterfaceColors::light_blue()
            } else {
                InterfaceColors::gray()
            };
            set_color(first_text, color);
            set_color(second_text, color);
            let mut name = String::new();
            match key.bound_keys.get() {
                BoundKeys::FirstKeyOnly => {
                    KeyMap::get_key_name(&key.first_key, &mut name, 256);
                    first_text.set_text(Some(&name));
                    second_text.set_text(Some(if key.changeable.get() { "" } else { &name }));
                }
                BoundKeys::Both => {
                    KeyMap::get_key_name(&key.first_key, &mut name, 256);
                    first_text.set_text(Some(&name));
                    KeyMap::get_key_name(&key.second_key, &mut name, 256);
                    second_text.set_text(Some(&name));
                }
                _ => {
                    first_text.set_text(Some(""));
                    second_text.set_text(Some(""));
                }
            }
            if is_listed(key.name_ids.get()) {
                Self::set_text_resource(&controls.command_texts[row], key.name_ids.get());
            } else {
                controls.command_texts[row].replace_text(Some(""));
            }
        }
    }
    pub fn await_key(&self, row: i32, second_key: bool) {
        let key = self.get_shown_group_keys()[row as usize].clone();
        if key.bound_keys.get() == BoundKeys::NoCommand || !key.changeable.get() {
            return;
        }
        self.awaiting_key.set(true);
        WindowManager::set_capture_window3d(self.window3d_rc());
        self.awaited_key_row.copy_from(&key);
        let controls = self.controls();
        Self::set_text_resource(&controls.set_key_top_text, Self::IDS_PRESS_NEW_KEY_FOR);
        Self::set_text_resource(&controls.set_key_middle_text, key.name_ids.get());
        Self::set_text_resource(&controls.set_key_overwrite_text, Self::IDS_CLEAR);
        Self::set_text_resource(&controls.set_key_cancel_text, ResourceStrings::IDS_CANCEL);
        self.hide_rows(true);
        controls.set_key_frame.show();
        controls.set_key_top_text.show();
        controls.set_key_middle_text.show();
        controls.set_key_cancel_button.show();
        controls.set_key_cancel_text.show();
        self.awaiting_second_key.set(second_key);
        let bound = if second_key {
            key.bound_keys.get() == BoundKeys::Both
        } else {
            key.bound_keys.get() != BoundKeys::None
        };
        if bound {
            controls.set_key_overwrite_button.show();
            controls.set_key_overwrite_text.show();
        }
    }
    pub fn read_options(&self, file: &str) -> bool {
        let mut ini = IniReader::new();
        let opened = ini.open(&DataFolder::path(file));
        if !opened {
            Log::error(&format!("Could not open {file}"));
        }
        let apply = self.apply_options_when_read.get();
        let pages = [
            ("Interface", &self.interface_options),
            ("Audio", &self.audio_options),
            ("Video", &self.video_options),
        ];
        while opened && ini.read_header() {
            for (name, options) in pages {
                if ini.is_header(name) {
                    while ini.read_value() {
                        if ini.is_value("option") {
                            let option = PreferenceOption::new();
                            option.read(&mut ini, apply);
                            if !Self::REMOVED_OPTIONS.contains(&option.ids.get()) {
                                options.borrow_mut().push(option);
                            }
                        }
                    }
                }
            }
        }
        self.add_master_volume(apply);
        self.add_camera_speed();
        self.take_mouse_sensitivity();
        self.add_window_mode();
        self.add_anti_aliasing();
        self.add_interface_bounds();
        self.add_intro_movies();
        self.add_network_quality();
        self.move_difficulty();
        for (_, options) in pages {
            let mut options = options.borrow_mut();
            while options.len() <= Self::OPTION_ROW_COUNT as usize {
                options.push(PreferenceOption::new());
            }
        }
        let run_in_background = PreferenceOption::new();
        run_in_background
            .ids
            .set(PerformanceOptions::RUN_IN_BACKGROUND_TEXT_ID);
        run_in_background
            .tool_tip_ids
            .set(PerformanceOptions::RUN_IN_BACKGROUND_TIP_TEXT_ID);
        run_in_background.default_percent.set(100);
        if apply
            && let Some(callback) =
                PerformanceOptions::find_callback_ids_name(run_in_background.ids.get())
        {
            callback
                .performance_options_callback_class_base()
                .value
                .set(run_in_background.default_percent.get() as f32 * 0.01);
        }
        let row = Self::OPTION_ROW_COUNT as usize;
        self.video_options.borrow_mut().splice(
            row..row,
            [run_in_background, Self::performance_metrics_option()],
        );
        if !opened {
            return false;
        }
        ini.close();
        if apply {
            PerformanceOptions::apply_all();
        }
        true
    }
    fn take_mouse_sensitivity(&self) {
        let mut options = self.interface_options.borrow_mut();
        let Some(row) = options
            .iter()
            .position(|option| option.ids.get() == Self::IDS_OPTION_MOUSE_SENSITIVITY)
        else {
            return;
        };
        *self.mouse_sensitivity.borrow_mut() = Some(options.remove(row));
        if row > 0
            && options[row - 1].name_only.get()
            && options
                .get(row)
                .is_some_and(|option| option.ids.get() == StringId::Invalid)
        {
            options.drain(row - 1..=row);
        }
    }
    fn add_camera_speed(&self) {
        let speed = PreferenceOption::new();
        speed.ids.set(Self::IDS_OPTION_CAMERA_SPEED);
        speed.tool_tip_ids.set(Self::IDS_OPTION_CAMERA_SPEED_TIP);
        speed.default_percent.set(CameraSpeed::default().percent());
        speed.is_slider.set(true);
        let mut options = self.interface_options.borrow_mut();
        let row = options
            .iter()
            .position(|option| option.ids.get() == Self::IDS_OPTION_MOUSE_SENSITIVITY)
            .map_or(options.len(), |row| row + 1);
        options.insert(row, speed);
    }
    fn camera_speed_text(share: f32) -> String {
        format!("{:.2}", CameraSpeed::from_share(share).scale())
    }
    fn set_mouse_sensitivity(&self, percent: i32) {
        self.controls()
            .mouse_sensitivity_scroll
            .set_scroll_position(percent);
        self.set_slider_option(Self::IDS_OPTION_MOUSE_SENSITIVITY, percent, -1);
    }
    fn add_window_mode(&self) {
        let window_mode = PreferenceOption::new();
        window_mode.ids.set(Self::IDS_OPTION_WINDOW_MODE);
        window_mode
            .tool_tip_ids
            .set(Self::IDS_OPTION_WINDOW_MODE_TIP);
        window_mode.is_slider.set(true);
        let mut options = self.interface_options.borrow_mut();
        match options
            .iter()
            .position(|option| option.ids.get() == Self::IDS_OPTION_RESOLUTION)
        {
            Some(row) if cfg!(target_arch = "wasm32") => options[row] = window_mode,
            Some(row) => options.insert(row + 1, window_mode),
            None => options.push(window_mode),
        }
    }
    fn add_anti_aliasing(&self) {
        let anti_aliasing = PreferenceOption::new();
        anti_aliasing.ids.set(Self::IDS_OPTION_ANTI_ALIASING);
        anti_aliasing
            .tool_tip_ids
            .set(Self::IDS_OPTION_ANTI_ALIASING_TIP);
        anti_aliasing.is_slider.set(true);
        let mut options = self.interface_options.borrow_mut();
        let display = [Self::IDS_OPTION_RESOLUTION, Self::IDS_OPTION_WINDOW_MODE];
        let row = options
            .iter()
            .position(|option| display.contains(&option.ids.get()))
            .map_or(options.len(), |row| row + 1);
        options.insert(row, anti_aliasing);
    }
    fn add_interface_bounds(&self) {
        let width = PreferenceOption::new();
        width.ids.set(Self::IDS_OPTION_INTERFACE_WIDTH);
        width.tool_tip_ids.set(Self::IDS_OPTION_INTERFACE_WIDTH_TIP);
        width.is_slider.set(true);
        width
            .default_percent
            .set(InterfaceWidth::default().percent());
        let confine = PreferenceOption::new();
        confine.ids.set(Self::IDS_OPTION_CONFINE_TARGET_MARKERS);
        confine
            .tool_tip_ids
            .set(Self::IDS_OPTION_CONFINE_TARGET_MARKERS_TIP);
        confine.default_percent.set(0);
        let mut options = self.interface_options.borrow_mut();
        let display = [
            Self::IDS_OPTION_RESOLUTION,
            Self::IDS_OPTION_WINDOW_MODE,
            Self::IDS_OPTION_ANTI_ALIASING,
        ];
        let row = options
            .iter()
            .rposition(|option| display.contains(&option.ids.get()))
            .map_or(options.len(), |row| row + 1);
        options.splice(row..row, [width, confine]);
    }
    fn add_intro_movies(&self) {
        let movies = PreferenceOption::new();
        movies.ids.set(Self::IDS_OPTION_INTRO_MOVIES);
        movies.tool_tip_ids.set(Self::IDS_OPTION_INTRO_MOVIES_TIP);
        movies.default_percent.set(100);
        self.interface_options.borrow_mut().push(movies);
    }
    fn add_network_quality(&self) {
        let quality = PreferenceOption::new();
        quality.ids.set(Self::IDS_OPTION_NETWORK_QUALITY);
        quality
            .tool_tip_ids
            .set(Self::IDS_OPTION_NETWORK_QUALITY_TIP);
        quality
            .default_percent
            .set(NetworkQuality::default().index() as i32);
        quality.is_slider.set(true);
        self.interface_options.borrow_mut().push(quality);
    }
    fn move_difficulty(&self) {
        let mut options = self.video_options.borrow_mut();
        if let Some(row) = options
            .iter()
            .position(|option| option.ids.get() == Self::IDS_OPTION_DIFFICULTY)
        {
            self.interface_options
                .borrow_mut()
                .push(options.remove(row));
        }
    }
    fn performance_metrics_option() -> Rc<PreferenceOption> {
        let metrics = PreferenceOption::new();
        metrics.ids.set(Self::IDS_OPTION_PERFORMANCE_METRICS);
        metrics
            .tool_tip_ids
            .set(Self::IDS_OPTION_PERFORMANCE_METRICS_TIP);
        metrics.default_percent.set(0);
        metrics.is_slider.set(true);
        metrics
    }
    fn add_master_volume(&self, apply: bool) {
        let master = PreferenceOption::new();
        master.ids.set(Self::IDS_OPTION_MASTER_VOLUME);
        master.tool_tip_ids.set(Self::IDS_OPTION_MASTER_VOLUME_TIP);
        master.is_slider.set(true);
        let mut options = self.audio_options.borrow_mut();
        let first_row = options
            .iter()
            .take_while(|option| option.name_only.get())
            .count();
        options.insert(first_row, master);
        for option in options.iter() {
            let ids = option.ids.get();
            if matches!(
                ids,
                Self::IDS_OPTION_MASTER_VOLUME
                    | Self::IDS_OPTION_VOICE_VOLUME
                    | Self::IDS_OPTION_SOUND_EFFECTS_VOLUME
                    | Self::IDS_OPTION_MUSIC_VOLUME
            ) {
                option.default_percent.set(Self::VOLUME_DEFAULT_PERCENT);
                if apply && let Some(callback) = PerformanceOptions::find_callback_ids_name(ids) {
                    callback
                        .performance_options_callback_class_base()
                        .value
                        .set(Self::VOLUME_DEFAULT_PERCENT as f32 * 0.01);
                }
            }
        }
    }
    pub fn set_options_to_defaults(&self, detail_percent: i32) {
        for options in [
            &self.interface_options,
            &self.audio_options,
            &self.video_options,
        ] {
            for option in current(options) {
                if option.default_percent.get() == -1 {
                    continue;
                }
                if option.is_slider.get() {
                    self.set_slider_option(option.ids.get(), option.default_percent.get(), -1);
                } else {
                    self.set_check_option(option.ids.get(), option.default_percent.get(), -1);
                }
            }
        }
        if let Some(option) = current(&self.mouse_sensitivity) {
            self.set_slider_option(option.ids.get(), option.default_percent.get(), -1);
        }
        self.set_slider_option(Self::IDS_OPTION_GRAPHICS_DETAIL, detail_percent, -1);
        PerformanceOptions::require_callback("advanced_graphics").set_value(0.0);
    }
    pub fn page_options(&self) -> Option<Vec<Rc<PreferenceOption>>> {
        match self.shown_page.get() {
            PreferencesButton::Interface => Some(current(&self.interface_options)),
            PreferencesButton::Video => Some(current(&self.video_options)),
            PreferencesButton::Audio => Some(current(&self.audio_options)),
            _ => None,
        }
    }
    pub fn offered_option_count(&self) -> i32 {
        let Some(options) = self.page_options() else {
            return 0;
        };
        options
            .iter()
            .rposition(|option| is_listed(option.ids.get()))
            .map_or(0, |last| last as i32 + 1)
    }
    pub fn scroll_options(&self, first_option: i32) {
        let offered_count = self.offered_option_count();
        let last_first_option = (offered_count - Self::OPTION_ROW_COUNT).max(0);
        self.first_shown_option
            .set(first_option.clamp(0, last_first_option));
        let controls = self.controls();
        controls
            .options_scroll
            .set_scroll_range(0, (offered_count - 1).max(0));
        controls
            .options_scroll
            .set_scroll_position(self.first_shown_option.get());
        set_shown(&controls.options_scroll, last_first_option > 0);
        if self.shown_page.get() == PreferencesButton::Video {
            set_shown(
                &controls.option_static_bar,
                self.first_shown_option.get() <= 0,
            );
        }
        self.layout_rows(StringId::Invalid);
    }
    pub fn read_row_values(&self) {
        if self.apply_options_when_read.get() {
            return;
        }
        let controls = self.controls();
        let count = self.offered_option_count();
        let mut values = vec![-1.0; count as usize];
        for option_index in 0..count {
            let row_index = option_index - self.first_shown_option.get();
            let option = Self::get_page_option(&self.rc(), row_index);
            values[option_index as usize] = if option.name_only.get() {
                -1.0
            } else if !(0..Self::OPTION_ROW_COUNT).contains(&row_index) {
                Self::get_option_row_value(&option)
            } else if option.is_slider.get() {
                controls
                    .row_scroll(row_index as usize, option.ids.get())
                    .get_scroll_position() as u32 as f32
            } else if controls.option_toggles[row_index as usize].state.get() {
                1.0
            } else {
                0.0
            };
        }
        *self.option_values_when_shown.borrow_mut() = values;
        Self::stop_test_sounds();
    }
    pub fn restore_row_values(&self) {
        if self.apply_options_when_read.get() {
            return;
        }
        let controls = self.controls();
        let count = self.option_values_when_shown.borrow().len() as i32;
        for option_index in 0..count {
            let row_index = option_index - self.first_shown_option.get();
            let option = Self::get_page_option(&self.rc(), row_index);
            let ids = option.ids.get();
            let shown_value = element(&self.option_values_when_shown, option_index);
            if option.name_only.get() {
                continue;
            }
            if !(0..Self::OPTION_ROW_COUNT).contains(&row_index) {
                if ids != Self::IDS_OPTION_RESOLUTION
                    && Self::get_option_row_value(&option) != shown_value
                {
                    if option.is_slider.get() {
                        self.set_slider_option(ids, FloatConversion::float_to_int(shown_value), -1);
                    } else {
                        self.set_check_option(ids, FloatConversion::float_to_int(shown_value), -1);
                    }
                }
                continue;
            }
            let row = row_index as usize;
            if option.is_slider.get() {
                if ids == Self::IDS_OPTION_RESOLUTION {
                    if (self.display_size.get() != self.chosen_size.get()
                        || self.display_is32_bit.get() != self.chosen_is32_bit.get())
                        && let Some(position) = self.resolution_position(
                            self.display_size.get(),
                            self.display_is32_bit.get(),
                        )
                    {
                        self.set_slider_option(Self::IDS_OPTION_RESOLUTION, position, row_index);
                    }
                } else if controls.row_scroll(row, ids).get_scroll_position() as u32 as f32
                    != shown_value
                {
                    let value = FloatConversion::float_to_int(shown_value);
                    controls.row_scroll(row, ids).set_scroll_position(value);
                    self.set_slider_option(ids, value, row_index);
                }
            } else if controls.option_toggle_texts[row]
                .window3d_base()
                .visible
                .get()
            {
                let enabled = shown_value >= 0.999;
                controls.option_toggles[row].state.set(enabled);
                self.set_check_option(ids, if enabled { 0 } else { 1 }, row_index);
            }
        }
        Self::stop_test_sounds();
    }
    pub fn layout_rows(&self, ids: StringId) {
        let applying = self.apply_options_when_read.get();
        let shift = if self.offered_option_count() > Self::OPTION_ROW_COUNT {
            Self::SCROLLED_ROW_SHIFT
        } else {
            0.0
        };
        if !applying {
            let controls = self.controls();
            controls.option_scrolls[0].set_size(0.24, 0.014);
            controls.option_texts[0].set_font_nickname(Some("SubHeader"));
            controls.option_texts[0].set_width(0.215);
        }
        for row_index in 0..Self::OPTION_ROW_COUNT {
            let row = row_index as usize;
            if !applying {
                self.controls().option_toggles[row]
                    .button_control_base()
                    .enabled
                    .set(true);
            }
            let option = Self::get_page_option(&self.rc(), row_index);
            let option_ids = option.ids.get();
            let disabled = match option_ids {
                Self::IDS_OPTION_ENVIRONMENT_MAPS => {
                    !RenderHost::pipeline().borrow().abilities().cube_maps()
                }
                Self::IDS_OPTION_DITHER => ClientConfig::current().display.color_bpp.get() == 32,
                _ => false,
            };
            if ids != StringId::Invalid && ids != option_ids {
                continue;
            }
            let controls = self.controls();
            let text = &controls.option_texts[row];
            let small_text = &controls.option_small_texts[row];
            let scroll = &controls.option_scrolls[row];
            scroll.set_scroll_range(0, 100);
            controls.option_title_texts[row].hide();
            controls.hide_option_row(row);
            controls.shift_option_row(row, shift);
            if option_ids == StringId::Invalid {
                text.hide();
                continue;
            }
            if option.name_only.get() {
                text.hide();
                Self::set_text_resource(&controls.option_title_texts[row], option_ids);
                controls.option_title_texts[row].show();
                continue;
            }
            if disabled {
                text.hide();
                continue;
            }
            self.gray_option_row(row_index);
            text.show();
            Self::set_text_resource(text, option_ids);
            let callback = PerformanceOptions::find_callback_ids_name(option_ids);
            if let Some(callback) = &callback {
                let applied = applied_value(callback);
                if option.is_slider.get() {
                    scroll.set_scroll_position(FloatConversion::float_to_int(applied * 100.0));
                    scroll.show();
                } else {
                    controls.show_toggle(row, applied > 0.999);
                }
            }
            match option_ids {
                Self::IDS_OPTION_GAMMA => {
                    if let Some(callback) = &callback {
                        small_text.replace_text(Some(&format!("{:.2}", applied_value(callback))));
                        small_text.show();
                    }
                }
                Self::IDS_OPTION_CAMERA_SPEED => {
                    if let Some(callback) = &callback {
                        small_text
                            .replace_text(Some(&Self::camera_speed_text(applied_value(callback))));
                        small_text.show();
                    }
                }
                Self::IDS_OPTION_RESOLUTION => self.layout_resolution_row(&controls, row),
                Self::IDS_OPTION_APPLY_DISPLAY => {
                    let button = &controls.option_small_buttons[row];
                    let button_text = &controls.option_small_button_texts[row];
                    button.show();
                    button_text.show();
                    Self::set_text_resource(button_text, Self::IDS_APPLY);
                    let unchanged = self.display_unchanged();
                    set_color(
                        button_text,
                        if unchanged {
                            InterfaceColors::gray()
                        } else {
                            InterfaceColors::light_blue()
                        },
                    );
                    button.wire_static_control_base().has_color.set(unchanged);
                    set_enabled(button, !unchanged);
                }
                Self::IDS_OPTION_WINDOW_MODE => {
                    let mode = self.chosen_window_mode.get();
                    controls.show_choice(
                        row,
                        WindowMode::OFFERED.len(),
                        Self::window_mode_position(mode),
                        &Self::window_mode_name(mode),
                    );
                }
                Self::IDS_OPTION_ANTI_ALIASING => {
                    let anti_aliasing = self.chosen_anti_aliasing.get();
                    controls.show_choice(
                        row,
                        Self::offered_anti_aliasing().len(),
                        Self::anti_aliasing_position(anti_aliasing),
                        &Self::anti_aliasing_name(anti_aliasing),
                    );
                }
                Self::IDS_OPTION_PERFORMANCE_METRICS => {
                    let metrics = PerformanceMetrics::current();
                    controls.show_choice(
                        row,
                        PerformanceMetrics::ALL.len(),
                        metrics.index() as i32,
                        &Self::performance_metrics_name(metrics),
                    );
                }
                Self::IDS_OPTION_NETWORK_QUALITY => {
                    let quality = PerformanceOptions::network_quality();
                    controls.show_choice(
                        row,
                        NetworkQuality::ALL.len(),
                        quality.index() as i32,
                        &Self::network_quality_name(quality),
                    );
                }
                Self::IDS_OPTION_DIFFICULTY => {
                    let scale =
                        applied_value(&PerformanceOptions::require_callback_ids_name(option_ids));
                    scroll.set_scroll_range(0, 3);
                    scroll.set_scroll_position(FloatConversion::float_to_int(scale * 2.0));
                    scroll.show();
                    small_text.replace_text(Some(&Self::difficulty_name(
                        FloatConversion::float_to_int(scale * 2.0),
                    )));
                    small_text.show();
                }
                Self::IDS_OPTION_GRAPHICS_DETAIL => {
                    scroll.set_size(0.353 + shift, 0.018);
                    scroll.move_to(Vec3::new(-0.11, 0.0, 0.0));
                    if !self.spreading_detail.get() {
                        let applied = applied_value(&PerformanceOptions::require_callback(
                            "general_graphics",
                        ));
                        scroll.set_scroll_position(FloatConversion::float_to_int(applied * 100.0));
                    }
                    scroll.show();
                    text.set_width(0.185);
                    text.set_font_nickname(Some("PageHeader"));
                }
                _ => {
                    if callback.is_none() {
                        text.hide();
                        Self::set_text_resource(text, option_ids);
                        text.show();
                    }
                }
            }
        }
    }
    pub fn set_slider_option(&self, ids: StringId, value: i32, row: i32) {
        if ids == Self::IDS_OPTION_ENVIRONMENT_MAPS
            && !RenderHost::pipeline().borrow().abilities().cube_maps()
        {
            return;
        }
        if ids != Self::IDS_OPTION_DIFFICULTY
            && let Some(option) = PerformanceOptions::find_callback_ids_name(ids)
        {
            let percent = value as f32 * 0.01;
            option.set_value(percent);
            let followers: &[StringId] = match ids {
                Self::IDS_OPTION_SOUND_EFFECTS_VOLUME => &[Self::IDS_OPTION_INTERFACE_VOLUME],
                Self::IDS_OPTION_MUSIC_VOLUME => &[Self::IDS_OPTION_AMBIENT_VOLUME],
                Self::IDS_OPTION_ASTEROIDS => {
                    &[Self::IDS_OPTION_NEBULA, Self::IDS_OPTION_SUN_EFFECT]
                }
                _ => &[],
            };
            for &follower in followers {
                PerformanceOptions::require_callback_ids_name(follower).set_value(percent);
            }
        }
        match ids {
            Self::IDS_OPTION_DIFFICULTY => {
                let scale = value as f32 * 0.5;
                if PerformanceOptions::get_enum_option(
                    PerformanceOptionsEnumOptionType::DifficultyScale,
                ) != scale
                {
                    PerformanceOptions::require_callback_ids_name(ids).set_value(scale);
                    if ClientMain::has_server() && Player::client_id() != ClientId::none() {
                        ClientMain::server().request_difficulty_scale(scale, Player::client_id());
                    }
                }
                if row >= 0 {
                    self.controls().option_small_texts[row as usize]
                        .replace_text(Some(&Self::difficulty_name(value)));
                }
            }
            Self::IDS_OPTION_SOUND_EFFECTS_VOLUME | Self::IDS_OPTION_MASTER_VOLUME if row >= 0 => {
                InterfaceSound::play_looped(InterfaceSoundId::EffectsTest)
            }
            Self::IDS_OPTION_MUSIC_VOLUME if row >= 0 => {
                let mut music = None;
                if !Sound::get_music(&mut music) {
                    InterfaceSound::play_looped(InterfaceSoundId::MusicTest);
                } else if let Some(music) = music {
                    music.release();
                }
            }
            Self::IDS_OPTION_RESOLUTION => {
                let Some(mode) = usize::try_from(value)
                    .ok()
                    .and_then(|index| self.resolutions.borrow().get(index).copied())
                else {
                    return;
                };
                self.chosen_size.set((mode.width, mode.height));
                self.chosen_is32_bit.set(mode.bits_per_pixel == 32);
                let mut text = String::new();
                Self::format_resolution(
                    &mut text,
                    mode.width,
                    mode.height,
                    true,
                    self.chosen_is32_bit.get(),
                );
                self.show_chosen(row, value, &text);
            }
            Self::IDS_OPTION_WINDOW_MODE => {
                if let Some(&mode) = WindowMode::OFFERED.get(value.max(0) as usize) {
                    self.chosen_window_mode.set(mode);
                    self.show_chosen(row, value, &Self::window_mode_name(mode));
                    let resolution_row =
                        Self::find_interface_row(&self.rc(), Self::IDS_OPTION_RESOLUTION);
                    if row >= 0 && resolution_row >= 0 {
                        self.gray_option_row(resolution_row);
                    }
                }
            }
            Self::IDS_OPTION_ANTI_ALIASING => {
                if let Some(&anti_aliasing) =
                    Self::offered_anti_aliasing().get(value.max(0) as usize)
                {
                    self.chosen_anti_aliasing.set(anti_aliasing);
                    self.show_chosen(row, value, &Self::anti_aliasing_name(anti_aliasing));
                }
            }
            Self::IDS_OPTION_PERFORMANCE_METRICS => {
                if let Some(&metrics) = PerformanceMetrics::ALL.get(value.max(0) as usize) {
                    PerformanceOptions::require_callback(PerformanceOptions::PERFORMANCE_METRICS)
                        .set_value(metrics.value());
                    self.show_chosen(row, value, &Self::performance_metrics_name(metrics));
                }
            }
            Self::IDS_OPTION_NETWORK_QUALITY => {
                if let Some(&quality) = NetworkQuality::ALL.get(value.max(0) as usize) {
                    PerformanceOptions::require_callback(PerformanceOptions::NETWORK_QUALITY)
                        .set_value(quality.value());
                    self.show_chosen(row, value, &Self::network_quality_name(quality));
                }
            }
            Self::IDS_OPTION_GAMMA if row >= 0 => {
                self.controls().option_small_texts[row as usize]
                    .replace_text(Some(&format!("{:.2}", value as f32 * 0.01)));
            }
            Self::IDS_OPTION_CAMERA_SPEED if row >= 0 => {
                self.controls().option_small_texts[row as usize]
                    .replace_text(Some(&Self::camera_speed_text(value as f32 * 0.01)));
            }
            Self::IDS_OPTION_VOICE_VOLUME if row >= 0 => {
                InterfaceSound::play_looped(InterfaceSoundId::VoiceTest)
            }
            Self::IDS_OPTION_AMBIENT_VOLUME if row >= 0 => {
                InterfaceSound::play_looped(InterfaceSoundId::AmbianceTest)
            }
            Self::IDS_OPTION_INTERFACE_VOLUME if row >= 0 => {
                InterfaceSound::play_looped(InterfaceSoundId::InterfaceTest)
            }
            Self::IDS_OPTION_GRAPHICS_DETAIL => self.spread_detail(value),
            _ => {}
        }
        self.update_changed(StringId::Invalid, -1.0);
    }
    pub fn set_resolution(
        &self,
        size: (u32, u32),
        is32_bit: bool,
        window_mode: WindowMode,
        anti_aliasing: AntiAliasing,
    ) -> bool {
        let mode = ClientConfig::current().display.as_ref().duplicate();
        mode.window_mode.set(window_mode);
        mode.anti_aliasing.set(anti_aliasing);
        mode.width.set(size.0);
        mode.height.set(size.1);
        mode.color_bpp.set(if is32_bit { 32 } else { 16 });
        if !self.in_game.get() {
            BaseSupport::refresh_view();
        }
        if mode.width.get() > 0 && mode.height.get() > 0 {
            DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
            self.confirm_seconds_left.set(Self::CONFIRM_DURATION);
            return true;
        }
        false
    }
    pub fn set_check_option(&self, ids: StringId, value: i32, row: i32) {
        if ids == Self::IDS_OPTION_ENVIRONMENT_MAPS
            && !RenderHost::pipeline().borrow().abilities().cube_maps()
        {
            return;
        }
        let value = i32::from(value > 0);
        if let Some(option) = PerformanceOptions::find_callback_ids_name(ids) {
            option.set_value(value as f32);
            if !self.apply_options_when_read.get() && row >= 0 {
                Self::set_text_resource(
                    &self.controls().option_toggle_texts[row as usize],
                    if value != 0 {
                        Self::IDS_ENABLED
                    } else {
                        Self::IDS_DISABLED
                    },
                );
            }
        }
        if ids == Self::IDS_OPTION_APPLY_DISPLAY {
            if self.apply_chosen_display() {
                self.confirming_display.set(true);
                let controls = self.controls();
                controls
                    .set_key_top_text
                    .set_text(Some(&ResourceStrings::load(Self::IDS_KEEP_SETTINGS, 64)));
                controls
                    .set_key_middle_text
                    .set_text(Some(&ResourceStrings::load(Self::IDS_REVERTING_IN, 64)));
                self.show_prompt();
                for text in &controls.option_texts {
                    text.set_clickable(false);
                }
            } else {
                self.layout_rows(StringId::Invalid);
            }
        }
        self.update_changed(ids, value as f32);
    }
    pub fn update_changed(&self, ids: StringId, value: f32) {
        if self.apply_options_when_read.get() {
            return;
        }
        let controls = self.controls();
        let mut changed = !self.display_unchanged();
        let count = self.option_values_when_shown.borrow().len() as i32;
        for option_index in 0..count {
            if changed {
                break;
            }
            let row_index = option_index - self.first_shown_option.get();
            let option = Self::get_page_option(&self.rc(), row_index);
            let shown_value = element(&self.option_values_when_shown, option_index);
            if option.name_only.get() {
                continue;
            }
            let is_resolution = option.ids.get() == Self::IDS_OPTION_RESOLUTION;
            if !(0..Self::OPTION_ROW_COUNT).contains(&row_index) {
                changed = !is_resolution && Self::get_option_row_value(&option) != shown_value;
                continue;
            }
            if option.is_slider.get() {
                if !is_resolution {
                    let position = controls
                        .row_scroll(row_index as usize, option.ids.get())
                        .get_scroll_position() as u32 as f32;
                    changed = FloatConversion::float_to_int(shown_value)
                        != FloatConversion::float_to_int(position);
                }
                continue;
            }
            let toggle = &controls.option_toggles[row_index as usize];
            if !toggle.window3d_base().visible.get() {
                continue;
            }
            changed = if option.ids.get() == ids {
                shown_value == value
            } else {
                (toggle.state.get() as i32) as f32 != shown_value
            };
        }
        self.set_changed(changed);
    }
    pub fn set_changed(&self, changed: bool) {
        self.page_changed.set(changed);
        let controls = self.controls();
        set_color(
            &controls.cancel_text,
            if changed {
                InterfaceColors::light_blue()
            } else {
                InterfaceColors::gray()
            },
        );
        controls
            .cancel_button
            .wire_static_control_base()
            .has_color
            .set(!changed);
        set_enabled(&controls.cancel_button, changed);
    }
    pub fn show_row_tip(&self, row: i32) {
        let page = self.shown_page.get();
        if page == PreferencesButton::Keys {
            let first_shown_key = self.controls().keymap_scroll.get_scroll_position();
            if (0..Self::KEY_GROUP_COUNT).contains(&self.shown_group.get()) {
                let description_ids = self.get_shown_group_keys()[(first_shown_key + row) as usize]
                    .description_ids
                    .get();
                if is_listed(description_ids) {
                    Self::show_tip(description_ids);
                }
            }
            return;
        }
        if page != PreferencesButton::Interface
            && page != PreferencesButton::Video
            && page != PreferencesButton::Audio
        {
            return;
        }
        let option = Self::get_page_option(&self.rc(), row);
        if is_listed(option.tool_tip_ids.get())
            && !self.awaiting_key.get()
            && !self.confirming_display.get()
        {
            Self::show_tip(option.tool_tip_ids.get());
        }
    }
    pub fn find_resolutions(&self) {
        let pipeline = RenderHost::pipeline();
        let pipeline = pipeline.borrow();
        let mut count = 0;
        pipeline.get_display_mode_count(&mut count);
        let mut resolutions = Vec::new();
        for mode_index in 0..count {
            let mut display_mode = liberty_graphics::DisplayMode::default();
            if !pipeline.get_display_mode(mode_index, &mut display_mode)
                || display_mode.pixel_format.bits() != 32
            {
                continue;
            }
            let resolution = PreferenceResolution {
                width: display_mode.width,
                height: display_mode.height,
                bits_per_pixel: 32,
            };
            if !resolutions.contains(&resolution) {
                resolutions.push(resolution);
            }
        }
        resolutions.sort_by_key(|resolution| (resolution.width, resolution.height));
        *self.resolutions.borrow_mut() = resolutions;
    }
    pub fn show_question(&self, show: bool) {
        if self.setting_up.get() {
            return;
        }
        self.question_shown.set(show);
        if !show {
            Self::hide_prompt(&self.rc());
            self.hide_rows(false);
            return;
        }
        let controls = self.controls();
        if !self.display_unchanged() {
            if self.apply_chosen_display() {
                self.confirming_display.set(true);
                controls
                    .set_key_middle_text
                    .set_text(Some(&ResourceStrings::load(Self::IDS_REVERTING_IN, 64)));
                controls.credits_message.hide();
            } else {
                self.layout_rows(Self::IDS_OPTION_RESOLUTION);
            }
        }
        controls
            .set_key_top_text
            .set_text(Some(&ResourceStrings::load(Self::IDS_KEEP_SETTINGS, 64)));
        self.show_prompt();
        Self::set_text_resource(&controls.set_key_overwrite_text, ResourceStrings::IDS_YES);
        Self::set_text_resource(&controls.set_key_cancel_text, ResourceStrings::IDS_NO);
    }
    pub fn cancel(&self) {
        if self.shown_page.get() == PreferencesButton::Keys {
            Self::load_user_keys();
            self.reload_keys();
            self.set_mouse_sensitivity(self.mouse_sensitivity_shown.get());
        } else {
            if self.confirming_display.get() {
                self.apply_shown_display();
                self.confirming_display.set(false);
                self.revert_display();
                self.layout_rows(Self::IDS_OPTION_RESOLUTION);
            }
            self.restore_row_values();
        }
        self.set_changed(false);
        self.show_question(false);
        Self::hide_shown_page(&self.rc());
        if !self.page_changed.get() {
            self.press_button();
        }
    }
    pub fn apply_defaults() {
        let window = Self::new();
        window.apply_options_when_read.set(true);
        window.read_options(Self::OPTIONS_FILE);
        let detail = Self::get_default_detail();
        for (name, value) in [
            ("default_graphics", detail),
            ("general_graphics", detail),
            ("advanced_graphics", 0.0),
        ] {
            if let Some(option) = PerformanceOptions::find_callback(Some(name)) {
                option.set_value(value);
            }
        }
        window.set_options_to_defaults(FloatConversion::float_to_int(detail * 100.0));
        window.delete();
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let window = Self::new();
        let read = window.read_options(Self::OPTIONS_FILE);
        window.read_key_groups(Self::KEYS_FILE);
        census.section(Some("client.preferences"));
        census.flag(Some("option.read"), read);
        for (name, options) in [
            ("interface", &window.interface_options),
            ("audio", &window.audio_options),
            ("video", &window.video_options),
        ] {
            let options = options.borrow();
            for (option_index, option) in options.iter().enumerate() {
                let _scope =
                    CensusScope::new(census.clone(), &format!("option.{name}[{option_index}]"));
                census.integer_value(Some("ids"), option.ids.get());
                census.integer_value(Some("tool_tip"), option.tool_tip_ids.get());
                census.integer(Some("percent"), option.default_percent.get() as i64);
                census.integer(Some("detail_from"), option.detail_from.get() as i64);
                census.integer(Some("detail_to"), option.detail_to.get() as i64);
                census.flag(Some("slider"), option.is_slider.get());
                census.flag(Some("grey_in_game"), option.gray_in_game.get());
                census.flag(Some("single"), option.name_only.get());
            }
            let _count_scope = CensusScope::new(census.clone(), &format!("option.{name}"));
            census.integer(Some("count"), options.len() as i64);
        }
        for (group, keys) in window.key_groups.borrow().iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("key_group[{group}]"));
            for (key_index, key) in keys.iter().enumerate() {
                let _row = CensusScope::new(census.clone(), &format!("key[{key_index}]"));
                census.integer(Some("first.key"), key.first_key.key.get().0 as i64);
                census.hex(
                    Some("first.modifiers"),
                    key.first_key.modifiers.get().census_value(),
                );
                census.integer(Some("second.key"), key.second_key.key.get().0 as i64);
                census.hex(
                    Some("second.modifiers"),
                    key.second_key.modifiers.get().census_value(),
                );
                census.integer_value(Some("ids"), key.name_ids.get());
                census.integer_value(Some("info"), key.description_ids.get());
                census.integer(Some("id"), key.command_id.get().0 as i64);
                census.integer(Some("kind"), key.bound_keys.get() as i64);
                census.flag(Some("changeable"), key.changeable.get());
            }
            census.integer(Some("key.count"), keys.len() as i64);
        }
        window.delete();
    }
    fn difficulty_name(step: i32) -> String {
        if (0..4).contains(&step) {
            ResourceStrings::load(Self::DIFFICULTY_IDS[step as usize], 64)
        } else {
            String::new()
        }
    }
    fn layout_resolution_row(&self, controls: &NeuroNetPreferencesControlSet, row: usize) {
        let mode = ClientConfig::current().display.clone();
        let size = (mode.width.get(), mode.height.get());
        self.display_size.set(size);
        self.chosen_size.set(size);
        self.chosen_is32_bit.set(mode.color_bpp.get() == 32);
        let mut resolution = String::new();
        Self::format_resolution(
            &mut resolution,
            size.0,
            size.1,
            true,
            self.chosen_is32_bit.get(),
        );
        let position = self
            .resolution_position(size, self.chosen_is32_bit.get())
            .unwrap_or(0);
        controls.show_choice(row, self.resolutions.borrow().len(), position, &resolution);
    }
    fn gray_option_row(&self, row: i32) {
        let option = Self::get_page_option(&self.rc(), row);
        let unused = match option.ids.get() {
            Self::IDS_OPTION_RESOLUTION => !self.chosen_window_mode.get().uses_resolution(),
            Self::IDS_OPTION_DIFFICULTY => !SessionSettings::current().difficulty,
            _ => false,
        };
        self.controls().set_option_row_grayed(
            row as usize,
            option.gray_in_game.get() && self.in_game.get() || unused,
        );
    }
    fn show_chosen(&self, row: i32, position: i32, text: &str) {
        if row < 0 {
            return;
        }
        let choice = &self.controls().option_choices[row as usize];
        choice.cycle.set_scroll_position(position);
        choice.text.replace_text(Some(text));
        self.layout_rows(Self::IDS_OPTION_APPLY_DISPLAY);
    }
    fn spread_detail(&self, value: i32) {
        for option in current(&self.video_options) {
            let ids = option.ids.get();
            let (start, end) = (option.detail_from.get(), option.detail_to.get());
            if start == -1 || ids == Self::IDS_OPTION_GRAPHICS_DETAIL {
                continue;
            }
            if option.is_slider.get() {
                let percent = if value <= start {
                    0
                } else if value >= end {
                    100
                } else {
                    FloatConversion::double_to_int(
                        (100.0 / (end - start) as f64) * (value - start) as f64,
                    )
                };
                self.set_slider_option(ids, percent, -1);
            } else {
                self.set_check_option(ids, (value >= start && value <= end) as i32, -1);
            }
        }
        PerformanceOptions::require_callback("general_graphics").set_value(value as f32 * 0.01);
        if self.apply_options_when_read.get() {
            self.layout_rows(Self::IDS_OPTION_GRAPHICS_DETAIL);
        } else {
            self.spreading_detail.set(true);
            self.layout_rows(StringId::Invalid);
            self.spreading_detail.set(false);
        }
    }
    pub fn set_text_resource<T: WindowControl + ?Sized>(control: &Rc<T>, ids: StringId) {
        control.replace_text(Some(&ResourceStrings::load(ids, 64)));
    }
    pub fn make_discrete(scroll: &Rc<dyn UIScroll>) {
        scroll.ui_scroll_base().discrete.set(true);
        scroll.ui_scroll_base().page.set(1.0);
    }
    pub fn format_resolution(
        text: &mut String,
        width: u32,
        height: u32,
        show_depth: bool,
        is32_bit: bool,
    ) {
        *text = if !show_depth {
            format!("{width} x {height}")
        } else if is32_bit {
            format!("{width} x {height} x 32")
        } else {
            format!("{width} x {height} x 16")
        };
    }
    pub fn show_tip(ids: StringId) {
        let tip = ToolTipInfo::new();
        tip.id.set(ids.0 as i32);
        tip.text_id.set(ids);
        Rollover::show_tip_at(&tip, 0.0, 0.2);
        tip.dispose();
    }
    pub fn stop_test_sounds() {
        InterfaceSound::stop(InterfaceSoundId::VoiceTest);
        InterfaceSound::stop(InterfaceSoundId::EffectsTest);
        InterfaceSound::stop(InterfaceSoundId::MusicTest);
    }
    pub fn get_page_option(window: &Rc<NeuroNetPreferences>, row: i32) -> Rc<PreferenceOption> {
        let index = window.first_shown_option.get() + row;
        let options = window.page_options().unwrap_or_default();
        usize::try_from(index)
            .ok()
            .and_then(|index| options.get(index).cloned())
            .unwrap_or_else(PreferenceOption::new)
    }
    pub fn get_option_row_value(option: &Rc<PreferenceOption>) -> f32 {
        if option.ids.get() == Self::IDS_OPTION_PERFORMANCE_METRICS {
            return PerformanceMetrics::current().value();
        }
        if option.ids.get() == Self::IDS_OPTION_NETWORK_QUALITY {
            return PerformanceOptions::network_quality().value();
        }
        let Some(callback) = PerformanceOptions::find_callback_ids_name(option.ids.get()) else {
            return -1.0;
        };
        if option.name_only.get() {
            return -1.0;
        }
        let applied = applied_value(&callback);
        if option.is_slider.get() {
            return FloatConversion::float_to_long(applied * 100.0) as u32 as f32;
        }
        if applied > 0.999 { 1.0 } else { 0.0 }
    }
    pub fn find_interface_row(window: &Rc<NeuroNetPreferences>, ids: StringId) -> i32 {
        let options = window.interface_options.borrow();
        let first = window.first_shown_option.get() as usize;
        (0..Self::OPTION_ROW_COUNT)
            .find(|&row_index| {
                options
                    .get(first + row_index as usize)
                    .is_some_and(|option| option.ids.get() == ids)
            })
            .unwrap_or(-1)
    }
    pub fn get_default_detail() -> f32 {
        let geometry = RenderHost::pipeline().borrow().abilities().geometry();
        let device_detail: f32 = if geometry { 1.0 } else { 0.75 };
        let megahertz = Timing::get_machine_speed();
        let processor_detail = if megahertz > 1000 {
            1.0
        } else if megahertz >= 800 {
            if geometry { 0.75 } else { 0.6 }
        } else if megahertz >= 700 {
            0.6
        } else {
            0.25
        };
        if device_detail < processor_detail {
            device_detail
        } else {
            processor_detail
        }
    }
    pub fn hide_prompt(window: &Rc<NeuroNetPreferences>) {
        let controls = window.controls();
        controls.set_key_top_text.hide();
        controls.set_key_middle_text.hide();
        controls.set_key_bottom_text.hide();
        controls.set_key_overwrite_text.hide();
        controls.set_key_cancel_text.hide();
        controls.set_key_overwrite_button.hide();
        controls.set_key_cancel_button.hide();
        controls.set_key_frame.hide();
    }
    pub fn end_key_wait(window: &Rc<NeuroNetPreferences>) {
        window.awaiting_key.set(false);
        WindowManager::release_capture(Some(&window.window3d_rc()));
        Self::hide_prompt(window);
        window.hide_rows(false);
        let controls = window.controls();
        for row in 0..Self::KEY_ROW_COUNT as usize {
            controls.key_buttons[row].show();
            controls.second_key_buttons[row].show();
            controls.row_frames[row].show();
        }
    }
    pub fn hide_credits(window: &Rc<NeuroNetPreferences>) {
        let controls = window.controls();
        controls.credits_message.hide();
        set_color(&controls.credits_text(), InterfaceColors::light_blue());
        Self::set_text_resource(&controls.defaults_text, Self::IDS_DEFAULT);
        controls.defaults_button.hide();
        controls.defaults_text.hide();
        controls.screen_title.hide();
    }
    pub fn hide_shown_page(window: &Rc<NeuroNetPreferences>) {
        match window.shown_page.get() {
            PreferencesButton::Keys => window.hide_key_map_page(),
            PreferencesButton::Interface => window.hide_interface_page(),
            PreferencesButton::Video => window.hide_video_page(),
            PreferencesButton::Audio => window.hide_audio_page(),
            PreferencesButton::Credits => Self::hide_credits(window),
            _ => {}
        }
    }
    pub fn show_chosen_page(window: &Rc<NeuroNetPreferences>) {
        match window.shown_page.get() {
            PreferencesButton::Keys => window.show_key_map_page(),
            PreferencesButton::Interface => window.show_interface_page(),
            PreferencesButton::Video => window.show_video_page(),
            PreferencesButton::Audio => window.show_audio_page(),
            PreferencesButton::Credits => window.show_credits_page(),
            _ => {}
        }
    }
    pub fn press(window: &Rc<NeuroNetPreferences>, button: PreferencesButton) {
        if window.shown_page.get() != button {
            window.pressed_button.set(button);
            Self::hide_shown_page(window);
            if !window.page_changed.get() {
                window.press_button();
            }
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetPreferences {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetPreferences {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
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
        self.setting_up.set(true);
        self.apply_options_when_read.set(false);
        self.model_turn_degrees.set(0.0);
        self.page_chosen.set(false);
        self.turned_over.set(false);
        self.sliding_out.set(false);
        self.tab_slide.set(-2.0);
        self.awaiting_key.set(false);
        self.confirming_display.set(false);
        self.closed.set(false);
        self.spreading_detail.set(false);
        self.page_changed.set(false);
        self.key_found.set(false);
        self.question_shown.set(false);
        self.find_resolutions();
        self.shown_group.set(0);
        WindowManager::set_neuro_net_dialog_open(true);
        let in_game = Window3DBase::require_setup::<PreferencesSetup>(setup).in_game();
        self.in_game.set(in_game);
        if in_game {
            self.mouse_shown_before_pause.set(NeuroNetPause::suspend());
        }
        self.shown_page.set(PreferencesButton::Keys);
        let display = ClientConfig::current().display.clone();
        self.display_size
            .set((display.width.get(), display.height.get()));
        self.chosen_size.set(self.display_size.get());
        self.display_is32_bit
            .set(ClientConfig::current().display.color_bpp.get() == 32);
        self.chosen_is32_bit.set(self.display_is32_bit.get());
        self.display_window_mode
            .set(ClientConfig::current().display.window_mode.get());
        self.chosen_window_mode.set(self.display_window_mode.get());
        self.display_anti_aliasing
            .set(ClientConfig::current().display.anti_aliasing.get());
        self.chosen_anti_aliasing
            .set(self.display_anti_aliasing.get());
        self.read_options(Self::OPTIONS_FILE);
        self.read_key_groups(Self::KEYS_FILE);
        self.first_shown_option.set(0);
        *self.controls.borrow_mut() = Some(NeuroNetPreferencesControlSet::new(&self.rc()));
        self.set_changed(false);
        self.hide_audio_page();
        self.hide_video_page();
        self.fill_key_rows(0);
        self.hide_key_map_page();
        if !in_game {
            Self::hide_credits(&self.rc());
        }
        Self::hide_prompt(&self.rc());
        self.hide_rows(false);
        self.hide_rows(true);
        self.hide_interface_page();
        if in_game {
            self.show_interface_page();
        }
        self.set_offset(Vec3::new(0.0, 0.0, -1.0));
        self.move_to(self.window3d_base().transform.get().translation);
        self.window3d_base().z_order.set(100);
        self.window3d_base().layer.set(GeneralDialogs::DIALOG_LAYER);
        self.setting_up.set(false);
        if !window3d_setup(self, parent, setup) {
            self.closed.set(true);
            return false;
        }
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3d_update(self);
        let controls = self.controls();
        let in_game = self.in_game.get();
        let mut delta = FrameTiming::get_delta();
        if delta > 0.2 {
            delta = 0.2;
        }
        if self.tab_slide.get() < 1.0 && !in_game && !self.sliding_out.get() {
            self.tab_slide.set(self.tab_slide.get() + delta * 1.5);
            self.slide_tabs();
            if self.tab_slide.get() > 0.0 {
                self.show_interface_page();
                self.show_interface_page();
                self.page_chosen.set(false);
                controls.r#box().move_to(Vec3::ZERO);
                self.tab_slide.set(1.0);
            } else {
                controls
                    .r#box()
                    .move_to(Vec3::new((self.tab_slide.get() * -1.2) as f32, 0.0, 0.0));
            }
            if self.tab_slide.get() > -0.8 && self.tab_slide.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        } else if self.sliding_out.get() && !in_game {
            if delta > 0.03 {
                delta = 0.03;
            }
            self.tab_slide.set(self.tab_slide.get() - delta * 1.5);
            self.slide_tabs();
            if self.tab_slide.get() + 0.6 > 0.0 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
            if self.tab_slide.get() < -1.0 {
                for (button, text) in &controls.sliding_tabs {
                    button.hide();
                    text.hide();
                }
                self.closed.set(true);
                WindowManager::set_neuro_net_dialog_open(false);
                return;
            }
            controls
                .r#box()
                .move_to(Vec3::new((self.tab_slide.get() * -1.2) as f32, 0.0, 0.0));
        }
        if in_game {
            Self::show_chosen_page(&self.rc());
            self.page_chosen.set(false);
        } else if self.page_chosen.get() {
            if delta > 0.03 {
                delta = 0.03;
            }
            self.model_turn_degrees
                .set(self.model_turn_degrees.get() + delta * Self::TURN_DEGREES_PER_SECOND);
            if self.model_turn_degrees.get() >= 180.0 {
                self.model_turn_degrees.set(0.0);
                Self::show_chosen_page(&self.rc());
                self.turned_over.set(!self.turned_over.get());
                self.page_chosen.set(false);
            }
            let degrees = if self.turned_over.get() {
                self.model_turn_degrees.get() + 180.0
            } else {
                self.model_turn_degrees.get()
            };
            let orientation =
                OrientationMatrices::from_yaw_pitch_roll(Vec3::new(degrees as f32, 0.0, 0.0));
            if let Some(instance) = controls.r#box().window_control_base().object.instance() {
                instance.set_orientation(orientation);
                instance.update_joints();
            }
        }
        if self.shown_page.get() == PreferencesButton::Credits && !self.page_chosen.get() {
            self.credits_scroll_position
                .set(self.credits_scroll_position.get() + delta * Self::CREDITS_SCROLL_SPEED);
            controls.credits_message.set_scroll(
                0,
                FloatConversion::double_to_int(self.credits_scroll_position.get()),
            );
        }
        if self.confirming_display.get() {
            self.confirm_seconds_left
                .set(self.confirm_seconds_left.get() - delta);
            if self.confirm_seconds_left.get() <= 0.0 {
                self.cancel();
                return;
            }
            controls
                .set_key_bottom_text
                .replace_text(Some(&format!("{:.0}", self.confirm_seconds_left.get())));
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if self.awaiting_key.get() {
            let key = mouse_event.key.get();
            return key == KeyMap::KEY_BUTTON0
                || mouse_event.r#type.get() != WindowEventType::Pressed
                || self.take_key(key, KeyModifiers::default());
        }
        false
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        if self.awaiting_key.get() {
            if !state.down {
                return false;
            }
            let held = KeyMap::get_modifiers();
            if key == VirtualKey::F4 {
                if held == KeyModifiers::new(false, false, true) {
                    return false;
                }
            } else if key == VirtualKey::Print {
                return false;
            } else if key == VirtualKey::Escape {
                Self::end_key_wait(&self.rc());
                return true;
            }
            let mut modifiers = KeyModifiers::default();
            if Keyboard::is_down(VirtualKey::Shift) {
                modifiers.shift = true;
            } else if Keyboard::is_down(VirtualKey::Control) {
                modifiers.control = true;
            } else if Keyboard::is_down(VirtualKey::Menu) {
                modifiers.alt = true;
            }
            self.take_key(key, modifiers);
            return true;
        }
        if !state.down || key != VirtualKey::Escape {
            return false;
        }
        if self.question_shown.get() {
            self.cancel();
            return true;
        }
        Self::press(&self.rc(), PreferencesButton::Close);
        Self::stop_test_sounds();
        true
    }
    fn handle_command(
        &self,
        _command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        false
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        let mut child = self.window3d_base().child();
        while let Some(window) = child {
            if window.window3d_base().visible.get() {
                if same_object(
                    window.as_control().as_ref(),
                    Some(&self.controls().set_key_frame),
                ) {
                    NeuroNet::flush_controls();
                }
                WindowManager::draw_anchored(&window);
            }
            child = window.window3d_base().next();
        }
    }
}

impl WindowControl for NeuroNetPreferences {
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
        if message == ControlNotification::TextMouseOver
            || message == ControlNotification::MouseOver
        {
            self.show_control_tip(sender);
        }
        if message == ControlNotification::HandlesToolTip && self.tab_slide.get() < 0.0 {
            return true;
        }
        if self.page_chosen.get() || self.tab_slide.get() < 1.0 && !self.in_game.get() {
            return false;
        }
        let clicked = message == ControlNotification::Clicked;
        if self.question_shown.get() {
            return clicked && self.answer_question(sender);
        }
        if self.confirming_display.get() {
            return clicked && self.answer_display(sender);
        }
        if self.awaiting_key.get() {
            return clicked && self.answer_key_wait(sender);
        }
        match message {
            ControlNotification::Clicked => self.click(sender),
            ControlNotification::ReleasedOutside => self.stop_released_test(sender),
            ControlNotification::ScrollChanged => self.scroll(sender, value),
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for NeuroNetPreferences {}

pub struct OptionChoice {
    pub cycle: Rc<UICycle>,
    pub r#box: Rc<dyn WireStaticControl>,
    pub cycle_box: Rc<dyn WireStaticControl>,
    pub text: Rc<dyn TextControl>,
}

pub struct NeuroNetPreferencesControlSet {
    pub this: Weak<Self>,
    r#box: Option<Rc<StaticControl>>,
    pub screen_title: Rc<dyn TextControl>,
    pub close_button: Option<Rc<dyn Window3D>>,
    pub keymap_button: Rc<dyn ButtonControl>,
    pub interface_button: Rc<dyn ButtonControl>,
    pub video_button: Rc<dyn ButtonControl>,
    pub audio_button: Rc<dyn ButtonControl>,
    pub credits_button: Option<Rc<dyn Window3D>>,
    pub account_button: Option<Rc<dyn Window3D>>,
    pub main_menu_button: Rc<dyn ButtonControl>,
    pub tab_texts: Vec<Rc<dyn TextControl>>,
    credits_text: Option<Rc<dyn TextControl>>,
    pub main_menu_text: Rc<dyn TextControl>,
    pub command_texts: Vec<Rc<dyn TextControl>>,
    pub key_texts: Vec<Rc<dyn TextControl>>,
    pub second_key_texts: Vec<Rc<dyn TextControl>>,
    pub row_frames: Vec<Rc<dyn WireStaticControl>>,
    pub key_buttons: Vec<Rc<dyn WireButtonControl>>,
    pub second_key_buttons: Vec<Rc<dyn WireButtonControl>>,
    pub keymap_scroll: Rc<dyn UIScroll>,
    pub keymap_primary_heading: Rc<dyn Window3D>,
    pub keymap_secondary_heading: Rc<dyn Window3D>,
    pub mouse_sensitivity_text: Rc<dyn TextControl>,
    pub mouse_sensitivity_scroll: Rc<dyn UIScroll>,
    pub group_buttons: Vec<Rc<dyn WireButtonControl>>,
    pub group_texts: Vec<Rc<dyn TextControl>>,
    pub set_key_frame: Rc<dyn Window3D>,
    pub set_key_top_text: Rc<dyn TextControl>,
    pub set_key_middle_text: Rc<dyn TextControl>,
    pub set_key_bottom_text: Rc<dyn TextControl>,
    pub set_key_overwrite_button: Rc<dyn WireButtonControl>,
    pub set_key_cancel_button: Rc<dyn WireButtonControl>,
    pub set_key_overwrite_text: Rc<dyn WindowControl>,
    pub set_key_cancel_text: Rc<dyn WindowControl>,
    pub option_title_texts: Vec<Rc<dyn TextControl>>,
    pub option_texts: Vec<Rc<dyn TextControl>>,
    pub option_toggles: Vec<Rc<ToggleButtonControl>>,
    pub option_toggle_texts: Vec<Rc<dyn TextControl>>,
    pub option_scrolls: Vec<Rc<dyn UIScroll>>,
    pub option_scroll_texts_left: Vec<Rc<dyn TextControl>>,
    pub option_scroll_texts_right: Vec<Rc<dyn TextControl>>,
    pub option_small_texts: Vec<Rc<dyn TextControl>>,
    pub option_small_buttons: Vec<Rc<dyn WireButtonControl>>,
    pub option_small_button_texts: Vec<Rc<dyn TextControl>>,
    pub option_choices: Vec<OptionChoice>,
    pub option_static_bar: Rc<dyn Window3D>,
    pub cancel_button: Rc<dyn WireButtonControl>,
    pub cancel_text: Rc<dyn TextControl>,
    pub defaults_button: Rc<dyn WireButtonControl>,
    pub defaults_text: Rc<dyn TextControl>,
    pub options_scroll: Rc<dyn UIScroll>,
    pub credits_message: Rc<dyn BaseRichTextWindow>,
    pub sliding_tabs: Vec<(Rc<dyn Window3D>, Rc<dyn Window3D>)>,
}

impl NeuroNetPreferencesControlSet {
    pub fn new(window: &Rc<NeuroNetPreferences>) -> Rc<Self> {
        type Window = NeuroNetPreferences;
        let zero = Vec3::ZERO;
        let in_game = window.in_game.get();
        let r#box = if in_game {
            window.create_static(
                Some("Options_BlackPlane"),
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
            window.create_static(
                Some("OptionsBox"),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\FRONT_options_box2.cmp"),
                    position: Vec3::new(0.0, -0.075, -1.0),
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
            None
        } else {
            Some(window.create_static(
                Some("big box"),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box2.cmp"),
                    position: Vec3::new(0.15, -0.051, -1.0),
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
            ))
        };
        let close_button = in_game.then(|| {
            window.create_button_control(
                Some("PreferencesCloseButton"),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: Vec3::new(0.43, 0.231, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.02, 0.02, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: ResourceStrings::IDS_CLOSE,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            ) as Rc<dyn Window3D>
        });
        let make_text = |name: &str,
                         font: &str,
                         position: Vec3,
                         width: f32,
                         height: f32,
                         ids: StringId,
                         align: TextAlignment,
                         top_left: bool| {
            window.create_text(
                Some(name),
                TextSpec {
                    font: Some(font),
                    position,
                    hardpoint: None,
                    width,
                    height,
                    ids,
                    justification: align,
                    tool_tip: StringId::None,
                },
                top_left,
            )
        };
        let (near, center, far) = (
            TextAlignment::Near,
            TextAlignment::Center,
            TextAlignment::Far,
        );
        let title_position = Vec3::new(-0.09, if in_game { 0.247 } else { 0.279 }, 0.0);
        let screen_title = make_text(
            "Screen Title",
            "PageHeader",
            title_position,
            0.481,
            0.06,
            Window::IDS_OPTIONS,
            center,
            true,
        );
        set_color(&screen_title, InterfaceColors::light_blue());

        let (tab_x, tab_top, step) = if in_game {
            (-0.3f32, 0.205f32, 0.077f32)
        } else {
            (-0.33, 0.21, 0.085)
        };
        let make_tab = |name: &str, y: f32, height: f32| {
            window.create_button_control(
                Some(name),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\FRONT_button.cmp"),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: Vec3::new(tab_x, y, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.13, height, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: StringId::None,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            )
        };
        let interface_button = make_tab("interfaceButton", tab_top, 0.026);
        let keymap_button = make_tab("keymapButton", tab_top - step, 0.025);
        let video_button = make_tab("VideoButton", tab_top - step * 2.0, 0.026);
        let audio_button = make_tab("AudioButton", tab_top - step * 3.0, 0.026);
        let account_button = (!in_game)
            .then(|| make_tab("AccountButton", tab_top - step * 4.0, 0.026) as Rc<dyn Window3D>);
        let credits_button = (!in_game)
            .then(|| make_tab("CreditsButton", tab_top - step * 5.0, 0.026) as Rc<dyn Window3D>);
        let main_menu_button = make_tab("MainMenuButton", tab_top - step * 6.0, 0.026);

        let text_x = tab_x - 0.13;
        let make_tab_text = |name: &str, y: f32, ids: StringId| {
            let text = make_text(
                name,
                "ButtonText",
                Vec3::new(text_x, y, 0.0),
                0.258,
                0.03,
                ids,
                center,
                true,
            );
            text.set_clickable(true);
            text
        };
        let text_top = tab_top + 0.015;
        let interface_text = make_tab_text("InterfaceText", text_top, Window::IDS_GENERAL);
        let keys_text = make_tab_text("keymapText", text_top - step, Window::IDS_CONTROLS);
        let video_text = make_tab_text("VideoText", text_top - step * 2.0, Window::IDS_PERFORMANCE);
        let audio_text = make_tab_text("AudioText", text_top - step * 3.0, Window::IDS_AUDIO);
        let account_text = (!in_game)
            .then(|| make_tab_text("AccountText", text_top - step * 4.0, Window::IDS_ACCOUNT_ID));
        let credits_text = (!in_game)
            .then(|| make_tab_text("CreditsText", text_top - step * 5.0, Window::IDS_CREDITS));
        let main_menu_ids = if in_game {
            ResourceStrings::IDS_RETURN_TO_GAME
        } else {
            Window::IDS_MAIN_MENU
        };
        let main_menu_text = make_tab_text("mainMenuText", text_top - step * 6.0, main_menu_ids);
        set_color(&main_menu_text, InterfaceColors::light_blue());
        let tab_texts = vec![keys_text, interface_text, video_text, audio_text];

        let top: f32 = if in_game { 0.195 } else { 0.205 };
        let make_button = |name: &str, position: Vec3, size: Vec3, sides: Option<FrameSides>| {
            window.create_button(
                Some(name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position,
                    size,
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides,
                },
            )
        };
        let mut option_title_texts = Vec::new();
        let mut option_texts = Vec::new();
        let mut option_toggles = Vec::new();
        let mut option_toggle_texts = Vec::new();
        let mut option_scrolls = Vec::new();
        let mut option_small_texts = Vec::new();
        let mut option_scroll_texts_left = Vec::new();
        let mut option_scroll_texts_right = Vec::new();
        let mut option_small_buttons = Vec::new();
        let mut option_small_button_texts = Vec::new();
        let mut option_choices = Vec::new();
        for index in 0..Window::OPTION_ROW_COUNT {
            let row_y = top - index as f32 * 0.035;
            option_title_texts.push(make_text(
                &format!("opt_titleText {index}"),
                "PageHeader",
                Vec3::new(-0.03, row_y, 0.0),
                0.215,
                0.03,
                StringId::None,
                near,
                false,
            ));
            let option_text = make_text(
                &format!("opt_text {index}"),
                "SubHeader",
                Vec3::new(0.0, row_y, 0.0),
                0.215,
                0.03,
                StringId::None,
                near,
                false,
            );
            option_text.set_clickable(true);
            option_text.text_control_base().mouse_blink.set(false);
            option_texts.push(option_text);
            let toggle = window.create_toggle_button(
                Some(&format!("opt_toggle {index}")),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\check.3db"),
                    toggled_model: Some("Interface\\NeuroNet\\Inventory\\repairblackbox.3db"),
                    sound: Some("ui_shipview_select"),
                    event_name: None,
                    offset: Vec3::new(0.415, row_y, 0.0),
                    hardpoint: None,
                    size: Vec3::new(0.015, 0.015, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: Window::IDS_ENABLED,
                    toggled_tool_tip: Window::IDS_DISABLED,
                },
            );
            toggle.set_draw_wire(true);
            toggle
                .button_control_base()
                .custom_color
                .set(InterfaceColors::gray());
            option_toggles.push(toggle);
            option_toggle_texts.push(make_text(
                &format!("opt_toggleText {index}"),
                "SubHeader",
                Vec3::new(0.28, row_y - 0.003, 0.0),
                0.22,
                0.03,
                StringId::None,
                far,
                false,
            ));
            let scroll = window.create_scroll(
                Some(&format!("opt_scroll {index}")),
                Vec3::new(0.19, top + 0.007 - index as f32 * 0.035, -1.0),
                0.24,
                0.014,
                ScrollRange {
                    first: 0,
                    last: 100,
                    page: 1,
                },
                true,
            );
            scroll.set_scroll_range(0, 100);
            Window::make_discrete(&scroll);
            option_scrolls.push(scroll);
            option_small_texts.push(make_text(
                &format!("opt_smallText {index}"),
                "HudSmall",
                Vec3::new(0.133, row_y, 0.0),
                0.11,
                0.02,
                StringId::None,
                far,
                false,
            ));
            option_scroll_texts_left.push(make_text(
                &format!("opt_scrollTextLeft {index}"),
                "ToolTip",
                Vec3::new(0.26, row_y + 0.017, 0.0),
                0.11,
                0.02,
                StringId::None,
                near,
                false,
            ));
            option_scroll_texts_right.push(make_text(
                &format!("opt_scrollTextRight {index}"),
                "ToolTip",
                Vec3::new(0.359, row_y + 0.017, 0.0),
                0.11,
                0.02,
                StringId::None,
                far,
                false,
            ));
            let small_button = make_button(
                &format!("opt_smallBtn {index}"),
                Vec3::new(0.32, row_y, 0.0),
                Vec3::new(0.09, 0.011, 0.0),
                None,
            );
            small_button
                .wire_static_control_base()
                .color
                .set(InterfaceColors::gray());
            small_button.wire_static_control_base().flush.set(true);
            option_small_buttons.push(small_button);
            option_small_button_texts.push(make_text(
                &format!("opt_smallBtnText {index}"),
                "ItemName",
                Vec3::new(0.32, row_y - 0.003, 0.0),
                0.18,
                0.03,
                StringId::None,
                center,
                false,
            ));
            let cycle = window.create_cycle(
                Some(&format!("opt_cycle {index}")),
                Vec3::new(0.415, row_y + 0.014, -1.0),
                0.012,
                0.025,
                ScrollRange {
                    first: 0,
                    last: 0,
                    page: 0,
                },
                false,
            );
            Window::make_discrete(&(cycle.clone() as Rc<dyn UIScroll>));
            let choice_box = |name: &str, x: f32, width: f32| {
                window.create_wire_static(
                    Some(&format!("{name} {index}")),
                    Vec3::new(x, (row_y + 0.001) * 2.0, -1.0),
                    Vec3::new(width, 0.025, 0.0),
                    false,
                    StringId::None,
                    None,
                )
            };
            let (r#box, cycle_box) = (
                choice_box("opt_cycleBox", 0.604, 0.22),
                choice_box("opt_cycleArrowBox", 0.842, 0.013),
            );
            let text = make_text(
                &format!("opt_cycleText {index}"),
                "ItemName",
                Vec3::new(0.301, row_y - 0.003, 0.0),
                0.219,
                0.03,
                StringId::None,
                center,
                false,
            );
            text.set_clickable(true);
            option_choices.push(OptionChoice {
                cycle,
                r#box,
                cycle_box,
                text,
            });
        }

        let options_scroll = window.create_scroll(
            Some("opt_rows_scroll"),
            Vec3::new(0.415, top + 0.015, -1.0),
            0.015,
            Window::OPTION_ROW_COUNT as f32 * 0.035 - 0.005,
            ScrollRange {
                first: 0,
                last: Window::OPTION_ROW_COUNT - 1,
                page: Window::OPTION_ROW_COUNT,
            },
            false,
        );
        options_scroll.hide();
        let option_static_bar = window.create_wire_static(
            Some("opt_static_bar"),
            Vec3::new(0.31 + Window::SCROLLED_ROW_SHIFT / 2.0, 0.31, -1.0),
            Vec3::new(0.53 + Window::SCROLLED_ROW_SHIFT, 0.0295, 0.0),
            false,
            StringId::None,
            Some(FrameSides::top_only()),
        );
        let cancel_button = make_button(
            "opt_cancel_btn",
            Vec3::new(0.301, -0.295, 0.0),
            Vec3::new(0.07, 0.015, 0.0),
            None,
        );
        let defaults_button = make_button(
            "opt_set_defaults_btn",
            Vec3::new(-0.015, -0.295, 0.0),
            Vec3::new(0.07, 0.015, 0.0),
            None,
        );
        cancel_button
            .wire_static_control_base()
            .color
            .set(InterfaceColors::gray());
        defaults_button
            .wire_static_control_base()
            .color
            .set(InterfaceColors::gray());
        let cancel_text = make_text(
            "opt_cancel_txt",
            "ItemName",
            Vec3::new(0.301, -0.297, 0.0),
            0.27,
            0.03,
            ResourceStrings::IDS_CANCEL,
            center,
            false,
        );
        let defaults_text = make_text(
            "opt_set_defaults_txt",
            "ItemName",
            Vec3::new(-0.015, -0.297, 0.0),
            0.27,
            0.03,
            Window::IDS_DEFAULT,
            center,
            false,
        );
        let key_count = window.get_group_keys(0).len() as i32;
        let keymap_scroll = window.create_scroll(
            Some("keymap_scroll"),
            Vec3::new(0.415, 0.1055, -1.0),
            0.015,
            0.36,
            ScrollRange {
                first: 0,
                last: key_count,
                page: Window::KEY_ROW_COUNT,
            },
            false,
        );

        let mut group_buttons = Vec::new();
        for button_index in 0..Window::KEY_GROUP_COUNT {
            let position = Vec3::new(button_index as f32 * 0.175 - 0.03, 0.19, 0.0);
            let button = make_button(
                &format!("IGroup_Btn_Row{button_index}"),
                position,
                Vec3::new(0.07, 0.015, 0.0),
                None,
            );
            button.wire_static_control_base().blink_over.set(false);
            group_buttons.push(button);
        }
        let group_texts = vec![
            make_text(
                "IGroup_Txt_Row1",
                "ItemName",
                Vec3::new(-0.028, 0.1875, 0.0),
                0.125,
                0.0295,
                Window::IDS_SHIP_CONTROLS,
                center,
                false,
            ),
            make_text(
                "IGroup_Txt_Row2",
                "ItemName",
                Vec3::new(0.148, 0.1875, 0.0),
                0.125,
                0.0295,
                Window::IDS_USER_INTERFACE,
                center,
                false,
            ),
            make_text(
                "IGroup_Txt_Row3",
                "ItemName",
                Vec3::new(0.324, 0.1875, 0.0),
                0.125,
                0.0295,
                Window::IDS_MULTIPLAYER,
                center,
                false,
            ),
        ];
        for text in &group_texts {
            text.set_clickable(true);
        }

        let mut key_buttons = Vec::new();
        let mut second_key_buttons = Vec::new();
        let mut command_texts = Vec::new();
        let mut key_texts = Vec::new();
        let mut second_key_texts = Vec::new();
        for button_index in 0..Window::KEY_ROW_COUNT {
            let button_y = 0.1745 - button_index as f32 * 0.059;
            let text_y = |base: f32| base - (button_index as f32 + 1.5) * 0.0295;
            let button_size = Vec3::new(0.15, 0.0295, 0.0);
            let button = make_button(
                &format!("IBtn_Row{button_index}"),
                Vec3::new(0.34, button_y, -1.0),
                button_size,
                Some(FrameSides::left_and_right()),
            );
            button.wire_static_control_base().blink_over.set(false);
            key_buttons.push(button);
            let second_button = make_button(
                &format!("IBtn_alt_Row{button_index}"),
                Vec3::new(0.64, button_y, -1.0),
                button_size,
                None,
            );
            second_button
                .wire_static_control_base()
                .sides
                .set(FrameSides::default());
            second_key_buttons.push(second_button);
            let command_text = make_text(
                &format!("ICommand_Row{button_index}"),
                "ItemName",
                Vec3::new(-0.014, text_y(0.128), 0.0),
                0.196,
                0.03,
                StringId::None,
                near,
                false,
            );
            command_text.set_clickable(true);
            command_text.text_control_base().mouse_blink.set(false);
            command_texts.push(command_text);
            let key_text = make_text(
                &format!("IKey_Row{button_index}"),
                "ItemName",
                Vec3::new(0.17, text_y(0.133), 0.0),
                0.145,
                0.017,
                StringId::None,
                center,
                false,
            );
            let second_key_text = make_text(
                &format!("IKey_alt_Row{button_index}"),
                "ItemName",
                Vec3::new(0.316, text_y(0.133), 0.0),
                0.145,
                0.017,
                StringId::None,
                center,
                false,
            );
            key_text.set_clickable(true);
            second_key_text.set_clickable(true);
            key_texts.push(key_text);
            second_key_texts.push(second_key_text);
        }
        let keymap_primary_heading = make_text(
            "keymap_col1",
            "ItemName",
            Vec3::new(0.17, 0.1235, 0.0),
            0.145,
            0.017,
            Window::IDS_PRIMARY,
            center,
            false,
        );
        let keymap_secondary_heading = make_text(
            "keymap_col2",
            "ItemName",
            Vec3::new(0.316, 0.1235, 0.0),
            0.145,
            0.017,
            Window::IDS_SECONDARY,
            center,
            false,
        );
        let mouse_sensitivity_text = make_text(
            "mouse_sensitivity_text",
            "SubHeader",
            Vec3::new(-0.014, 0.151, 0.0),
            0.215,
            0.03,
            Window::IDS_OPTION_MOUSE_SENSITIVITY,
            near,
            false,
        );
        let mouse_sensitivity_scroll = window.create_scroll(
            Some("mouse_sensitivity_scroll"),
            Vec3::new(0.19, 0.158, -1.0),
            0.24,
            0.014,
            ScrollRange {
                first: 0,
                last: 100,
                page: 1,
            },
            true,
        );
        Window::make_discrete(&mouse_sensitivity_scroll);
        let mut row_frames = Vec::new();
        for index in 1..=Window::KEY_ROW_COUNT + 1 {
            let position = Vec3::new(0.287, 0.1745 - (index - 1) as f32 * 0.059, -1.0);
            row_frames.push(window.create_wire_static(
                Some(&format!("Istatics_Row{index}")),
                position,
                Vec3::new(0.53, 0.0295, 0.0),
                false,
                StringId::None,
                Some(FrameSides::top_only()),
            ));
        }
        row_frames[Window::KEY_ROW_COUNT as usize]
            .wire_static_control_base()
            .flush
            .set(true);

        let credits_message = window.create_rich_text(
            Some("CreditsMessageText"),
            0.5,
            0.44,
            Vec3::new(-0.113, 0.208, -1.0),
            false,
        );
        credits_message.clear();
        let infocards: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
        for _ in 0..20 {
            show_node(&credits_message, ParagraphNode::new());
        }
        for ids in Window::IDS_CREDITS_FIRST.0..=Window::IDS_CREDITS_LAST.0 {
            RichText::read_infocard(StringId(ids), &infocards);
        }
        credits_message.append(&infocards);
        infocards.delete();

        let set_key_frame = window.create_static(
            Some("SetKeyFrame"),
            StaticSpec {
                model: Some(WindowManager::DIMMING_FRAME),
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
        let set_key_top_text = make_text(
            "SetKeyFrameText1",
            "ConfirmText",
            Vec3::new(-0.011, 0.08, 0.0),
            0.27,
            0.03,
            Window::IDS_PRESS_NEW_KEY_FOR,
            center,
            false,
        );
        let set_key_middle_text = make_text(
            "SetKeyFrameText2",
            "ConfirmText",
            Vec3::new(-0.011, 0.04, 0.0),
            0.27,
            0.03,
            StringId::None,
            center,
            false,
        );
        let set_key_bottom_text = make_text(
            "SetKeyFrameText3",
            "ConfirmText",
            Vec3::new(-0.011, -0.006, 0.0),
            0.27,
            0.03,
            StringId::None,
            center,
            false,
        );
        let set_key_overwrite_button = make_button(
            "SetKeyOverwriteBtn",
            Vec3::new(-0.112, -0.07, 0.0),
            Vec3::new(0.1, 0.021, 0.0),
            None,
        );
        let set_key_cancel_button = make_button(
            "SetKeyCancelBtn",
            Vec3::new(0.112, -0.07, 0.0),
            Vec3::new(0.1, 0.021, 0.0),
            None,
        );
        set_key_cancel_button
            .wire_static_control_base()
            .flush
            .set(true);
        let set_key_overwrite_text = make_text(
            "keymap_keyBtnText1",
            "ButtonText",
            Vec3::new(-0.112, -0.07, 0.0),
            0.27,
            0.03,
            Window::IDS_CONTINUE,
            center,
            false,
        );
        let set_key_cancel_text = make_text(
            "keymap_keyBtnText2",
            "ButtonText",
            Vec3::new(0.112, -0.07, 0.0),
            0.27,
            0.03,
            ResourceStrings::IDS_CANCEL,
            center,
            false,
        );

        let mut sliding_tabs: Vec<(Rc<dyn Window3D>, Rc<dyn Window3D>)> = Vec::new();
        if let (
            Some(account_button),
            Some(account_text),
            Some(credits_button),
            Some(credits_text),
        ) = (
            &account_button,
            account_text,
            &credits_button,
            &credits_text,
        ) {
            sliding_tabs.push((
                interface_button.clone(),
                tab_texts[PreferencesButton::Interface.0 as usize].clone(),
            ));
            sliding_tabs.push((
                keymap_button.clone(),
                tab_texts[PreferencesButton::Keys.0 as usize].clone(),
            ));
            sliding_tabs.push((
                video_button.clone(),
                tab_texts[PreferencesButton::Video.0 as usize].clone(),
            ));
            sliding_tabs.push((
                audio_button.clone(),
                tab_texts[PreferencesButton::Audio.0 as usize].clone(),
            ));
            sliding_tabs.push((account_button.clone(), account_text));
            sliding_tabs.push((credits_button.clone(), credits_text.clone()));
            sliding_tabs.push((main_menu_button.clone(), main_menu_text.clone()));
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#box,
            screen_title,
            close_button,
            keymap_button,
            interface_button,
            video_button,
            audio_button,
            credits_button,
            account_button,
            main_menu_button,
            tab_texts,
            credits_text,
            main_menu_text,
            command_texts,
            key_texts,
            second_key_texts,
            row_frames,
            key_buttons,
            second_key_buttons,
            keymap_scroll,
            keymap_primary_heading,
            keymap_secondary_heading,
            mouse_sensitivity_text,
            mouse_sensitivity_scroll,
            group_buttons,
            group_texts,
            set_key_frame,
            set_key_top_text,
            set_key_middle_text,
            set_key_bottom_text,
            set_key_overwrite_button,
            set_key_cancel_button,
            set_key_overwrite_text,
            set_key_cancel_text,
            option_title_texts,
            option_texts,
            option_toggles,
            option_toggle_texts,
            option_scrolls,
            option_scroll_texts_left,
            option_scroll_texts_right,
            option_small_texts,
            option_small_buttons,
            option_small_button_texts,
            option_choices,
            option_static_bar,
            cancel_button,
            cancel_text,
            defaults_button,
            defaults_text,
            options_scroll,
            credits_message,
            sliding_tabs,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn show_toggle(&self, row: usize, enabled: bool) {
        self.option_toggles[row].state.set(!enabled);
        self.option_toggles[row].show();
        NeuroNetPreferences::set_text_resource(
            &self.option_toggle_texts[row],
            if enabled {
                NeuroNetPreferences::IDS_ENABLED
            } else {
                NeuroNetPreferences::IDS_DISABLED
            },
        );
        self.option_toggle_texts[row].show();
    }
    fn hide_option_row(&self, row: usize) {
        self.option_toggles[row].hide();
        self.option_scrolls[row].hide();
        self.option_small_texts[row].hide();
        self.option_scroll_texts_left[row].hide();
        self.option_scroll_texts_right[row].hide();
        self.option_small_buttons[row].hide();
        self.option_small_button_texts[row].hide();
        self.option_toggle_texts[row].hide();
        let choice = &self.option_choices[row];
        choice.cycle.hide();
        choice.r#box.hide();
        choice.cycle_box.hide();
        choice.text.hide();
    }
    fn show_choice(&self, row: usize, count: usize, position: i32, text: &str) {
        let choice = &self.option_choices[row];
        choice.cycle.set_scroll_range(0, count as i32 - 1);
        choice.cycle.set_scroll_position(position);
        choice.text.replace_text(Some(text));
        choice.cycle.show();
        choice.r#box.show();
        choice.cycle_box.show();
        choice.text.show();
    }
    fn row_scroll(&self, row: usize, ids: StringId) -> Rc<dyn UIScroll> {
        if NeuroNetPreferences::CHOICE_OPTIONS.contains(&ids) {
            self.option_choices[row].cycle.clone()
        } else {
            self.option_scrolls[row].clone()
        }
    }
    fn shift_option_row(&self, row: usize, shift: f32) {
        let offset = Vec3::new(shift, 0.0, 0.0);
        self.option_toggles[row].move_to(offset);
        self.option_scrolls[row].move_to(offset);
        self.option_small_texts[row].move_to(offset);
        self.option_scroll_texts_left[row].move_to(offset);
        self.option_scroll_texts_right[row].move_to(offset);
        self.option_small_buttons[row].move_to(offset);
        self.option_small_button_texts[row].move_to(offset);
        self.option_toggle_texts[row].move_to(offset);
        let choice = &self.option_choices[row];
        choice.cycle.move_to(offset);
        choice.r#box.move_to(offset * 2.0);
        choice.cycle_box.move_to(offset * 2.0);
        choice.text.move_to(offset);
    }
    fn set_option_row_grayed(&self, row: usize, grayed: bool) {
        let color = if grayed {
            InterfaceColors::gray()
        } else {
            InterfaceColors::light_blue()
        };
        set_color(&self.option_texts[row], color);
        set_color(&self.option_small_button_texts[row], color);
        set_color(&self.option_toggle_texts[row], color);
        set_color(&self.option_scroll_texts_left[row], color);
        set_color(&self.option_scroll_texts_right[row], color);
        set_color(&self.option_small_texts[row], color);
        self.option_small_buttons[row]
            .wire_static_control_base()
            .has_color
            .set(grayed);
        set_enabled(&self.option_small_buttons[row], !grayed);
        let toggle = self.option_toggles[row].button_control_base();
        toggle.use_custom_color.set(grayed);
        toggle.enabled.set(!grayed);
        let scroll = self.option_scrolls[row].ui_scroll_base();
        scroll.use_color.set(grayed);
        scroll.enabled.set(!grayed);
        let choice = &self.option_choices[row];
        set_color(&choice.text, color);
        choice.cycle.set_colors(color, color);
        choice.cycle.set_hot_colors(color, color);
        choice.cycle.ui_scroll_base().enabled.set(!grayed);
        choice.r#box.set_custom_color(color, grayed);
        choice.cycle_box.set_custom_color(color, grayed);
    }
    pub fn r#box(&self) -> Rc<StaticControl> {
        self.r#box
            .clone()
            .expect("The window in the game has no options box.")
    }
    pub fn credits_text(&self) -> Rc<dyn TextControl> {
        self.credits_text
            .clone()
            .expect("The window in the game has no credits tab.")
    }
}
