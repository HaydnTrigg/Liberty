use crate::ClientMain;
use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::interface::Anchor;
use crate::interface::ButtonControl;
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
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_handle_message;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::screens::GroupRequest;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetNavMap;
use crate::screens::NeuroNetStoryStar;
use crate::screens::NeuroNetTrade;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GameMode;
use liberty_game::common::StringId;
use liberty_game::server::TradeResult;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct MainButtonPair<'a> {
    pub name: &'a str,
    pub root_name: &'a str,
    pub model: &'a str,
    pub position: Vector,
    pub tool_tip: StringId,
    pub event: UserCommand,
}

thread_local! {
    static NEURO_NET_MAIN_BUTTON_OPENED: RefCell<Option<Rc<NeuroNetMainButton>>> = RefCell::new(Default::default());

}

pub struct NeuroNetMainButton {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub current_window: RefCell<Option<Rc<dyn WindowControl>>>,
    pub open_id: Cell<UserCommand>,
    pub open_tool_tip: Cell<StringId>,
    pub buttons: RefCell<Vec<Option<Rc<dyn ButtonControl>>>>,
    pub roots: RefCell<Vec<Option<Rc<dyn ButtonControl>>>>,

    pub window_positions: RefCell<Vec<Vector>>,

    pub window_background: RefCell<Option<Rc<StaticControl>>>,
    pub closing_window: RefCell<Option<Rc<dyn WindowControl>>>,
    pub closing_id: Cell<UserCommand>,
    pub closing_tool_tip: Cell<StringId>,
    pub closing_position: Cell<Vector>,
    pub waiting_window: RefCell<Option<Rc<dyn WindowControl>>>,
    pub waiting_id: Cell<UserCommand>,
    pub big_infocard: Cell<bool>,
    pub inventory_after_dealer_closes: Cell<bool>,
    pub inventory_after_buttons_stop: Cell<bool>,
    pub story_pending: Cell<bool>,
    pub button_mover_state: Rc<ButtonMoverState>,
    pub button_scaler_state: Rc<ButtonScalerState>,
}

impl NeuroNetMainButton {
    pub fn opened() -> Option<Rc<NeuroNetMainButton>> {
        NEURO_NET_MAIN_BUTTON_OPENED.with(current)
    }
    const BUTTON_POSITIONS: [Vector; 7] = [
        Vector::new(0.0, 0.06, -1.25),
        Vector::new(0.0, 0.07, -1.25),
        Vector::new(0.0, 0.07, -1.25),
        Vector::new(0.0, 0.08, -1.25),
        Vector::new(0.0, 0.08, -1.25),
        Vector::new(0.0, 0.055, -1.0),
        Vector::new(0.0, 0.05, -1.0),
    ];
    const WINDOW_POSITIONS: [Vector; 7] = [
        Vector::new(-0.62, 0.3, -1.25),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.0, -1.0),
        Vector::new(0.0, 0.0, -1.0),
    ];
    const BACKGROUND_POSITIONS: [Vector; 7] = [
        Vector::new(0.0, 0.07, -1.47),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.076, -1.288),
        Vector::new(0.0, 0.055, -1.0),
        Vector::new(0.0, 0.05, -1.0),
    ];
    const CLOSE_SCALES: [f32; 7] = [0.08, 0.05, 0.05, 0.05, 0.05, 0.08, 0.08];
    const BACKGROUND_MODELS: [&str; 7] = [
        "Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp",
        "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
        "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
        "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
        "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
        "Interface\\NeuroNet\\Chat\\CHAT_background.cmp",
        "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp",
    ];
    const GROUP_MODELS: [&str; 3] = [
        "interface\\NeuroNet\\icons\\NN_request.3db",
        "interface\\NeuroNet\\icons\\NN_traderequest.3db",
        "interface\\NeuroNet\\icons\\NN_grouprequest.3db",
    ];
    pub const MOVE_AND_SCALE_TIME: f32 = 0.3;

    pub const IDS_NAV_MAP_TIP: StringId = StringId(1020);
    pub const IDS_INVENTORY_TIP: StringId = StringId(1005);
    pub const IDS_MISSION_LOG_TIP: StringId = StringId(1057);
    pub const IDS_PLAYER_INFO_TIP: StringId = StringId(1375);
    pub const IDS_HELP_TIP: StringId = StringId(1392);
    pub const IDS_CHAT_TIP: StringId = StringId(1077);
    pub const IDS_GROUP_TIP: StringId = StringId(1376);

    pub const GROUP_SLOT: i32 = 6;
    pub const NAV_MAP_SLOT: i32 = 0;
    pub const INVENTORY_SLOT: i32 = 1;
    pub const STORY_STAR_SLOT: i32 = 2;
    pub const PLAYER_INFO_SLOT: i32 = 3;
    pub const HELP_SLOT: i32 = 4;
    pub const CHAT_SLOT: i32 = 5;
    pub const SLOT_COUNT: i32 = 7;
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            current_window: RefCell::new(None),
            open_id: Cell::new(UserCommand::None),
            open_tool_tip: Cell::new(StringId::None),
            buttons: RefCell::new(vec![None; Self::SLOT_COUNT as usize]),
            roots: RefCell::new(vec![None; Self::SLOT_COUNT as usize]),
            window_positions: RefCell::new(vec![Vector::default(); Self::SLOT_COUNT as usize]),
            window_background: RefCell::new(None),
            closing_window: RefCell::new(None),
            closing_id: Cell::new(UserCommand::None),
            closing_tool_tip: Cell::new(StringId::None),
            closing_position: Cell::new(Vector::default()),
            waiting_window: RefCell::new(None),
            waiting_id: Cell::new(UserCommand::None),
            big_infocard: Cell::new(false),
            inventory_after_dealer_closes: Cell::new(false),
            inventory_after_buttons_stop: Cell::new(false),
            story_pending: Cell::new(false),
            button_mover_state: ButtonMoverState::new(),
            button_scaler_state: ButtonScalerState::new(),
        });
        NEURO_NET_MAIN_BUTTON_OPENED.with(|cell| *cell.borrow_mut() = Some(window.clone()));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn create_pair(&self, slot: i32, pair: MainButtonPair<'_>) {
        let MainButtonPair {
            name,
            root_name,
            model,
            position,
            tool_tip,
            event,
        } = pair;
        let size = Vector::new(0.018, 0.018, 0.0);
        let make = |name: &str, tool_tip: StringId, event: UserCommand| {
            self.create_button_control(
                Some(name),
                ButtonSpec {
                    model: Some(model),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: position,
                    hardpoint: None,
                    size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip,
                    toggled_tool_tip: StringId::None,
                },
                event,
            )
        };
        let button = make(name, StringId::None, UserCommand::None);
        button.window_control_base().home_position.set(position);
        button.hide();
        let root = make(root_name, tool_tip, event);
        root.set_rotate(true);
        self.buttons.borrow_mut()[slot as usize] = Some(button);
        self.roots.borrow_mut()[slot as usize] = Some(root);
    }
    fn moving(&self) -> bool {
        IButtonMover::is_active(self)
    }
    fn scaling(&self) -> bool {
        IButtonScaler::is_active(self)
    }
    fn button(&self, slot: i32) -> Option<Rc<dyn WindowControl>> {
        element(&self.buttons, slot).map(|button| button as Rc<dyn WindowControl>)
    }
    pub fn open_scale(&self, slot: i32) -> f32 {
        if self.big_infocard.get() {
            0.05
        } else {
            Self::CLOSE_SCALES[slot as usize]
        }
    }
    pub fn open_position(&self, slot: i32) -> Vector {
        if self.big_infocard.get() {
            Vector::new(0.0, -0.075, -1.25)
        } else {
            Self::BUTTON_POSITIONS[slot as usize]
        }
    }
    pub fn anchor_of(&self, window: &Rc<dyn Window3D>) -> Option<Anchor> {
        if same_object(current(&self.window_background).as_ref(), Some(window)) {
            return Some(Anchor::CENTRE);
        }
        let control = window.as_control()?;
        let slot = (0..Self::SLOT_COUNT)
            .find(|&slot| same_object(self.button(slot).as_ref(), Some(&control)))?;
        let base = control.window_control_base();
        let travel = (self.open_position(slot) - base.home_position.get()).magnitude();
        let done = if travel > 0.0 {
            (base.offset.get() - base.home_position.get()).magnitude() / travel
        } else {
            0.0
        };
        Some(Anchor::TOP_RIGHT.scaled(1.0 - done.clamp(0.0, 1.0)))
    }
    pub fn select_roots(&self) {
        let (current_window, closing_window) =
            (current(&self.current_window), current(&self.closing_window));
        for button_index in 0..Self::SLOT_COUNT {
            if let Some(root) = element(&self.roots, button_index) {
                let button = self.button(button_index);
                root.set_selected(
                    same_object(button.as_ref(), current_window.as_ref())
                        || same_object(button.as_ref(), closing_window.as_ref()),
                );
            }
        }
    }
    pub fn required() -> Rc<NeuroNetMainButton> {
        Self::opened().expect("The neural net has no button bar.")
    }
    pub fn set_window_position(&self, id: UserCommand, position: Vector) {
        self.window_positions.borrow_mut()[Self::button_slot(id) as usize] = position;
    }
    pub fn get_button(&self, id: UserCommand) -> Option<Rc<dyn Window3D>> {
        element(&self.buttons, Self::button_slot(id)).map(|button| button as Rc<dyn Window3D>)
    }
    pub fn open_window(&self, window: Option<Rc<dyn WindowControl>>, id: UserCommand) {
        if self.waiting_window.borrow().is_none() && WindowManager::neuro_net_dialog_open() {
            return;
        }
        if self.moving() || self.scaling() {
            return;
        }
        if let Some(trade) = NeuroNetTrade::with_open_window(current) {
            ClientMain::server().terminate_trade(Player::client_id(), TradeResult::Stopped);
            trade.close_trade();
        }
        if same_object(window.as_ref(), current(&self.current_window).as_ref()) {
            return;
        }
        NavBar::resume_pending_entry(true);
        if self.current_window.borrow().is_some() {
            self.waiting_id.set(id);
            *self.waiting_window.borrow_mut() = window;
            self.close_window();
            return;
        }
        let Some(window) = window else {
            return;
        };
        InterfaceSound::play_or_restart(InterfaceSoundId::MotionSwish);
        window.show();
        IButtonMover::begin(self, Self::MOVE_AND_SCALE_TIME);
        IButtonMover::add(
            self,
            &window,
            window.window_control_base().home_position.get(),
            self.open_position(Self::button_slot(id)),
        );
        *self.current_window.borrow_mut() = Some(window);
        self.open_id.set(id);
        self.add_cancel();
        self.select_roots();
    }
    pub fn close(&self) {
        if let Some(window) = current(&self.current_window) {
            window.hide();
        }
        *self.current_window.borrow_mut() = None;
        self.destroy_background();
        IButtonMover::finish(self);
    }
    pub fn close_window(&self) {
        if self.moving() || self.scaling() || self.current_window.borrow().is_none() {
            return;
        }
        let Some(name) = Self::window_name(self.open_id.get()) else {
            return;
        };
        InterfaceSound::play_or_restart(InterfaceSoundId::MotionSwish);
        *self.closing_window.borrow_mut() = current(&self.current_window);
        self.closing_id.set(self.open_id.get());
        self.closing_tool_tip.set(self.open_tool_tip.get());
        let slot = Self::button_slot(self.closing_id.get());
        self.closing_position.set(self.open_position(slot));
        if let Some(window) = WindowManager::find(Some(&name)) {
            window.handle_command(WindowCommand::Hide, None, 0);
        }
        self.make_background(1.0);
        IButtonScaler::begin(self, Self::MOVE_AND_SCALE_TIME);
        let background =
            current(&self.window_background).map(|background| background as Rc<dyn WindowControl>);
        IButtonScaler::add(self, background.as_ref(), 1.0, self.open_scale(slot));
        *self.current_window.borrow_mut() = None;
        self.select_roots();
    }
    pub fn make_background(&self, scale: f32) {
        self.destroy_background();
        let zero = Vector::new(0.0, 0.0, 0.0);
        let slot = Self::button_slot(self.open_id.get()) as usize;
        let (model, position) = if self.big_infocard.get() {
            (
                "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp",
                Vector::new(0.0, -0.086, -1.288),
            )
        } else {
            (
                Self::BACKGROUND_MODELS[slot],
                Self::BACKGROUND_POSITIONS[slot],
            )
        };
        let background = self.create_static(
            Some("ScaledBackground"),
            StaticSpec {
                model: Some(model),
                position,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        *self.window_background.borrow_mut() = Some(background.clone());
        if let Some(instance) = background.window_control_base().object.instance() {
            let mut transform = Transform::identity();
            transform.translation = instance.transform().translation;
            transform.orientation.scale(scale);
            instance.set_transform(transform);
            instance.update_joints();
        }
    }
    pub fn destroy_background(&self) {
        if let Some(background) = current(&self.window_background) {
            WindowManager::destroy(Some(&background.window3_d_rc()));
            *self.window_background.borrow_mut() = None;
        }
    }
    pub fn is_window_open(&self) -> bool {
        self.current_window.borrow().is_some()
    }
    pub fn set_group_red(&self, red: bool) {
        for buttons in [&self.buttons, &self.roots] {
            element(buttons, Self::GROUP_SLOT)
                .expect("Value cannot be null.")
                .set_custom_color(InterfaceColors::red(), red);
        }
    }
    pub fn set_group_request(&self, request: GroupRequest) {
        if request < GroupRequest::None || request > GroupRequest::Group {
            return;
        }
        let mut model_transform = Transform::identity();
        for buttons in [&self.buttons, &self.roots] {
            let button = element(buttons, Self::GROUP_SLOT).expect("Value cannot be null.");
            Self::swap_model(
                &button,
                Self::GROUP_MODELS[request as usize].to_string(),
                &mut model_transform,
            );
        }
    }
    pub fn use_big_infocard(&self) {
        self.big_infocard.set(true);
    }
    pub fn button_slot(id: UserCommand) -> i32 {
        match id {
            UserCommand::Inventory => Self::INVENTORY_SLOT,
            UserCommand::StoryStar => Self::STORY_STAR_SLOT,
            UserCommand::PlayerStatistics => Self::PLAYER_INFO_SLOT,
            UserCommand::Help => Self::HELP_SLOT,
            UserCommand::ChatWindow => Self::CHAT_SLOT,
            UserCommand::GroupWindow => Self::GROUP_SLOT,
            _ => Self::NAV_MAP_SLOT,
        }
    }
    pub fn window_name(id: UserCommand) -> Option<String> {
        let name = match id {
            UserCommand::NavMap => "NeuroNetNavMap",
            UserCommand::Inventory => "NN_Inventory",
            UserCommand::StoryStar => "NeuroNetStoryStar",
            UserCommand::PlayerStatistics => "NN_PlayerInfo",
            UserCommand::Help => "NN_Help",
            UserCommand::ChatWindow => "ChatControl",
            UserCommand::GroupWindow => "NN_GroupControl",
            _ => return None,
        };
        Some(name.to_string())
    }
    pub fn swap_model(
        control: &Rc<dyn ButtonControl>,
        model: String,
        model_transform: &mut Transform,
    ) {
        let base = control.window_control_base();
        if let Some(instance) = base.object.instance() {
            *model_transform = instance.transform();
        }
        *base.model_file.borrow_mut() = model.clone();
        base.object.release();
        base.object.load(Some(&model), None, false);
        if let Some(instance) = base.object.instance() {
            instance.set_transform(*model_transform);
            instance.update_joints();
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetMainButton {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetMainButton {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        if same_object(Self::opened().as_ref(), Some(&self.rc())) {
            NEURO_NET_MAIN_BUTTON_OPENED.with(|cell| *cell.borrow_mut() = None);
        }
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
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
        let zero = Vector::new(0.0, 0.0, 0.0);
        let single_player = GameMode::is_single_player();
        let (model, x) = if single_player {
            ("Interface\\HUD\\HUD_nnbox5.cmp", 0.403)
        } else {
            ("Interface\\HUD\\HUD_nnbox7.cmp", 0.362)
        };
        self.create_static(
            Some("NNBackground"),
            StaticSpec {
                model: Some(model),
                position: Vector::new(x, 0.366, -1.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let at = |x: f32| Vector::new(x, 0.459, -1.25);
        self.create_pair(
            Self::NAV_MAP_SLOT,
            MainButtonPair {
                name: "NNNavmapButton",
                root_name: "NNNavmapButtonRoot",
                model: "interface\\NeuroNet\\icons\\NN_Map.3db",
                position: at(0.45600003),
                tool_tip: Self::IDS_NAV_MAP_TIP,
                event: UserCommand::NavMap,
            },
        );
        self.create_pair(
            Self::INVENTORY_SLOT,
            MainButtonPair {
                name: "NNInventoryButton",
                root_name: "NNInventoryButtonRoot",
                model: "interface\\NeuroNet\\icons\\NN_Inventory.3db",
                position: at(0.504),
                tool_tip: Self::IDS_INVENTORY_TIP,
                event: UserCommand::Inventory,
            },
        );
        self.create_pair(
            Self::STORY_STAR_SLOT,
            MainButtonPair {
                name: "NNMissionLogButton",
                root_name: "NNMissionLogButtonRoot",
                model: "interface\\NeuroNet\\icons\\NN_storystar.3db",
                position: at(0.40800002),
                tool_tip: Self::IDS_MISSION_LOG_TIP,
                event: UserCommand::StoryStar,
            },
        );
        self.create_pair(
            Self::PLAYER_INFO_SLOT,
            MainButtonPair {
                name: "NNPlayerInfoButton",
                root_name: "NNPlayerInfoButtonRoot",
                model: "interface\\NeuroNet\\icons\\NN_PlayerStatus.3db",
                position: at(0.55200005),
                tool_tip: Self::IDS_PLAYER_INFO_TIP,
                event: UserCommand::PlayerStatistics,
            },
        );
        self.create_pair(
            Self::HELP_SLOT,
            MainButtonPair {
                name: "NNHelpButton",
                root_name: "NNHelpButtonRoot",
                model: "interface\\NeuroNet\\icons\\NN_info.3db",
                position: at(0.6),
                tool_tip: Self::IDS_HELP_TIP,
                event: UserCommand::Help,
            },
        );
        if !single_player {
            self.create_pair(
                Self::CHAT_SLOT,
                MainButtonPair {
                    name: "NNChatButton",
                    root_name: "NNChatButtonRoot",
                    model: "interface\\NeuroNet\\icons\\NN_Chat.3db",
                    position: at(0.36),
                    tool_tip: Self::IDS_CHAT_TIP,
                    event: UserCommand::ChatWindow,
                },
            );
            self.create_pair(
                Self::GROUP_SLOT,
                MainButtonPair {
                    name: "NNGroupButton",
                    root_name: "NNGroupButtonRoot",
                    model: Self::GROUP_MODELS[0],
                    position: at(0.31200004),
                    tool_tip: Self::IDS_GROUP_TIP,
                    event: UserCommand::GroupWindow,
                },
            );
        }
        for event in [
            UserCommand::NavMap,
            UserCommand::Inventory,
            UserCommand::StoryStar,
            UserCommand::PlayerStatistics,
            UserCommand::Help,
            UserCommand::ChatWindow,
            UserCommand::GroupWindow,
            UserCommand::DisplayLastObjective,
            UserCommand::InventoryClose,
        ] {
            EventIHandler::add(self, event);
        }
        *self.window_positions.borrow_mut() = Self::WINDOW_POSITIONS.to_vec();
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if !GameMode::is_single_player()
            && self.story_pending.get()
            && self.current_window.borrow().is_none()
            && !FrameTiming::is_suspended()
        {
            Letterbox::set(0.0, 3.0);
            Mouse::set_is_enabled(true);
            Mouse::set_cursor(Some("Arrow"), false);
            WindowManager::set_neuro_net_dialog_open(false);
            self.handle(UserCommand::StoryStar);
            WindowManager::set_neuro_net_dialog_open(true);
        }
        window3_d_update(self);
        self.update_moves();
        self.update_scales();
        NeuroNetStoryStar::show_next_objective();
        Messaging::update();
        if self.inventory_after_dealer_closes.get()
            && !NeuroNet::is_unavailable()
            && WindowManager::find(Some("NN_Dealer")).is_none()
            && !self.moving()
            && !self.scaling()
        {
            self.inventory_after_dealer_closes.set(false);
            KeyMap::send_event(UserCommand::Inventory, false);
        }
        if self.inventory_after_buttons_stop.get()
            && !NeuroNet::is_unavailable()
            && WindowManager::find(Some("NN_Dealer")).is_some()
            && !self.moving()
            && !self.scaling()
        {
            self.inventory_after_buttons_stop.set(false);
            KeyMap::send_event(UserCommand::Inventory, false);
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
        if NeuroNet::is_unavailable() && !WindowManager::neuro_net_dialog_open() {
            if self.is_window_open() && !self.moving() && !NeuroNet::interface_moving() {
                self.close_window();
            }
            return;
        }
        if Letterbox::is_on() && !self.story_pending.get() {
            return;
        }
        if WindowManager::neuro_net_dialog_open() && !self.is_window_open() {
            return;
        }
        let mut child = self.window3_d_base().child();
        while let Some(window) = child {
            if self.scaling() && same_object(Some(&window), current(&self.closing_window).as_ref())
            {
                child = window.window3_d_base().next();
                continue;
            }
            if !self.moving() && same_object(Some(&window), current(&self.current_window).as_ref())
            {
                WindowManager::with_own_anchor(&window, || WindowManager::draw_children(&window));
            } else if window.window3_d_base().visible.get() {
                WindowManager::draw_anchored(&window);
            }
            child = window.window3_d_base().next();
        }
        NeuroNetNavMap::open_pending();
    }
}

impl WindowControl for NeuroNetMainButton {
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
        if message == ControlNotification::HandlesToolTip && (self.scaling() || self.moving()) {
            return true;
        }
        window_control_handle_message(self, message, sender, value)
    }
}

impl IDataViewOwner for NeuroNetMainButton {}

impl EventIHandler for NeuroNetMainButton {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::StoryStar {
            if WindowManager::neuro_net_dialog_open()
                || !Mouse::is_enabled()
                || FrameTiming::is_suspended()
                || LocationController::instance().changing_location.get()
            {
                return false;
            }
        } else if NeuroNet::is_unavailable() {
            return false;
        }
        match event {
            UserCommand::DisplayLastObjective => {
                NeuroNetStoryStar::requeue_last_objective();
                true
            }
            UserCommand::StackableCancel => {
                self.close_window();
                true
            }
            UserCommand::InventoryClose => {
                let inventory = self.button(Self::INVENTORY_SLOT);
                if same_object(current(&self.current_window).as_ref(), inventory.as_ref()) {
                    self.close_window();
                } else {
                    self.inventory_after_dealer_closes.set(false);
                    self.open_window(inventory, UserCommand::Inventory);
                }
                true
            }
            UserCommand::NavMap
            | UserCommand::PlayerStatistics
            | UserCommand::Inventory
            | UserCommand::StoryStar
            | UserCommand::ChatWindow
            | UserCommand::GroupWindow
            | UserCommand::Help => {
                let window = self.button(Self::button_slot(event));
                if same_object(current(&self.current_window).as_ref(), window.as_ref()) {
                    if WindowManager::find(Some("NN_Dealer")).is_some() {
                        self.inventory_after_dealer_closes.set(true);
                    }
                    self.close_window();
                    return true;
                }
                self.inventory_after_dealer_closes.set(false);
                self.inventory_after_buttons_stop.set(false);
                if WindowManager::find(Some("NN_Dealer")).is_some()
                    && (self.moving() || self.scaling())
                {
                    self.inventory_after_buttons_stop.set(true);
                    return false;
                }
                self.open_window(window, event);
                true
            }
            _ => false,
        }
    }
}

impl IButtonMover for NeuroNetMainButton {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        self.button_mover_state.clone()
    }
    fn move_done(&self) {
        if self.scaling() {
            self.scale_done();
        }
        if let Some(closing) = current(&self.closing_window) {
            closing.hide();
            *self.closing_window.borrow_mut() = None;
            self.select_roots();
        }
        if self.current_window.borrow().is_some() {
            let slot = Self::button_slot(self.open_id.get());
            self.make_background(self.open_scale(slot));
            IButtonScaler::begin(self, Self::MOVE_AND_SCALE_TIME);
            let background = current(&self.window_background)
                .map(|background| background as Rc<dyn WindowControl>);
            IButtonScaler::add(self, background.as_ref(), self.open_scale(slot), 1.0);
            return;
        }
        self.destroy_background();
        let waiting = current(&self.waiting_window);
        if waiting.is_some() {
            self.open_window(waiting, self.waiting_id.get());
            *self.waiting_window.borrow_mut() = None;
        }
    }
}

impl IButtonScaler for NeuroNetMainButton {
    fn button_scaler_state(&self) -> Rc<ButtonScalerState> {
        self.button_scaler_state.clone()
    }
    fn scale_done(&self) {
        if let Some(closing) = current(&self.closing_window) {
            self.destroy_background();
            if !self.moving() {
                IButtonMover::begin(self, Self::MOVE_AND_SCALE_TIME);
            }
            closing.move_to(Vector::new(0.0, 0.0, 0.0));
            IButtonMover::add(
                self,
                &closing,
                self.closing_position.get(),
                closing.window_control_base().home_position.get(),
            );
            closing
                .window_control_base()
                .tool_tip
                .set(self.closing_tool_tip.get());
            self.remove_cancel();
            return;
        }
        let Some(current_window) = current(&self.current_window) else {
            return;
        };
        if self.open_id.get() != UserCommand::Inventory || self.big_infocard.get() {
            self.destroy_background();
        }
        self.big_infocard.set(false);
        let Some(name) = Self::window_name(self.open_id.get()) else {
            return;
        };
        if !self.story_pending.get() && WindowManager::neuro_net_dialog_open() {
            current_window.hide();
            *self.current_window.borrow_mut() = None;
            self.select_roots();
            return;
        }
        let owner = current_window.window3_d_rc();
        let window = match WindowManager::find(Some(&name)) {
            Some(window) => {
                WindowManager::set_parent(Some(&window), Some(owner));
                Some(window)
            }
            None => WindowManager::create_window(
                Some(name.clone()),
                Some(name.clone()),
                Some(&owner),
                None,
            ),
        };
        let tool_tip = &current_window.window_control_base().tool_tip;
        self.open_tool_tip.set(tool_tip.get());
        tool_tip.set(StringId::None);
        let Some(window) = window else {
            return;
        };
        current_window.move_to(element(
            &self.window_positions,
            Self::button_slot(self.open_id.get()),
        ));
        window.handle_command(WindowCommand::Show, None, 0);
        window.show();
        InterfaceSound::play_or_restart(InterfaceSoundId::WindowOpen);
        self.add_cancel();
        self.select_roots();
    }
}
