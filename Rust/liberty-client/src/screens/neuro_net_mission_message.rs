use crate::ClientMain;
use crate::bases::NavBar;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::common::WString;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::Space;
use crate::flight::Standing;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextWindow;
use crate::interface::TextControl;
use crate::interface::TextSpec;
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
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::screens::GeneralDialogs;
use crate::screens::MissionMessageMode;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMainButton;
use crate::screens::NeuroNetPause;
use crate::screens::Player;
use crate::screens::formatted_text_list;
use crate::screens::same_object;
use crate::screens::to_upper_invariant;
use crate::screens::write_neuro_net_text;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::ObjectId;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::StringId;
use liberty_game::content::mission_scripts::MissionBaseBase;
use liberty_game::server::DialogButton;
use liberty_game::server::DialogButtons;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_MISSION_MESSAGE_SCANNER_ID: Cell<ObjectId> = Cell::new(Default::default());
    static NEURO_NET_MISSION_MESSAGE_MISSION_TEXT: Rc<FormattedText> = NeuroNetMissionMessage::initial_mission_text();
    static NEURO_NET_MISSION_MESSAGE_MISSION_TITLE: Rc<FormattedText> = NeuroNetMissionMessage::initial_mission_title();
    static NEURO_NET_MISSION_MESSAGE_MISSION_BUTTONS: Cell<DialogButtons> = Cell::new(Default::default());
    static NEURO_NET_MISSION_MESSAGE_SCAN_GOOD: Cell<GoodId> = Cell::new(Default::default());
    static NEURO_NET_MISSION_MESSAGE_OPEN_WINDOW: RefCell<Option<Rc<NeuroNetMissionMessage>>> = RefCell::new(Default::default());
    static NEURO_NET_MISSION_MESSAGE_NEXT_WINDOW_MODE: Cell<MissionMessageMode> = Cell::new(Default::default());
}

pub struct NeuroNetMissionMessage {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub mouse_shown_before_pause: Cell<bool>,
    pub close_button: RefCell<Option<Rc<dyn ButtonControl>>>,
    pub title: RefCell<Option<Rc<dyn TextControl>>>,
    pub text: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub drop_cargo_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub cancel_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub yes_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub no_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub later_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub ok_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    pub mode: Cell<MissionMessageMode>,
    pub time_open: Cell<f32>,
    pub paused_game: Cell<bool>,
}

impl NeuroNetMissionMessage {
    pub fn scanner_id() -> ObjectId {
        NEURO_NET_MISSION_MESSAGE_SCANNER_ID.with(Cell::get)
    }
    pub fn set_scanner_id(value: ObjectId) {
        NEURO_NET_MISSION_MESSAGE_SCANNER_ID.with(|cell| cell.set(value));
    }
    pub const SCAN_MESSAGE_TIME: f32 = 20.0;
    fn initial_mission_text() -> Rc<FormattedText> {
        FormattedText::new()
    }
    pub fn mission_text() -> Rc<FormattedText> {
        NEURO_NET_MISSION_MESSAGE_MISSION_TEXT.with(Clone::clone)
    }
    fn initial_mission_title() -> Rc<FormattedText> {
        FormattedText::new()
    }
    pub fn mission_title() -> Rc<FormattedText> {
        NEURO_NET_MISSION_MESSAGE_MISSION_TITLE.with(Clone::clone)
    }
    pub fn mission_buttons() -> DialogButtons {
        NEURO_NET_MISSION_MESSAGE_MISSION_BUTTONS.with(Cell::get)
    }
    pub fn set_mission_buttons(value: DialogButtons) {
        NEURO_NET_MISSION_MESSAGE_MISSION_BUTTONS.with(|cell| cell.set(value));
    }
    pub fn scan_good() -> GoodId {
        NEURO_NET_MISSION_MESSAGE_SCAN_GOOD.with(Cell::get)
    }
    pub fn set_scan_good(value: GoodId) {
        NEURO_NET_MISSION_MESSAGE_SCAN_GOOD.with(|cell| cell.set(value));
    }
    pub fn with_static_open_window<R>(
        f: impl FnOnce(&RefCell<Option<Rc<NeuroNetMissionMessage>>>) -> R,
    ) -> R {
        NEURO_NET_MISSION_MESSAGE_OPEN_WINDOW.with(f)
    }
    pub fn next_window_mode() -> MissionMessageMode {
        NEURO_NET_MISSION_MESSAGE_NEXT_WINDOW_MODE.with(Cell::get)
    }
    pub fn set_next_window_mode(value: MissionMessageMode) {
        NEURO_NET_MISSION_MESSAGE_NEXT_WINDOW_MODE.with(|cell| cell.set(value));
    }
    pub const IDS_ACCEPT_TIP: StringId = StringId(821);
    pub const IDS_DECLINE_TIP: StringId = StringId(822);
    pub const IDS_POSTPONE_TIP: StringId = StringId(823);
    pub const IDS_LATER: StringId = StringId(1570);
    pub const IDS_DROP_CARGO_TIP: StringId = StringId(824);
    pub const IDS_DROP_CARGO: StringId = StringId(1311);
    pub const IDS_KEEP_CARGO_TIP: StringId = StringId(1598);
    pub const IDS_CANCEL: StringId = StringId(1597);
    pub const IDS_CARGO_DEMAND: StringId = StringId(1310);
    pub const IDS_OPEN_PARENTHESIS: StringId = StringId(970);
    pub const IDS_CLOSE_PARENTHESIS: StringId = StringId(971);
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown_before_pause: Cell::new(false),
            close_button: RefCell::new(None),
            title: RefCell::new(None),
            text: RefCell::new(None),
            drop_cargo_button: RefCell::new(None),
            cancel_button: RefCell::new(None),
            yes_button: RefCell::new(None),
            no_button: RefCell::new(None),
            later_button: RefCell::new(None),
            ok_button: RefCell::new(None),
            mode: Cell::new(MissionMessageMode::None),
            time_open: Cell::new(0.0),
            paused_game: Cell::new(false),
        });
        Self::with_static_open_window(|open| open.replace(Some(window.clone())));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn make_close_button(&self) -> Rc<dyn ButtonControl> {
        self.create_button_control(
            Some("MissionCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.401, 0.237, 0.0),
                hardpoint: None,
                size: Vector::new(0.018, 0.018, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        )
    }
    pub fn scan_notify(scanner_id: ObjectId, good: GoodId) {
        Self::set_scanner_id(scanner_id);
        Self::set_scan_good(good);

        let mut count = 0;
        let items = Player::equipment().equip.borrow().clone();
        for item in &items {
            if GoodList::get_good_id(item.get_archetype_id()) == good {
                count = item.get_count();
                break;
            }
        }

        let message = FormattedText::new();
        message.begin_mad_lib(Self::IDS_CARGO_DEMAND);
        message.append_good(Self::scan_good());
        message.append_string(Self::IDS_OPEN_PARENTHESIS);
        message.append_int(count as u32);
        message.append_string(Self::IDS_CLOSE_PARENTHESIS);

        Self::mission_text().copy_from(&message);
        Self::open_window(MissionMessageMode::Scan);
    }
    pub fn show_pop_up(
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    ) {
        Self::mission_title().copy_from(title);
        Self::set_mission_buttons(buttons);
        let opened = NeuroNetMainButton::opened();
        if let Some(opened) = opened {
            opened.close();
        }
        Self::mission_text().copy_from(text);
        Self::open_window(MissionMessageMode::Popup);
    }
    pub fn close_window() {
        let window = Self::with_static_open_window(|open| open.borrow().clone());
        if let Some(window) = window {
            WindowManager::set_neuro_net_dialog_open(false);
            WindowManager::destroy(Some(&window.window3_d_rc()));
        }
    }
    pub fn open_window(mode: MissionMessageMode) {
        Self::close_window();
        Self::set_next_window_mode(mode);
        WindowManager::create_window(
            Some("NeuroNetMissionMessage".to_string()),
            Some("NeuroNetMissionMessage".to_string()),
            None,
            None,
        );
    }
}

impl LinkTree<dyn Window3D> for NeuroNetMissionMessage {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetMissionMessage {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_static_open_window(|open| open.replace(None));
        if self.paused_game.get() {
            self.paused_game.set(false);
            NeuroNetPause::resume(self.mouse_shown_before_pause.get());
        }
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
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.mode.set(Self::next_window_mode());
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        let mut size = self.base.size.get();
        size.set(&self.base.object);
        self.base.size.set(size);

        if self.mode.get() == MissionMessageMode::Popup {
            if !Player::is_docked() {
                self.mouse_shown_before_pause.set(NeuroNetPause::suspend());
                self.paused_game.set(true);
            }
            WindowManager::set_neuro_net_dialog_open(true);
            Mouse::set_is_enabled(true);
            Mouse::set_cursor(Some("Arrow"), false);
        }

        self.base.base.layer.set(GeneralDialogs::DIALOG_LAYER);
        self.base.base.z_order.set(1);

        if self.mode.get() != MissionMessageMode::Popup {
            *self.close_button.borrow_mut() = Some(self.make_close_button());
        }

        let title_ids = if self.mode.get() == MissionMessageMode::Scan {
            StringId::None
        } else {
            MissionBaseBase::IDS_MISSION_FAILED
        };
        let title = self.create_text(
            Some("MissionMessageTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.417, 0.258, 0.0),
                hardpoint: None,
                width: 0.837,
                height: 0.06,
                ids: title_ids,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        *self.title.borrow_mut() = Some(title.clone());

        if self.mode.get() == MissionMessageMode::Popup {
            let mut formatted = String::new();
            Self::mission_title().format(&mut formatted, NeuroNet::BUFFER_SIZE);
            write_neuro_net_text(&formatted);
            write_neuro_net_text(&to_upper_invariant(&NeuroNet::text()));
            title.replace_text(Some(&NeuroNet::text()));

            let buttons = Self::mission_buttons();
            if buttons.yes {
                let yes_button = self.create_button(
                    Some("MMYesButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vector::new(-0.23, -0.209, 0.0),
                        size: Vector::new(0.1, 0.026, 0.0),
                        white: false,
                        tool_tip: NeuroNetMissionMessage::IDS_ACCEPT_TIP,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                self.create_text(
                    Some("MMYesText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vector::new(-0.33, -0.187, 0.0),
                        hardpoint: None,
                        width: 0.198,
                        height: 0.03,
                        ids: ResourceStrings::IDS_YES,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                *self.yes_button.borrow_mut() = Some(yes_button);
            }
            if buttons.no {
                let no_button = self.create_button(
                    Some("MMNoButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vector::new(0.0, -0.209, 0.0),
                        size: Vector::new(0.1, 0.026, 0.0),
                        white: false,
                        tool_tip: NeuroNetMissionMessage::IDS_DECLINE_TIP,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                self.create_text(
                    Some("MMNoText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vector::new(-0.098, -0.187, 0.0),
                        hardpoint: None,
                        width: 0.198,
                        height: 0.03,
                        ids: ResourceStrings::IDS_NO,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                *self.no_button.borrow_mut() = Some(no_button);
            }
            if buttons.later {
                let later_button = self.create_button(
                    Some("MMLaterButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vector::new(0.23, -0.209, 0.0),
                        size: Vector::new(0.1, 0.026, 0.0),
                        white: false,
                        tool_tip: NeuroNetMissionMessage::IDS_POSTPONE_TIP,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                self.create_text(
                    Some("MMLaterText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vector::new(0.132, -0.187, 0.0),
                        hardpoint: None,
                        width: 0.198,
                        height: 0.03,
                        ids: NeuroNetMissionMessage::IDS_LATER,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                *self.later_button.borrow_mut() = Some(later_button);
            }
            if buttons.close {
                *self.close_button.borrow_mut() = Some(self.make_close_button());
                let ok_button = self.create_button(
                    Some("MMOkButton"),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position: Vector::new(-0.012, -0.209, 0.0),
                        size: Vector::new(0.1, 0.026, 0.0),
                        white: false,
                        tool_tip: StringId::None,
                        command: UserCommand::None,
                        sides: None,
                    },
                );
                self.create_text(
                    Some("MMOkText"),
                    TextSpec {
                        font: Some("ButtonText"),
                        position: Vector::new(-0.109, -0.187, 0.0),
                        hardpoint: None,
                        width: 0.195,
                        height: 0.03,
                        ids: ResourceStrings::IDS_OK,
                        justification: TextAlignment::Center,
                        tool_tip: StringId::None,
                    },
                    true,
                );
                *self.ok_button.borrow_mut() = Some(ok_button);
            }
        }

        if self.mode.get() == MissionMessageMode::Scan {
            let drop_cargo_button = self.create_button(
                Some("DropCargoButton"),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(-0.184, -0.209, 0.0),
                    size: Vector::new(0.133, 0.026, 0.0),
                    white: false,
                    tool_tip: NeuroNetMissionMessage::IDS_DROP_CARGO_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            self.create_text(
                Some("DropCargoText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: Vector::new(-0.313, -0.187, 0.0),
                    hardpoint: None,
                    width: 0.26,
                    height: 0.03,
                    ids: NeuroNetMissionMessage::IDS_DROP_CARGO,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            let cancel_button = self.create_button(
                Some("DCCancelButton"),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(0.18, -0.209, 0.0),
                    size: Vector::new(0.133, 0.026, 0.0),
                    white: false,
                    tool_tip: NeuroNetMissionMessage::IDS_KEEP_CARGO_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            self.create_text(
                Some("DCCancelText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: Vector::new(0.05, -0.187, 0.0),
                    hardpoint: None,
                    width: 0.26,
                    height: 0.03,
                    ids: NeuroNetMissionMessage::IDS_CANCEL,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            *self.drop_cargo_button.borrow_mut() = Some(drop_cargo_button);
            *self.cancel_button.borrow_mut() = Some(cancel_button);

            let scanner = ObjectDatabase::find_by_id(Self::scanner_id(), ObjectKind::Any);
            let simple = scanner.and_then(|scanner| {
                SimpleObjectBase::cast_base(Some(&(scanner as Rc<dyn ICommonObjectLink>)))
            });
            if let Some(simple) = simple {
                let name = WString::new();
                ObjectNames::get_pilot_name(Some(&simple), &name);
                if !name.empty() {
                    write_neuro_net_text(&name.required_text());
                    title.replace_text(Some(&NeuroNet::text()));
                }
                name.delete();
            }
        }

        let text = self.create_rich_text(
            Some("MissionMessageText"),
            0.77,
            0.37,
            Vector::new(-0.39, 0.276, -1.288),
            true,
        );
        *self.text.borrow_mut() = Some(text.clone());
        let list = formatted_text_list(&Self::mission_text());
        text.set_scroll(0, 0);
        text.clear();
        text.append(&list);

        self.set_offset(Vector::new(0.0, 0.076, -1.288));
        self.move_to(self.base.base.transform.get().translation);
        NeuroNet::close_window();
        NavBar::resume_pending_entry(true);
        let result = window3_d_setup(self, parent, setup);
        list.delete();
        result
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3_d_update(self);

        if !self.paused_game.get() && (NeuroNet::is_window_open() || NavBar::is_vendor_open()) {
            if self.mode.get() == MissionMessageMode::Popup {
                ClientMain::server().pop_up_dialog(Player::client_id(), DialogButton::Later);
            }
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return;
        }

        if self.mode.get() == MissionMessageMode::Scan {
            let player = Space::get_player();
            let scanner = ObjectDatabase::find_by_id(Self::scanner_id(), ObjectKind::Any);
            let lost = match (&scanner, &player) {
                (Some(scanner), Some(_)) => {
                    SimpleObjectBase::cast_base(Some(
                        &(scanner.clone() as Rc<dyn ICommonObjectLink>),
                    ))
                    .is_none()
                        || NeuroNet::get_standing(player.as_ref(), Some(scanner))
                            == Standing::Hostile
                }
                _ => true,
            };
            if lost {
                self.time_open.set(Self::SCAN_MESSAGE_TIME);
            }
            self.time_open
                .set((self.time_open.get() as f64 + FrameTiming::get_delta()) as f32);
            if self.time_open.get() > Self::SCAN_MESSAGE_TIME {
                WindowManager::destroy(Some(&self.window3_d_rc()));
            }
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
        if Mouse::is_enabled() {
            window_control_draw(self);
        }
    }
}

impl WindowControl for NeuroNetMissionMessage {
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

        let is_sender = |button: &RefCell<Option<Rc<dyn WireButtonControl>>>| {
            same_object(sender, button.borrow().as_ref())
        };
        if is_sender(&self.drop_cargo_button) {
            let cargo_archetype_id = GoodList::get_archetype_id(Self::scan_good());
            if cargo_archetype_id != ArchetypeId::none() {
                let item = Player::find_cargo(cargo_archetype_id);
                let player = Space::get_player();
                if let (Some(item), Some(player)) = (item, player)
                    && !item.is_equipped()
                {
                    player.jettison_cargo(
                        item.get_id(),
                        item.get_count() as u32,
                        Player::client_id(),
                    );
                }
            }
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return true;
        }
        if is_sender(&self.cancel_button) {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return true;
        }

        let answer = if is_sender(&self.yes_button) {
            DialogButton::Yes
        } else if is_sender(&self.no_button) {
            DialogButton::No
        } else if is_sender(&self.later_button) {
            DialogButton::Later
        } else if same_object(sender, self.close_button.borrow().as_ref())
            || is_sender(&self.ok_button)
        {
            if Self::next_window_mode() == MissionMessageMode::Popup {
                DialogButton::Close
            } else {
                DialogButton::None
            }
        } else {
            return false;
        };

        if answer != DialogButton::None {
            ClientMain::server().pop_up_dialog(Player::client_id(), answer);
        }
        WindowManager::set_neuro_net_dialog_open(false);
        WindowManager::destroy(Some(&self.window3_d_rc()));
        true
    }
}

impl IDataViewOwner for NeuroNetMissionMessage {}
