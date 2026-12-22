use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::IFont;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use crate::common::WString;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::HudItemState;
use crate::flight::HudObjectInfo;
use crate::flight::HudObjectText;
use crate::flight::HudReceiver;
use crate::flight::HudWarnings;
use crate::flight::IHudItem;
use crate::flight::LeadMark;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::ObjectTextLines;
use crate::flight::PickResult;
use crate::flight::Space;
use crate::flight::SpaceMath;
use crate::flight::Standing;
use crate::flight::TargetablePlace;
use crate::flight::same_client_object;
use crate::interface::ButtonIcon;
use crate::interface::ButtonIcons;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Object3D;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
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
use crate::interface::WireControls;
use crate::interface::window_control_delete;
use crate::remote_server::RemoteGameServer;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ClientId;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::HardpointType;
use liberty_game::common::Loot;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ScanList;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_graphics::BlendFactor;
use liberty_graphics::CullMode;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_TARGETABLE_OBJECTS_ARROW_BACK_COLOR: Cell<Rgba> = Cell::new(Rgba::new_u8_u8_u8_u8(0x0C, 0x3E, 0x7A, 0xFF));
    static HUD_TARGETABLE_OBJECTS_HOVER_OBJECT_ID: Cell<ObjectId> = Cell::new(Default::default());
    static HUD_TARGETABLE_OBJECTS_HOVER_PLACE: RefCell<Option<Rc<TargetablePlace>>> = RefCell::new(Default::default());
    static HUD_TARGETABLE_OBJECTS_CURRENT: RefCell<Option<Rc<HudTargetableObjects>>> = RefCell::new(Default::default());
    static HUD_TARGETABLE_OBJECTS_INCOMING_TORPEDO_LINE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("incoming_torpedo")));
    static HUD_TARGETABLE_OBJECTS_INCOMING_MISSILE_LINE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("incoming_missile")));
}

pub struct HudTargetableObjects {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub scanner: RefCell<Option<Rc<ScannerEquip>>>,
    pub scanner_list: RefCell<Option<Rc<ScanList>>>,
    pub places: RefCell<Vec<Rc<TargetablePlace>>>,
    pub waypoint_place: Rc<TargetablePlace>,
    pub objective_place: Rc<TargetablePlace>,
    pub hover_index: Cell<i32>,
    pub hover_size: Cell<f32>,
    pub pick: RefCell<Rc<PickResult>>,
    pub picked_object: RefCell<Option<Rc<dyn SimpleObject>>>,
    pub range_text: OnceCell<Rc<dyn TextControl>>,
    pub missile_alarm: OnceCell<Rc<StaticControl>>,
    pub trailing_indicator: OnceCell<Rc<StaticControl>>,
    pub radiation_alarm: OnceCell<Rc<StaticControl>>,
    pub lag_indicator: OnceCell<Rc<StaticControl>>,
    pub alarm_time: Cell<f32>,
    pub alarm_period: Cell<f32>,
    pub alarm_off: Cell<bool>,
    pub trail_time: Cell<f32>,
    pub trail_period: Cell<f32>,
    pub trail_off: Cell<bool>,
    pub radiation_time: Cell<f32>,
    pub radiation_off: Cell<bool>,
    pub lag_time: Cell<f32>,
    pub lag_off: Cell<bool>,
    pub click_target_sub_object: Cell<u16>,
    pub click_target_id: Cell<ObjectId>,
    pub alarm_said: Cell<bool>,
    pub target_arrow_model: Rc<Object3D>,
    pub target_arrow_hat_model: Rc<Object3D>,
    pub target_arrow_player_model: Rc<Object3D>,
    pub target_health_model: Rc<Object3D>,
    pub target_shields_model: Rc<Object3D>,
    pub target_arrow_quotes_model: Rc<Object3D>,
    pub non_selected_arrow_model: Rc<Object3D>,
    pub non_selected_arrow_hat_model: Rc<Object3D>,
    pub non_selected_arrow_quotes_model: Rc<Object3D>,
    pub non_selected_player_arrow_model: Rc<Object3D>,
    pub loot_arrow_model: Rc<Object3D>,
    pub arrow_hull_bar: [f32; 4],
    pub arrow_shield_bar: [f32; 4],
    pub reticle_model: Rc<Object3D>,
    pub reticle_quotes_model: Rc<Object3D>,
    pub reticle_arrows_model: Rc<Object3D>,
    pub reticle_health_model: Rc<Object3D>,
    pub reticle_shields_model: Rc<Object3D>,
    pub waypoint_reticle_model: Rc<Object3D>,
    pub selected_waypoint_model: Rc<Object3D>,
    pub non_selected_waypoint_model: Rc<Object3D>,
    pub waypoint_reticle_width: f32,
    pub reticle_box: [f32; 4],
    pub reticle_hull_bar: [f32; 4],
    pub reticle_shield_bar: [f32; 4],
    pub current_target_corner: Option<Rc<ButtonIcon>>,
    pub current_target_arrow: Option<Rc<ButtonIcon>>,
    pub current_target_arrow_outline: Option<Rc<ButtonIcon>>,
    pub current_target_arrow_hat: Option<Rc<ButtonIcon>>,
    pub current_target_hat: Option<Rc<ButtonIcon>>,
    pub waypoint_target: Option<Rc<ButtonIcon>>,
    pub waypoint_arrow: Option<Rc<ButtonIcon>>,
    pub loot_arrow: Option<Rc<ButtonIcon>>,
    pub non_selected_target_arrow: Option<Rc<ButtonIcon>>,
    pub non_selected_target_hat: Option<Rc<ButtonIcon>>,
    pub player_arrow: Option<Rc<ButtonIcon>>,
    pub non_selected_arrow_background: Option<Rc<ButtonIcon>>,
    pub loot_arrow_background: Option<Rc<ButtonIcon>>,
    pub waypoint_arrow_background: Option<Rc<ButtonIcon>>,
    pub player_arrow_background: Option<Rc<ButtonIcon>>,
    pub waypoint_label: Rc<TextBlock>,
    pub objective_label: Rc<TextBlock>,
    pub name_object_id: Cell<ObjectId>,
    pub name_units: Cell<i32>,
    pub name_visited: Cell<i32>,
    pub name_time: Cell<f32>,
    pub name_label: Rc<TextBlock>,
    pub player_name_label: Rc<TextBlock>,
    pub rank: Cell<i32>,
    pub rank_label: Rc<TextBlock>,
    pub small_font: Option<Rc<dyn IFont>>,
    pub player_name_font: Option<Rc<dyn IFont>>,
    pub player_labels: RefCell<BTreeMap<ObjectId, Rc<TextBlock>>>,
    pub lead_marks: RefCell<Vec<Rc<LeadMark>>>,
    pub aim: Cell<Vector>,
    pub aim_at_mark: Cell<bool>,
    pub aim_standing: Cell<Standing>,
    pub last_target_id: Cell<ObjectId>,
    pub zoom_time: Cell<f32>,
    pub click_taken: Cell<bool>,
    pub item_state: Rc<HudItemState>,
}

impl HudTargetableObjects {
    pub const IDS_RANGE_TEXT: StringId = StringId(1107);
    pub const IDS_MISSILE_ALERT: StringId = StringId(1232);
    pub const IDS_TRAIL_ALERT: StringId = StringId(1558);
    pub const IDS_RADIATION_ALERT: StringId = StringId(1559);
    pub const MARK_MIN_SIZE: f32 = 10.0;
    pub const MARK_MAX_SIZE: f32 = 100.0;
    pub const PICK_RADII: f32 = 45.0;
    pub const LABEL_WIDTH: f32 = 0.171;
    pub const ARROW_DEPTH: f32 = -1.3;
    pub const EDGE_ARROW_REACH: f32 = 0.945;
    pub const OBJECT_ARROW_REACH_X: f32 = 0.89;
    pub const OBJECT_ARROW_REACH_Y: f32 = 0.855;
    pub const ARROW_MOUSE_SIZE: f32 = 0.02733;
    pub const OBJECT_ARROW_MOUSE_SIZE: f32 = 0.03;
    pub const ZOOM_DURATION: f32 = 0.3;
    pub const ALARM_MIN_PERIOD: f32 = 0.1;
    pub const TRAIL_HALF_PERIOD: f32 = 0.5;
    pub const TRAIL_DISTANCE: f32 = 500.0;
    pub const RADIATION_PERIOD: f32 = 0.7;
    pub const LAG_PERIOD: f32 = 1.0;
    pub const LEAD_MARK_UNIT: f32 = 0.0015625;
    pub const LEAD_REACH_TARGET: f32 = 0.003;
    pub const LEAD_REACH: f32 = 0.002;
    pub const LEAD_REACH_EXACT: f32 = 0.001;
    pub const HOSTILE_PICK_SLACK: f32 = 0.003;
    pub fn arrow_back_color() -> Rgba {
        HUD_TARGETABLE_OBJECTS_ARROW_BACK_COLOR.with(Cell::get)
    }
    pub fn set_arrow_back_color(value: Rgba) {
        HUD_TARGETABLE_OBJECTS_ARROW_BACK_COLOR.with(|cell| cell.set(value));
    }
    pub fn hover_object_id() -> ObjectId {
        HUD_TARGETABLE_OBJECTS_HOVER_OBJECT_ID.with(Cell::get)
    }
    pub fn set_hover_object_id(value: ObjectId) {
        HUD_TARGETABLE_OBJECTS_HOVER_OBJECT_ID.with(|cell| cell.set(value));
    }
    pub fn current() -> Option<Rc<HudTargetableObjects>> {
        Self::with_current(|cell| cell.borrow().clone())
    }
    fn camera() -> Rc<dyn EngineCamera> {
        EngineCameraBase::current_engine_camera().expect("A required object is missing.")
    }
    fn load_model(name: &str) -> Rc<Object3D> {
        let model = Object3D::new();
        model.load(Some(&format!("interface\\hud\\{name}.3db")), None, true);
        model
    }
    fn model_box(model: &Rc<Object3D>, bounds: &mut [f32; 6]) -> [f32; 6] {
        model.get_bounding_box(bounds);
        *bounds
    }
    fn range_text(&self) -> &Rc<dyn TextControl> {
        self.range_text.get().unwrap()
    }
    fn alarms(&self) -> [&Rc<StaticControl>; 4] {
        [
            &self.missile_alarm,
            &self.trailing_indicator,
            &self.radiation_alarm,
            &self.lag_indicator,
        ]
        .map(|alarm| alarm.get().unwrap())
    }
    fn listed_object(&self, index: i32) -> Option<Rc<dyn SpaceObject>> {
        self.scanner_list().objects[index as usize].get()
    }
    fn place(&self, index: i32) -> Rc<TargetablePlace> {
        self.places.borrow()[index as usize].clone()
    }
    fn set_hover_place(place: Option<Rc<TargetablePlace>>) {
        Self::with_hover_place(|cell| *cell.borrow_mut() = place);
    }
    fn clear_lead_marks(&self) {
        for mark in self.lead_marks.take() {
            mark.delete();
        }
    }
    fn is_mouse_in(position: Vector, size: f32) -> bool {
        let mouse = Mouse::position();
        let (x, y) = (mouse.x as f32, mouse.y as f32);
        x >= position.x - size
            && x <= position.x + size
            && y >= position.y - size
            && y <= position.y + size
    }
    fn mouse_share() -> (f32, f32) {
        Self::screen_share(Mouse::position().x as f32, Mouse::position().y as f32)
    }
    fn screen_share(x: f32, y: f32) -> (f32, f32) {
        let width = DisplayManager::screen_width() as f32;
        let height = DisplayManager::screen_height() as f32;
        ((x - width * 0.5) / width, (y - height * 0.5) / height)
    }
    fn place_view_position(x: f32, y: f32) -> Vector {
        let mut position = WindowManager::whole_window_camera().screen_to_view(x, y);
        position *= -1.0 / position.z;
        position
    }
    fn update_screen_place(&self, place: &Rc<TargetablePlace>, radius: f32) {
        let mut screen = place.position.get();
        let mut size = place.radius.get();
        let mut distance = place.distance.get();
        place.on_screen.set(self.get_screen_place(
            place.world_position.get(),
            radius,
            &mut screen,
            &mut size,
            &mut distance,
        ));
        place.position.set(screen);
        place.radius.set(if size < 30.0 { 30.0 } else { size });
        place.distance.set(distance);
    }
    fn request_object_tip(tip: &Rc<ToolTipInfo>, simple: &Rc<dyn SimpleObject>, unvisited_id: i32) {
        if HudObjectInfo::is_unvisited_solar(simple) {
            tip.text_id.set(HudObjectInfo::get_type_name(simple));
            if tip.text_id.get() != StringId::None {
                tip.id.set(unvisited_id);
                ToolTip::request_tip(tip);
            }
        } else {
            let lines = if simple.get_owner_player() != ClientId::none() {
                ObjectTextLines::Details
            } else {
                ObjectTextLines::Both
            };
            if HudObjectText::get(simple, &tip.text, lines, true) {
                tip.id.set(simple.get_id().value as i32);
                tip.text_id
                    .set(ObjectNames::get_name_resource_id(Some(simple)));
                ToolTip::request_tip(tip);
            }
        }
    }
    fn is_cloaked(object: Option<&Rc<dyn GameObject>>) -> bool {
        EquippedObjectBase::cast_game_object(object).is_some_and(|object| object.is_cloaked())
    }
    pub fn with_hover_place<R>(f: impl FnOnce(&RefCell<Option<Rc<TargetablePlace>>>) -> R) -> R {
        HUD_TARGETABLE_OBJECTS_HOVER_PLACE.with(f)
    }
    pub fn with_current<R>(f: impl FnOnce(&RefCell<Option<Rc<HudTargetableObjects>>>) -> R) -> R {
        HUD_TARGETABLE_OBJECTS_CURRENT.with(f)
    }
    fn incoming_torpedo_line_id() -> u32 {
        HUD_TARGETABLE_OBJECTS_INCOMING_TORPEDO_LINE_ID.with(Cell::get)
    }
    fn incoming_missile_line_id() -> u32 {
        HUD_TARGETABLE_OBJECTS_INCOMING_MISSILE_LINE_ID.with(Cell::get)
    }
    pub fn new() -> Rc<Self> {
        let target_arrow_model = Self::load_model("hud_targetarrow");
        let target_arrow_hat_model = Self::load_model("hud_targetarrowhat");
        let target_arrow_player_model = Self::load_model("hud_targetarrowplayer");
        let target_health_model = Self::load_model("hud_targethealth");
        let target_shields_model = Self::load_model("hud_targetshields");
        let target_arrow_quotes_model = Self::load_model("hud_targetarrowquotes");
        let non_selected_arrow_model = Self::load_model("hud_nonselectedarrow");
        let non_selected_arrow_hat_model = Self::load_model("hud_nonselectedarrowhat");
        let non_selected_player_arrow_model = Self::load_model("hud_nonselectedplayerarrow");
        let loot_arrow_model = Self::load_model("hud_lootarrow");
        let non_selected_arrow_quotes_model = Self::load_model("hud_nonselectedarrowquotes");
        let mut bounds = [0.0; 6];
        let r#box = Self::model_box(&target_health_model, &mut bounds);
        let arrow_hull_bar = [r#box[1], r#box[5], r#box[0] - r#box[1], r#box[4]];
        let r#box = Self::model_box(&target_shields_model, &mut bounds);
        let arrow_shield_bar = [r#box[1], r#box[5], r#box[0] - r#box[1], r#box[4]];

        let reticle_model = Self::load_model("hud_reticle");
        let reticle_quotes_model = Self::load_model("hud_reticle_quotes");
        let reticle_arrows_model = Self::load_model("hud_reticle_arrows");
        let reticle_health_model = Self::load_model("hud_reticle_health");
        let reticle_shields_model = Self::load_model("hud_reticle_shields");
        let waypoint_reticle_model = Self::load_model("hud_waypointreticle");
        let selected_waypoint_model = Self::load_model("hud_selectedwaypoint");
        let non_selected_waypoint_model = Self::load_model("hud_nonselectedwaypoint");
        let r#box = Self::model_box(&waypoint_reticle_model, &mut bounds);
        let waypoint_reticle_width = r#box[0] - r#box[1];
        let r#box = Self::model_box(&reticle_model, &mut bounds);
        let reticle_box = [r#box[1], r#box[3], r#box[0] - r#box[1], r#box[2] - r#box[3]];
        let r#box = Self::model_box(&reticle_health_model, &mut bounds);
        let reticle_hull_bar = [r#box[1], r#box[3], r#box[0] - r#box[1], r#box[2]];
        let r#box = Self::model_box(&reticle_shields_model, &mut bounds);
        let reticle_shield_bar = [r#box[1], r#box[3], r#box[0] - r#box[1], r#box[2]];

        let icon = |name: &str| ButtonIcons::find(Some(name));
        let targets = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            scanner: RefCell::new(None),
            scanner_list: RefCell::new(None),
            places: RefCell::new(Vec::new()),
            waypoint_place: TargetablePlace::new(),
            objective_place: TargetablePlace::new(),
            hover_index: Cell::new(-1),
            hover_size: Cell::new(0.0),
            pick: RefCell::new(PickResult::new()),
            picked_object: RefCell::new(None),
            range_text: OnceCell::new(),
            missile_alarm: OnceCell::new(),
            trailing_indicator: OnceCell::new(),
            radiation_alarm: OnceCell::new(),
            lag_indicator: OnceCell::new(),
            alarm_time: Cell::new(Self::ALARM_MIN_PERIOD),
            alarm_period: Cell::new(Self::ALARM_MIN_PERIOD),
            alarm_off: Cell::new(true),
            trail_time: Cell::new(Self::TRAIL_HALF_PERIOD),
            trail_period: Cell::new(Self::TRAIL_HALF_PERIOD),
            trail_off: Cell::new(true),
            radiation_time: Cell::new(Self::RADIATION_PERIOD),
            radiation_off: Cell::new(true),
            lag_time: Cell::new(Self::LAG_PERIOD),
            lag_off: Cell::new(false),
            click_target_sub_object: Cell::new(SubObjectIds::NONE),
            click_target_id: Cell::new(ObjectId::none()),
            alarm_said: Cell::new(false),
            target_arrow_model,
            target_arrow_hat_model,
            target_arrow_player_model,
            target_health_model,
            target_shields_model,
            target_arrow_quotes_model,
            non_selected_arrow_model,
            non_selected_arrow_hat_model,
            non_selected_arrow_quotes_model,
            non_selected_player_arrow_model,
            loot_arrow_model,
            arrow_hull_bar,
            arrow_shield_bar,
            reticle_model,
            reticle_quotes_model,
            reticle_arrows_model,
            reticle_health_model,
            reticle_shields_model,
            waypoint_reticle_model,
            selected_waypoint_model,
            non_selected_waypoint_model,
            waypoint_reticle_width,
            reticle_box,
            reticle_hull_bar,
            reticle_shield_bar,
            current_target_corner: icon("CurrentTargetCorner"),
            current_target_arrow: icon("CurrentTargetArrow"),
            current_target_arrow_outline: icon("CurrentTargetArrowOutline"),
            current_target_arrow_hat: icon("CurrentTargetArrowHat"),
            current_target_hat: icon("CurrentTargetHat"),
            waypoint_target: icon("WaypointTarget"),
            waypoint_arrow: icon("WaypointArrow"),
            loot_arrow: icon("LootArrow"),
            non_selected_target_arrow: icon("NSTargetArrow"),
            non_selected_target_hat: icon("NSTargetHat"),
            player_arrow: icon("PlayerArrow"),
            non_selected_arrow_background: icon("NSArrowBackground"),
            loot_arrow_background: icon("LootArrowBackground"),
            waypoint_arrow_background: icon("WaypointArrowBackground"),
            player_arrow_background: icon("PlayerArrowBackground"),
            waypoint_label: TextBlock::new(),
            objective_label: TextBlock::new(),
            name_object_id: Cell::new(ObjectId::none()),
            name_units: Cell::new(-1),
            name_visited: Cell::new(-1),
            name_time: Cell::new(0.0),
            name_label: TextBlock::new(),
            player_name_label: TextBlock::new(),
            rank: Cell::new(-1),
            rank_label: TextBlock::new(),
            small_font: Font::find_font(Some("HudSmall")),
            player_name_font: Font::find_font(Some("PlayerName")),
            player_labels: RefCell::new(BTreeMap::new()),
            lead_marks: RefCell::new(Vec::new()),
            aim: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            aim_at_mark: Cell::new(false),
            aim_standing: Cell::new(Standing::Neutral),
            last_target_id: Cell::new(ObjectId::none()),
            zoom_time: Cell::new(0.0),
            click_taken: Cell::new(false),
            item_state: HudItemState::new(),
        });
        Self::with_current(|cell| *cell.borrow_mut() = Some(targets.clone()));
        targets.setup(None, None);
        targets
            .base
            .base
            .set_name(Some("Targetable_Objects".to_string()));
        *targets.base.base.r#type.borrow_mut() = Some("Targetable_Objects".to_string());
        targets.waypoint_place.waypoint.set(true);
        targets.waypoint_place.r#type.set(ObjectType::Waypoint);
        targets.objective_place.objective.set(true);
        targets.objective_place.r#type.set(ObjectType::Waypoint);

        let range_text = targets.create_text(
            Some("ReticleRangeText"),
            TextSpec {
                font: Some("HudSmall"),
                position: Vector::new(0.003, 0.0, 0.0),
                hardpoint: None,
                width: Self::LABEL_WIDTH,
                height: 0.03,
                ids: Self::IDS_RANGE_TEXT,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        range_text.hide();
        range_text.set_custom_color(InterfaceColors::white(), true);
        let _ = targets.range_text.set(range_text);

        let alerts = [
            (
                &targets.missile_alarm,
                "MissileAlert",
                "Interface\\hud\\HUD_missilealert.3db",
                Vector::new(0.126, 0.213, -0.6),
                Self::IDS_MISSILE_ALERT,
            ),
            (
                &targets.trailing_indicator,
                "TrailAlert",
                "Interface\\hud\\HUD_trailalert.3db",
                Vector::new(-0.126, 0.213, -0.6),
                Self::IDS_TRAIL_ALERT,
            ),
            (
                &targets.radiation_alarm,
                "RadiationAlert",
                "Interface\\hud\\HUD_radiationalert.3db",
                Vector::new(0.126, 0.177, -0.6),
                Self::IDS_RADIATION_ALERT,
            ),
            (
                &targets.lag_indicator,
                "LagAlert",
                "Interface\\multiplayer\\MULTI_lag.3db",
                Vector::new(-0.126, 0.177, -0.6),
                StringId::None,
            ),
        ];
        for (cell, name, model, position, tool_tip) in alerts {
            let window = targets.create_static(
                Some(name),
                StaticSpec {
                    model: Some(model),
                    position,
                    hardpoint: None,
                    size: Vector::new(0.018, 0.018, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: false,
                    no_wire_render: true,
                    no_coloring: false,
                    render_to_window: false,
                    force_radius: 0,
                },
            );
            window.set_colors(InterfaceColors::red(), InterfaceColors::red());
            if tool_tip != StringId::None {
                window.set_tool_tip(tool_tip);
            }
            window.hide();
            let _ = cell.set(window);
        }

        let small_font = targets.small_font.as_ref();
        Self::set_up_label(
            &targets.waypoint_label,
            small_font,
            waypoint_reticle_width * 2.0,
            Some(&ResourceStrings::load(ResourceStrings::IDS_WAYPOINT, 128)),
        );
        Self::set_up_label(
            &targets.objective_label,
            small_font,
            waypoint_reticle_width * 2.0,
            Some(&ResourceStrings::load(
                HudContactList::IDS_MISSION_WAYPOINT,
                128,
            )),
        );
        targets
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn scanner_list(&self) -> Rc<ScanList> {
        self.scanner_list
            .borrow()
            .clone()
            .expect("No scanner has listed objects.")
    }
    fn required_player_ship() -> Rc<dyn ClientGameObject> {
        Space::get_player().expect("The player has no ship.")
    }
    pub fn clamp_to_screen(screen: &mut Vector) -> bool {
        let pane = DisplayManager::window_pane();
        let (left, top, right, bottom) = (
            pane.left as f32,
            pane.top as f32,
            pane.right as f32,
            pane.bottom as f32,
        );
        let mut clamped = false;
        if screen.x < left {
            screen.x = left;
            clamped = true;
        } else if screen.x > right {
            screen.x = right;
            clamped = true;
        }
        if screen.y < top {
            screen.y = top;
            clamped = true;
        } else if screen.y > bottom {
            screen.y = bottom;
            clamped = true;
        }
        !clamped
    }
    pub fn surface_distance(
        object: &Rc<dyn SimpleObject>,
        player: &Rc<dyn ClientGameObject>,
    ) -> f32 {
        let mut center = Vector::default();
        let radius = object.get_physical_radius(&mut center);
        ((center - player.get_position()).magnitude() - radius).abs()
    }
    pub fn parent_of(object: Option<&Rc<dyn SimpleObject>>) -> Option<Rc<dyn SimpleObject>> {
        let Some(parent) =
            Self::parent_solar(object.map(|object| object.game_object_rc()).as_ref())
        else {
            return object.cloned();
        };
        Solar::cast_game_object_2(parent.common_object().as_ref())
            .map(|solar| solar.simple_object_rc())
    }
    pub fn parent_solar(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn ClientGameObject>> {
        let nickname = Solar::cast_game_object_2(object)?.get_parent_nickname();
        if nickname.is_empty() {
            return None;
        }
        ObjectDatabase::find_by_id(ObjectId::new(nickname.id), ObjectKind::Solar)
    }
    pub fn set_up_label(
        block: &Rc<TextBlock>,
        font: Option<&Rc<dyn IFont>>,
        width: f32,
        text: Option<&str>,
    ) {
        block.set_font(font.cloned());
        block.set_size(width, -1.0);
        block.set_text(text);
    }
    pub fn draw_label(
        control: &Rc<dyn TextControl>,
        block: Option<&Rc<TextBlock>>,
        position: Vector,
    ) {
        let old = control.block();
        control.set_block_text_block(block.cloned());
        control.move_to(position);
        control.draw();
        control.set_block_text_block(Some(old));
    }
    pub fn mark_color(object: &Rc<dyn SpaceObject>) -> Rgba {
        let mut color = InterfaceColors::light_blue();
        let mut r#type = ObjectType::None;
        if object.query_object_type(&mut r#type) == ObjectResult::Ok {
            if r#type == ObjectType::Waypoint {
                color = InterfaceColors::waypoint();
            } else if r#type == ObjectType::Loot {
                color = InterfaceColors::white();
            } else if matches!(r#type, ObjectType::Guided | ObjectType::Mine) {
                color = InterfaceColors::red();
            } else if let Some(player) = Space::get_player()
                .filter(|player| player.client_game_object_base().kind == ObjectKind::Ship)
            {
                color = NeuroNet::get_object_color(
                    Some(&player),
                    Some(&object.require_client_game_object()),
                );
            }
        }
        color
    }
    pub fn draw_chevron(
        position: Vector,
        x: f32,
        half: f32,
        inward: f32,
        rise: f32,
        argb: u32,
        rgb: u32,
    ) {
        let top = position + Vector::new(x, half, 0.0);
        let bottom = position + Vector::new(x, -half, 0.0);
        WireControls::add_screen_line(bottom, top, argb, rgb, 2.0);
        WireControls::add_screen_line(
            bottom,
            bottom + Vector::new(inward, rise, 0.0),
            argb,
            rgb,
            2.0,
        );
        WireControls::add_screen_line(top, top + Vector::new(inward, -rise, 0.0), argb, rgb, 2.0);
    }
    pub fn edge_point(local: Vector, depth: f32, reach_x: f32, reach_y: f32) -> Vector {
        let camera = WindowManager::whole_window_camera();
        let camera = camera.engine_camera_base();
        let mut edge = Vector::default();
        if local.x.abs() > local.y.abs() * camera.aspect_ratio.get() {
            let x = (camera.half_fov_y.get() * (MathConstants::PI / 180.0)).tan()
                * camera.aspect_ratio.get()
                * -depth
                * reach_x;
            edge.x = if local.x > 0.0 { x } else { -x };
            edge.y = local.y / local.x * edge.x;
        } else {
            let y =
                (camera.half_fov_y.get() * (MathConstants::PI / 180.0)).tan() * -depth * reach_y;
            edge.y = if local.y > 0.0 { y } else { -y };
            edge.x = edge.y / (local.y / local.x);
        }
        edge.z = depth;
        edge
    }
    pub fn is_mouse_on(position: Vector, depth: f32, size: f32) -> bool {
        let camera = WindowManager::whole_window_camera();
        let mut screen = Vector::default();
        if !camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, position) {
            return false;
        }
        let mouse = Vector::new(
            Mouse::position().x as f32,
            Mouse::position().y as f32,
            screen.z,
        );
        (screen - mouse).magnitude()
            <= -size / depth * camera.engine_camera_base().pixels_per_unit_x.get()
    }
    pub fn camera_transform(camera: &Rc<dyn IRenderCamera>) -> Transform {
        EngineCameraBase::from_render_camera(camera)
            .engine_camera_base()
            .transform
            .get()
    }
    pub fn add_lead_mark(
        marks: &mut Vec<Rc<LeadMark>>,
        ship: &Rc<Ship>,
        object: Option<&Rc<dyn SpaceObject>>,
    ) {
        let mut lead = Vector::default();
        let mut screen = Vector::default();
        if ship.get_target_lead_fire_position_target_object(
            object
                .map(|object| object.read_only_space_object_rc())
                .as_ref(),
            &mut lead,
        ) && Self::camera().vector_to_screen(&mut screen, lead)
        {
            marks.push(LeadMark::new(object, lead, screen));
        }
    }
    pub fn hide_indicators_in_letterbox() {
        if let Some(current) = Self::current()
            && Letterbox::is_on()
        {
            current.hide_indicators();
        }
    }
    pub fn required() -> Rc<HudTargetableObjects> {
        Self::current().expect("There is no list of targets.")
    }
    pub fn hide_indicators(&self) {
        for alarm in self.alarms() {
            alarm.hide();
        }
    }
    pub fn get_screen_place(
        &self,
        position: Vector,
        radius: f32,
        screen: &mut Vector,
        size: &mut f32,
        distance: &mut f32,
    ) -> bool {
        let camera = Self::camera();
        let view = camera.inverse_transform().rotate_translate(position);
        let mut on_screen = false;
        if -view.z >= camera.z_near() && camera.vector_to_screen(screen, position) {
            on_screen = Self::clamp_to_screen(screen);
            screen.z = 0.0;
        }
        *distance = (Self::required_player_ship().get_position() - position).magnitude();
        if on_screen {
            let radii = *distance / radius * 10.0;
            let scale = if radii < 100.0 {
                10.0 * radii + 2000.0
            } else {
                3000.0
            };
            *size = scale / radii;
            *size = (*size).clamp(Self::MARK_MIN_SIZE, Self::MARK_MAX_SIZE);
        }
        on_screen
    }
    pub fn make_places(&self) {
        let scanner_list = self
            .scanner
            .borrow()
            .as_ref()
            .expect("A required object is missing.")
            .scan_list
            .clone();
        *self.scanner_list.borrow_mut() = Some(scanner_list.clone());
        self.places.borrow_mut().clear();
        let player = Space::get_player();
        let ship = Ship::cast_game_object_2(
            player
                .as_ref()
                .and_then(|player| player.common_object())
                .as_ref(),
        );

        let waypoint_place = &self.waypoint_place;
        waypoint_place.on_screen.set(false);
        waypoint_place.in_system.set(false);
        waypoint_place.id.set(ObjectId::none());
        if Player::waypoint_count() > 0
            && let Some(waypoint) = Player::get_waypoint(0)
            && waypoint.system_id.get() == Player::system()
        {
            let mut position = waypoint.position.get();
            let mut radius = 40.0;
            if waypoint.object_id.get() != ObjectId::none()
                && let Some(object) =
                    ObjectDatabase::find_by_id(waypoint.object_id.get(), ObjectKind::Any)
            {
                waypoint_place.id.set(waypoint.object_id.get());
                radius = object.required_common_object().get_radius();
                position = object.required_common_object().get_transform().translation;
            }
            waypoint_place.in_system.set(true);
            waypoint_place.world_position.set(position);
            self.update_screen_place(waypoint_place, radius);
        }

        let objective_place = &self.objective_place;
        objective_place.on_screen.set(false);
        objective_place.in_system.set(false);
        objective_place.id.set(ObjectId::none());
        if Player::get_objective_count() > 0
            && let Some(objective) = Player::get_objective(0)
        {
            let mut position = Vector::default();
            let mut system = SystemId::none();
            if objective.get_location(&mut position, &mut system) && system == Player::system() {
                objective_place.in_system.set(true);
                objective_place.world_position.set(position);
                objective_place.id.set(
                    objective
                        .get_object()
                        .map_or(ObjectId::none(), |object| object.get_id()),
                );
                self.update_screen_place(objective_place, 40.0);
            }
        }

        let mut best_distance = 0.0;
        self.hover_size.set(1e8);
        self.hover_index.set(-1);
        *self.picked_object.borrow_mut() = None;
        for entry_index in 0..scanner_list.count.get() {
            let place = TargetablePlace::new();
            self.places.borrow_mut().push(place.clone());
            let Some(object) = scanner_list.objects[entry_index as usize].get() else {
                continue;
            };
            if ship.is_none() {
                continue;
            }

            place.world_position.set(object.get_position());
            place.objective.set(
                objective_place.in_system.get() && object.get_id() == objective_place.id.get(),
            );
            place
                .waypoint
                .set(waypoint_place.in_system.get() && object.get_id() == waypoint_place.id.get());
            place.id.set(object.get_id());
            let mut r#type = ObjectType::None;
            if object.query_object_type(&mut r#type) != ObjectResult::Ok {
                continue;
            }
            if Ship::cast_game_object_2(object.get_common_object().as_ref())
                .is_some_and(|other| other.is_player())
            {
                place.player_ship.set(true);
            }
            if matches!(r#type, ObjectType::Asteroid | ObjectType::NonTargetable) {
                continue;
            }
            let mut kind = ObjectKind::Any;
            if r#type.is_ship() {
                kind = ObjectKind::Ship;
            } else if r#type.is_solar() {
                kind = ObjectKind::Solar;
            } else if r#type == ObjectType::Loot {
                kind = ObjectKind::Loot;
            }
            if kind != ObjectKind::Any
                && let Some(database_object) = ObjectDatabase::find_object_kind(
                    Some(&object.read_only_space_object_rc()),
                    kind,
                )
            {
                place.listed.set(
                    database_object
                        .require_client_simple()
                        .client_simple_base()
                        .listed
                        .get(),
                );
            }

            let position = object.get_center_of_mass();
            let radius = object.required_common_object().hierarchy_radius();
            let mut screen = Vector::default();
            let mut size = 0.0;
            let mut distance = 0.0;
            place.r#type.set(r#type);
            if self.get_screen_place(position, radius, &mut screen, &mut size, &mut distance) {
                place.position.set(screen);
                place.radius.set(size);
                place.distance.set(distance);
                place.on_screen.set(true);
                if Self::is_mouse_in(screen, size) {
                    if (size, distance) > (self.hover_size.get(), best_distance) {
                        continue;
                    }
                    self.hover_index.set(entry_index);
                    best_distance = distance;
                    self.hover_size.set(size);
                }
            } else {
                place.on_screen.set(false);
                place.distance.set(distance);
            }
        }

        if self.hover_index.get() >= 0 {
            self.place(self.hover_index.get()).under_mouse.set(true);
            return;
        }

        let Some(player) = player.filter(|_| ship.is_some()) else {
            return;
        };
        let pick = self.pick.borrow().clone();
        let picked = pick.object.borrow().clone();
        let Some(simple) = SimpleObjectBase::cast(picked.as_ref()) else {
            return;
        };
        if matches!(
            simple.simple_object_base().r#type.get(),
            ObjectType::Asteroid | ObjectType::NonTargetable
        ) {
            return;
        }
        let mut center = Vector::default();
        let pick_radius = simple.get_physical_radius(&mut center);
        let pick_distance = (center - player.get_position()).magnitude();
        if (pick_distance / pick_radius)
            .partial_cmp(&Self::PICK_RADII)
            .is_none_or(Ordering::is_ge)
        {
            return;
        }
        let Some(simple) = Self::parent_of(Some(&simple)) else {
            return;
        };
        *self.picked_object.borrow_mut() = Some(simple.clone());
        let id = simple.get_id();
        for entry_index in 0..scanner_list.count.get() {
            if scanner_list.objects[entry_index as usize]
                .get()
                .is_some_and(|object| object.get_id() == id)
            {
                self.hover_index.set(entry_index);
                self.place(entry_index).under_mouse.set(true);
                return;
            }
        }
    }
    pub fn draw_listed(&self) {
        let Some(player) = Space::get_player().filter(|_| self.scanner.borrow().is_some()) else {
            return;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return;
        };
        let target_id = ship
            .get_target()
            .map_or(ObjectId::none(), |target| target.get_id());

        OpenGl::disable(GlCapability::Lighting);
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::Fog);
        EngineLightBase::disable_all();
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().states().ambient = 0xFFFFFFFF;
        pipeline.borrow_mut().states().cull_mode = CullMode::None;
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);

        for entry_index in 0..self.scanner_list().count.get() {
            let Some(object) = self.listed_object(entry_index) else {
                continue;
            };
            let place = self.place(entry_index);
            let flags = place.r#type.get();
            if flags == ObjectType::None || object.get_id() == target_id || place.objective.get() {
                continue;
            }

            let mut color = InterfaceColors::light_blue();
            let mut hostile = false;
            if player.client_game_object_base().kind == ObjectKind::Ship {
                let client = object.require_client_game_object();
                color = NeuroNet::get_object_color(Some(&player), Some(&client));
                if NeuroNet::get_standing(Some(&player), Some(&client)) == Standing::Hostile {
                    hostile = true;
                }
            }
            if flags == ObjectType::Loot {
                color = InterfaceColors::white();
            }
            if place.under_mouse.get() {
                if !NeuroNet::is_unavailable() {
                    color = InterfaceColors::blink_color(color);
                }
            } else {
                if HudReceiver::is_speaker(object.get_id()) {
                    color = InterfaceColors::yellow();
                }
                let mut alpha = 1.25 - place.distance.get() * 0.0004;
                if flags == ObjectType::Loot {
                    alpha *= 0.5;
                }
                alpha = alpha.clamp(0.0, 1.0);
                color.a = FloatConversion::float_to_int(color.a as f32 * alpha) as u8;
            }
            if flags.is_ship()
                || flags == ObjectType::Loot
                || place.objective.get()
                || place.listed.get()
            {
                self.draw_mark(&place, color, hostile, place.listed.get());
            }

            if !place.on_screen.get() {
                continue;
            }
            if flags.is_ship() {
                if !hostile {
                    continue;
                }
            } else if flags == ObjectType::Guided {
                let mut its_target = None;
                object.get_target(&mut its_target);
                if its_target.is_none_or(|its_target| its_target.get_id() != player.get_id()) {
                    continue;
                }
            } else if flags != ObjectType::Mine {
                continue;
            }
            Self::add_lead_mark(&mut self.lead_marks.borrow_mut(), &ship, Some(&object));
        }
    }
    pub fn draw_mark(&self, place: &Rc<TargetablePlace>, color: Rgba, hostile: bool, listed: bool) {
        let radius = place.radius.get();
        if radius == 0.0 {
            return;
        }
        let position = place.position.get();
        let corners = [
            Vector::new(-radius, -radius, 0.0) + position,
            Vector::new(radius, -radius, 0.0) + position,
            Vector::new(radius, radius, 0.0) + position,
            Vector::new(-radius, radius, 0.0) + position,
        ];
        let mut argb = Rgba::to_argb(color);
        let mut rgb = argb & 0x00FFFFFF;

        let arm_share = 0.2
            - (radius - Self::MARK_MIN_SIZE) * 0.15 / (Self::MARK_MAX_SIZE - Self::MARK_MIN_SIZE);
        let along = |from: usize, toward: usize| {
            (corners[toward] - corners[from]) * arm_share + corners[from]
        };
        let line =
            |from: Vector, end: Vector| WireControls::add_screen_line(from, end, argb, rgb, 2.0);
        if hostile {
            let left_start = along(0, 3);
            line(along(0, 1), left_start);
            let mut right_end = along(2, 1);
            line(along(2, 3), right_end);
            right_end.y += 1.0;
            let right_start = along(1, 2);
            line(along(1, 0), right_start);
            let mut left_end = along(3, 0);
            line(left_end, along(3, 2));
            left_end.y += 1.0;
            if listed {
                line(left_start, left_end);
                line(right_start, right_end);
            }
        } else {
            for (corner, first, second) in [(0, 1, 3), (2, 3, 1), (1, 0, 2), (3, 0, 2)] {
                line(along(corner, first), corners[corner]);
                line(corners[corner], along(corner, second));
            }
        }

        let half = arm_share * radius;
        let width = half + half;
        if place.player_ship.get() {
            if listed {
                argb = (color.a as u32) << 24 | 0xFF;
                rgb = 0xFF;
            }
            let height = width * 0.25;
            Self::draw_chevron(position, -radius, half, width, height, argb, rgb);
            Self::draw_chevron(position, radius, half, -width, height, argb, rgb);
        } else if listed {
            Self::draw_chevron(position, -radius, half, width, half, argb, rgb);
            Self::draw_chevron(position, radius, half, -width, half, argb, rgb);
        }
    }
    pub fn draw_diamond(&self, place: &Rc<TargetablePlace>, color: Rgba) {
        let radius = place.radius.get();
        let position = place.position.get();
        let points = [
            position + Vector::new(0.0, radius, 0.0),
            position + Vector::new(radius, 0.0, 0.0),
            position + Vector::new(0.0, -radius, 0.0),
            position + Vector::new(-radius, 0.0, 0.0),
        ];
        let argb = Rgba::to_argb(color);
        let rgb = argb & 0x00FFFFFF;
        for point_index in 0..4 {
            WireControls::add_screen_line(
                points[point_index],
                points[(point_index + 1) % 4],
                argb,
                rgb,
                2.0,
            );
        }
    }
    pub fn draw_places(&self) {
        let range_text = self.range_text();
        range_text.show();
        Self::set_hover_object_id(ObjectId::none());
        let camera: Rc<dyn IRenderCamera> = WindowManager::whole_window_camera();
        OpenGl::set_viewport_to_camera(Some(&camera));
        OpenGl::set_camera(Some(&camera));
        if let Some(player) = Space::get_player().filter(|_| self.scanner.borrow().is_some()) {
            let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
                return;
            };

            let waypoint_place = &self.waypoint_place;
            let objective_place = &self.objective_place;
            let is_at = |target: &Rc<dyn SpaceObject>, place: &Rc<TargetablePlace>| {
                place.in_system.get() && target.get_position() == place.world_position.get()
            };
            let mut waypoint_target = false;
            let mut objective_target = false;
            let mut target_id = ObjectId::none();
            if let Some(target) = ship.get_target() {
                target_id = target.get_id();
                if self.last_target_id.get() != target_id {
                    self.zoom_time.set(0.0);
                    self.last_target_id.set(target_id);
                }
                waypoint_target = is_at(&target, waypoint_place);
                objective_target = is_at(&target, objective_place);
            } else {
                self.last_target_id.set(ObjectId::none());
            }
            let target_at_marked_place = waypoint_target || objective_target;
            let mut target_listed = target_at_marked_place;

            for (is_target, place, label) in [
                (waypoint_target, waypoint_place, &self.waypoint_label),
                (objective_target, objective_place, &self.objective_label),
            ] {
                if is_target || !place.in_system.get() {
                    continue;
                }
                if place.on_screen.get() {
                    self.draw_diamond(place, InterfaceColors::waypoint());
                    let screen = place.position.get();
                    Self::draw_label(
                        range_text,
                        Some(label),
                        Self::place_view_position(screen.x, screen.y - place.radius.get() * 1.1),
                    );
                } else {
                    self.draw_edge_arrow(place.clone());
                }
            }

            let mut labels = BTreeMap::new();
            for entry_index in 0..self.scanner_list().count.get() {
                let Some(object) = self.listed_object(entry_index) else {
                    continue;
                };
                let place = self.place(entry_index);
                let is_target = object.get_id() == target_id;
                if is_target {
                    target_listed = true;
                }
                if !place.on_screen.get() {
                    self.draw_object_arrow(&object, place, is_target);
                    continue;
                }
                if is_target {
                    if !target_at_marked_place {
                        self.draw_target_place(&object, &place);
                    }
                    continue;
                }
                if !place.player_ship.get()
                    || place
                        .distance
                        .get()
                        .partial_cmp(&3000.0)
                        .is_none_or(Ordering::is_ge)
                {
                    continue;
                }
                let screen = place.position.get();
                let position =
                    Self::place_view_position(screen.x, screen.y - place.radius.get() - 2.0);
                let Some(other) = Ship::cast_game_object_2(object.get_common_object().as_ref())
                else {
                    continue;
                };

                let label = self
                    .player_labels
                    .borrow_mut()
                    .remove(&other.get_id())
                    .unwrap_or_else(|| {
                        let label = TextBlock::new();
                        let mut short_name = StringId::None;
                        let mut affiliation = ReputationGroupId::default();
                        if ReputationVibe::get_affiliation(
                            other.get_vibe(),
                            &mut affiliation,
                            false,
                        ) {
                            short_name = Reputation::get_short_name(affiliation);
                        }
                        let mut name = String::new();
                        if HudObjectText::is_shown_faction(short_name) {
                            HudObjectText::append_faction(&mut name, short_name);
                        }
                        name.push_str(&other.get_pilot_name().unwrap_or_default());
                        Self::set_up_label(
                            &label,
                            self.player_name_font.as_ref(),
                            Self::LABEL_WIDTH,
                            Some(&name),
                        );
                        label
                    });
                labels.insert(other.get_id(), label.clone());
                Self::draw_label(range_text, Some(&label), position);
            }
            for stale in self.player_labels.replace(labels).into_values() {
                stale.delete();
            }

            if (!target_listed || target_at_marked_place)
                && let Some(target) = ship.get_target()
            {
                let place = TargetablePlace::new();
                let mut r#type = place.r#type.get();
                target.query_object_type(&mut r#type);
                place.r#type.set(r#type);
                place.world_position.set(target.get_position());
                if (r#type.is_solar() || r#type.is_ship() || r#type == ObjectType::Loot)
                    && let Some(simple) = ObjectDatabase::find_object_kind(
                        Some(&target.read_only_space_object_rc()),
                        ObjectKind::Any,
                    )
                    .and_then(|object| object.as_client_simple())
                {
                    place.listed.set(simple.client_simple_base().listed.get());
                }
                if Ship::cast_game_object_2(target.get_common_object().as_ref())
                    .is_some_and(|other| other.is_player())
                {
                    place.player_ship.set(true);
                }
                let position = target.get_center_of_mass();
                let radius = target.required_common_object().hierarchy_radius();
                let mut screen = Vector::default();
                let mut size = 0.0;
                let mut distance = 0.0;
                let shown =
                    self.get_screen_place(position, radius, &mut screen, &mut size, &mut distance);
                if shown {
                    place.position.set(screen);
                    place.radius.set(size);
                }
                place.distance.set(distance);
                place.objective.set(is_at(&target, objective_place));
                place.waypoint.set(is_at(&target, waypoint_place));
                if shown {
                    self.draw_target_place(&target, &place);
                } else {
                    self.draw_object_arrow(&target, place, true);
                }
            }
        }
        range_text.hide();
    }
    pub fn draw_distance(&self, closing: f32, distance: i32, position: Vector) {
        let mut range = distance;
        if closing > 0.0 {
            range = FloatConversion::float_to_int(distance as f32 - closing);
            if range < 0 {
                range = 0;
            }
        }
        let text = if range <= 2000 {
            format!("{range} M")
        } else {
            let thousands = range / 1000;
            format!("{thousands}.{} K", (range - thousands * 1000) / 100)
        };
        let range_text = self.range_text();
        range_text.set_text_ascii(&text);
        range_text.move_to(position);
        range_text.draw();
    }
    pub fn draw_target_place(&self, object: &Rc<dyn SpaceObject>, place: &Rc<TargetablePlace>) {
        let mut flags = place.r#type.get();
        let common_object = object.get_common_object();
        let ship = Ship::cast_game_object_2(common_object.as_ref());
        if flags.is_ship() {
            let Some(target_ship) = &ship else {
                return;
            };
            let mut affiliation = ReputationGroupId::default();
            if !ReputationVibe::get_affiliation(target_ship.get_vibe(), &mut affiliation, false) {
                return;
            }
        }
        let mut marked = false;
        if HudContactList::is_waypoint_or_objective(object.get_id()) {
            flags = ObjectType::Waypoint;
            marked = true;
        }
        let speaking = HudReceiver::is_speaker(object.get_id());
        let hats = place.listed.get() || place.objective.get();

        let mut corner = Vector::new(0.08, 0.05, 0.0);
        let mut offset = Vector::new(0.091, 0.0, 0.0);
        let mut scale = 1.0 - (1.0 - place.radius.get() / Self::MARK_MAX_SIZE) * 0.25;
        if self.zoom_time.get() < Self::ZOOM_DURATION {
            if self.zoom_time.get() == 0.0 {
                InterfaceSound::play_or_restart(InterfaceSoundId::TargetExpandBrackets);
            }
            self.zoom_time
                .set(self.zoom_time.get() + FrameTiming::get_delta() as f32);
            let zoom = self.zoom_time.get() / Self::ZOOM_DURATION;
            if zoom < 1.0 {
                if scale > 0.25 {
                    scale = (scale - 0.25) * zoom + 0.25;
                }
                corner *= zoom;
                offset *= zoom;
            }
        }

        let position = Self::place_view_position(place.position.get().x, place.position.get().y);
        let mut transform = Transform::identity();
        transform.orientation.scale(scale);
        transform.translation = position;

        let waypoint = flags == ObjectType::Waypoint;
        let mut color = if waypoint || place.objective.get() {
            InterfaceColors::waypoint()
        } else {
            Self::mark_color(object)
        };
        if speaking {
            color = InterfaceColors::yellow();
        }

        if !waypoint && self.current_target_corner.is_some() {
            let icon = self.current_target_corner.as_ref();
            let mirrored = Vector::new(-corner.x, corner.y, corner.z);
            let size = scale * 0.04;
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                icon,
                corner + position,
                color,
                size,
                1,
                0.0,
            );
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                icon,
                position - corner,
                color,
                size,
                2,
                0.0,
            );
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                icon,
                mirrored + position,
                color,
                size,
                0,
                0.0,
            );
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                icon,
                position - mirrored,
                color,
                size,
                3,
                0.0,
            );
        } else if waypoint && self.waypoint_target.is_some() {
            let size = scale * 0.25;
            let mut fade =
                ((position.x * position.x + position.y * position.y) * 4.0 - 0.01) / 0.29;
            fade = fade.clamp(0.0, 1.0);
            let mut faded = color;
            faded.a = FloatConversion::float_to_int(fade * 255.0 + (1.0 - fade) * 150.0) as u8;
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                self.waypoint_target.as_ref(),
                position,
                faded,
                size,
                0,
                0.0,
            );
        }
        if hats && !waypoint {
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                self.current_target_hat.as_ref(),
                position - offset,
                color,
                0.04,
                0,
                0.0,
            );
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                self.current_target_hat.as_ref(),
                position + offset,
                color,
                0.04,
                1,
                0.0,
            );
        }

        let bars = HudTargetableObjectsBars::new(object);
        if waypoint {
            transform.translation += Vector::new(0.003, -0.04, 0.0);
        }
        OpenGl::world_transform(
            None,
            transform
                * WindowManager::whole_window_camera()
                    .engine_camera_base()
                    .transform
                    .get(),
        );
        bars.draw(&self.reticle_hull_bar, &self.reticle_shield_bar, false);

        let range_text = self.range_text();
        let raised = |y: f32| Vector::new(position.x, y, position.z);
        let height = self.reticle_box[3];
        let distance = FloatConversion::float_to_int(place.distance.get());
        if place.r#type.get() == ObjectType::Waypoint {
            self.draw_distance(0.0, distance, raised(scale * (height * 0.4) + position.y));
            let label = if place.waypoint.get() {
                &self.waypoint_label
            } else {
                &self.objective_label
            };
            Self::draw_label(
                range_text,
                Some(label),
                raised(scale * (height * 0.8) + position.y),
            );
            return;
        }

        let closing = common_object
            .as_ref()
            .map_or(0.0, |common_object| common_object.hierarchy_radius());
        self.draw_distance(closing, distance, raised(height * 0.4 * scale + position.y));

        let is_player = ship
            .as_ref()
            .is_some_and(|ship| ship.get_owner_player() != ClientId::none());
        if let Some(simple) = SimpleObjectBase::cast(common_object.as_ref()) {
            let units = Loot::cast_game_object(common_object.as_ref())
                .map_or(1, |loot| loot.units.get() as i32);
            let visited = if HudObjectInfo::is_unvisited_solar(&simple) {
                0
            } else {
                1
            };
            let ring = simple.simple_object_base().r#type.get() == ObjectType::TradelaneRing;
            let gate = simple.simple_object_base().r#type.get() == ObjectType::JumpGate;
            let label = if is_player {
                &self.player_name_label
            } else {
                &self.name_label
            };
            if self.name_object_id.get() != simple.get_id()
                || self.name_units.get() != units
                || visited != self.name_visited.get()
            {
                let based = EquippedObjectBase::cast_game_object(common_object.as_ref())
                    .is_some_and(|equipped| equipped.is_base());
                let name = WString::new();
                let lines = if ship.is_some() || based || ring || gate {
                    ObjectTextLines::Details
                } else {
                    ObjectTextLines::Name
                };
                if HudObjectText::get(&simple, &name, lines, false) {
                    let mut text = String::new();
                    let name = name.value.borrow().clone().unwrap_or_default();
                    if let Some(ship) = &ship {
                        let mut affiliation = ReputationGroupId::default();
                        if ReputationVibe::get_affiliation(ship.get_vibe(), &mut affiliation, false)
                        {
                            let short_name = Reputation::get_short_name(affiliation);
                            if HudObjectText::is_shown_faction(short_name) {
                                HudObjectText::append_faction(&mut text, short_name);
                            }
                        }
                        text.push_str(&name);
                    } else if visited == 0 {
                        text = ResourceStrings::load(HudObjectInfo::get_type_name(&simple), 128);
                    } else {
                        text = name;
                    }
                    self.name_object_id.set(simple.get_id());
                    self.name_units.set(units);
                    self.name_visited.set(visited);
                    self.name_time.set(0.0);
                    let font = if is_player {
                        self.player_name_font.as_ref()
                    } else {
                        self.small_font.as_ref()
                    };
                    Self::set_up_label(label, font, Self::LABEL_WIDTH, Some(&text));
                } else {
                    self.name_units.set(-1);
                    self.name_visited.set(-1);
                    self.name_object_id.set(ObjectId::none());
                    self.name_time.set(0.0);
                    label.clear();
                }
            }
            if ring {
                self.name_time
                    .set(self.name_time.get() + FrameTiming::get_delta() as f32);
                if self.name_time.get() > 10.0 {
                    self.name_object_id.set(ObjectId::none());
                }
            }
            let mut named = raised(height * 0.55 * scale + position.y);
            if marked {
                named.y += 0.03;
            }
            Self::draw_label(range_text, Some(label), named);
            if place.objective.get() {
                let rise = if marked { height } else { height * 0.7 };
                Self::draw_label(
                    range_text,
                    Some(&self.objective_label),
                    raised(rise * scale + position.y),
                );
            }
        }
        if ship.is_some() {
            let toughness = object.get_toughness();
            if toughness != self.rank.get() {
                let mut buffer = String::new();
                if (0..10000).contains(&toughness) {
                    buffer = toughness.to_string();
                    self.rank.set(toughness);
                }
                Self::set_up_label(
                    &self.rank_label,
                    self.small_font.as_ref(),
                    Self::LABEL_WIDTH,
                    Some(&buffer),
                );
            }
            let mut ranked = raised(height * 0.34 * scale + position.y);
            ranked.x += self.reticle_box[2] * 0.37 * scale;
            Self::draw_label(range_text, Some(&self.rank_label), ranked);
        }
        if !place.r#type.get().is_solar() {
            let own = Self::required_player_ship()
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.");
            Self::add_lead_mark(&mut self.lead_marks.borrow_mut(), &own, Some(object));
        }
    }
    pub fn draw_edge_arrow(&self, place: Rc<TargetablePlace>) {
        let camera = Self::camera() as Rc<dyn IRenderCamera>;
        let local =
            Self::camera_transform(&camera).inverse_rotate_translate(place.world_position.get());
        let edge = Self::edge_point(
            local,
            Self::ARROW_DEPTH,
            Self::EDGE_ARROW_REACH,
            Self::EDGE_ARROW_REACH,
        );
        if self.waypoint_arrow.is_some() && self.waypoint_arrow_background.is_some() {
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                self.waypoint_arrow_background.as_ref(),
                edge,
                Self::arrow_back_color(),
                0.06,
                0,
                0.0,
            );
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                self.waypoint_arrow.as_ref(),
                edge,
                InterfaceColors::waypoint(),
                0.06,
                0,
                0.0,
            );
        }
        if Self::is_mouse_on(edge, Self::ARROW_DEPTH, Self::ARROW_MOUSE_SIZE) {
            Self::set_hover_place(Some(place));
            Self::set_hover_object_id(ObjectId::none());
        }
    }
    pub fn draw_object_arrow(
        &self,
        object: &Rc<dyn SpaceObject>,
        place: Rc<TargetablePlace>,
        selected: bool,
    ) {
        let flags = place.r#type.get();
        if flags.is_ship() {
            let Some(ship) = Ship::cast_game_object_2(object.get_common_object().as_ref()) else {
                return;
            };
            let mut affiliation = ReputationGroupId::default();
            if !ReputationVibe::get_affiliation(ship.get_vibe(), &mut affiliation, false) {
                return;
            }
        }

        let player_ship = place.player_ship.get();
        let loot = flags == ObjectType::Loot;
        let speaking = HudReceiver::is_speaker(object.get_id());
        let listed_or_objective = place.listed.get() || place.objective.get();
        let mut waypoint = flags == ObjectType::Waypoint;
        let mut attitude = 0.0;
        if let Some(player) = Space::get_player() {
            object.get_attitude_towards(&mut attitude, Some(&player.read_only_space_object_rc()));
        }

        if !selected {
            if !listed_or_objective
                && !player_ship
                && attitude
                    .partial_cmp(&Reputation::HOSTILE_REPUTATION)
                    .is_none_or(Ordering::is_gt)
            {
                return;
            }
            if matches!(
                flags,
                ObjectType::Planet | ObjectType::DockingRing | ObjectType::JumpGate
            ) || place.objective.get()
                || place.waypoint.get()
            {
                return;
            }
        } else {
            if HudContactList::is_waypoint_or_objective(object.get_id()) {
                waypoint = true;
            }
            self.zoom_time.set(0.0);
        }

        let mut fade = 1.0;
        if !selected {
            let from = if loot { 500.0 } else { 1500.0 };
            if place.distance.get() > from {
                fade = 1.0 - (place.distance.get() - from) * 0.001;
            }
        }
        fade = fade.clamp(0.0, 1.0);
        let alpha = FloatConversion::float_to_int(fade * 255.0) as u8;
        let mut dark = Self::arrow_back_color();
        dark.a = alpha;
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        EngineLightBase::disable_all();
        let mut color = if waypoint {
            InterfaceColors::waypoint()
        } else {
            Self::mark_color(object)
        };
        if speaking {
            color = InterfaceColors::yellow();
        }
        color.a = alpha;

        let camera = Self::camera() as Rc<dyn IRenderCamera>;
        let local =
            Self::camera_transform(&camera).inverse_rotate_translate(object.get_center_of_mass());
        let rotate = OrientationMatrices::from_yaw_pitch_roll(Vector::new(0.0, 0.0, 180.0));
        let orientation = OrientationMatrices::look(Vector::new(local.x, local.y, 0.0)) * rotate;
        let arrow = Transform::new(
            orientation,
            Self::edge_point(
                local,
                Self::ARROW_DEPTH,
                Self::OBJECT_ARROW_REACH_X,
                Self::OBJECT_ARROW_REACH_Y,
            ),
        );
        let mut heading = 0.0;
        if !waypoint {
            let z_axis = orientation.get_k();
            heading = SpaceMath::heading_angle(z_axis.x, z_axis.y);
        }
        let angle = heading + MathConstants::PI - MathConstants::PI / 4.0;
        let draw = |icon: &Option<Rc<ButtonIcon>>, color: Rgba, size: f32, angle: f32| {
            ButtonIcons::draw(
                WindowManager::whole_window_camera(),
                icon.as_ref(),
                arrow.translation,
                color,
                size,
                0,
                angle,
            )
        };

        if !selected {
            if loot {
                if self.loot_arrow.is_some() && self.loot_arrow_background.is_some() {
                    draw(&self.loot_arrow_background, dark, 0.05, angle);
                    draw(&self.loot_arrow, color, 0.05, angle);
                }
            } else if !waypoint
                && !player_ship
                && self.non_selected_target_arrow.is_some()
                && self.non_selected_arrow_background.is_some()
            {
                draw(&self.non_selected_arrow_background, dark, 0.05, angle);
                draw(&self.non_selected_target_arrow, color, 0.05, angle);
            }
            if player_ship && self.player_arrow.is_some() && self.player_arrow_background.is_some()
            {
                draw(&self.player_arrow_background, dark, 0.05, angle);
                draw(&self.player_arrow, color, 0.05, angle);
            }
        }

        if !waypoint && !selected {
            if listed_or_objective && self.non_selected_target_hat.is_some() {
                draw(&self.non_selected_target_hat, color, 0.05, angle);
            }
        } else if waypoint {
            if self.waypoint_arrow.is_some() && self.waypoint_arrow_background.is_some() {
                let size = if selected { 0.1 } else { 0.05 };
                draw(&self.waypoint_arrow_background, dark, size, 0.0);
                draw(&self.waypoint_arrow, color, size, 0.0);
                if Self::is_mouse_on(arrow.translation, Self::ARROW_DEPTH, Self::ARROW_MOUSE_SIZE) {
                    Self::set_hover_place(Some(place.clone()));
                    Self::set_hover_object_id(ObjectId::none());
                }
            }
        } else {
            if self.current_target_arrow.is_some()
                && self.current_target_arrow_outline.is_some()
                && self.player_arrow.is_some()
                && self.current_target_arrow_hat.is_some()
            {
                if listed_or_objective {
                    draw(&self.current_target_arrow_hat, color, 0.1, angle);
                }
                if player_ship {
                    draw(&self.player_arrow_background, dark, 0.1, angle);
                    draw(&self.player_arrow, color, 0.1, angle);
                } else {
                    draw(&self.current_target_arrow, dark, 0.1, angle);
                    draw(&self.current_target_arrow_outline, color, 0.1, angle);
                }
            }
            let bars = HudTargetableObjectsBars::new(object);
            OpenGl::world_transform(
                None,
                arrow
                    * WindowManager::whole_window_camera()
                        .engine_camera_base()
                        .transform
                        .get(),
            );
            bars.draw(&self.arrow_hull_bar, &self.arrow_shield_bar, true);
            return;
        }

        if !selected
            && Self::is_mouse_on(
                arrow.translation,
                Self::ARROW_DEPTH,
                Self::OBJECT_ARROW_MOUSE_SIZE,
            )
        {
            Self::set_hover_object_id(place.id.get());
            Self::set_hover_place(None);
        }
    }
    pub fn choose_click_target(&self, test: bool) -> bool {
        self.click_target_sub_object.set(SubObjectIds::NONE);
        self.click_target_id.set(ObjectId::none());
        let Some(player) = Space::get_player() else {
            return false;
        };
        let player_object = player.common_object();
        if Ship::cast_game_object_2(player_object.as_ref()).is_none() {
            return false;
        }

        if Self::hover_object_id() != ObjectId::none() {
            self.click_target_id.set(Self::hover_object_id());
            self.click_target_sub_object.set(SubObjectIds::NONE);
            return true;
        }

        let waypoint_place = &self.waypoint_place;
        let objective_place = &self.objective_place;
        if let Some(hover_place) = Self::with_hover_place(|cell| cell.borrow().clone()) {
            let is_waypoint =
                Rc::ptr_eq(&hover_place, waypoint_place) || hover_place.waypoint.get();
            if is_waypoint
                || Rc::ptr_eq(&hover_place, objective_place)
                || hover_place.objective.get()
            {
                if test {
                    return false;
                }
                if is_waypoint {
                    HudContactList::show_waypoint(0);
                } else {
                    HudContactList::show_objective(0);
                }
                return true;
            }
        }

        self.make_places();
        let place = [waypoint_place, objective_place].into_iter().find(|place| {
            place.on_screen.get() && Self::is_mouse_in(place.position.get(), place.radius.get())
        });
        if let Some(place) = place
            && (self.hover_index.get() < 0 || self.hover_size.get() > place.radius.get())
        {
            if !test {
                if Rc::ptr_eq(place, waypoint_place) {
                    HudContactList::show_waypoint(0);
                } else {
                    HudContactList::show_objective(0);
                }
            }
            return !test;
        }

        let hovered = if self.hover_index.get() >= 0 {
            self.listed_object(self.hover_index.get())
        } else {
            None
        };
        if let Some(object) = hovered {
            self.click_target_id.set(object.get_id());
            self.click_target_sub_object.set(SubObjectIds::NONE);
            if let Some(parent) = Self::parent_solar(object.get_common_object().as_ref()) {
                self.click_target_id.set(parent.get_id());
            }
        } else {
            let mut nearest = f32::MAX;
            let camera = Self::camera() as Rc<dyn IRenderCamera>;
            let picked = PickResult::pick_screen(
                Some(&camera),
                Mouse::position().x as f32,
                Mouse::position().y as f32,
                player_object.as_ref(),
                true,
            );
            let mut id = self.click_target_id.get();
            let mut sub_object = self.click_target_sub_object.get();
            self.get_pick_target(&picked, &mut id, &mut sub_object);
            self.click_target_id.set(id);
            self.click_target_sub_object.set(sub_object);
            if id != ObjectId::none() {
                nearest = picked.distance.get() * picked.distance.get();
            } else if let Some(ring) = self.find_ring_under_mouse() {
                self.click_target_id.set(ring.get_id());
                nearest = (ring.get_position() - camera.position()).magnitude_squared();
            }
            if let Some(hostile) = self.find_hostile_under_mouse()
                && (hostile.get_position() - camera.position()).magnitude_squared() < nearest
            {
                self.click_target_id.set(hostile.get_id());
                Log::warning("Used Hostile Pick Assistance!");
            }
        }
        self.click_target_id.get() != ObjectId::none()
    }
    pub fn get_pick_target(&self, pick: &Rc<PickResult>, id: &mut ObjectId, sub_object: &mut u16) {
        *id = ObjectId::none();
        *sub_object = SubObjectIds::NONE;
        let Some(ship) = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        ) else {
            return;
        };
        let picked = pick.object.borrow().clone();
        let Some(simple) = SimpleObjectBase::cast(picked.as_ref()) else {
            return;
        };

        let mut range = HudContactList::DEFAULT_SCANNER_RANGE;
        let mut out_of_range = false;
        if let Some(scanner) = self.scanner.borrow().as_ref() {
            range = scanner.get_radar_range();
        }
        let mut center = Vector::default();
        if range < HudContactList::DEFAULT_SCANNER_RANGE {
            let radius = simple.get_physical_radius(&mut center);
            let distance = (center - ship.get_position()).magnitude();
            if (distance - radius).abs() > range {
                out_of_range = true;
            }
        }
        let r#type = simple.simple_object_base().r#type.get();
        if !out_of_range && !matches!(r#type, ObjectType::Asteroid | ObjectType::NonTargetable) {
            if r#type.is_planetary() {
                *id = simple.get_id();
            } else {
                let mut center = Vector::default();
                let radius = simple.get_physical_radius(&mut center);
                if (center - ship.get_position()).magnitude() / radius < Self::PICK_RADII {
                    *id = simple.get_id();
                }
            }
        }

        let Some(equipped) =
            EquippedObjectBase::cast_game_object(picked.as_ref()).filter(|_| !out_of_range)
        else {
            return;
        };
        if let Some(parent) = Self::parent_solar(picked.as_ref()) {
            *id = parent.get_id();
            return;
        }
        *sub_object = equipped.instance_to_sub_object_id(pick.instance.borrow().as_ref());
        if *sub_object == SubObjectIds::ROOT {
            *sub_object = SubObjectIds::NONE;
        }
    }
    pub fn find_ring_under_mouse(&self) -> Option<Rc<dyn ClientGameObject>> {
        let mut found = None;
        let mut nearest = 1e20;
        let mut next = ObjectDatabase::first(ObjectKind::Solar);
        while let Some(object) = next {
            next = object.client_game_object_base().next.borrow().clone();
            if SimpleObjectBase::cast(object.common_object().as_ref()).is_none_or(|simple| {
                simple.simple_object_base().r#type.get() != ObjectType::TradelaneRing
            }) {
                continue;
            }
            let position = object.get_center_of_mass();
            let radius = object.required_common_object().hierarchy_radius();
            let mut screen = Vector::default();
            let mut size = 0.0;
            let mut distance = 0.0;
            if self.get_screen_place(position, radius, &mut screen, &mut size, &mut distance) {
                size += size;
                if Self::is_mouse_in(screen, size) && distance < nearest {
                    found = Some(object);
                    nearest = distance;
                }
            }
        }
        if nearest < 11000.0 { found } else { None }
    }
    pub fn find_hostile_under_mouse(&self) -> Option<Rc<dyn ClientGameObject>> {
        let player = Space::get_player()?;

        let mut found = None;
        let mut nearest = f32::MAX;
        let (mouse_x, mouse_y) = Self::mouse_share();
        for entry_index in 0..self.scanner_list().count.get() {
            let Some(object) = self
                .listed_object(entry_index)
                .map(|object| object.require_client_game_object())
            else {
                continue;
            };
            let place = self.place(entry_index);
            if place.on_screen.get()
                && place.r#type.get() == ObjectType::Fighter
                && NeuroNet::get_standing(Some(&player), Some(&object)) == Standing::Hostile
            {
                let (x, y) = Self::screen_share(place.position.get().x, place.position.get().y);
                let offset_x = mouse_x - x;
                let offset_y = mouse_y - y;
                let radius = place.radius.get() / DisplayManager::screen_width() as f32;
                if offset_x * offset_x + offset_y * offset_y
                    < radius * radius + Self::HOSTILE_PICK_SLACK
                    && place.distance.get() < nearest
                {
                    found = Some(object);
                    nearest = place.distance.get();
                }
            }
        }
        found
    }
    pub fn gather_lead_marks(&self) {
        if Space::get_player().is_none() {
            return;
        }
        let camera = Self::camera();
        let mut next = ObjectDatabase::first(ObjectKind::DynamicAsteroid);
        while let Some(object) = next {
            next = object.client_game_object_base().next.borrow().clone();
            if object.is_vanished() {
                continue;
            }
            if !PhysicsSystem::get_collision_state(&object.required_common_object()) {
                continue;
            }
            let mut screen = Vector::new(0.0, 0.0, 0.0);
            if !camera.vector_to_screen(&mut screen, object.get_position()) {
                continue;
            }
            if !Self::clamp_to_screen(&mut screen) {
                continue;
            }
            let ship = Self::required_player_ship()
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.");
            Self::add_lead_mark(
                &mut self.lead_marks.borrow_mut(),
                &ship,
                Some(&object.space_object_rc()),
            );
        }
    }
    pub fn draw_lead_marks(&self) {
        let mut target = None;
        Self::required_player_ship().get_target(&mut target);
        let argb = Rgba::to_argb(InterfaceColors::red());
        let rgb = argb & 0x00FFFFFF;
        for mark in self.lead_marks.borrow().iter() {
            let Some(object) = mark.object.get() else {
                continue;
            };
            let mut r#type = ObjectType::None;
            object.query_object_type(&mut r#type);
            let mut size = 0.0;
            if same_client_object(Some(&object), target.as_ref()) {
                size = DisplayManager::layout_width() as f32 * Self::LEAD_MARK_UNIT * 6.0;
            } else if (r#type.is_ship() && r#type != ObjectType::Capital)
                || matches!(r#type, ObjectType::Guided | ObjectType::Mine)
            {
                size = DisplayManager::layout_width() as f32 * Self::LEAD_MARK_UNIT * 2.0;
            }
            if size != 0.0 {
                let screen = mark.screen_position.get();
                WireControls::add_screen_line(
                    Vector::new(screen.x - size, screen.y, 0.0),
                    Vector::new(screen.x + size, screen.y, 0.0),
                    argb,
                    rgb,
                    2.0,
                );
                WireControls::add_screen_line(
                    Vector::new(screen.x, screen.y - size, 0.0),
                    Vector::new(screen.x, screen.y + size, 0.0),
                    argb,
                    rgb,
                    2.0,
                );
            }
        }
    }
    pub fn update_aim(&self) {
        let Some(player) = Space::get_player() else {
            return;
        };
        self.aim_standing.set(Standing::Neutral);
        let mut target = None;
        player.get_target(&mut target);
        let target_id = target.map_or(ObjectId::none(), |target| target.get_id());

        let pick = self.pick.borrow().clone();
        let pick_distance = pick.distance.get();
        let mut stop_at = false;
        let picked = pick.object.borrow().clone();
        if let Some(simple) = SimpleObjectBase::cast(picked.as_ref()) {
            let r#type = simple.simple_object_base().r#type.get();
            if simple.get_velocity().magnitude_squared() < 25.0
                && (r#type.is_solar() || r#type.is_ship() || r#type == ObjectType::Loot)
            {
                stop_at = true;
                if let Some(object) = ObjectDatabase::find_kind(picked.as_ref(), ObjectKind::Any) {
                    self.aim_standing
                        .set(NeuroNet::get_standing(Some(&player), Some(&object)));
                }
            }
        }

        let camera = Self::camera() as Rc<dyn IRenderCamera>;
        let mut found = None;
        let mut nearest = f32::MAX;
        let mut range = if stop_at {
            pick_distance * pick_distance
        } else {
            f32::MAX
        };
        let mut standing = Standing::Neutral;
        let (mouse_x, mouse_y) = Self::mouse_share();
        for mark in self.lead_marks.borrow().iter() {
            let reach = if mark.required_object().get_id() == target_id {
                Self::LEAD_REACH_TARGET
            } else {
                Self::LEAD_REACH
            };
            let (x, y) =
                Self::screen_share(mark.screen_position.get().x, mark.screen_position.get().y);
            let offset_x = mouse_x - x;
            let offset_y = mouse_y - y;
            let mouse_distance = offset_x * offset_x + offset_y * offset_y;
            if mouse_distance < reach {
                let distance = (mark.lead - camera.position()).magnitude_squared();
                if distance < range {
                    range = distance;
                    nearest = mouse_distance;
                    found = Some(mark.clone());
                    standing = NeuroNet::get_standing(
                        Some(&player),
                        mark.object
                            .get()
                            .map(|object| object.require_client_game_object())
                            .as_ref(),
                    );
                }
            }
        }

        self.aim_at_mark.set(found.is_some());
        let mouse_ray = || {
            let mut ray = Vector::default();
            camera.screen_to_point(
                &mut ray,
                Mouse::position().x as f32,
                Mouse::position().y as f32,
            );
            ray.normalize();
            ray
        };
        if let Some(found) = found {
            self.aim_standing.set(standing);
            if (ClientConfig::get_option(ConfigOption::Player) <= 0
                || ClientConfig::get_option(ConfigOption::AutoAim) != 5)
                && nearest < Self::LEAD_REACH_EXACT
            {
                self.aim.set(found.lead);
                return;
            }
            let ray = mouse_ray();
            self.aim
                .set(ray * (found.lead - camera.position()).magnitude() + camera.position());
        } else {
            let ray = mouse_ray();
            let mut gun_range = 0.0;
            if !Self::required_player_ship()
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.")
                .get_farthest_active_gun_range(&mut gun_range)
            {
                gun_range = 1e10;
            }
            if stop_at && pick_distance < gun_range {
                self.aim.set(ray * pick_distance + camera.position());
            } else {
                self.aim.set(ray * gun_range + camera.position());
            }
        }
    }
    pub fn update_trailing_indicator(&self) {
        self.trail_time
            .set(self.trail_time.get() + FrameTiming::get_delta() as f32);
        if self.trail_time.get() < Self::TRAIL_HALF_PERIOD {
            return;
        }
        if self.trail_time.get() >= self.trail_period.get() {
            self.trail_time.set(0.0);
            self.trail_period.set(Self::TRAIL_HALF_PERIOD);
            self.trail_off.set(!self.trail_off.get());
        }
        let trailed = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        )
        .and_then(|ship| ship.get_behavior_interface())
        .is_some_and(|behavior| behavior.get_closest_trailing_ship() < Self::TRAIL_DISTANCE);
        self.trailing_indicator
            .get()
            .unwrap()
            .set_shown(trailed && !self.trail_off.get());
    }
    pub fn update_missile_alarm(&self) {
        self.alarm_time
            .set(self.alarm_time.get() + FrameTiming::get_delta() as f32);
        if self.alarm_time.get() < Self::ALARM_MIN_PERIOD {
            return;
        }
        let mut blink = false;
        if self.alarm_time.get() >= self.alarm_period.get() {
            self.alarm_time.set(0.0);
            self.alarm_off.set(!self.alarm_off.get());
            blink = true;
        }
        let mut nearest = 1.0e12;
        let mut incoming = false;
        if let Some(player) = Space::get_player() {
            for entry_index in 0..self.scanner_list().count.get() {
                let Some(object) = self
                    .listed_object(entry_index)
                    .filter(|_| self.place(entry_index).r#type.get() == ObjectType::Guided)
                else {
                    continue;
                };
                let mut target = None;
                if object.get_target(&mut target) != ObjectResult::Ok
                    || target.is_none_or(|target| target.get_id() != player.get_id())
                {
                    continue;
                }
                let distance = (player.get_position() - object.get_position()).magnitude_squared();
                if distance < nearest {
                    nearest = distance;
                    incoming = true;
                    if !self.alarm_said.get() {
                        self.alarm_said.set(true);
                        let archetype: Rc<dyn Any> =
                            object.required_common_object().get_archetype();
                        let munition = archetype
                            .downcast::<ArchetypeMunition>()
                            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
                        if munition.hardpoint_type.get() == HardpointType::Torpedo {
                            Messaging::say(Self::incoming_torpedo_line_id());
                        } else {
                            Messaging::say(Self::incoming_missile_line_id());
                        }
                    }
                }
            }
        }
        self.missile_alarm
            .get()
            .unwrap()
            .set_shown(incoming && !self.alarm_off.get());
        self.alarm_said.set(incoming);
        if !incoming {
            self.alarm_period.set(Self::ALARM_MIN_PERIOD);
            return;
        }
        if blink {
            InterfaceSound::play_or_restart(InterfaceSoundId::IncomingMissile);
        }
        self.alarm_period.set(nearest.sqrt() * 0.001);
        if self.alarm_period.get() < Self::ALARM_MIN_PERIOD {
            self.alarm_period.set(Self::ALARM_MIN_PERIOD);
        }
    }
    pub fn update_radiation(&self) {
        self.radiation_time
            .set(self.radiation_time.get() + FrameTiming::get_delta() as f32);
        if self.radiation_time.get() < Self::RADIATION_PERIOD {
            return;
        }
        self.radiation_time
            .set(self.radiation_time.get() - Self::RADIATION_PERIOD);
        self.radiation_off.set(!self.radiation_off.get());
        self.radiation_alarm
            .get()
            .unwrap()
            .set_shown(HudWarnings::in_radiation() && !self.radiation_off.get());
    }
    pub fn update_lag_indicator(&self) {
        if GameMode::is_single_player() {
            return;
        }
        self.lag_time
            .set(self.lag_time.get() + FrameTiming::get_delta() as f32);
        if self.lag_time.get() < Self::LAG_PERIOD {
            return;
        }
        self.lag_time.set(self.lag_time.get() - Self::LAG_PERIOD);
        let mut ping = 0;
        if ClientMain::has_server() {
            let server: Rc<dyn Any> = ClientMain::server();
            ping = server
                .downcast::<RemoteGameServer>()
                .map_or(0, |remote| remote.ping_delay());
        }
        let lag = ping > 600;
        let lag_indicator = self.lag_indicator.get().unwrap();
        if ping > 1200 {
            self.lag_off.set(!self.lag_off.get());
            lag_indicator.set_colors(InterfaceColors::red(), InterfaceColors::red());
        } else {
            self.lag_off.set(false);
            lag_indicator.set_colors(InterfaceColors::yellow(), InterfaceColors::yellow());
        }
        lag_indicator.set_shown(lag && !self.lag_off.get());
    }
}

impl LinkTree<dyn Window3D> for HudTargetableObjects {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudTargetableObjects {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_current(|cell| cell.take());
        self.clear_lead_marks();
        for label in self.player_labels.take().into_values().rev() {
            label.delete();
        }
        for label in [
            &self.rank_label,
            &self.player_name_label,
            &self.name_label,
            &self.objective_label,
            &self.waypoint_label,
        ] {
            label.delete();
        }
        let models = [
            &self.non_selected_waypoint_model,
            &self.selected_waypoint_model,
            &self.waypoint_reticle_model,
            &self.reticle_shields_model,
            &self.reticle_health_model,
            &self.reticle_arrows_model,
            &self.reticle_quotes_model,
            &self.reticle_model,
            &self.loot_arrow_model,
            &self.non_selected_player_arrow_model,
            &self.non_selected_arrow_quotes_model,
            &self.non_selected_arrow_hat_model,
            &self.non_selected_arrow_model,
            &self.target_arrow_quotes_model,
            &self.target_shields_model,
            &self.target_health_model,
            &self.target_arrow_player_model,
            &self.target_arrow_hat_model,
            &self.target_arrow_model,
        ];
        for model in models {
            model.delete();
        }
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
        self.item_state.delete();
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.move_to(self.base.base.transform.get().translation);
        if !self.setup_own(parent) {
            return false;
        }
        self.add(UserCommand::Button0);
        true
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
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for HudTargetableObjects {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for HudTargetableObjects {}

impl IHudItem for HudTargetableObjects {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.item_state.target.copy_from(object);
        let mut scanner = None;
        if self.item_state.target.get().is_some() {
            let ship = self
                .item_state
                .required_target()
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.");
            scanner = ScannerEquip::cast(
                ship.equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Scanner)
                    .as_ref(),
            );
        }
        *self.scanner.borrow_mut() = scanner;
    }
    fn render(&self, _delta: f32) {
        let player = Space::get_player();
        let shown = ClientConfig::is_option_on(ConfigOption::Interface)
            && ClientConfig::is_option_on(ConfigOption::Hud)
            && Mouse::is_enabled();
        let Some(player) = player.filter(|_| shown) else {
            self.hide_indicators();
            return;
        };

        Self::set_hover_place(None);
        let pick = PickResult::pick_screen(
            EngineCameraBase::current().as_ref(),
            Mouse::position().x as f32,
            Mouse::position().y as f32,
            player.common_object().as_ref(),
            true,
        );
        *self.pick.borrow_mut() = pick;
        self.clear_lead_marks();
        self.make_places();
        self.draw_listed();
        self.draw_places();
        self.gather_lead_marks();
        if Ship::cast_game_object_2(player.common_object().as_ref())
            .is_some_and(|ship| !ship.is_using_tradelane() && !ship.is_cruise_active())
        {
            self.draw_lead_marks();
        }
        self.update_aim();
        self.update_missile_alarm();
        self.update_trailing_indicator();
        self.update_radiation();
        self.update_lag_indicator();

        let mut range = HudContactList::DEFAULT_SCANNER_RANGE;
        if let Some(scanner) = self.scanner.borrow().as_ref() {
            range = scanner.get_radar_range();
        }
        let mut limited = false;
        let mut reach = 1.0e30;
        if range < HudContactList::DEFAULT_SCANNER_RANGE {
            reach = range;
            limited = true;
        }

        let over = WindowManager::mouse_over();
        let picked_object = self.picked_object.borrow().clone();
        let player_ship = ClientShip::cast(&player).map(|ship| ship.client_game_object_rc());
        let mut standing = Standing::Neutral;
        let mut cross = true;
        if over.is_none() {
            if self.hover_index.get() < 0 {
                if let Some(picked_object) = &picked_object {
                    let game_object = picked_object.game_object_rc();
                    if let Some(object) =
                        ObjectDatabase::find_kind(Some(&game_object), ObjectKind::Any)
                    {
                        standing = NeuroNet::get_standing(player_ship.as_ref(), Some(&object));
                        cross = false;
                    }
                    if limited && Self::surface_distance(picked_object, &player) > reach {
                        cross = true;
                    }
                    if Self::is_cloaked(Some(&game_object)) {
                        cross = true;
                    }
                }
            } else if let Some(object) = self.listed_object(self.hover_index.get()) {
                let mut object = object.require_client_game_object();
                if let Some(parent) = Self::parent_solar(object.common_object().as_ref()) {
                    object = parent;
                }
                standing = NeuroNet::get_standing(player_ship.as_ref(), Some(&object));
                if !Self::is_cloaked(object.common_object().as_ref()) {
                    cross = false;
                }
            }
        }
        if cross && over.is_some() {
            Mouse::set_cursor(Some("Arrow"), false);
        } else {
            if cross {
                if !self.aim_at_mark.get() {
                    Mouse::set_cursor(Some("Cross"), false);
                }
            } else if standing == Standing::Hostile {
                Mouse::set_cursor(Some("hostile"), false);
            } else if standing == Standing::Neutral {
                Mouse::set_cursor(Some("neutral"), false);
            } else if standing == Standing::Friendly {
                Mouse::set_cursor(Some("friendly"), false);
            }
            if self.aim_at_mark.get() {
                let aim_standing = self.aim_standing.get();
                if aim_standing == Standing::Hostile {
                    Mouse::set_cursor(Some("fire"), false);
                } else if aim_standing == Standing::Neutral {
                    Mouse::set_cursor(Some("fire_neutral"), false);
                } else if aim_standing == Standing::Friendly {
                    Mouse::set_cursor(Some("fire_friendly"), false);
                }
            }
        }

        if ToolTip::is_requested()
            || over.is_some()
            || NeuroNet::is_unavailable()
            || !Hud::is_shown()
            || Hud::is_mouse_steering()
        {
            return;
        }

        let (unvisited_id, simple) = if self.hover_index.get() < 0 {
            let Some(picked_object) = picked_object else {
                return;
            };
            if limited && Self::surface_distance(&picked_object, &player) > reach {
                return;
            }
            (!picked_object.get_id().value as i32, picked_object)
        } else {
            let hovered = self
                .listed_object(self.hover_index.get())
                .map(|object| object.require_client_game_object());
            let hovered =
                SimpleObjectBase::cast(hovered.and_then(|object| object.common_object()).as_ref());
            let Some(hovered) = hovered.and_then(|hovered| Self::parent_of(Some(&hovered))) else {
                return;
            };
            (hovered.get_id().value as i32, hovered)
        };
        if Self::is_cloaked(Some(&simple.game_object_rc())) {
            return;
        }
        let tip = ToolTipInfo::new();
        Self::request_object_tip(&tip, &simple, unvisited_id);
        tip.dispose();
    }
}

impl EventIHandler for HudTargetableObjects {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable()
            || WindowManager::mouse_over().is_some()
            || event != UserCommand::Button0
        {
            return false;
        }
        if Hud::is_mouse_steering() && !Hud::is_hidden() {
            return false;
        }
        let state = KeyMap::state();
        if state.key_map_state_base().down.get() {
            self.click_taken.set(self.choose_click_target(true));
            return false;
        }
        if state.key_map_state_base().double_click.get() {
            return false;
        }
        if self.click_target_id.get() == ObjectId::none() && !self.click_taken.get() {
            self.choose_click_target(false);
        }
        self.click_taken.set(false);
        if self.click_target_id.get() == ObjectId::none() {
            return false;
        }
        Hud::target_object(
            self.click_target_id.get(),
            self.click_target_sub_object.get(),
        );
        true
    }
}

#[derive(Default)]
pub struct HudTargetableObjectsBars {
    pub this: Weak<Self>,
    pub has_hull_bar: bool,
    pub has_shield_bar: bool,
    pub health: f32,
    pub shield_ratio: f32,
}

impl HudTargetableObjectsBars {
    pub fn new(object: &Rc<dyn SpaceObject>) -> Rc<Self> {
        let mut has_hull_bar = false;
        let mut has_shield_bar = false;
        let mut health = 0.0;
        let mut shield_ratio = 0.0;
        let common_object = object.get_common_object();
        if let Some(simple) = SimpleObjectBase::cast(common_object.as_ref()) {
            let solar = Solar::cast_game_object_2(common_object.as_ref());
            has_hull_bar = solar.is_none_or(|solar| {
                solar.game_object_base().archetype.borrow().is_none()
                    || solar.solar_archetype().destructible.get()
            }) && !matches!(
                simple.simple_object_base().r#type.get(),
                ObjectType::Moon | ObjectType::Planet
            );
            health = simple.get_relative_health();
            if let Some(equipped) = EquippedObjectBase::cast_game_object(common_object.as_ref()) {
                let (capacity, strength, active) = HudObjectInfo::get_shield_points(&equipped);
                has_shield_bar = active;
                if capacity > 0.0 {
                    shield_ratio = strength / capacity;
                }
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            has_hull_bar,
            has_shield_bar,
            health,
            shield_ratio,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw(&self, hull_bar: &[f32], shield_bar: &[f32], flat: bool) {
        let vertex = |x: f32, y: f32| {
            if flat {
                OpenGl::vertex3f(x, 0.0, y);
            } else {
                OpenGl::vertex3f(x, y, 0.0);
            }
        };
        let quad = |rect: &[f32], share: f32| {
            vertex(rect[0], rect[1]);
            vertex(rect[0] + share * rect[2], rect[1]);
            vertex(rect[0] + share * rect[2], rect[3]);
            vertex(rect[0], rect[3]);
        };
        let dimmed = |component: u8| (component as i32 * 3 / 4) as u8;
        let red = InterfaceColors::red();
        let blue = InterfaceColors::blue();

        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::color4ub(0, 0, 0, 0xFF);
        if self.has_hull_bar {
            quad(hull_bar, 1.0);
        }
        if self.has_shield_bar {
            quad(shield_bar, 1.0);
        }
        if self.has_hull_bar && self.health > 0.0 {
            OpenGl::color4ub(red.r, red.g, red.b, 0xFF);
            quad(hull_bar, self.health);
        }
        if self.has_shield_bar && self.shield_ratio > 0.0 {
            OpenGl::color4ub(blue.r, blue.g, blue.b, 0xFF);
            quad(shield_bar, self.shield_ratio);
        }
        OpenGl::end();
        if self.has_hull_bar {
            OpenGl::begin(PrimitiveMode::LineLoop);
            OpenGl::color4ub(dimmed(red.r), dimmed(red.g), dimmed(red.b), 0xFF);
            quad(hull_bar, 1.0);
            OpenGl::end();
        }
        if self.has_shield_bar {
            OpenGl::begin(PrimitiveMode::LineLoop);
            OpenGl::color4ub(dimmed(blue.r), dimmed(blue.g), dimmed(blue.b), 0xFF);
            quad(shield_bar, 1.0);
            OpenGl::end();
        }
    }
}
