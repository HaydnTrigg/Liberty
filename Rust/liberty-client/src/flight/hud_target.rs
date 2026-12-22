use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::IFont;
use crate::common::Letterbox;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::WString;
use crate::common::WireSphere;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::HudObjectInfo;
use crate::flight::HudObjectText;
use crate::flight::HudTargetBase;
use crate::flight::HudTargetBaseBase;
use crate::flight::IHudItem;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::ObjectTextLines;
use crate::flight::Space;
use crate::flight::Standing;
use crate::flight::SubObjectFlash;
use crate::flight::TargetWindowMode;
use crate::flight::hud_target_base_delete;
use crate::flight::hud_target_base_draw;
use crate::flight::hud_target_base_handle_message;
use crate::flight::hud_target_base_update;
use crate::flight::is_sender;
use crate::interface::ButtonMoverState;
use crate::interface::ButtonScalerState;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IButtonMover;
use crate::interface::IButtonScaler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::StaticSpec;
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
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::screens::Chat;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetHelp;
use crate::screens::NeuroNetScanner;
use crate::screens::NeuroNetTrade;
use crate::screens::Player;
use crate::screens::ToolTip;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::ArchetypeId;
use liberty_game::common::AttachedEquipBase;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupTraverser;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::Loot;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::SubObjectIds;
use liberty_game::common::TextStyle;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::GroupMessageType;
use liberty_game::server::InterfaceState;
use liberty_game::server::TradeResult;
use liberty_graphics::BlendFactor;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_TARGET_SCANNING_CARGO_LINE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("scanning_cargo")));
    static HUD_TARGET_CURRENT: RefCell<Option<Rc<HudTarget>>> = RefCell::new(Default::default());
    static HUD_TARGET_TRADE_REQUEST_SENT: Cell<bool> = Cell::new(Default::default());

}

pub struct HudTarget {
    pub this: Weak<Self>,
    pub base: HudTargetBaseBase,
    pub name_text: OnceCell<Rc<dyn TextControl>>,
    pub sub_target_text: OnceCell<Rc<dyn TextControl>>,
    pub scan_button: OnceCell<Rc<dyn WindowControl>>,
    pub tractor_button: OnceCell<Rc<dyn WindowControl>>,
    pub trade_button: OnceCell<Rc<dyn WindowControl>>,
    pub previous_button: OnceCell<Rc<dyn WindowControl>>,
    pub next_button: OnceCell<Rc<dyn WindowControl>>,
    pub comm_button: OnceCell<Rc<dyn WindowControl>>,
    pub request_group_button: OnceCell<Rc<dyn WindowControl>>,
    pub close_button: OnceCell<Rc<dyn WindowControl>>,
    pub trade_request_title: Rc<dyn RenderDisplayList>,
    pub flash: Rc<SubObjectFlash>,
    pub details_timer: Cell<f32>,
    pub had_object: Cell<bool>,
    pub parts: RefCell<BTreeMap<u16, Option<Rc<EngineInstance>>>>,
    pub part_index: Cell<i32>,
    pub part_count: Cell<i32>,
    pub hardpoints: RefCell<Vec<String>>,
    pub scan_point_count: Cell<i32>,
    pub scan_next_hardpoint: Cell<i32>,
    pub scanner_open: Cell<bool>,
    pub scan_from: Cell<Vector>,
    pub scan_to: Cell<Vector>,
    pub scan_time: Cell<f32>,
    pub scan_restart: Cell<bool>,
    pub scan_trail: RefCell<Vec<Vector>>,
    pub scan_trail_count: Cell<i32>,
    pub minimized_frame: OnceCell<Rc<dyn WindowControl>>,
    pub contact_list_button: OnceCell<Rc<dyn WindowControl>>,
    pub target_button: OnceCell<Rc<dyn WindowControl>>,
    pub next_enemy_button: OnceCell<Rc<dyn WindowControl>>,
    pub formation_list: OnceCell<Rc<dyn WindowControl>>,
    pub mode: Cell<TargetWindowMode>,
    pub shown_mode: Cell<TargetWindowMode>,
    pub formation_shown: Cell<bool>,
    pub rank_text: OnceCell<Rc<dyn WindowControl>>,
    pub rank_shown: Cell<f32>,
    pub rank: Cell<f32>,
    pub hostile: Cell<bool>,
    pub small_font: RefCell<Option<Rc<dyn IFont>>>,
    pub player_name_font: RefCell<Option<Rc<dyn IFont>>>,
    pub first_update: Cell<bool>,
    pub button_scaler_state: Rc<ButtonScalerState>,
}

impl HudTarget {
    pub fn scanning_cargo_line_id() -> u32 {
        HUD_TARGET_SCANNING_CARGO_LINE_ID.with(Cell::get)
    }
    pub fn set_scanning_cargo_line_id(value: u32) {
        HUD_TARGET_SCANNING_CARGO_LINE_ID.with(|cell| cell.set(value));
    }
    pub const IDS_TARGET_STATUS: StringId = StringId(1022);
    pub const IDS_PREVIOUS_SUB_TARGET: StringId = StringId(1056);
    pub const IDS_NEXT_SUB_TARGET: StringId = StringId(1055);
    pub const IDS_START_SCANNER: StringId = StringId(1088);
    pub const IDS_TOGGLE_TRACTOR_BEAM: StringId = StringId(3010);
    pub const IDS_HAIL: StringId = StringId(1021);
    pub const IDS_INVITE_TO_GROUP: StringId = StringId(1569);
    pub const IDS_REQUEST_TRADE: StringId = StringId(3011);
    pub const IDS_SWITCH_TO_CONTACT_LIST: StringId = StringId(1096);
    pub const IDS_SWITCH_TO_TARGET: StringId = StringId(1535);
    pub const IDS_CLOSEST_ENEMY: StringId = StringId(994);
    pub const IDS_FORMATION_MEMBERS: StringId = StringId(1548);
    pub const IDS_TOUGHNESS_RATING: StringId = StringId(1396);
    pub const IDS_LEVEL: StringId = StringId(1561);
    pub const SCAN_TRAIL_LENGTH: i32 = 10;
    pub const REFRESH_TIME: f32 = 1.0;
    pub const TYPE_SPEED: u32 = 20;
    pub const TRADE_REQUEST_TITLE_INFOCARD: StringId = StringId(393328);
    pub const TRADE_RANGE: f32 = 1500.0;
    pub const TARGET_RANGE_SQUARED: f32 = 100000000.0;
    pub const SCAN_STEP_TIME: f32 = 0.3;
    const HANDLED_EVENTS: [UserCommand; 16] = [
        UserCommand::Target,
        UserCommand::NextSubtarget,
        UserCommand::PreviousSubtarget,
        UserCommand::TargetChanged,
        UserCommand::ContactList,
        UserCommand::SwitchToTarget,
        UserCommand::FormationList,
        UserCommand::TractorBeam,
        UserCommand::NextEnemy,
        UserCommand::PreviousEnemy,
        UserCommand::ClosestEnemy,
        UserCommand::FireForward,
        UserCommand::GroupInvite,
        UserCommand::TradeRequest,
        UserCommand::ClearTarget,
        UserCommand::ScanCargo,
    ];
    const NEXT_ENEMY_PLACES: [Vector; 3] = [
        Vector {
            x: -0.479,
            y: -0.37,
            z: 0.0,
        },
        Vector {
            x: -0.479,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: -0.465,
            y: -0.171,
            z: 0.0,
        },
    ];
    const SCAN_PLACES: [Vector; 3] = [
        Vector {
            x: -0.411,
            y: -0.37,
            z: 0.0,
        },
        Vector {
            x: -0.411,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: -0.397,
            y: -0.171,
            z: 0.0,
        },
    ];
    const COMM_PLACES: [Vector; 3] = [
        Vector {
            x: -0.445,
            y: -0.37,
            z: 0.0,
        },
        Vector {
            x: -0.445,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: -0.431,
            y: -0.171,
            z: 0.0,
        },
    ];
    const CONTACT_LIST_PLACES: [Vector; 3] = [
        Vector {
            x: -0.343,
            y: -0.37,
            z: 0.0,
        },
        Vector {
            x: -0.343,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: -0.295,
            y: -0.171,
            z: 0.0,
        },
    ];
    const TARGET_PLACES: [Vector; 3] = [
        Vector {
            x: -0.377,
            y: -0.37,
            z: 0.0,
        },
        Vector {
            x: -0.377,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: -0.329,
            y: -0.171,
            z: 0.0,
        },
    ];
    pub fn current() -> Option<Rc<HudTarget>> {
        Self::with_current(|cell| cell.borrow().clone())
    }
    fn control<T: ?Sized>(cell: &OnceCell<Rc<T>>) -> &Rc<T> {
        cell.get().expect("The target window is not set up.")
    }
    fn moved_controls(&self) -> [(&Rc<dyn WindowControl>, [Vector; 3]); 7] {
        [
            (
                Self::control(&self.next_enemy_button),
                Self::NEXT_ENEMY_PLACES,
            ),
            (Self::control(&self.scan_button), Self::SCAN_PLACES),
            (Self::control(&self.tractor_button), Self::SCAN_PLACES),
            (Self::control(&self.comm_button), Self::COMM_PLACES),
            (Self::control(&self.request_group_button), Self::COMM_PLACES),
            (
                Self::control(&self.contact_list_button),
                Self::CONTACT_LIST_PLACES,
            ),
            (Self::control(&self.target_button), Self::TARGET_PLACES),
        ]
    }
    fn select_mode_buttons(&self) {
        let mode = self.mode.get();
        Self::control(&self.contact_list_button)
            .set_selected(mode == TargetWindowMode::ContactList);
        Self::control(&self.target_button).set_selected(mode == TargetWindowMode::Target);
        Self::control(&self.formation_list).set_selected(mode == TargetWindowMode::Formation);
    }
    fn show_details(&self, shown: bool) {
        let details = [
            &self.rank_text,
            &self.previous_button,
            &self.next_button,
            &self.trade_button,
        ];
        for control in details {
            Self::control(control).set_shown(shown);
        }
    }
    fn show_texts(&self, shown: bool) {
        Self::control(&self.name_text).set_shown(shown);
        Self::control(&self.sub_target_text).set_shown(shown);
    }
    fn moving_or_scaling(&self) -> bool {
        IButtonMover::is_active(self) || IButtonScaler::is_active(self)
    }
    fn common_view_object(&self) -> Option<Rc<dyn GameObject>> {
        self.view_object().and_then(|object| object.common_object())
    }
    fn hide_scanner() {
        if let Some(scanner) = WindowManager::find(Some("NN_Scanner")) {
            scanner.handle_command(WindowCommand::Hide, None, 0);
        }
    }
    fn color_texts(&self) {
        let color =
            NeuroNet::get_object_color(self.watched_object().as_ref(), self.view_object().as_ref());
        Self::control(&self.name_text).set_custom_color(color, true);
        Self::control(&self.sub_target_text).set_custom_color(color, true);
    }
    fn target_part(&self, choose: impl FnOnce(i32, i32) -> i32) {
        let count = self.list_parts(&mut self.parts.borrow_mut());
        if self.part_count.get() != count {
            self.part_count.set(count);
            self.part_index.set(0);
        }
        if count <= 0 || self.base.shown_object.get().is_none() {
            return;
        }
        self.part_index.set(choose(self.part_index.get(), count));
        let id = self.part_id(&mut self.parts.borrow_mut(), self.part_index.get());
        if id != SubObjectIds::NONE {
            Hud::target_object(self.required_shown_object().get_id(), id);
        }
    }
    pub fn with_current<R>(f: impl FnOnce(&RefCell<Option<Rc<HudTarget>>>) -> R) -> R {
        HUD_TARGET_CURRENT.with(f)
    }
    pub fn trade_request_sent() -> bool {
        HUD_TARGET_TRADE_REQUEST_SENT.with(Cell::get)
    }
    pub fn set_trade_request_sent(value: bool) {
        HUD_TARGET_TRADE_REQUEST_SENT.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        let target = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudTargetBaseBase::new(),
            name_text: OnceCell::new(),
            sub_target_text: OnceCell::new(),
            scan_button: OnceCell::new(),
            tractor_button: OnceCell::new(),
            trade_button: OnceCell::new(),
            previous_button: OnceCell::new(),
            next_button: OnceCell::new(),
            comm_button: OnceCell::new(),
            request_group_button: OnceCell::new(),
            close_button: OnceCell::new(),
            trade_request_title: RenderDisplayListBase::new_rc(),
            flash: SubObjectFlash::new(),
            details_timer: Cell::new(0.0),
            had_object: Cell::new(false),
            parts: RefCell::new(BTreeMap::new()),
            part_index: Cell::new(0),
            part_count: Cell::new(0),
            hardpoints: RefCell::new(Vec::new()),
            scan_point_count: Cell::new(0),
            scan_next_hardpoint: Cell::new(0),
            scanner_open: Cell::new(false),
            scan_from: Cell::new(Vector::default()),
            scan_to: Cell::new(Vector::default()),
            scan_time: Cell::new(0.0),
            scan_restart: Cell::new(false),
            scan_trail: RefCell::new(vec![Vector::default(); Self::SCAN_TRAIL_LENGTH as usize]),
            scan_trail_count: Cell::new(0),
            minimized_frame: OnceCell::new(),
            contact_list_button: OnceCell::new(),
            target_button: OnceCell::new(),
            next_enemy_button: OnceCell::new(),
            formation_list: OnceCell::new(),
            mode: Cell::new(TargetWindowMode::ContactList),
            shown_mode: Cell::new(TargetWindowMode::ContactList),
            formation_shown: Cell::new(false),
            rank_text: OnceCell::new(),
            rank_shown: Cell::new(0.0),
            rank: Cell::new(0.0),
            hostile: Cell::new(false),
            small_font: RefCell::new(None),
            player_name_font: RefCell::new(None),
            first_update: Cell::new(false),
            button_scaler_state: ButtonScalerState::new(),
        });
        Self::with_current(|cell| *cell.borrow_mut() = Some(target.clone()));
        let base = &target.base;
        base.open_position.set(Vector::new(-0.296, -0.367, 0.0));
        target.setup(None, None);
        base.base.base.set_name(Some("HUD_Target".to_string()));
        base.view_center.set(Vector::new(-0.387, -0.29, -1.0));
        *base.base.base.r#type.borrow_mut() = Some("HUD_Target".to_string());
        base.view_half_width.set(0.11);
        base.view_half_height.set(0.11);
        base.shown_object.copy_from(None);
        target.scan_restart.set(true);
        target.rank_shown.set(-1.0);
        *target.small_font.borrow_mut() = Font::find_font(Some("HudSmall"));
        *target.player_name_font.borrow_mut() = Font::find_font(Some("PlayerName"));

        for event in Self::HANDLED_EVENTS {
            EventIHandler::add(&*target, event);
        }

        target.first_update.set(true);
        target
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn part_id(&self, list: &mut BTreeMap<u16, Option<Rc<EngineInstance>>>, index: i32) -> u16 {
        self.list_parts(list);
        if index < 0 {
            return SubObjectIds::NONE;
        }
        list.keys()
            .nth(index as usize)
            .copied()
            .unwrap_or(SubObjectIds::NONE)
    }
    pub fn stop_trade() {
        let server = ClientMain::server();
        server.stop_trade_request(Player::client_id(), Player::client_id());
        server.terminate_trade(Player::client_id(), TradeResult::Stopped);
        Self::set_trade_request_sent(false);
    }
    pub fn required() -> Rc<HudTarget> {
        Self::current().expect("There is no target window.")
    }
    pub fn update_details(&self, full: bool) {
        self.details_timer
            .set(self.details_timer.get() + FrameTiming::get_delta() as f32);
        if self.details_timer.get() <= Self::REFRESH_TIME {
            return;
        }
        self.details_timer
            .set(self.details_timer.get() - Self::REFRESH_TIME);

        let is_open = self.base.is_open.get();
        if is_open && self.base.shown_object.get().is_some() && full {
            if self.base.item_state.target.get().is_some() {
                self.color_texts();
            }
            self.show_names();
        }

        let ship = Ship::cast_game_object_2(self.common_view_object().as_ref());
        let mut has_parts = self.base.shown_object.get().is_some() && self.part_count.get() > 0;
        if ship
            .as_ref()
            .is_some_and(|ship| ship.simple_object_base().r#type.get() != ObjectType::Capital)
        {
            has_parts = false;
        }
        if full {
            Self::control(&self.previous_button).set_shown(has_parts && is_open);
            Self::control(&self.next_button).set_shown(has_parts && is_open);

            let rank_text = Self::control(&self.rank_text);
            if ship.is_some() {
                if is_open && !IButtonMover::is_active(self) {
                    rank_text.show();
                    self.rank
                        .set(self.required_shown_object().get_toughness() as f32);
                    if self.rank.get() < 0.0 || self.rank.get() > 10000.0 {
                        self.rank.set(self.rank_shown.get());
                    }
                    if self.rank.get() != self.rank_shown.get() {
                        self.rank_shown.set(self.rank.get());
                        let mut text =
                            ResourceStrings::load(Self::IDS_LEVEL, NeuroNet::BUFFER_SIZE);
                        text.push_str(&format!(
                            " {}",
                            FloatConversion::float_to_int(self.rank.get())
                        ));
                        rank_text.replace_text(Some(&text));
                    }
                }
            } else {
                rank_text.hide();
            }
        }

        let loot = Loot::cast_game_object(self.common_view_object().as_ref());
        let mut hide_scan = true;
        if loot.is_none()
            && ship.is_some()
            && let Some(player) = Space::get_player()
        {
            let distance =
                (self.required_shown_object().get_position() - player.get_position()).magnitude();
            if let Some(own) = Ship::cast_game_object_2(player.common_object().as_ref()) {
                let scanner = ScannerEquip::cast(
                    own.equipped_object_base()
                        .equip_manager
                        .find_first(EquipType::Scanner)
                        .as_ref(),
                );
                if scanner.is_some_and(|scanner| {
                    distance <= scanner.scanner_archetype().cargo_scan_range.get()
                }) {
                    hide_scan = false;
                }
            }
        }
        let scan_button = Self::control(&self.scan_button);
        scan_button.set_shown(!hide_scan);
        let window = WindowManager::find(Some("NN_Scanner"));
        self.scanner_open.set(window.is_some());
        scan_button.set_selected(self.scanner_open.get());
        if let Some(window) = window.filter(|_| hide_scan) {
            window.handle_command(WindowCommand::Hide, None, 0);
        }

        Self::control(&self.tractor_button).set_shown(loot.is_some());
        let is_player_ship = ship.as_ref().is_some_and(|ship| ship.player.get());
        Self::control(&self.comm_button).set_shown(!(ship.is_none() || is_player_ship));
        Self::control(&self.request_group_button).set_shown(is_player_ship);
        self.update_trade_button();
    }
    pub fn update_trade_button(&self) {
        let ship = Ship::cast_game_object_2(self.common_view_object().as_ref());
        let mut distance = 999999.0;
        if ship.is_some()
            && let Some(player) = Space::get_player()
        {
            distance =
                (self.required_shown_object().get_position() - player.get_position()).magnitude();
        }
        let trading = || NeuroNetTrade::with_open_window(|window| window.borrow().is_some());
        if distance > Self::TRADE_RANGE && (Self::trade_request_sent() || trading()) {
            Self::stop_trade();
        }

        let show = !trading()
            && distance <= Self::TRADE_RANGE
            && ship.is_some_and(|ship| {
                ship.get_owner_player() != ClientId::none()
                    && ship.get_owner_player() != Player::client_id()
            });
        Self::control(&self.trade_button).set_shown(show);
    }
    pub fn verify_target(&self) -> Option<Rc<dyn SpaceObject>> {
        let ship = Ship::cast_game_object_2(
            self.watched_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        )?;
        ship.verify_target();
        if self.base.shown_object.get().is_some() {
            let object = ObjectDatabase::find_object_kind(
                Some(&self.required_shown_object().read_only_space_object_rc()),
                ObjectKind::Any,
            );
            if object.is_none_or(|object| object.is_vanished()) {
                self.base.item_state.required_target().set_target(
                    None,
                    SubObjectIds::NONE,
                    Player::client_id(),
                );
            }
        }
        ship.get_target()
    }
    pub fn draw_sphere(&self, simple: &Rc<dyn SimpleObject>) {
        let color = Rgba::scale(InterfaceColors::light_blue_alpha(), 0.8);
        OpenGl::color4ubv(&[color.r, color.g, color.b, color.a]);
        let mut center = Vector::default();
        let radius = simple.get_physical_radius(&mut center);
        WireSphere::draw(
            Some(&(self.base.camera.clone() as Rc<dyn IRenderCamera>)),
            self.required_shown_object().get_transform(),
            radius,
            16,
            16,
        );
    }
    pub fn draw_flash(&self, simple: Option<&Rc<dyn SimpleObject>>) {
        let sub_object = self.flash.sub_object.get();
        if sub_object == SubObjectIds::NONE {
            return;
        }
        let Some(object) = EquippedObjectBase::cast_game_object(
            simple.map(|simple| simple.game_object_rc()).as_ref(),
        ) else {
            return;
        };
        let mut position = Vector::default();
        if !object.get_sub_object_center_of_mass(sub_object, &mut position) {
            position = self.required_shown_object().get_position();
        }
        let mut screen = Vector::default();
        if self.base.camera.vector_to_screen(&mut screen, position) {
            self.flash
                .draw(Some(&WindowManager::get_camera()), &mut screen);
        }
    }
    pub fn get_picked_name(&self, name: &mut String) {
        name.clear();
        let sub_object = self.flash.sub_object.get();
        if sub_object == SubObjectIds::NONE {
            return;
        }
        let Some(object) = EquippedObjectBase::cast_game_object(self.common_view_object().as_ref())
        else {
            return;
        };
        let base = object.equipped_object_base();

        let ids;
        if let Some(group) = base.collision_group_manager.find_by_id(sub_object) {
            ids = NeuroNet::get_part_name(group.get_collision_group_type());
        } else {
            let equipment =
                AttachedEquipBase::cast_equip(base.equip_manager.find_by_id(sub_object).as_ref());
            let Some(equipment) = equipment.filter(|equipment| equipment.is_connected()) else {
                return;
            };
            ids = equipment
                .get_archetype()
                .archetype_root_base()
                .ids_name
                .get();
        }
        *name = ResourceStrings::load(ids, 128);
    }
    pub fn target_next_part(&self) {
        self.target_part(|index, count| if index + 1 >= count { 0 } else { index + 1 });
    }
    pub fn target_previous_part(&self) {
        self.target_part(|index, count| if index - 1 < 0 { count - 1 } else { index - 1 });
    }
    pub fn list_parts(&self, parts: &mut BTreeMap<u16, Option<Rc<EngineInstance>>>) -> i32 {
        parts.clear();
        if let Some(object) =
            EquippedObjectBase::cast_game_object(self.common_view_object().as_ref())
        {
            let base = object.equipped_object_base();
            let groups = CollisionGroupTraverser::new();
            while let Some(group) = base.collision_group_manager.traverse(&groups) {
                parts.insert(group.get_id(), group.get_root_instance());
            }

            for equipment in base
                .equip_manager
                .equipment(EquipType::Attached & !EquipType::Shield, false)
            {
                let attached = equipment
                    .as_attached_equip()
                    .expect("Specified cast is not valid.");
                if attached.is_connected()
                    && attached
                        .get_archetype()
                        .archetype_root_base()
                        .ids_name
                        .get()
                        != StringId::None
                {
                    parts.insert(attached.get_id(), attached.get_root_instance());
                }
            }
        }
        parts.len() as i32
    }
    pub fn next_scan_point(&self, point: &mut Vector) {
        if self.scan_next_hardpoint.get() >= self.scan_point_count.get() {
            self.scan_next_hardpoint.set(0);
        }
        let index = self.scan_next_hardpoint.get();
        self.scan_next_hardpoint.set(index + 1);
        if self.scan_next_hardpoint.get() >= self.scan_point_count.get() {
            self.scan_next_hardpoint.set(0);
        }

        let mut instance = None;
        let mut hardpoint = HardpointInfo::default();
        let name = self.hardpoints.borrow()[index as usize].clone();
        if !Hierarchy::find_hardpoint_in_object_space(
            self.required_shown_object().get_instance().as_ref(),
            Some(&name),
            &mut instance,
            &mut hardpoint,
        ) {
            return;
        }
        let Some(instance) = instance else {
            return;
        };

        let camera = &self.base.camera;
        let world = instance.transform().rotate_translate(hardpoint.point);
        if !camera.vector_to_screen(point, world) {
            point.x = camera.engine_camera_base().center_x.get();
            point.y = camera.engine_camera_base().center_y.get();
        } else {
            let pane = camera.pane();
            point.x -= pane.left as f32;
            point.y -= pane.top as f32;
        }
    }
    pub fn draw_scan_line(&self) {
        if !self.scanner_open.get() || self.scan_point_count.get() == 0 {
            self.scan_restart.set(true);
            return;
        }
        let next_point = |cell: &Cell<Vector>| {
            let mut point = cell.get();
            self.next_scan_point(&mut point);
            cell.set(point);
        };
        if self.scan_restart.get() {
            self.scan_restart.set(false);
            next_point(&self.scan_from);
            next_point(&self.scan_to);
            self.scan_time.set(0.0);
            self.scan_trail_count.set(0);
        }

        self.scan_time
            .set(self.scan_time.get() + FrameTiming::get_delta() as f32);
        while self.scan_time.get() >= Self::SCAN_STEP_TIME {
            self.scan_time
                .set(self.scan_time.get() - Self::SCAN_STEP_TIME);
            self.scan_from.set(self.scan_to.get());
            next_point(&self.scan_to);
        }
        let progress = self.scan_time.get() / Self::SCAN_STEP_TIME;
        let from = self.scan_from.get();
        let delta = self.scan_to.get() - from;
        let point = Vector::new(
            (delta.x * progress + from.x + 0.49999).floor(),
            (delta.y * progress + from.y + 0.49999).floor(),
            0.0,
        );

        let camera = self.base.camera.clone() as Rc<dyn IRenderCamera>;
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::ortho_camera(Some(&camera));
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        OpenGl::color4ubv(&[255, 0, 0, 128]);
        OpenGl::begin(PrimitiveMode::Lines);
        let screen = self.base.camera.engine_camera_base().screen_pane.get();
        let height = (screen.bottom - screen.top + 1) as f32;
        let width = (screen.right - screen.left + 1) as f32;
        let draw_cross = |point: Vector| {
            OpenGl::vertex3f(point.x, 0.0, 0.0);
            OpenGl::vertex3f(point.x, height, 0.0);
            OpenGl::vertex3f(0.0, point.y, 0.0);
            OpenGl::vertex3f(width, point.y, 0.0);
        };
        draw_cross(point);
        let mut alpha = 128.0;
        let trail_count = self.scan_trail_count.get();
        let step = (128 / (trail_count + 1)) as f32;
        let mut trail = self.scan_trail.borrow_mut();
        for trail_index in (0..trail_count as usize).rev() {
            alpha -= step;
            OpenGl::color4ubv(&[255, 0, 0, FloatConversion::float_to_int(alpha) as u8]);
            draw_cross(trail[trail_index]);
        }
        OpenGl::end();

        if trail_count < Self::SCAN_TRAIL_LENGTH {
            trail[trail_count as usize] = point;
            self.scan_trail_count.set(trail_count + 1);
        } else {
            trail.rotate_left(1);
            trail[9] = point;
        }
    }
    pub fn get_mode(&self, now: bool) -> TargetWindowMode {
        if now || (self.base.is_open.get() && !self.moving_or_scaling()) {
            return self.mode.get();
        }
        TargetWindowMode::Busy
    }
    pub fn scan_cargo(&self) {
        let Some(player) = Space::get_player() else {
            return;
        };
        let mut object = None;
        player.get_target(&mut object);
        let Some(object) = object else {
            return;
        };
        let mut r#type = ObjectType::None;
        if object.query_object_type(&mut r#type) != ObjectResult::Ok || !r#type.is_ship() {
            return;
        }

        Messaging::say(Self::scanning_cargo_line_id());
        let cargo = EquipmentItemVector::new();
        if player.scan_cargo(&object, &cargo) == ObjectResult::Ok {
            let archetype_id = object
                .get_common_object()
                .map_or(ArchetypeId::none(), |common_object| {
                    common_object.get_archetype().get_id()
                });
            let list = EquipmentItemList::new_source(&cargo);
            NeuroNetScanner::open(&list, archetype_id);
        }
    }
}

impl LinkTree<dyn Window3D> for HudTarget {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudTarget {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_current(|cell| cell.take());
        self.trade_request_title.delete();
        hud_target_base_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::flight::hud_target_base_hit_test(self, mouse)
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
        let none = Vector::new(0.0, 0.0, 0.0);
        let base = &self.base.base;
        self.set_frame_window(self.create_static(
            Some("TargetBackground"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_target.cmp"),
                position: Vector::new(-0.3405, -0.243, -0.91),
                hardpoint: None,
                size: none,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        let _ = self.minimized_frame.set(self.create_static(
            Some("TargetMinimizedFrame"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_target_min.cmp"),
                position: Vector::new(-0.4105, -0.37, -1.0),
                hardpoint: None,
                size: none,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        base.size.set(WindowSize::new_x_y_z(0.109, 0.02, 0.0));
        base.mouse_area_offset.set(Vector::new(-0.402, -0.371, 0.0));
        self.set_open_button(self.create_button_control(
            Some("HudTargetOpen"),
            ButtonSpec {
                model: Some("interface\\hud\\hud_ShipTarget.3db"),
                toggled_model: None,
                sound: Some("ui_window_open"),
                event_name: None,
                offset: self.base.open_position.get(),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_TARGET_STATUS,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        ));
        self.open_button().set_rotate(true);

        let name_text = |name: &str, position: Vector| {
            let text = self.create_text(
                Some(name),
                TextSpec {
                    font: Some("HudSmall"),
                    position,
                    hardpoint: None,
                    width: 0.205,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            text.type_out(Self::TYPE_SPEED);
            text.window_control_base().home_position.set(position);
            text
        };
        let _ = self
            .name_text
            .set(name_text("TargetShipName", Vector::new(-0.488, -0.2, 0.0)));
        let _ = self
            .sub_target_text
            .set(name_text("SubtargetName", Vector::new(-0.488, -0.218, 0.0)));

        let button = |cell: &OnceCell<Rc<dyn WindowControl>>,
                      name: &str,
                      model: &str,
                      sound: &str,
                      position: Vector,
                      tool_tip: StringId,
                      command: UserCommand| {
            let control = self.create_button_control(
                Some(name),
                ButtonSpec {
                    model: Some(model),
                    toggled_model: None,
                    sound: Some(sound),
                    event_name: None,
                    offset: position,
                    hardpoint: None,
                    size: Vector::new(0.014, 0.014, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip,
                    toggled_tool_tip: StringId::None,
                },
                command,
            );
            let _ = cell.set(control);
        };
        button(
            &self.previous_button,
            "TargetPreviousButton",
            "interface\\hud\\HUD_previoussub.3db",
            "ui_item_select",
            Vector::new(-0.262, -0.237, 0.0),
            Self::IDS_PREVIOUS_SUB_TARGET,
            UserCommand::None,
        );
        button(
            &self.next_button,
            "TargetNextButton",
            "interface\\hud\\HUD_nextsub.3db",
            "ui_item_select",
            Vector::new(-0.262, -0.268, 0.0),
            Self::IDS_NEXT_SUB_TARGET,
            UserCommand::None,
        );
        button(
            &self.scan_button,
            "TargetScanButton",
            "interface\\hud\\HUD_scanshipinactive.3db",
            "ui_item_select",
            Self::SCAN_PLACES[0],
            Self::IDS_START_SCANNER,
            UserCommand::ScanCargo,
        );
        button(
            &self.tractor_button,
            "TargetTractorButton",
            "interface\\hud\\HUD_tractorbeam2.3db",
            "ui_item_select",
            Self::SCAN_PLACES[0],
            Self::IDS_TOGGLE_TRACTOR_BEAM,
            UserCommand::TractorBeam,
        );
        button(
            &self.comm_button,
            "TargetCommButton",
            "interface\\hud\\HUD_communication.3db",
            "ui_item_select",
            Self::COMM_PLACES[0],
            Self::IDS_HAIL,
            UserCommand::None,
        );
        button(
            &self.request_group_button,
            "TargetRequestGroupButton",
            "interface\\hud\\HUD_grouprequest.3db",
            "ui_item_select",
            Self::COMM_PLACES[0],
            Self::IDS_INVITE_TO_GROUP,
            UserCommand::None,
        );
        button(
            &self.trade_button,
            "TargetTradeButton",
            "interface\\hud\\HUD_trade.3db",
            "ui_item_select",
            Vector::new(-0.202, -0.37, 0.0),
            Self::IDS_REQUEST_TRADE,
            UserCommand::None,
        );
        button(
            &self.close_button,
            "TargetCloseButton",
            "interface\\NeuroNet\\Inventory\\x.3db",
            "ui_select_item",
            Vector::new(-0.386, -0.308, -0.5),
            ResourceStrings::IDS_CLOSE,
            UserCommand::None,
        );
        button(
            &self.contact_list_button,
            "SwitchToContactList",
            "interface\\hud\\HUD_contactlist.3db",
            "ui_select_item",
            Self::CONTACT_LIST_PLACES[0],
            Self::IDS_SWITCH_TO_CONTACT_LIST,
            UserCommand::ContactList,
        );
        button(
            &self.target_button,
            "SwitchToTarget",
            "interface\\HUD\\HUD_targetedobject.3db",
            "ui_select_item",
            Self::TARGET_PLACES[0],
            Self::IDS_SWITCH_TO_TARGET,
            UserCommand::SwitchToTarget,
        );
        button(
            &self.next_enemy_button,
            "NextEnemyButton",
            "interface\\HUD\\HUD_nextenemy.3db",
            "ui_select_item",
            Self::NEXT_ENEMY_PLACES[0],
            Self::IDS_CLOSEST_ENEMY,
            UserCommand::ClosestEnemy,
        );
        button(
            &self.formation_list,
            "FormationList",
            "interface\\HUD\\HUD_formation.3db",
            "ui_select_item",
            Vector::new(-0.278, -0.37, 0.0),
            Self::IDS_FORMATION_MEMBERS,
            UserCommand::FormationList,
        );
        Self::control(&self.formation_list).hide();
        let _ = self.rank_text.set(self.create_text(
            Some("TargetRankText"),
            TextSpec {
                font: Some("HudSmall"),
                position: Vector::new(-0.49, -0.361, 0.0),
                hardpoint: None,
                width: 0.228,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: Self::IDS_TOUGHNESS_RATING,
            },
            true,
        ));

        self.set_buttons(true);
        Self::control(&self.previous_button).hide();
        Self::control(&self.next_button).hide();
        Self::control(&self.trade_button).hide();
        Self::control(&self.contact_list_button)
            .set_selected(self.mode.get() == TargetWindowMode::ContactList);
        Self::control(&self.target_button)
            .set_selected(self.mode.get() == TargetWindowMode::Target);

        let title = &self.trade_request_title;
        let style: Rc<dyn RdlNode> = StyleNode::new_new_style_id(TextStyle::Notice);
        title
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&style));
        if RichText::read_infocard(Self::TRADE_REQUEST_TITLE_INFOCARD, title) {
            RichText::remove_last_paragraph(title);
        }
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(base.base.transform.get().translation);
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if self.first_update.get() {
            self.first_update.set(false);
            if Hud::interface_state().contains(InterfaceState::TargetOpen)
                != self.base.is_open.get()
            {
                self.toggle();
            }
        }

        if let Some(target_target) = self.verify_target()
            && let Some(watched) = self.base.item_state.target.get()
            && let Some(object) = ObjectDatabase::find_object_kind(
                Some(&target_target.read_only_space_object_rc()),
                ObjectKind::Ship,
            )
        {
            let listed = object
                .require_client_simple()
                .client_simple_base()
                .listed
                .get();
            let other = Ship::cast_game_object_2(object.common_object().as_ref());
            if other.is_some_and(|other| other.equipped_object_base().cloak_percentage.get() >= 1.0)
                || (!listed
                    && (watched.get_position() - object.get_position()).magnitude_squared()
                        > Self::TARGET_RANGE_SQUARED)
            {
                watched.set_target(None, SubObjectIds::NONE, Player::client_id());
            }
        }

        if self.moving_or_scaling() {
            self.open_button()
                .set_shown(!(self.base.is_open.get() && !IButtonMover::is_active(self)));
            self.update_scales();
            self.update_trade_button();
            hud_target_base_update(self);
            return;
        }

        if self.base.is_open.get() {
            let mut formation = false;
            if let Some(player) = Space::get_player()
                && let Some(own) = Ship::cast_game_object_2(player.common_object().as_ref())
            {
                if let Some(behavior) = own.get_behavior_interface() {
                    formation = behavior.current_behavior.get() == BehaviorType::Formation;
                }
                if GameMode::is_single_player() {
                    if !formation && !own.formation_followers.borrow().is_empty() {
                        formation = true;
                    }
                } else {
                    let count = Player::get_formation_count();
                    let leader = count != 0 && Player::get_formation_ship(0) == own.get_id();
                    if own.formation_leader.get().is_some() || leader {
                        let mut members = 0;
                        let mut own_listed = false;
                        for ship_index in 0..count {
                            let id = Player::get_formation_ship(ship_index);
                            if id != ObjectId::none()
                                && ObjectDatabase::find_by_id(id, ObjectKind::Ship).is_some()
                            {
                                if id == player.get_id() {
                                    own_listed = true;
                                }
                                members += 1;
                            }
                        }
                        if members > 1 && own_listed {
                            formation = true;
                        }
                    }
                }
            }
            Self::control(&self.formation_list).set_shown(formation);
            if !formation && self.mode.get() == TargetWindowMode::Formation {
                self.mode.set(TargetWindowMode::ContactList);
            }
            self.formation_shown.set(formation);
        }

        let ship = Ship::cast_game_object_2(
            self.watched_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        );
        if ship.is_some() {
            let own_target = self.verify_target();
            if own_target.is_none() && self.had_object.get() && self.base.is_open.get() {
                self.mode.set(TargetWindowMode::ContactList);
            }
            self.set_object(own_target.as_ref());
            self.had_object.set(self.base.shown_object.get().is_some());
        }

        if self.mode.get() != self.shown_mode.get() {
            self.select_mode_buttons();
        }

        if self.base.shown_object.get().is_none() && self.hostile.get() {
            self.hostile.set(false);
            KeyMap::send_event(UserCommand::ClosestEnemy, false);
            if self.verify_target().is_some() {
                InterfaceSound::play_or_restart(InterfaceSoundId::TargetChange);
            }
        }

        if self.base.is_open.get() && self.mode.get() != TargetWindowMode::Target {
            if self.shown_mode.get() == TargetWindowMode::Target {
                self.set_hidden(true);
                self.show();
                self.frame_window().show();
                for control in [
                    &self.close_button,
                    &self.contact_list_button,
                    &self.next_enemy_button,
                    &self.target_button,
                ] {
                    Self::control(control).show();
                }
                Self::control(&self.formation_list).set_shown(self.formation_shown.get());
                self.details_timer.set(Self::REFRESH_TIME);
            }
            self.shown_mode.set(self.mode.get());
            self.update_own();
            self.update_moves();
            self.update_scales();
            self.update_details(false);
            return;
        }

        if self.base.is_open.get() && self.shown_mode.get() != TargetWindowMode::Target {
            self.shown_mode.set(self.mode.get());
            self.show_texts(true);
            self.show_details(true);
            self.open_button().hide();
        }
        hud_target_base_update(self);
        if let Some(ship) = ship.filter(|_| self.base.shown_object.get().is_some()) {
            let sub_target = ship.sub_target.get();
            let changed = sub_target != self.flash.sub_object.get();
            self.flash
                .update(FrameTiming::get_delta() as f32, sub_target);
            if self.base.is_open.get() && changed {
                self.show_names();
                Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
            }
        } else {
            self.show_texts(false);
            self.show_details(false);
        }
        self.update_details(true);
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.key.get() == KeyMap::KEY_BUTTON0 {
            ToolTip::hide_window();

            let picked = self.base.picked_sub_object.get();
            if picked != SubObjectIds::NONE
                && mouse_event.r#type.get() == WindowEventType::Pressed
                && self.base.shown_object.get().is_some()
            {
                InterfaceSound::play_or_restart(InterfaceSoundId::Subtarget);
                Hud::target_object(self.required_shown_object().get_id(), picked);
            }
        }
        true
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
        if Space::is_loading() || Letterbox::is_on() {
            return;
        }

        let trade_button = Self::control(&self.trade_button);
        if self.moving_or_scaling() && trade_button.window3_d_base().visible.get() {
            trade_button.draw();
        }
        if IButtonScaler::is_active(self) {
            self.frame_window().draw();
        } else {
            hud_target_base_draw(self);
        }
    }
}

impl WindowControl for HudTarget {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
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
        if message == ControlNotification::Clicked {
            let is_clicked =
                |cell: &OnceCell<Rc<dyn WindowControl>>| is_sender(sender, Self::control(cell));
            if is_clicked(&self.close_button) {
                self.toggle();
                return true;
            }
            if self.base.shown_object.get().is_some() {
                let next = is_clicked(&self.next_button);
                if next || is_clicked(&self.previous_button) {
                    if next {
                        self.target_next_part();
                    } else {
                        self.target_previous_part();
                    }
                    self.show_names();
                    Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
                    return true;
                }
                if is_clicked(&self.request_group_button) {
                    if Space::get_player().is_some()
                        && self.base.shown_object.get().is_some()
                        && Ship::cast_game_object_2(self.common_view_object().as_ref())
                            .is_some_and(|ship| ship.get_owner_player() != ClientId::none())
                    {
                        return KeyMap::send_event(UserCommand::GroupInvite, false);
                    }
                    return true;
                }
                if is_clicked(&self.comm_button) {
                    if let Some(player) = Space::get_player()
                        && self.base.shown_object.get().is_some()
                    {
                        ClientMain::server().hail(
                            player.get_id(),
                            self.required_shown_object().get_id(),
                            Player::client_id(),
                        );
                    }
                    return true;
                }
                if is_clicked(&self.trade_button) {
                    return KeyMap::send_event(UserCommand::TradeRequest, false);
                }
            }
        }
        hud_target_base_handle_message(self, message, sender, value)
    }
}

impl HudTargetBase for HudTarget {
    fn hud_target_base_base(&self) -> &HudTargetBaseBase {
        &self.base
    }
    fn hud_target_base_rc(&self) -> Rc<dyn HudTargetBase> {
        self.rc()
    }
    fn toggle(&self) {
        if self.moving_or_scaling() {
            return;
        }
        if !self.base.is_open.get() {
            IButtonMover::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonMover::add(
                self,
                &self.open_button(),
                self.base.open_position.get(),
                Vector::new(-0.375, -0.27, 0.0),
            );
            for (control, [closed, hidden, _]) in self.moved_controls() {
                IButtonMover::add(self, control, closed, hidden);
            }
            IButtonMover::add(
                self,
                Self::control(&self.minimized_frame),
                Vector::new(-0.4105, -0.37, -1.0),
                Vector::new(-0.4105, -0.4, -1.0),
            );
            self.details_timer.set(Self::REFRESH_TIME);
            Self::control(&self.name_text).type_out(Self::TYPE_SPEED);
            Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
        } else {
            self.set_buttons(true);
            IButtonScaler::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonScaler::add(self, Some(&self.frame_window()), 1.0, 0.1);
            Self::control(&self.formation_list).hide();
        }
    }
    fn set_buttons(&self, collapsed: bool) {
        self.frame_window().set_shown(!collapsed);
        self.show_texts(!collapsed);
        Self::control(&self.close_button).set_shown(!collapsed);
        self.show_details(!collapsed);
    }
    fn draw_view(&self) {
        if self.base.shown_object.get().is_none()
            || self.base.item_state.target.get().is_none()
            || !ClientConfig::is_option_on(ConfigOption::ShipWires)
            || self.mode.get() != TargetWindowMode::Target
        {
            return;
        }

        let mut viewport = [0; 4];
        OpenGl::get_viewport(&mut viewport);
        self.set_view(
            ClientConfig::is_option_on(ConfigOption::TargetWindowLock),
            -0.0125,
        );
        let simple = SimpleObjectBase::cast(self.common_view_object().as_ref());
        if let Some(simple) = &simple {
            let camera = self.base.camera.clone() as Rc<dyn IRenderCamera>;
            if simple.simple_object_base().r#type.get().is_planetary() {
                OpenGl::disable(GlCapability::DepthTest);
                self.base.camera.set_fov_y(45.0);
                OpenGl::perspective_camera(Some(&camera));
                self.draw_sphere(simple);
            } else {
                self.show_wire_parts();
                self.base
                    .wire
                    .draw(&camera, self.required_shown_object().get_transform());
            }
            self.draw_scan_line();
        }
        OpenGl::set_camera(Some(&WindowManager::get_camera()));
        OpenGl::set_viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
        self.draw_flash(simple.as_ref());
    }
    fn show_names(&self) {
        let name_text = Self::control(&self.name_text);
        let sub_target_text = Self::control(&self.sub_target_text);
        self.show_texts(false);
        name_text.replace_text_ids(FormattedStringIds::IDS_SPACE);
        sub_target_text.replace_text_ids(FormattedStringIds::IDS_SPACE);
        if self.base.shown_object.get().is_none() {
            return;
        }
        let Some(simple) = SimpleObjectBase::cast(self.common_view_object().as_ref()) else {
            return;
        };
        let visible = self.base.is_open.get() && !self.moving_or_scaling();

        if HudObjectInfo::is_unvisited_solar(&simple) {
            let type_name = ResourceStrings::load(HudObjectInfo::get_type_name(&simple), 128);
            name_text.replace_text(Some(&type_name));
            name_text.set_shown(visible);
            sub_target_text.hide();
            return;
        }

        let ship = Ship::cast_game_object_2(Some(&simple.game_object_rc()));
        let player_ship = ship.as_ref().is_some_and(|ship| ship.player.get());
        let font = if player_ship {
            self.player_name_font.borrow().clone()
        } else {
            self.small_font.borrow().clone()
        };
        for text in [name_text, sub_target_text] {
            text.set_font(font.as_ref());
            let base = text.window_control_base();
            let mut offset = base.home_position.get();
            if player_ship {
                offset.y -= 0.004;
            }
            base.offset.set(offset);
            HudTargetBaseBase::set_control_offset(&text.window_control_rc(), offset);
        }

        let has_sub_object = self.flash.sub_object.get() != SubObjectIds::NONE;
        let mut picked = String::new();
        let label = WString::new();
        let label_text = || label.value.borrow().clone();
        if HudObjectText::get(&simple, &label, ObjectTextLines::Name, true) {
            name_text.replace_text(label_text().as_deref());
            name_text.set_shown(visible);
            if has_sub_object {
                self.get_picked_name(&mut picked);
                if !picked.is_empty() {
                    sub_target_text.replace_text(Some(&picked));
                    sub_target_text.set_shown(visible);
                    return;
                }
            }
            if HudObjectText::get(&simple, &label, ObjectTextLines::Details, true) {
                sub_target_text.replace_text(label_text().as_deref());
            }
            sub_target_text.set_shown(visible);
            return;
        }

        let mut name = String::new();
        let mut group = String::new();
        if HudObjectInfo::is_unvisited_solar(&simple) {
            name = ResourceStrings::load(HudObjectInfo::get_type_name(&simple), 128);
        } else {
            let mut named = false;
            let pilot = WString::new();
            ObjectNames::get_pilot_name(Some(&simple), &pilot);
            if let Some(pilot) = pilot
                .value
                .borrow()
                .clone()
                .filter(|pilot| !pilot.is_empty())
            {
                name = pilot;
                named = true;
            }
            if has_sub_object {
                self.get_picked_name(&mut picked);
                group = picked;
            } else if let Some(ship) = &ship {
                let ids = ship.get_group_name();
                if ids != StringId::None {
                    group = ResourceStrings::load(ids, 128);
                }
            }
            if !named {
                name = ResourceStrings::load(ObjectNames::get_name_resource_id(Some(&simple)), 128);
            }
        }
        name_text.replace_text(Some(&name));
        name_text.set_shown(visible);
        sub_target_text.replace_text(Some(&group));
        sub_target_text.set_shown(visible);
    }
    fn object_changed(&self) {
        self.flash.sub_object.set(SubObjectIds::NONE);
        let scanner_shown = WindowManager::find(Some("NN_Scanner")).is_some();
        Self::hide_scanner();

        if self.base.shown_object.get().is_some() {
            if let Some(help) = WindowManager::find(Some("NN_Help")) {
                NeuroNetHelp::cast_window(&help)
                    .expect("Specified cast is not valid.")
                    .show_object(self.view_object().as_ref());
            }

            if self.base.item_state.target.get().is_some() {
                self.color_texts();
            }
            Self::control(&self.name_text).type_out(Self::TYPE_SPEED);
            Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
            self.part_count
                .set(self.list_parts(&mut self.parts.borrow_mut()));

            let mut hardpoints = Vec::new();
            if let Some(instance) = self.required_shown_object().get_instance() {
                hardpoints.extend(instance.archetype().hardpoint_names());
                for child in instance.descendants() {
                    hardpoints.extend(child.archetype().hardpoint_names());
                }
            }
            self.scan_point_count.set(hardpoints.len() as i32);
            *self.hardpoints.borrow_mut() = hardpoints;
            self.scan_next_hardpoint.set(0);

            self.hostile.set(false);
            let player = Space::get_player();
            if self.base.shown_object.get().is_some()
                && player.is_some()
                && NeuroNet::get_standing(player.as_ref(), self.view_object().as_ref())
                    == Standing::Hostile
            {
                self.hostile.set(true);
            }

            if scanner_shown {
                self.scan_cargo();
            }
        }
        if Self::trade_request_sent()
            || NeuroNetTrade::with_open_window(|window| window.borrow().is_some())
        {
            Self::stop_trade();
        }
    }
}

impl IDataViewOwner for HudTarget {}

impl IHudItem for HudTarget {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        crate::flight::hud_target_base_item_state(self)
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
}

impl IButtonMover for HudTarget {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        crate::flight::hud_target_base_button_mover_state(self)
    }
    fn move_done(&self) {
        if !self.base.is_open.get() {
            self.set_buttons(false);
            self.open_button().hide();
            Self::control(&self.minimized_frame).hide();
            IButtonScaler::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonScaler::add(self, Some(&self.frame_window()), 0.1, 1.0);
            self.update_scales();
        } else {
            self.base.is_open.set(false);
            Hud::update_interface_state(Hud::interface_state() & !InterfaceState::TargetOpen);
            self.select_mode_buttons();
            self.base
                .base
                .size
                .set(Vector::new(0.109, 0.02, 0.0).into());
            self.base
                .base
                .mouse_area_offset
                .set(Vector::new(-0.402, -0.371, 0.0));
            self.details_timer.set(Self::REFRESH_TIME);
        }
    }
}

impl EventIHandler for HudTarget {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() {
            return false;
        }
        let Some(player) = Space::get_player() else {
            return false;
        };
        let Some(player_ship) = ClientShip::cast(&player) else {
            return false;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return false;
        };

        let target_enemy = |enemy: Option<Rc<dyn SpaceObject>>| {
            if enemy.is_some() {
                player_ship.target_object(enemy.as_ref(), SubObjectIds::NONE);
            }
        };
        let switch_mode = |mode: TargetWindowMode| {
            self.mode.set(mode);
            if !self.base.is_open.get() {
                self.toggle();
            }
        };
        match event {
            UserCommand::FireForward => player_ship.fire_weapons(&[], 0, None, Player::client_id()),
            UserCommand::PreviousEnemy => target_enemy(ship.previous_enemy()),
            UserCommand::NextEnemy => target_enemy(ship.next_enemy()),
            UserCommand::ClosestEnemy => target_enemy(player_ship.find_nearest_enemy()),

            UserCommand::TractorBeam => {
                if let Some(watched) = Ship::cast_game_object_2(
                    self.watched_object()
                        .and_then(|object| object.common_object())
                        .as_ref(),
                ) {
                    player_ship.tractor_object(watched.get_target().as_ref());
                }
            }

            UserCommand::MinimizeHud | UserCommand::Target => self.toggle(),

            UserCommand::ScanCargo => {
                self.details_timer.set(Self::REFRESH_TIME);
                if WindowManager::find(Some("NN_Scanner")).is_none() {
                    self.scan_cargo();
                } else {
                    Self::hide_scanner();
                }
            }

            UserCommand::TargetChanged => {
                self.details_timer.set(Self::REFRESH_TIME);
                if self.base.is_open.get() && self.mode.get() == TargetWindowMode::Target {
                    self.show_names();
                }
                return false;
            }

            UserCommand::NextSubtarget => {
                self.target_next_part();
                self.show_names();
                Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
            }
            UserCommand::PreviousSubtarget => {
                self.target_previous_part();
                self.show_names();
                Self::control(&self.sub_target_text).type_out(Self::TYPE_SPEED);
            }

            UserCommand::ContactList => switch_mode(TargetWindowMode::ContactList),
            UserCommand::FormationList => switch_mode(TargetWindowMode::Formation),
            UserCommand::SwitchToTarget => {
                switch_mode(TargetWindowMode::Target);
                self.details_timer.set(Self::REFRESH_TIME);
            }

            UserCommand::GroupInvite => {
                let watched = Ship::cast_game_object_2(
                    self.watched_object()
                        .and_then(|object| object.common_object())
                        .as_ref(),
                );
                if let Some(object) = watched.and_then(|watched| watched.get_target())
                    && let Some(other) =
                        Ship::cast_game_object_2(object.get_common_object().as_ref())
                {
                    let owner = other.get_owner_player();
                    if owner != ClientId::none() {
                        Chat::send_group_message(GroupMessageType::Invite, owner);
                    }
                }
            }

            UserCommand::TradeRequest => {
                if !Self::trade_request_sent()
                    && let Some(simple) = SimpleObjectBase::cast(self.common_view_object().as_ref())
                    && simple.get_owner_player() != ClientId::none()
                {
                    ClientMain::server()
                        .request_trade(Player::client_id(), simple.get_owner_player());
                    Self::set_trade_request_sent(true);
                    if let Some(name) = Chat::get_member_name(simple.get_owner_player().into()) {
                        let line = Chat::new_log_line();
                        for list in [&self.trade_request_title, &name] {
                            let nodes = list
                                .render_display_list_base()
                                .nodes
                                .borrow()
                                .iter()
                                .map(|node| RdlEntry::duplicate(node))
                                .collect::<Vec<_>>();
                            line.render_display_list_base()
                                .nodes
                                .borrow_mut()
                                .extend(nodes);
                        }
                        Chat::rebuild_log();
                    }
                }
            }

            UserCommand::ClearTarget => {
                if let Some(cleared) = self.base.item_state.target.get() {
                    cleared.set_target(None, SubObjectIds::NONE, Player::client_id());
                }
                self.hostile.set(false);
                return false;
            }
            _ => return false,
        }
        true
    }
}

impl IButtonScaler for HudTarget {
    fn button_scaler_state(&self) -> Rc<ButtonScalerState> {
        self.button_scaler_state.clone()
    }
    fn scale_done(&self) {
        let base = &self.base.base;
        let minimized_frame = Self::control(&self.minimized_frame);
        if !self.base.is_open.get() {
            self.base.is_open.set(true);
            Hud::update_interface_state(Hud::interface_state() | InterfaceState::TargetOpen);

            for (control, [_, _, open]) in self.moved_controls() {
                HudTargetBaseBase::set_control_offset(control, open);
            }
            HudTargetBaseBase::set_control_offset(
                Self::control(&self.formation_list),
                Vector::new(-0.363, -0.171, 0.0),
            );
            if self.mode.get() != TargetWindowMode::Target {
                self.set_hidden(true);
                self.show();
                self.frame_window().show();
                Self::control(&self.close_button).show();
                self.show_texts(false);
                self.show_details(false);
            } else {
                self.open_button().hide();
                minimized_frame.hide();
                self.show_names();
                self.show_details(true);
            }
            self.details_timer.set(Self::REFRESH_TIME);
            Self::control(&self.contact_list_button).show();
            Self::control(&self.target_button).show();
            Self::control(&self.next_enemy_button).show();
            Self::control(&self.formation_list).set_shown(self.formation_shown.get());
            self.select_mode_buttons();
            base.size.set(Vector::new(0.131, 0.117, 0.0).into());
            base.mouse_area_offset.set(Vector::new(-0.379, -0.266, 0.0));
        } else {
            IButtonMover::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonMover::add(
                self,
                &self.open_button(),
                Vector::new(-0.375, -0.27, 0.0),
                self.base.open_position.get(),
            );
            for (control, [closed, hidden, _]) in self.moved_controls() {
                HudTargetBaseBase::set_control_offset(control, hidden);
                IButtonMover::add(self, control, hidden, closed);
            }
            minimized_frame.show();
            HudTargetBaseBase::set_control_offset(
                minimized_frame,
                Vector::new(-0.4105, -0.4, -1.0),
            );
            IButtonMover::add(
                self,
                minimized_frame,
                Vector::new(-0.4105, -0.4, -1.0),
                Vector::new(-0.4105, -0.37, -1.0),
            );
        }
    }
}
