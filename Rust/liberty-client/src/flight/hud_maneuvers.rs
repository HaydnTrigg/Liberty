use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ObjectHandle;
use crate::flight::FormationRequestState;
use crate::flight::HudItemState;
use crate::flight::HudObjectInfo;
use crate::flight::HudStatus;
use crate::flight::IHudItem;
use crate::flight::Maneuver;
use crate::flight::NameValue;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::flight::is_sender;
use crate::interface::ButtonControl;
use crate::interface::ButtonIcon;
use crate::interface::ButtonIcons;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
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
use crate::interface::WindowSize;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window_control_hit_test;
use crate::interface::window3_d_update_disabled;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_files::ini::IniReader;
use liberty_game::common::BaseWatcher;
use liberty_game::common::DirectiveInfo;
use liberty_game::common::DirectiveInfoKind;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::EvaluateResult;
use liberty_game::common::FormationRequestResult;
use liberty_game::common::IRequestCallback;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::common::StrafeDirection;
use liberty_game::common::StringId;
use liberty_game::common::Watcher;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::BehaviorTypes;
use liberty_game::common::ai::FaceType;
use liberty_game::server::GotoType;
use liberty_game::server::SetManeuverRequest;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiFaceDirective;
use liberty_game::server::ShipAiFormationDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiOperation;
use liberty_game::server::ShipAiStrafeDirective;
use liberty_game::server::ShipAiTrailDirective;
use liberty_game::server::space::ShipRequest;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_MANEUVERS_INSTANCE: RefCell<Option<Rc<HudManeuvers>>> = RefCell::new(Default::default());

}

pub struct HudManeuvers {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub buttons: RefCell<Vec<Option<Rc<dyn ButtonControl>>>>,
    pub maneuvers: Vec<Rc<Maneuver>>,
    pub formation_request_state: Cell<FormationRequestState>,
    pub formation_target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub trail_distance: Cell<f32>,
    pub frame_button_count: Cell<i32>,
    pub frame: OnceCell<Rc<StaticControl>>,
    pub tab: OnceCell<Rc<StaticControl>>,
    pub tab_model: Cell<i32>,
    pub cruise_button: OnceCell<Rc<dyn ButtonControl>>,
    pub frame_size: Cell<WindowSize>,
    pub tab_size: Cell<WindowSize>,
    pub throttle_rate: Cell<f32>,
    pub item_state: Rc<HudItemState>,
}

impl HudManeuvers {
    pub fn instance() -> Option<Rc<HudManeuvers>> {
        Self::with_instance(|cell| cell.borrow().clone())
    }
    pub fn with_instance<R>(f: impl FnOnce(&RefCell<Option<Rc<HudManeuvers>>>) -> R) -> R {
        HUD_MANEUVERS_INSTANCE.with(f)
    }
    pub const TRAIL_DISTANCE_MIN: f32 = 20.0;
    pub const TRAIL_DISTANCE_MAX: f32 = 2000.0;
    pub const TRAIL_DISTANCE_STEP: f32 = 20.0;
    pub const TRAIL_DISTANCE_START: f32 = 100.0;
    pub const THROTTLE_WHEEL_STEP: f32 = 0.2;
    pub const GOTO_AHEAD: f32 = 100000.0;
    pub const IDS_CRUISE: StringId = StringId(3065);
    pub const BUTTON_COUNT: i32 = 4;
    pub const MAX_FRAME_BUTTONS: i32 = 9;
    pub const FACE_AHEAD: f32 = 10000.0;
    pub const TAB_MODEL: &str = "Interface\\Baseside\\CITY_maneuvertab1.cmp";
    pub const BUTTON_POSITIONS: [Vector; Self::BUTTON_COUNT as usize] = [
        Vector {
            x: 0.0,
            y: 0.231,
            z: 0.3,
        },
        Vector {
            x: -0.12,
            y: 0.231,
            z: 0.015,
        },
        Vector {
            x: -0.07,
            y: 0.231,
            z: 0.015,
        },
        Vector {
            x: -0.03,
            y: 0.231,
            z: 0.015,
        },
    ];
    pub const FRAME_MODELS: [&str; Self::MAX_FRAME_BUTTONS as usize] = [
        "Interface\\HUD\\HUD_maneuverbox2.cmp",
        "Interface\\HUD\\HUD_maneuverbox3.cmp",
        "Interface\\HUD\\HUD_maneuverbox4.cmp",
        "Interface\\HUD\\HUD_maneuverbox5.cmp",
        "Interface\\HUD\\HUD_maneuverbox6.cmp",
        "Interface\\HUD\\HUD_maneuverbox7.cmp",
        "Interface\\HUD\\HUD_maneuverbox8.cmp",
        "Interface\\HUD\\HUD_maneuverbox9.cmp",
        "Interface\\HUD\\HUD_maneuverbox9.cmp",
    ];
    pub const MANEUVER_EVENTS: [UserCommand; 24] = [
        UserCommand::ManeuverTrail,
        UserCommand::ManeuverEvade,
        UserCommand::ManeuverDock,
        UserCommand::ManeuverGoto,
        UserCommand::ManeuverFace,
        UserCommand::ManeuverEngineKill,
        UserCommand::ManeuverBrakeReverse,
        UserCommand::ManeuverDrasticEvade,
        UserCommand::ManeuverFormation,
        UserCommand::ManeuverStrafe,
        UserCommand::ManeuverFreeFlight,
        UserCommand::Cruise,
        UserCommand::ManeuverTrailCloser,
        UserCommand::ManeuverTrailFarther,
        UserCommand::ManeuverCorkscrewEvade,
        UserCommand::ManeuverSlideEvade,
        UserCommand::ManeuverSlideEvadeRight,
        UserCommand::ManeuverSlideEvadeLeft,
        UserCommand::ManeuverSlideEvadeUp,
        UserCommand::ManeuverSlideEvadeDown,
        UserCommand::IncreaseThrottle,
        UserCommand::DecreaseThrottle,
        UserCommand::Wheel,
        UserCommand::Cancel,
    ];
    fn maneuver_keys() -> Vec<Rc<NameValue<UserCommand>>> {
        [
            ("Dock", UserCommand::ManeuverDock),
            ("Goto", UserCommand::ManeuverGoto),
            ("Formation", UserCommand::ManeuverFormation),
            ("FreeFlight", UserCommand::ManeuverFreeFlight),
        ]
        .into_iter()
        .map(|(name, value)| NameValue::new(Some(name), value))
        .collect()
    }
    fn button(&self, index: i32) -> Option<Rc<dyn ButtonControl>> {
        self.buttons.borrow()[index as usize].clone()
    }
    fn set_size_of(size: &Cell<WindowSize>, control: &Rc<StaticControl>) {
        let mut value = size.get();
        value.set(&control.window_control_base().object);
        size.set(value);
    }
    fn change_model(
        button: &Rc<dyn ButtonControl>,
        model: &RefCell<String>,
        icon: &RefCell<Option<Rc<ButtonIcon>>>,
    ) {
        button.set_model(model.borrow().clone(), None);
        *button.button_control_base().icon.borrow_mut() = icon.borrow().clone();
    }
    pub fn new(ini: &mut IniReader) -> Rc<Self> {
        let keys = Self::maneuver_keys();
        let mut maneuvers = Vec::new();
        while ini.read_value() {
            if !ini.is_value("maneuver") {
                continue;
            }
            let maneuver = Maneuver::new();
            let nickname = ini.get_string(0).to_string();
            maneuver.tool_tip_id.set(StringId(
                FloatConversion::float_to_int(ini.get_float(1)) as _
            ));
            let icon_name = ini.get_string(3).to_string();
            let mut key = UserCommand::None;
            NameValue::find(&keys, Some(&nickname), &mut key);
            maneuver.key_event.set(key);
            maneuver
                .behavior
                .set(BehaviorTypes::get_behavior_id(Some(&nickname)));
            let lit_icon_name = ini.get_string(4).to_string();
            *maneuver.icon.borrow_mut() = ButtonIcons::find(Some(&icon_name));
            *maneuver.lit_icon.borrow_mut() = ButtonIcons::find(Some(&lit_icon_name));
            *maneuver.nickname.borrow_mut() = nickname;
            *maneuver.icon_name.borrow_mut() = icon_name;
            *maneuver.lit_icon_name.borrow_mut() = lit_icon_name;
            maneuvers.push(maneuver);
        }
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            buttons: RefCell::new(vec![None; Self::BUTTON_COUNT as usize]),
            maneuvers,
            formation_request_state: Cell::new(FormationRequestState::default()),
            formation_target: Watcher::new(None),
            trail_distance: Cell::new(0.0),
            frame_button_count: Cell::new(0),
            frame: OnceCell::new(),
            tab: OnceCell::new(),
            tab_model: Cell::new(0),
            cruise_button: OnceCell::new(),
            frame_size: Cell::new(WindowSize::new()),
            tab_size: Cell::new(WindowSize::new()),
            throttle_rate: Cell::new(0.0),
            item_state: HudItemState::new(),
        });
        Self::with_instance(|cell| *cell.borrow_mut() = Some(window.clone()));
        window.setup(None, None);
        window.base.base.set_name(Some("HUD_Maneuvers".to_string()));
        *window.base.base.r#type.borrow_mut() = Some("HUD_Maneuvers".to_string());
        window
            .formation_request_state
            .set(FormationRequestState::None);
        window.formation_target.copy_from(None);
        window.trail_distance.set(Self::TRAIL_DISTANCE_START);
        window.frame_button_count.set(0);
        window.throttle_rate.set(0.0);
        window.tab_model.set(1);
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update_buttons(&self) {
        let Some(player) = Space::get_player() else {
            return;
        };
        let behavior = player
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.")
            .required_behavior_interface();
        let current = behavior.current_behavior.get();

        let mut shown = 0;
        for button_index in [0, 2, 1, 3] {
            let Some(button) = self.button(button_index) else {
                continue;
            };
            let maneuver = &self.maneuvers[button_index as usize];
            let kind = maneuver.behavior.get();
            let offered = (kind != BehaviorType::None && kind != BehaviorType::DrasticEvade)
                || current == kind;
            let allowed = behavior.external_player_evaluate(kind) != EvaluateResult::Refused
                || (kind == BehaviorType::Dock && self.is_lane_disrupted())
                || current == kind;
            shown += 1;
            button.show();
            if offered && allowed {
                button.set_custom_color(InterfaceColors::gray(), false);
                let lit = kind == current;
                button.set_selected(lit);
                if (lit
                    || (!NeuroNet::is_unavailable()
                        && button.hit_test(WindowManager::mouse_position())))
                    && !maneuver.lit_icon_name.borrow().is_empty()
                {
                    Self::change_model(&button, &maneuver.lit_icon_name, &maneuver.lit_icon);
                } else {
                    Self::change_model(&button, &maneuver.icon_name, &maneuver.icon);
                }
            } else {
                Self::change_model(&button, &maneuver.lit_icon_name, &maneuver.lit_icon);
                button.set_custom_color(InterfaceColors::gray(), true);
            }
        }

        self.set_frame_model(shown);
        let mut x = if (shown & 1) != 0 { 0.0 } else { 0.02 };
        x -= (shown / 2) as f32 * 0.04;
        for button in self.buttons.borrow().clone().into_iter().flatten() {
            if button.window3_d_base().visible.get() {
                button.set_model_offset(Vector::new(x, 0.1777, 0.5));
                x += 0.04;
            }
        }
        self.show_tab(current);
    }
    pub fn show_tab(&self, current: BehaviorType) {
        let tab = self.tab.get().unwrap();
        let cruise_button = self.cruise_button.get().unwrap();
        if !matches!(
            current,
            BehaviorType::FreeFlight
                | BehaviorType::Goto
                | BehaviorType::Trail
                | BehaviorType::Evade
                | BehaviorType::Dock
        ) {
            tab.hide();
            cruise_button.hide();
            return;
        }

        tab.show();
        let index = match current {
            BehaviorType::Goto => 1,
            BehaviorType::Dock => 2,
            _ => 0,
        };
        let mut offset = Vector::new(0.0, 0.0, 0.0);
        if let Some(under) = self.button(index) {
            offset = under.window_control_base().offset.get();
        }
        if self.tab_model.get() != 1 {
            self.tab_model.set(1);
            tab.set_model(Self::TAB_MODEL.to_string(), None);
            Self::set_size_of(&self.tab_size, tab);
        }
        offset.x *= 2.0;
        offset.y = 0.2938;
        offset.z = -1.0;
        tab.set_model_offset(offset);

        cruise_button.show();
        if current != BehaviorType::Goto
            && current != BehaviorType::FreeFlight
            && current != BehaviorType::Dock
        {
            offset.x -= 0.032;
        }
        offset.y = 0.297;
        offset.z = 0.0;
        cruise_button.set_model_offset(offset);
        cruise_button.set_selected(PlayerControls::is_cruise_engaged());
    }
    pub fn start_maneuver(&self, maneuver: BehaviorType, formation_request_answered: bool) -> bool {
        let Some(ship) = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        ) else {
            return false;
        };
        let behavior = ship.required_behavior_interface();
        let mut result = false;
        let directive = DirectiveInfo::new();
        directive.behavior.set(maneuver);
        directive
            .fire_weapons
            .set(ShipAiDirectivePriority::HoldFire);
        directive.kind.set(DirectiveInfoKind::Behavior);

        match maneuver {
            BehaviorType::None | BehaviorType::FreeFlight => {
                let cancel = DirectiveInfo::new();
                cancel.fire_weapons.set(ShipAiDirectivePriority::HoldFire);
                cancel.kind.set(DirectiveInfoKind::Behavior);
                cancel.behavior.set(BehaviorType::FreeFlight);
                result = behavior.set_current_directive(&cancel, None);
                PlayerControls::reset_direction();
            }

            BehaviorType::Trail => {
                let Some(target) = ship.get_target() else {
                    return false;
                };
                let operation = ShipAiTrailDirective::new();
                operation.target.set(target.get_id());
                operation.distance.set(self.trail_distance.get());
                let operation: Rc<dyn ShipAiOperation> = operation;
                result = behavior.set_current_directive(&directive, Some(&operation));
            }

            BehaviorType::Strafe => {
                let Some(target) = ship.get_target() else {
                    return false;
                };
                let operation = ShipAiStrafeDirective::new();
                operation.target.set(target.get_id());
                let operation: Rc<dyn ShipAiOperation> = operation;
                result = behavior.set_current_directive(&directive, Some(&operation));
            }

            BehaviorType::Face => {
                let operation = ShipAiFaceDirective::new();
                if let Some(target) = ship.get_target() {
                    operation.target.set(target.get_id());
                    operation.face_type.set(FaceType::Object);
                } else {
                    operation.face_type.set(FaceType::Position);
                    operation.position.set(
                        ship.get_orientation().get_k() * -Self::FACE_AHEAD + ship.get_position(),
                    );
                    operation.target.set(ObjectId::none());
                }
                operation.engine_kill.set(true);
                let operation: Rc<dyn ShipAiOperation> = operation;
                result = behavior.set_current_directive(&directive, Some(&operation));
            }

            BehaviorType::Goto => {
                let operation = ShipAiGotoDirective::new();
                operation.keep_moving.set(false);
                let target = ship.get_target();
                if let Some(target) = &target {
                    operation.goto_type.set(GotoType::Object);
                    operation.target.set(target.get_id());
                    let mut radius = 0.0;
                    let mut center = Vector::default();
                    target.get_physical_radius(&mut radius, &mut center);
                    let mut r#type = ObjectType::None;
                    let mut factor = 1.0;
                    target.query_object_type(&mut r#type);
                    if r#type.is_fighter_or_freighter() {
                        factor = 5.0;
                    } else if matches!(r#type, ObjectType::Gunboat | ObjectType::Transport) {
                        factor = 2.0;
                    } else if matches!(
                        r#type,
                        ObjectType::Cruiser | ObjectType::Capital | ObjectType::Mining
                    ) {
                        factor = 1.0;
                    } else if matches!(
                        r#type,
                        ObjectType::Moon
                            | ObjectType::Planet
                            | ObjectType::Sun
                            | ObjectType::BlackHole
                    ) {
                        factor = 0.5;
                    }
                    operation.range.set(factor * radius);
                    if operation.range.get() < 100.0 {
                        operation.range.set(100.0);
                    }
                    if r#type == ObjectType::Waypoint {
                        operation.range.set(100.0);
                    } else if r#type == ObjectType::TradelaneRing {
                        operation.range.set(750.0);
                    }
                } else {
                    operation.goto_type.set(GotoType::Position);
                    operation.position.set(
                        ship.get_orientation().get_k() * -Self::GOTO_AHEAD + ship.get_position(),
                    );
                    operation.range.set(500.0);
                }
                let operation: Rc<dyn ShipAiOperation> = operation;
                result = behavior.set_current_directive(&directive, Some(&operation));
                if target.is_none() {
                    PlayerControls::reset_direction();
                }
            }

            BehaviorType::Formation => {
                if formation_request_answered {
                    let operation: Rc<dyn ShipAiOperation> = ShipAiFormationDirective::new();
                    behavior.set_current_directive(&directive, Some(&operation));
                } else if self.formation_request_state.get() != FormationRequestState::Waiting {
                    self.formation_target.copy_from(ship.get_target().as_ref());
                    if let Some(target) = self.formation_target.get() {
                        let mut leader = None;
                        target.get_formation_leader(&mut leader);
                        if leader.is_some() {
                            self.formation_target.copy_from(leader.as_ref());
                        }
                        self.formation_request_state
                            .set(FormationRequestState::Waiting);
                        if behavior.current_behavior.get() == BehaviorType::Dock {
                            directive.kind.set(DirectiveInfoKind::None);
                            behavior.set_current_directive(&directive, None);
                        }
                        let leader_id = self
                            .formation_target
                            .get()
                            .expect("A required object is missing.")
                            .get_id();
                        self.item_state.required_target().request_event(
                            ShipRequest::Formation,
                            leader_id,
                            ObjectId::none(),
                            false,
                            Some(self.rc()),
                        );
                    }
                    return true;
                }
            }

            BehaviorType::Dock => {
                let Some(target) = ship.get_target() else {
                    return false;
                };
                let operation = ShipAiDockDirective::new();
                operation.target.set(target.get_id());
                let operation: Rc<dyn ShipAiOperation> = operation;
                result = behavior.set_current_directive(&directive, Some(&operation));
            }

            BehaviorType::Cruise | BehaviorType::Loot => {
                result = behavior.set_current_directive(&directive, None)
            }
            _ => {}
        }

        if let Some(ship_target) = ship.get_target() {
            let request = SetManeuverRequest {
                target: self.item_state.required_target().get_id(),
                ship: ship_target.get_id(),
                maneuver,
            };
            ClientMain::server().set_maneuver(Player::client_id(), request);
        }
        result
    }
    pub fn choose_maneuver(&self, maneuver: &Rc<Maneuver>) {
        let Some(player) = Space::get_player().filter(|_| !NeuroNet::is_unavailable()) else {
            return;
        };

        let kind = maneuver.behavior.get();
        if kind == BehaviorType::None {
            self.start_maneuver(BehaviorType::None, false);
            Messaging::say(NicknameId::create(Some("cancelled")));
            return;
        }

        let behavior = player
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.")
            .required_behavior_interface();
        let current = behavior.current_behavior.get();
        if current == kind {
            if current != BehaviorType::None && current != BehaviorType::FreeFlight {
                self.start_maneuver(kind, false);
            }
            return;
        }

        if behavior.external_player_evaluate(kind) != EvaluateResult::Refused {
            Messaging::say_by_name(Some(&maneuver.nickname.borrow()));
            self.start_maneuver(kind, false);
            if kind == BehaviorType::Trail {
                self.trail_distance.set(Self::TRAIL_DISTANCE_START);
            }
        } else if kind == BehaviorType::Dock && self.is_lane_disrupted() {
            Messaging::say(NicknameId::create(Some("nnvoice_trade_lane_disrupted")));
        }
    }
    pub fn set_frame_model(&self, count: i32) {
        let mut count = count;
        if count == -1 {
            let Some(behavior) = Self::existing_player_behavior() else {
                return;
            };
            count = 0;
            for maneuver in &self.maneuvers {
                if maneuver.behavior.get() != BehaviorType::None
                    && behavior.external_player_evaluate(maneuver.behavior.get())
                        != EvaluateResult::Refused
                {
                    count += 1;
                }
            }
        }
        if self.frame_button_count.get() == count {
            return;
        }
        self.frame_button_count.set(count);
        if count > Self::MAX_FRAME_BUTTONS {
            self.frame_button_count.set(Self::MAX_FRAME_BUTTONS);
        }

        let frame = self.frame.get().unwrap();
        if self.frame_button_count.get() > 0 {
            frame.set_model(
                Self::FRAME_MODELS[(self.frame_button_count.get() - 1) as usize].to_string(),
                None,
            );
        }
        Self::set_size_of(&self.frame_size, frame);
        let mut size = self.frame_size.get();
        size.y *= 2.5;
        self.base.size.set(WindowSize::new_x_y_z(0.174, 0.036, 0.0));
        size.x *= 1.1;
        self.frame_size.set(size);
        self.base
            .mouse_area_offset
            .set(Vector::new(0.002, 0.351, 0.0));
    }
    pub fn is_lane_disrupted(&self) -> bool {
        let Some(target) = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        )
        .and_then(|ship| ship.get_target()) else {
            return false;
        };
        let mut r#type = ObjectType::None;
        if target.query_object_type(&mut r#type) != ObjectResult::Ok
            || r#type != ObjectType::TradelaneRing
        {
            return false;
        }
        let Some(object) =
            EquippedObjectBase::cast_game_object(target.get_common_object().as_ref())
        else {
            return false;
        };
        let (_, strength, _) = HudObjectInfo::get_shield_points(&object);
        strength.partial_cmp(&0.0).is_none_or(Ordering::is_le)
    }
    pub fn required() -> Rc<HudManeuvers> {
        Self::instance().expect("There is no maneuver window.")
    }
    pub fn existing_player_behavior() -> Option<Rc<BehaviorManager>> {
        Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        )
        .and_then(|ship| ship.get_behavior_interface())
    }
    pub fn area_transform(control: &Rc<StaticControl>) -> Transform {
        let base = control.window_control_base();
        let mut transform = Transform::identity();
        if base.object.is_valid() {
            transform = base
                .object
                .instance()
                .map_or(Transform::identity(), |instance| instance.transform());
        } else {
            transform.translation = control.get_position();
        }
        transform.translation += base.mouse_area_offset.get();
        transform
    }
    pub fn strafe_key_direction(event: UserCommand) -> StrafeDirection {
        match event {
            UserCommand::ManeuverSlideEvadeLeft => StrafeDirection::Left,
            UserCommand::ManeuverSlideEvadeRight => StrafeDirection::Right,
            UserCommand::ManeuverSlideEvadeUp => StrafeDirection::Up,
            UserCommand::ManeuverSlideEvadeDown => StrafeDirection::Down,
            _ => StrafeDirection::None,
        }
    }
    pub fn is_slide_key(event: UserCommand) -> bool {
        Self::strafe_key_direction(event) != StrafeDirection::None
    }
}

impl LinkTree<dyn Window3D> for HudManeuvers {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudManeuvers {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_instance(|cell| cell.take());
        self.formation_target.delete();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
        self.item_state.delete();
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        if window_control_hit_test(self, mouse) {
            return true;
        }
        self.tab_size
            .get()
            .hit(Self::area_transform(self.tab.get().unwrap()), mouse)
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
        let button_size = Vector::new(0.014, 0.014, 0.0);
        let frame = self.create_static(
            Some("ManeuverFrame"),
            StaticSpec {
                model: Some("Interface\\HUD\\HUD_maneuverbox9.cmp"),
                position: Vector::new(0.0, 0.176, -0.5),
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
        );
        self.frame_button_count.set(Self::MAX_FRAME_BUTTONS);
        Self::set_size_of(&self.frame_size, &frame);
        let _ = self.frame.set(frame);

        for (button_index, position) in Self::BUTTON_POSITIONS.into_iter().enumerate() {
            self.buttons.borrow_mut()[button_index] = None;
            let Some(maneuver) = self.maneuvers.get(button_index) else {
                continue;
            };
            let icon_name = maneuver.icon_name.borrow().clone();
            let button = self.create_button_control(
                Some(&format!("ManeuverButton{button_index}")),
                ButtonSpec {
                    model: Some(&icon_name),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: position,
                    hardpoint: None,
                    size: button_size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: maneuver.tool_tip_id.get(),
                    toggled_tool_tip: StringId::None,
                },
                maneuver.key_event.get(),
            );
            button.window_control_base().home_position.set(position);
            button.hide();
            self.buttons.borrow_mut()[button_index] = Some(button);
        }

        let tab = self.create_static(
            Some("ManeuverTab"),
            StaticSpec {
                model: Some(Self::TAB_MODEL),
                position: Vector::new(0.0, 0.292, -1.0),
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
        );
        tab.hide();
        Self::set_size_of(&self.tab_size, &tab);
        let _ = self.tab.set(tab);

        let cruise_button = self.create_button_control(
            Some("ManeuverCruiseButton"),
            ButtonSpec {
                model: Some("interface\\HUD\\hud_mnvrwarp.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.0, 0.297, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_CRUISE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::Cruise,
        );
        cruise_button.hide();
        let _ = self.cruise_button.set(cruise_button);

        for event in Self::MANEUVER_EVENTS {
            self.add(event);
        }

        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(self.base.base.transform.get().translation);
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if self.throttle_rate.get() != 0.0 {
            let mut throttle = PlayerControls::get_throttle()
                + (FrameTiming::get_delta() * self.throttle_rate.get() as f64) as f32;
            throttle = throttle.clamp(0.0, 1.0);
            PlayerControls::set_throttle(throttle);
        }
        if Mouse::is_enabled()
            && ClientConfig::is_option_on(ConfigOption::Interface)
            && ClientConfig::is_option_on(ConfigOption::Hud)
            && Space::get_player().is_some()
            && !Letterbox::is_on()
        {
            self.update_buttons();
        } else {
            self.set_hidden(true);
        }
        self.update_own();
    }
    fn update_disabled(&self) {
        if Mouse::is_enabled() && Space::get_player().is_some() && !Letterbox::is_on() {
            self.set_hidden(false);
        }
        window3_d_update_disabled(self);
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
        if Space::is_loading() {
            return;
        }

        if PerformanceOptions::require_callback("autohide_maneuver_bar")
            .performance_options_callback_class_base()
            .applied
            .get() as f64
            > 0.999
        {
            let mouse = WindowManager::mouse_position();
            if !self
                .frame_size
                .get()
                .hit(Self::area_transform(self.frame.get().unwrap()), mouse)
                && !self
                    .tab_size
                    .get()
                    .hit(Self::area_transform(self.tab.get().unwrap()), mouse)
            {
                return;
            }
        }
        window_control_draw(self);
    }
}

impl WindowControl for HudManeuvers {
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
        if message == ControlNotification::Clicked && Space::get_player().is_some() {
            let clicked = self.buttons.borrow().iter().position(|button| {
                button
                    .as_ref()
                    .map_or(sender.is_none(), |button| is_sender(sender, button))
            });
            if let Some(button_index) = clicked {
                self.choose_maneuver(&self.maneuvers[button_index]);
            }
        }
        false
    }
}

impl IDataViewOwner for HudManeuvers {}

impl IHudItem for HudManeuvers {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
}

impl EventIHandler for HudManeuvers {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        let down = || KeyMap::state().key_map_state_base().down.get();
        if event == UserCommand::ManeuverBrakeReverse && !down() {
            PlayerControls::set_brake_reverse(false);
            return true;
        }

        if NeuroNet::is_unavailable() || Letterbox::is_on() {
            if Self::is_slide_key(event) && !down() {
                PlayerControls::strafe_burst(StrafeDirection::None);
                return true;
            }
            return false;
        }

        let Some(behavior) = Self::existing_player_behavior() else {
            return false;
        };
        let current = behavior.current_behavior.get();

        match event {
            UserCommand::ManeuverTrailCloser => {
                if current == BehaviorType::Trail {
                    self.trail_distance
                        .set(self.trail_distance.get() - Self::TRAIL_DISTANCE_STEP);
                    if self.trail_distance.get() < Self::TRAIL_DISTANCE_MIN {
                        self.trail_distance.set(Self::TRAIL_DISTANCE_MIN);
                    }
                    PlayerControls::set_direction(0.0, 0.0, self.trail_distance.get());
                }
                true
            }

            UserCommand::ManeuverTrailFarther => {
                if current == BehaviorType::Trail {
                    self.trail_distance
                        .set(self.trail_distance.get() + Self::TRAIL_DISTANCE_STEP);
                    if self.trail_distance.get() > Self::TRAIL_DISTANCE_MAX {
                        self.trail_distance.set(Self::TRAIL_DISTANCE_MAX);
                    }
                    PlayerControls::set_direction(0.0, 0.0, self.trail_distance.get());
                }
                true
            }

            UserCommand::ManeuverCorkscrewEvade => {
                self.start_maneuver(BehaviorType::Evade, false);
                true
            }

            UserCommand::ManeuverSlideEvadeLeft
            | UserCommand::ManeuverSlideEvadeRight
            | UserCommand::ManeuverSlideEvadeUp
            | UserCommand::ManeuverSlideEvadeDown => {
                let slide_keys = [
                    UserCommand::ManeuverSlideEvadeLeft,
                    UserCommand::ManeuverSlideEvadeRight,
                    UserCommand::ManeuverSlideEvadeUp,
                    UserCommand::ManeuverSlideEvadeDown,
                ];
                let direction = if down() {
                    Self::strafe_key_direction(event)
                } else {
                    slide_keys
                        .into_iter()
                        .find(|key| KeyMap::is_command_key_down(*key))
                        .map_or(StrafeDirection::None, Self::strafe_key_direction)
                };
                PlayerControls::strafe_burst(direction);
                true
            }

            UserCommand::Cruise => {
                PlayerControls::set_cruise(!PlayerControls::is_cruise_engaged());
                true
            }

            UserCommand::Cancel => {
                if NeuroNet::is_window_open() {
                    return false;
                }

                let status = HudStatus::required();
                if !status.rear_view.get() && status.turret_view.get() {
                    KeyMap::send_event(UserCommand::AutoTurret, false);
                    return true;
                }

                if let Some(ship) = Ship::cast_game_object_2(
                    Space::get_player()
                        .and_then(|player| player.common_object())
                        .as_ref(),
                ) && !ship.is_launching()
                {
                    let running = ship.required_behavior_interface().current_behavior.get();
                    let mut canceled = false;
                    if running != BehaviorType::None && running != BehaviorType::FreeFlight {
                        if !self.start_maneuver(BehaviorType::FreeFlight, false) {
                            return false;
                        }
                        canceled = true;
                    }
                    if PlayerControls::is_cruise_engaged() {
                        PlayerControls::set_cruise(false);
                        canceled = true;
                    }
                    if canceled {
                        Messaging::say(NicknameId::create(Some("cancelled")));
                    }
                }
                true
            }

            UserCommand::ManeuverEngineKill => {
                PlayerControls::set_engine_engaged(!PlayerControls::is_engine_active());
                true
            }

            UserCommand::ManeuverBrakeReverse => {
                PlayerControls::set_brake_reverse(down());
                true
            }

            UserCommand::IncreaseThrottle => {
                self.throttle_rate.set(if down() { 1.0 } else { 0.0 });
                true
            }

            UserCommand::DecreaseThrottle => {
                if PlayerControls::is_cruise_engaged() {
                    PlayerControls::set_cruise(false);
                }
                self.throttle_rate.set(if down() { -1.0 } else { 0.0 });
                true
            }

            UserCommand::Wheel => {
                if Mouse::wheel() < 0 {
                    let mut throttle = PlayerControls::get_throttle() - Self::THROTTLE_WHEEL_STEP;
                    if throttle < 0.0 {
                        throttle = 0.0;
                    }
                    PlayerControls::set_throttle(throttle);
                } else if Mouse::wheel() > 0 {
                    let mut throttle = PlayerControls::get_throttle() + Self::THROTTLE_WHEEL_STEP;
                    if throttle > 1.0 {
                        throttle = 1.0;
                    }
                    PlayerControls::set_throttle(throttle);
                }
                true
            }

            UserCommand::ManeuverTrail
            | UserCommand::ManeuverEvade
            | UserCommand::ManeuverDock
            | UserCommand::ManeuverGoto
            | UserCommand::ManeuverFace
            | UserCommand::ManeuverDrasticEvade
            | UserCommand::ManeuverFormation
            | UserCommand::ManeuverStrafe
            | UserCommand::ManeuverFreeFlight => {
                for button_index in 0..Self::BUTTON_COUNT {
                    if self.button(button_index).is_some()
                        && self.maneuvers[button_index as usize].key_event.get() == event
                    {
                        self.choose_maneuver(&self.maneuvers[button_index as usize]);
                        break;
                    }
                }
                true
            }

            _ => false,
        }
    }
}

impl IRequestCallback for HudManeuvers {
    fn formation_response(&self, response: FormationRequestResult) -> bool {
        if response == FormationRequestResult::Joined {
            self.formation_request_state
                .set(FormationRequestState::Answered);
            self.start_maneuver(BehaviorType::Formation, true);
        } else if response == FormationRequestResult::AlreadyMember {
            self.formation_request_state
                .set(FormationRequestState::Answered);
        } else {
            self.formation_request_state
                .set(FormationRequestState::Refused);
            self.start_maneuver(BehaviorType::None, false);
        }
        false
    }
}
