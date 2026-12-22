use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::bases::MissionBriefing;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientSolar;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::Font;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::IFont;
use crate::common::LibraryTexture;
use crate::common::Mouse;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use crate::common::TextBox;
use crate::common::WString;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::Space;
use crate::flight::SpaceMath;
use crate::interface::ButtonMoverState;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IButtonMover;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::Object3D;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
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
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::WireButtonSpec;
use crate::interface::WireControls;
use crate::interface::WireStaticControl;
use crate::interface::window_control_delete;
use crate::interface::window_control_hit_test;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use crate::screens::InfocardMap;
use crate::screens::JumpRoute;
use crate::screens::NavMapMode;
use crate::screens::NavMapObjectKind;
use crate::screens::NavMapReputationFilter;
use crate::screens::NavMapView;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetCommodityByBase;
use crate::screens::NeuroNetDealer;
use crate::screens::NeuroNetHelp;
use crate::screens::NeuroNetPlayerInfo;
use crate::screens::NeuroNetStoryStar;
use crate::screens::Player;
use crate::screens::PulseColor;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use crate::screens::append_style;
use crate::screens::read_rich_text;
use crate::screens::same_object;
use crate::screens::styled_list;
use crate::screens::to_upper_invariant;
use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::GameRandom;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::GameMode;
use liberty_game::common::GeometrySphere;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_game::common::TextStyle;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::UniverseStarSystemConnection;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::UniverseZone;
use liberty_game::common::VisitState;
use liberty_game::common::ZoneProperties;
use liberty_game::common::ZoneShape;
use liberty_game::content::MissionKind;
use liberty_game::server::GroupPosition;
use liberty_game::server::ObjectiveKind;
use liberty_graphics::BlendFactor;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PipelineVertexBuffer;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::ScopedState;
use liberty_graphics::VertexBufferDescription;
use liberty_graphics::VertexItem;
use liberty_platform::FloatConversion;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use liberty_rendering::meshes::LodMode;
use liberty_rendering::meshes::RenderOptions;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct NavMapObjectSpec<'a> {
    pub kind: NavMapObjectKind,
    pub r#type: ObjectType,
    pub position: Vector,
    pub radius: f32,
    pub model: &'a str,
    pub ids: StringId,
    pub infocard_ids: StringId,
    pub angle: f32,
    pub object_id: ObjectId,
    pub visit: VisitState,
}

thread_local! {
    static NEURO_NET_NAV_MAP_BEST_PATH_FAILED: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_OBJECTIVES_CHANGED: Cell<bool> = Cell::new(Default::default());

    static NEURO_NET_NAV_MAP_MAP_MODE: Cell<NavMapMode> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_REPUTATION_FILTER: Cell<NavMapReputationFilter> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_LABELS_SHOWN: Cell<bool> = const { Cell::new(true) };
    static NEURO_NET_NAV_MAP_FIELD_BUFFER: RefCell<PipelineVertexBuffer> = RefCell::new(NeuroNetNavMap::initial_field_buffer());
    static NEURO_NET_NAV_MAP_ZONE_SHAPE_BUFFER: RefCell<PipelineVertexBuffer> = RefCell::new(NeuroNetNavMap::initial_zone_shape_buffer());
    static NEURO_NET_NAV_MAP_LANE_BUFFER: RefCell<PipelineVertexBuffer> = RefCell::new(NeuroNetNavMap::initial_lane_buffer());
    static NEURO_NET_NAV_MAP_PENDING_SYSTEM: Cell<SystemId> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_HAS_PENDING_POSITION: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_PENDING_POSITION: Cell<Vector> = Cell::new(Default::default());
    static NEURO_NET_NAV_MAP_GROUP_POSITIONS: RefCell<Vec<GroupPosition>> = RefCell::new(Default::default());
}

fn draw_visible<T: Window3D + ?Sized>(window: &Rc<T>) {
    if window.window3_d_base().visible.get() {
        window.draw();
    }
}

pub struct NeuroNetNavMap {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub system_view_map: Rc<Object3D>,
    pub zoomed_view_map: Rc<Object3D>,
    pub universe_map: Rc<Object3D>,
    pub label_place: Cell<Vector>,
    pub zoom: Cell<f32>,
    pub objects: RefCell<Vec<Rc<NeuroNetNavMapNavMapObject>>>,
    pub opened: Cell<bool>,
    pub map_corner: Vector,
    pub map_size: Vector,
    pub map_pixel_corner: Cell<Vector>,
    pub map_pixel_size: Cell<Vector>,
    pub map_first_corner: Cell<Vector>,
    pub map_third_corner: Cell<Vector>,
    pub pan: Cell<Vector>,
    pub moving: Cell<bool>,
    pub move_progress: Cell<f32>,
    pub move_time: Cell<f32>,
    pub move_duration: Cell<f32>,
    pub move_delta: Cell<Vector>,
    pub move_start_pan: Cell<Vector>,
    pub move_start_reach: Cell<f32>,
    pub next_view: Cell<NavMapView>,
    pub shown_types: ObjectTypeSet,
    pub player_marker: RefCell<Option<Rc<NeuroNetNavMapNavMapObject>>>,
    pub waypoint_marks: RefCell<Vec<Option<Rc<NeuroNetNavMapNavMapObject>>>>,
    pub objective_marks: RefCell<Vec<Option<Rc<NeuroNetNavMapNavMapObject>>>>,
    pub view: Cell<NavMapView>,
    pub dragging: Cell<bool>,
    pub dragged: Cell<bool>,
    pub drag_x: Cell<i32>,
    pub drag_y: Cell<i32>,
    pub shown_system: RefCell<Option<Rc<dyn UniverseStarSystem>>>,
    pub marker_radius: f32,
    pub route_mark_half_radius: f32,
    pub jumps: RefCell<Vec<Rc<NeuroNetNavMapNavMapJump>>>,
    pub map_model_position: Vector,
    pub zoomed_view_map_position: Vector,
    pub resources_loaded: Cell<bool>,
    pub cached_position_base: Cell<Option<BaseId>>,
    pub cached_base_position: Cell<Vector>,
    pub lanes: RefCell<Vec<Rc<NeuroNetNavMapNavMapLane>>>,
    pub rings: RefCell<Vec<Rc<NeuroNetNavMapNavMapRing>>>,
    pub labels: RefCell<Vec<Rc<NeuroNetNavMapNavMapLabel>>>,
    pub requested_system: RefCell<Option<Rc<dyn UniverseStarSystem>>>,
    pub layout_pending: Cell<bool>,
    pub drawn: Cell<bool>,
    pub shapes: Rc<dyn ShapeMap>,
    pub group_marker: Rc<Object3D>,
    pub fading: Cell<bool>,
    pub popup_system_point: Cell<Vector>,
    pub popup_window_point: Cell<Vector>,
    pub zoom_target_across: Cell<f32>,
    pub zoom_target_down: Cell<f32>,
    pub popup_open: Cell<bool>,
    pub digit_models: Vec<Rc<Object3D>>,
    pub hovered_row: Cell<i32>,
    pub first_row_entry: Cell<i32>,
    pub objective_zones: RefCell<Vec<u32>>,
    pub field_shapes: RefCell<Vec<Option<Rc<Shape>>>>,
    pub field_zones: RefCell<Vec<Rc<dyn UniverseZone>>>,
    pub cached_objective_hash: Cell<i32>,
    pub cached_objective_position: Cell<Vector>,
    pub cached_objective_system: Cell<SystemId>,
    pub blink_time: Cell<f32>,
    pub blink: Cell<bool>,
    pub panels_shown: Cell<bool>,
    pub unlit_pick_time: Cell<f32>,
    pub unlit_system_index: Cell<i32>,
    pub show_objectives: Cell<bool>,
    pub waypath_shape: RefCell<Option<Rc<Shape>>>,
    pub lane_frame_shapes: RefCell<Vec<Option<Rc<Shape>>>>,
    pub legend_model: Rc<Object3D>,
    pub marker_held: Cell<bool>,
    pub no_best_path_time: Cell<f32>,
    pub group_request_time: Cell<f32>,
    pub lane_frame: Cell<i32>,
    pub lane_time: Cell<f32>,
    pub listed_waypoint_count: Cell<i32>,
    pub map_camera: Rc<dyn EngineCamera>,
    pub lane_vertices: RefCell<Vec<NeuroNetNavMapNavMapVertex>>,
    pub lane_indices: RefCell<Vec<u16>>,
    pub lane_pan: Cell<Vector>,
    pub lane_zoom: Cell<f32>,
    pub lane_system: Cell<SystemId>,
    pub lane_count: Cell<i32>,
    pub field_vertices: RefCell<Vec<NeuroNetNavMapNavMapVertex>>,
    pub field_indices: RefCell<Vec<u16>>,
    pub field_batches: RefCell<Vec<NeuroNetNavMapFieldBatch>>,
    pub field_recount_time: Cell<f32>,
    pub shown_field_count: Cell<i32>,
    pub field_pan: Cell<Vector>,
    pub field_zoom: Cell<f32>,
    pub field_system: Cell<SystemId>,
    pub zone_shape_vertices: RefCell<Vec<NeuroNetNavMapNavMapColorVertex>>,
    pub zone_shape_indices: RefCell<Vec<u16>>,
    pub zone_shape_pan: Cell<Vector>,
    pub zone_shape_zoom: Cell<f32>,
    pub zone_shape_system: Cell<SystemId>,
    pub zone_shape_filter: Cell<NavMapReputationFilter>,
    pub zone_shape_mode: Cell<NavMapMode>,
    pub zone_shape_recount_time: Cell<f32>,
    pub shown_zone_shape_count: Cell<i32>,
    pub is_briefing_map: Cell<bool>,
    pub hidden_systems: Vec<SystemId>,
    pub previous_mode: Cell<NavMapMode>,
    pub nav_map_scale: Cell<f32>,
    pub list_sorted_by_name: Cell<bool>,
    pub entries: RefCell<Vec<Rc<NeuroNetNavMapNavMapEntry>>>,
    pub entry_names: RefCell<Vec<Rc<WString>>>,
    pub entry_system_names: RefCell<Vec<Rc<WString>>>,
    pub list_built: Cell<bool>,
    pub first_list_entry: Cell<i32>,
    pub controls: RefCell<Option<Rc<NeuroNetNavMapControlSet>>>,
    pub button_mover_state: Rc<ButtonMoverState>,
    pub label_font: RefCell<Option<Rc<dyn IFont>>>,
}

impl NeuroNetNavMap {
    pub fn best_path_failed() -> bool {
        NEURO_NET_NAV_MAP_BEST_PATH_FAILED.with(Cell::get)
    }
    pub fn set_best_path_failed(value: bool) {
        NEURO_NET_NAV_MAP_BEST_PATH_FAILED.with(|cell| cell.set(value));
    }
    pub fn objectives_changed() -> bool {
        NEURO_NET_NAV_MAP_OBJECTIVES_CHANGED.with(Cell::get)
    }
    pub fn set_objectives_changed(value: bool) {
        NEURO_NET_NAV_MAP_OBJECTIVES_CHANGED.with(|cell| cell.set(value));
    }
    const ROW_FRAME_Y: [f32; 3] = [0.181, 0.046, -0.089];
    const LEGEND_LABEL_NAMES: [&str; 5] = [
        "NavMapHostileLabel",
        "NavMapFriendlyLabel",
        "NavMapNeutralLabel",
        "NavMapPlayerShipLabel",
        "NavMapMissionWaypointsLabel",
    ];
    const LEGEND_LABEL_Y: [f32; 5] = [0.194, 0.09, 0.14, -0.047, -0.198];
    const LEGEND_LABEL_IDS: [StringId; 5] = [
        StringId(0x553),
        StringId(0x555),
        StringId(0x556),
        StringId(0x557),
        StringId(0x3AF),
    ];
    const LANE_QUAD_CORNERS: [u16; 12] = [0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5];
    const FIELD_TEXTURES: [NeuroNetNavMapFieldTexture; 9] = [
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Rock,
            texture: 0,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Debris,
            texture: 1,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Ice,
            texture: 5,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Lava,
            texture: 6,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Nomad,
            texture: 7,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Crystal,
            texture: 8,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Mines,
            texture: 3,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Badlands,
            texture: 4,
        },
        NeuroNetNavMapFieldTexture {
            property: ZoneProperties::Nebula,
            texture: Self::NEBULA_FIELD_TEXTURE,
        },
    ];
    const ZONE_SHAPE_QUAD_CORNERS: [u16; 6] = [0, 1, 2, 0, 2, 3];
    const HIDDEN_SYSTEMS: [&str; 4] = ["St02", "St03", "St03b", "St02c"];
    pub const UNLISTED_NAMES: [StringId; 11] = [
        StringId::None,
        StringId(0x3FC27),
        StringId(0x3FC2E),
        StringId(0x3FC28),
        StringId(0xEB41),
        StringId(0xEB3F),
        StringId(0x300EA),
        StringId(0x30052),
        StringId(0x3009C),
        StringId(0x3009D),
        StringId(0x300BF),
    ];
    pub const MAP_RENDER_OPTIONS: RenderOptions = RenderOptions {
        lod: LodMode::MostDetailed,
        skip_culling: true,
        skip_children: false,
        local_scale: false,
        no_vertex_buffer: false,
    };
    pub const OBJECT_RENDER_OPTIONS: RenderOptions = RenderOptions {
        lod: LodMode::Relative,
        ..Self::MAP_RENDER_OPTIONS
    };
    pub const PANE_OFFSET: Vector = Vector::new(0.005, 0.048, 0.0);
    pub const MAP_DEPTH: f32 = -0.71;
    pub const LABEL_FONT: &str = "NavMap1600";
    pub const OVERLAY_DEPTH: f32 = -0.54999995;
    pub const MAP_REACH: f32 = 112000.0;
    pub const ZOOMED_SCALE: f32 = 8.6;
    pub const FADE_TIME: f32 = 0.4;
    pub const PAN_TIME: f32 = 1.5;
    pub const RECOUNT_TIME: f32 = 1.0;
    pub const PANEL_LEFT: f32 = -0.434;
    pub const PANEL_RIGHT: f32 = 0.421;
    pub const ROW_TEXT_Y: [f32; 3] = [0.046 + 0.135 + 0.07, 0.046 + 0.07, -0.089 + 0.07];
    pub const DIGIT_OFFSET: f32 = 0.008;
    pub const SMALLEST_DRAWN_RADIUS: f32 = 550.0;
    pub const LABEL_HEIGHT_SCALE: f32 = 33.333336;
    pub const LABEL_SCALE_X: f32 = 0.2;
    pub const LABEL_SCALE_Y: f32 = 0.18;
    pub const IDS_HIDDEN_SYSTEM: StringId = StringId(1578);
    pub const IDS_UNIVERSE: StringId = StringId(1285);
    pub const IDS_GRID_SQUARE: StringId = StringId(1357);
    pub const IDS_WAYPOINT_NUMBER: StringId = StringId(1355);
    pub const IDS_WAYPOINT_SYSTEM: StringId = StringId(1356);
    pub const IDS_OBJECTIVE_STEP: StringId = StringId(1247);
    pub const IDS_OBJECTIVE: StringId = StringId(13084);
    pub const IDS_ABORT_SINGLE: StringId = StringId(1243);
    pub const IDS_ABORT_MULTI: StringId = StringId(1673);
    pub const IDS_PLAYER_POSITION: StringId = StringId(8602);
    pub const IDS_WAYPOINT_MARK: StringId = StringId(8603);
    pub const MODE_TITLES: [StringId; 8] = [
        StringId(0x53A),
        StringId(0x53B),
        StringId(0x53C),
        StringId(0x53D),
        StringId(0x550),
        StringId(0x551),
        FormattedStringIds::IDS_SPACE,
        StringId(0x3C8),
    ];
    pub const FIELD_SHAPE_NAMES: [&str; 9] = [
        "asteroidtest",
        "nav_terrain_debris",
        "dustcloud",
        "nav_terrain_mines",
        "nav_terrain_badlands",
        "nav_terrain_ice",
        "nav_terrain_lava",
        "nav_terrain_nomadast",
        "nav_terrain_ice",
    ];
    pub const SPACE_OBJECTS_FOLDER: &str = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\";
    pub const SPACE_OBJECTS_MATERIAL: &str =
        "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\spaceobjects.mat";
    pub const MAX_LANE_VERTICES: i32 = 1024;
    pub const MAX_LANE_INDICES: i32 = 3072;
    pub const MAX_FIELD_VERTICES: i32 = 1536;
    pub const MAX_FIELD_INDICES: i32 = 4608;
    pub const MAX_FIELD_BATCHES: i32 = 16;
    pub const MAX_ZONE_SHAPE_VERTICES: i32 = 6000;
    pub const MAX_ZONE_SHAPE_INDICES: i32 = 18000;

    pub fn map_mode() -> NavMapMode {
        NEURO_NET_NAV_MAP_MAP_MODE.with(Cell::get)
    }
    pub fn set_map_mode(value: NavMapMode) {
        NEURO_NET_NAV_MAP_MAP_MODE.with(|cell| cell.set(value));
    }
    pub fn reputation_filter() -> NavMapReputationFilter {
        NEURO_NET_NAV_MAP_REPUTATION_FILTER.with(Cell::get)
    }
    pub fn set_reputation_filter(value: NavMapReputationFilter) {
        NEURO_NET_NAV_MAP_REPUTATION_FILTER.with(|cell| cell.set(value));
    }
    pub fn labels_shown() -> bool {
        NEURO_NET_NAV_MAP_LABELS_SHOWN.with(Cell::get)
    }
    pub fn set_labels_shown(value: bool) {
        NEURO_NET_NAV_MAP_LABELS_SHOWN.with(|cell| cell.set(value));
    }
    fn initial_field_buffer() -> PipelineVertexBuffer {
        PipelineVertexBuffer::none()
    }
    pub fn with_field_buffer<R>(f: impl FnOnce(&RefCell<PipelineVertexBuffer>) -> R) -> R {
        NEURO_NET_NAV_MAP_FIELD_BUFFER.with(f)
    }
    fn initial_zone_shape_buffer() -> PipelineVertexBuffer {
        PipelineVertexBuffer::none()
    }
    pub fn with_zone_shape_buffer<R>(f: impl FnOnce(&RefCell<PipelineVertexBuffer>) -> R) -> R {
        NEURO_NET_NAV_MAP_ZONE_SHAPE_BUFFER.with(f)
    }
    fn initial_lane_buffer() -> PipelineVertexBuffer {
        PipelineVertexBuffer::none()
    }
    pub fn with_lane_buffer<R>(f: impl FnOnce(&RefCell<PipelineVertexBuffer>) -> R) -> R {
        NEURO_NET_NAV_MAP_LANE_BUFFER.with(f)
    }
    pub fn static_pending_system() -> SystemId {
        NEURO_NET_NAV_MAP_PENDING_SYSTEM.with(Cell::get)
    }
    pub fn set_static_pending_system(value: SystemId) {
        NEURO_NET_NAV_MAP_PENDING_SYSTEM.with(|cell| cell.set(value));
    }
    pub fn has_pending_position() -> bool {
        NEURO_NET_NAV_MAP_HAS_PENDING_POSITION.with(Cell::get)
    }
    pub fn set_has_pending_position(value: bool) {
        NEURO_NET_NAV_MAP_HAS_PENDING_POSITION.with(|cell| cell.set(value));
    }
    pub fn pending_position() -> Vector {
        NEURO_NET_NAV_MAP_PENDING_POSITION.with(Cell::get)
    }
    pub fn set_pending_position(value: Vector) {
        NEURO_NET_NAV_MAP_PENDING_POSITION.with(|cell| cell.set(value));
    }
    pub fn with_static_group_positions<R>(f: impl FnOnce(&RefCell<Vec<GroupPosition>>) -> R) -> R {
        NEURO_NET_NAV_MAP_GROUP_POSITIONS.with(f)
    }

    pub const IDS_UNIVERSE_MAP_TIP: StringId = StringId(8604);
    pub const IDS_TOGGLE_LABELS_TIP: StringId = StringId(1046);
    pub const IDS_MISSION_BRIEFING: StringId = StringId(1575);
    pub const IDS_CONTINUE_MISSION_TIP: StringId = StringId(806);
    pub const IDS_PLAYER_LOCATION_TIP: StringId = StringId(1246);
    pub const IDS_NO_BEST_PATH: StringId = StringId(1395);
    pub const IDS_LEGEND_TIP: StringId = StringId(1358);
    pub const IDS_BASE_LIST_TIP: StringId = StringId(967);
    pub const IDS_PHYSICAL_MAP_TIP: StringId = StringId(1235);
    pub const IDS_POLITICAL_MAP_TIP: StringId = StringId(1236);
    pub const IDS_PATROL_PATH_MAP_TIP: StringId = StringId(1313);
    pub const IDS_MINEABLE_ZONES_MAP_TIP: StringId = StringId(1359);
    pub const IDS_MISSION_ZONES_TIP: StringId = StringId(1314);
    pub const IDS_NEUTRAL_TIP: StringId = StringId(1369);
    pub const IDS_HOSTILE_TIP: StringId = StringId(1370);
    pub const IDS_FRIENDLY_TIP: StringId = StringId(1371);
    pub const IDS_ZOOM_IN_TIP: StringId = StringId(1237);
    pub const IDS_ZOOM_OUT_TIP: StringId = StringId(1238);
    pub const IDS_SET_WAYPOINT_TIP: StringId = StringId(1239);
    pub const IDS_CLEAR_WAYPOINT_TIP: StringId = StringId(1240);
    pub const IDS_INFORMATION_TIP: StringId = StringId(1241);
    pub const IDS_SET_BEST_PATH_TIP: StringId = StringId(1390);
    pub const IDS_SYSTEM_MAP_TIP: StringId = StringId(1393);
    pub const IDS_TARGET_OBJECT_TIP: StringId = StringId(1394);
    pub const IDS_CLEAR_ALL_WAYPOINTS_TIP: StringId = StringId(807);
    pub const IDS_CLEAR_ALL_WAYPOINTS: StringId = StringId(8605);
    pub const IDS_ABORT_MISSION_TIP: StringId = StringId(808);
    pub const IDS_ABORT_MISSION: StringId = StringId(1242);
    pub const IDS_CONFIRM_ABORT_TIP: StringId = StringId(809);
    pub const IDS_CANCEL_ABORT_TIP: StringId = StringId(810);
    pub const INFO_ROW_COUNT: i32 = 3;
    pub const LIST_ROW_COUNT: i32 = 15;
    pub const GRID_SIZE: i32 = 8;
    pub const DIGIT_COUNT: i32 = 10;
    pub const REPUTATION_FILTER_COUNT: i32 = 3;
    pub const LEGEND_LABEL_COUNT: i32 = 5;
    pub const FIELD_SHAPE_COUNT: i32 = 9;
    pub const LANE_FRAME_COUNT: i32 = 16;
    pub const NEBULA_FIELD_TEXTURE: i32 = 2;
    pub const MAX_OBJECTIVE_MARKS: i32 = 99;
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            system_view_map: Object3D::new(),
            zoomed_view_map: Object3D::new(),
            universe_map: Object3D::new(),
            label_place: Cell::new(Vector::default()),
            zoom: Cell::new(1.0),
            objects: RefCell::new(Vec::new()),
            opened: Cell::new(false),
            map_corner: Vector::new(-0.234, -0.234, 0.0),
            map_size: Vector::new(0.468, 0.468, 0.0),
            map_pixel_corner: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            map_pixel_size: Cell::new(Vector::new(1.0, 1.0, 0.0)),
            map_first_corner: Cell::new(Vector::default()),
            map_third_corner: Cell::new(Vector::default()),
            pan: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            moving: Cell::new(false),
            move_progress: Cell::new(0.0),
            move_time: Cell::new(0.0),
            move_duration: Cell::new(0.0),
            move_delta: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            move_start_pan: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            move_start_reach: Cell::new(1.0),
            next_view: Cell::new(NavMapView::Universe),
            shown_types: ObjectTypeSet::solars()
                .except(ObjectTypeSet::create(&[ObjectType::NonTargetable]))
                .union(ObjectTypeSet::create(&[
                    ObjectType::Capital,
                    ObjectType::Asteroid,
                ])),
            player_marker: RefCell::new(None),
            waypoint_marks: RefCell::new(vec![None; Player::MAX_WAYPOINTS as usize]),
            objective_marks: RefCell::new(vec![None; Self::MAX_OBJECTIVE_MARKS as usize]),
            view: Cell::new(NavMapView::System),
            dragging: Cell::new(false),
            dragged: Cell::new(false),
            drag_x: Cell::new(0),
            drag_y: Cell::new(0),
            shown_system: RefCell::new(None),
            marker_radius: 5000.0,
            route_mark_half_radius: 4500.0,
            jumps: RefCell::new(Vec::new()),
            map_model_position: Vector::new(0.0, 0.0, Self::MAP_DEPTH),
            zoomed_view_map_position: Vector::new(0.0, 0.0, Self::OVERLAY_DEPTH),
            resources_loaded: Cell::new(false),
            cached_position_base: Cell::new(None),
            cached_base_position: Cell::new(Vector::default()),
            lanes: RefCell::new(Vec::new()),
            rings: RefCell::new(Vec::new()),
            labels: RefCell::new(Vec::new()),
            requested_system: RefCell::new(None),
            layout_pending: Cell::new(false),
            drawn: Cell::new(false),
            shapes: ShapeMapBase::new_rc(),
            group_marker: Object3D::new(),
            fading: Cell::new(false),
            popup_system_point: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            popup_window_point: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            zoom_target_across: Cell::new(0.5),
            zoom_target_down: Cell::new(0.5),
            popup_open: Cell::new(false),
            digit_models: (0..Self::DIGIT_COUNT).map(|_| Object3D::new()).collect(),
            hovered_row: Cell::new(-1),
            first_row_entry: Cell::new(0),
            objective_zones: RefCell::new(Vec::new()),
            field_shapes: RefCell::new(vec![None; Self::FIELD_SHAPE_COUNT as usize]),
            field_zones: RefCell::new(Vec::new()),
            cached_objective_hash: Cell::new(0),
            cached_objective_position: Cell::new(Vector::default()),
            cached_objective_system: Cell::new(SystemId::none()),
            blink_time: Cell::new(0.0),
            blink: Cell::new(false),
            panels_shown: Cell::new(false),
            unlit_pick_time: Cell::new(0.0),
            unlit_system_index: Cell::new(-1),
            show_objectives: Cell::new(true),
            waypath_shape: RefCell::new(None),
            lane_frame_shapes: RefCell::new(vec![None; Self::LANE_FRAME_COUNT as usize]),
            legend_model: Object3D::new(),
            marker_held: Cell::new(false),
            no_best_path_time: Cell::new(0.0),
            group_request_time: Cell::new(0.0),
            lane_frame: Cell::new(0),
            lane_time: Cell::new(0.0),
            listed_waypoint_count: Cell::new(-1),
            map_camera: EngineCameraBase::new_rc(),
            lane_vertices: RefCell::new(Vec::new()),
            lane_indices: RefCell::new(Vec::new()),
            lane_pan: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            lane_zoom: Cell::new(-1.0),
            lane_system: Cell::new(SystemId::none()),
            lane_count: Cell::new(0),
            field_vertices: RefCell::new(Vec::new()),
            field_indices: RefCell::new(Vec::new()),
            field_batches: RefCell::new(Vec::new()),
            field_recount_time: Cell::new(Self::RECOUNT_TIME),
            shown_field_count: Cell::new(0),
            field_pan: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            field_zoom: Cell::new(-1.0),
            field_system: Cell::new(SystemId::none()),
            zone_shape_vertices: RefCell::new(Vec::new()),
            zone_shape_indices: RefCell::new(Vec::new()),
            zone_shape_pan: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            zone_shape_zoom: Cell::new(-1.0),
            zone_shape_system: Cell::new(SystemId::none()),
            zone_shape_filter: Cell::new(NavMapReputationFilter::None),
            zone_shape_mode: Cell::new(NavMapMode::None),
            zone_shape_recount_time: Cell::new(Self::RECOUNT_TIME),
            shown_zone_shape_count: Cell::new(0),
            is_briefing_map: Cell::new(false),
            hidden_systems: Self::HIDDEN_SYSTEMS
                .iter()
                .map(|nickname| Universe::get_system_id(Some(nickname)))
                .collect(),
            previous_mode: Cell::new(NavMapMode::Physical),
            nav_map_scale: Cell::new(1.0),
            list_sorted_by_name: Cell::new(true),
            entries: RefCell::new(Vec::new()),
            entry_names: RefCell::new(Vec::new()),
            entry_system_names: RefCell::new(Vec::new()),
            list_built: Cell::new(false),
            first_list_entry: Cell::new(0),
            controls: RefCell::new(None),
            button_mover_state: ButtonMoverState::new(),
            label_font: RefCell::new(None),
        });
        Self::set_best_path_failed(false);
        Self::set_objectives_changed(false);

        if !GameMode::is_single_player() {
            ClientMain::server().request_group_positions(Player::client_id());
        }
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn shown_system(&self) -> Rc<dyn UniverseStarSystem> {
        self.shown_system
            .borrow()
            .clone()
            .expect("The map shows no star system.")
    }
    fn controls(&self) -> Rc<NeuroNetNavMapControlSet> {
        self.controls
            .borrow()
            .clone()
            .expect("The navigation map has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetNavMapControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn systems() -> impl Iterator<Item = Rc<dyn UniverseStarSystem>> {
        let mut started = false;
        std::iter::from_fn(move || {
            if started {
                return Universe::get_next_system();
            }
            started = true;
            Universe::get_first_system()
        })
    }
    fn object_list(&self) -> Vec<Rc<NeuroNetNavMapNavMapObject>> {
        self.objects.borrow().clone()
    }
    fn is_view_zoomed(&self) -> bool {
        self.view.get() == NavMapView::Zoomed
    }
    fn is_view_universe(&self) -> bool {
        self.view.get() == NavMapView::Universe
    }
    fn camera(&self) -> Rc<dyn IRenderCamera> {
        self.map_camera.clone()
    }
    fn render(&self, instance: Option<&Rc<EngineInstance>>, options: RenderOptions) {
        RenderHost::renderer().render_instance(
            &*self.map_camera,
            instance,
            1.0,
            options,
            None,
            None,
        );
    }
    fn render_model(&self, model: &Rc<Object3D>) {
        self.render(model.instance().as_ref(), Self::MAP_RENDER_OPTIONS);
    }
    fn model_transform(model: &Rc<Object3D>) -> Transform {
        model
            .instance()
            .map_or(Transform::identity(), |instance| instance.transform())
    }
    fn set_model_transform(model: &Rc<Object3D>, transform: Transform) {
        if let Some(instance) = model.instance() {
            instance.set_transform(transform);
        }
    }
    fn set_model_position(model: &Rc<Object3D>, position: Vector) {
        if let Some(instance) = model.instance() {
            instance.set_position(position);
        }
    }
    fn update_model_joints(model: &Rc<Object3D>) {
        if let Some(instance) = model.instance() {
            instance.update_joints();
        }
    }
    fn stretch_model(model: &Rc<Object3D>) {
        let mut transform = Self::model_transform(model);
        transform.orientation.m00 *= 1.175;
        transform.orientation.m11 *= 1.5;
        Self::set_model_transform(model, transform);
        Self::update_model_joints(model);
    }
    fn house_labels(controls: &NeuroNetNavMapControlSet, hidden: bool) {
        Self::set_hidden_read_only_span_bool(&controls.house_labels, hidden);
    }
    fn delete_objects(&self) {
        self.jumps.borrow_mut().clear();
        for object in self.object_list() {
            object.delete();
        }
        self.objects.borrow_mut().clear();
        self.waypoint_marks.borrow_mut().fill(None);
        self.objective_marks.borrow_mut().fill(None);
    }
    fn refresh_visit(&self, object: &Rc<NeuroNetNavMapNavMapObject>) {
        if object.visit_id() == 0 {
            return;
        }
        let mut state = VisitState::default();
        Player::get_visited_state(object.visit_id(), &mut state);
        object.visit.set(object.visit.get() | state);
        object
            .shown
            .set(object.visit.get().contains(VisitState::Seen));
    }
    fn is_hidden(&self, system: Option<&Rc<dyn UniverseStarSystem>>) -> bool {
        system.is_none_or(|system| self.hidden_systems.contains(&system.get_id()))
    }
    fn show_system_title(&self) {
        let controls = self.controls();
        if self.is_hidden(self.shown_system.borrow().as_ref()) {
            controls
                .system_title
                .replace_text_ids(Self::IDS_HIDDEN_SYSTEM);
            return;
        }
        let text = ResourceStrings::load(self.shown_system().get_name(), NeuroNet::BUFFER_SIZE);
        controls
            .system_title
            .replace_text(Some(&to_upper_invariant(&text)));
    }
    fn load_resources(&self) {
        if self.resources_loaded.get() {
            return;
        }
        self.resources_loaded.set(true);

        self.system_view_map.load(
            Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db"),
            None,
            true,
        );
        self.zoomed_view_map.load(
            Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db"),
            None,
            true,
        );
        self.universe_map.load(
            Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_prettymap.3db"),
            None,
            true,
        );

        Self::set_model_position(&self.system_view_map, self.map_model_position);
        let mut map_transform = Self::model_transform(&self.system_view_map);
        for row in 0..3 {
            for column in 0..3 {
                let value = map_transform.orientation.get(row, column) * 1.5;
                map_transform.orientation.set(row, column, value);
            }
        }
        Self::set_model_transform(&self.system_view_map, map_transform);
        Self::update_model_joints(&self.system_view_map);

        Self::set_model_position(&self.zoomed_view_map, self.map_model_position);
        Self::update_model_joints(&self.zoomed_view_map);

        Self::set_model_position(&self.universe_map, self.map_model_position);
        Self::stretch_model(&self.universe_map);

        self.shapes
            .load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NavMapTextures.ini");
        *self.field_shapes.borrow_mut() = Self::FIELD_SHAPE_NAMES
            .iter()
            .map(|name| self.shapes.find_shape(Some(name)))
            .collect();
        *self.waypath_shape.borrow_mut() = self.shapes.find_shape(Some("nav_waypathtexture"));
        *self.lane_frame_shapes.borrow_mut() = (1..=Self::LANE_FRAME_COUNT)
            .map(|frame| {
                self.shapes
                    .find_shape(Some(&format!("TLRanimated_{frame:02}")))
            })
            .collect();
    }
    fn open(&self) {
        if self.opened.get() {
            return;
        }
        self.opened.set(true);
        self.load_resources();
        self.pan.set(Vector::new(0.0, 0.0, 0.0));
        if !self.is_view_universe() {
            if Self::static_pending_system() != SystemId::none() {
                *self.shown_system.borrow_mut() =
                    Universe::get_system(Self::static_pending_system());
                Self::set_static_pending_system(SystemId::none());
            } else {
                *self.shown_system.borrow_mut() = Universe::get_system(Player::system());
            }
            self.drawn.set(false);
            self.layout_pending.set(true);
            self.show_system_title();
        } else {
            self.add_systems();
        }

        self.map_first_corner.set(self.map_corner);
        self.map_third_corner.set(self.map_corner + self.map_size);
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.universe_button.clone(),
                controls.label_button.clone(),
                controls.physical_button.clone(),
                controls.political_button.clone(),
                controls.patrol_button.clone(),
                controls.mission_button.clone(),
                controls.mineable_button.clone(),
                controls.mode_title.clone(),
                controls.legend_button.clone(),
                controls.bases_button.clone(),
                controls.reputation_buttons[0].clone(),
                controls.reputation_buttons[1].clone(),
                controls.reputation_buttons[2].clone(),
            ],
            true,
        );
        self.update();
    }
    fn add_player_marker(&self) {
        let mut position = Vector::default();
        let mut heading = 0.0;
        self.get_player_place(&mut position, &mut heading);
        let marker = self.add_object(NavMapObjectSpec {
            kind: NavMapObjectKind::Player,
            r#type: ObjectType::None,
            position,
            radius: self.marker_radius,
            model: "NNM_SM_INFO_POSITION",
            ids: Self::IDS_PLAYER_POSITION,
            infocard_ids: StringId::None,
            angle: heading,
            object_id: ObjectId::none(),
            visit: VisitState::default(),
        });
        *self.player_marker.borrow_mut() = marker.clone();
        if let Some(marker) = marker {
            marker.pulse.set(-1.0);
            if !self.is_view_universe() && self.shown_system().get_id() != Player::system() {
                marker.shown.set(false);
            }
        }

        for (digit_index, digit) in self.digit_models.iter().enumerate() {
            let file = format!("Interface\\NeuroNet\\NavMap\\NewNavMap\\waypoint{digit_index}.3db");
            digit.load(Some(&file), None, true);
            digit.set_color(InterfaceColors::yellow());
            let mut digit_transform = Self::model_transform(digit);
            digit_transform.orientation.scale(0.6);
            Self::set_model_transform(digit, digit_transform);
        }
    }
    fn add_systems(&self) {
        self.nav_map_scale.set(1.0);
        for system in Self::systems() {
            let radius = (GameRandom::next(2000) + 3000) as f32;
            let grid = system.get_position();
            let position = Vector::new(
                grid.x * (1.0 / 15.0) * 200000.0 - 100000.0,
                0.0,
                grid.y * (1.0 / 15.0) * 200000.0 - 100000.0 + 5000.0,
            );

            let object = self.add_object(NavMapObjectSpec {
                kind: NavMapObjectKind::Solar,
                r#type: ObjectType::Sun,
                position,
                radius,
                model: "NAV_star",
                ids: system.get_name(),
                infocard_ids: system.get_ids_info(),
                angle: 0.0,
                object_id: ObjectId::none(),
                visit: system.get_visit(),
            });
            let Some(object) = object else {
                continue;
            };
            *object.system.borrow_mut() = Some(system);
            object.pulse_color.set(PulseColor(GameRandom::next(7)));
            object
                .pulse
                .set((GameRandom::next(900) + 100) as f32 * 0.001);
            object
                .pulse_speed
                .set((GameRandom::next(100) + 1) as f32 * 0.01);
            object.base_radius.set(radius);
            self.refresh_visit(&object);
        }
        self.update_jumps();
    }
    fn add_system_objects(&self) {
        self.lanes.borrow_mut().clear();
        self.rings.borrow_mut().clear();
        let shown_system = self.shown_system();
        let mut count = shown_system.get_object_count();
        if self.is_hidden(Some(&shown_system)) {
            count = 0;
        }
        self.nav_map_scale.set(shown_system.get_nav_map_scale());

        let system_object = UniverseStarSystemSystemObject::new();
        for object_index in 0..count {
            if !shown_system.get_object(object_index as i32, &system_object) {
                continue;
            }
            let Some(solar) = Archetype::get_solar(system_object.archetype_id.get()) else {
                continue;
            };

            let mut kind = solar.archetype_root_base().r#type.get();
            if kind == ObjectType::TradelaneRing {
                let ring = NeuroNetNavMapNavMapRing::new();
                *ring.nickname.borrow_mut() = system_object.nickname.borrow().clone();
                ring.position.set(system_object.position.get());
                *ring.next_ring.borrow_mut() = system_object.next_ring.borrow().clone();
                *ring.previous_ring.borrow_mut() = system_object.previous_ring.borrow().clone();
                self.rings.borrow_mut().push(ring);
                if !system_object.previous_ring.borrow().is_empty()
                    && !system_object.next_ring.borrow().is_empty()
                {
                    kind = ObjectType::None;
                }
            }
            if !self.shown_types.contains(kind) || kind == ObjectType::Asteroid {
                continue;
            }

            let client_solar = ArchetypeClient::cast_object::<ArchetypeClientSolar>(
                &solar.required_client_object(),
            )
            .expect("Unable to cast the client object.");
            let position = system_object.position.get();
            let angle = Self::center_angle(kind, position.x, position.z);
            let shape_name = client_solar.shape_name.borrow().clone();
            let map_object = self.add_object(NavMapObjectSpec {
                kind: NavMapObjectKind::Solar,
                r#type: kind,
                position: position * self.nav_map_scale.get(),
                radius: solar.solar_radius.get(),
                model: &shape_name,
                ids: system_object.ids_name.get(),
                infocard_ids: system_object.ids_info.get(),
                angle,
                object_id: ObjectId::from_nickname(Some(&system_object.nickname.borrow())),
                visit: system_object.visit.get(),
            });
            let Some(map_object) = map_object else {
                continue;
            };
            if kind == ObjectType::Sun {
                map_object.model.color.alpha.set(0.99);
            }
            if system_object.goto_system.get() != SystemId::none() {
                *map_object.system.borrow_mut() =
                    Universe::get_system(system_object.goto_system.get());
            }
        }

        self.build_lanes();
        if self.is_hidden(Some(&shown_system)) {
            self.field_zones.borrow_mut().clear();
        } else {
            self.collect_zones();
        }
        if !self.has_visited_system() {
            self.lanes.borrow_mut().clear();
        }
    }
    fn build_lanes(&self) {
        let rings = self.rings.borrow().clone();
        let scale = self.nav_map_scale.get();
        let mut lanes = Vec::new();
        for ring in &rings {
            if !ring.previous_ring.borrow().is_empty() || ring.next_ring.borrow().is_empty() {
                continue;
            }
            ring.nickname.borrow_mut().clear();
            let mut next = ring.next_ring.borrow().clone();
            let mut from = ring.position.get();
            let mut done = false;
            while !done {
                done = true;
                for other in &rings {
                    if other.nickname.borrow().is_empty()
                        || !eq_ignore_case(&next, &other.nickname.borrow())
                    {
                        continue;
                    }
                    lanes.push(Rc::new_cyclic(|this| NeuroNetNavMapNavMapLane {
                        this: this.clone(),
                        start: from * scale,
                        end: other.position.get() * scale,
                    }));
                    other.nickname.borrow_mut().clear();
                    from = other.position.get();
                    if !other.next_ring.borrow().is_empty() {
                        next = other.next_ring.borrow().clone();
                        done = false;
                    }
                    break;
                }
            }
        }
        self.lanes.borrow_mut().extend(lanes);
        self.rings.borrow_mut().clear();
    }
    fn get_player_place(&self, position: &mut Vector, heading: &mut f32) {
        *heading = 0.0;
        if self.is_view_universe() {
            *position = Vector::new(0.0, 0.0, 0.0);
            for system in Self::systems() {
                if system.get_id() == Player::system() {
                    let grid = system.get_position();
                    position.x = grid.x * 13333.333 - 100000.0;
                    position.y = 0.0;
                    position.z = grid.y * 13333.333 - 100000.0 + 5000.0;
                    return;
                }
            }
            return;
        }

        *position = Player::get_position();
        if Player::is_docked() {
            if let Some(base) = Universe::get_base(Player::get_base()) {
                *position = self.get_base_position(
                    base.get_id(),
                    Universe::get_system(Player::system()).as_ref(),
                );
            }
        } else {
            let orientation = Player::get_orientation();
            let forward_x = orientation.m02;
            let forward_z = orientation.m22;
            let length = (forward_x * forward_x + forward_z * forward_z).sqrt();
            *heading = -SpaceMath::heading_angle(forward_x / length, forward_z / length)
                * (180.0 / MathConstants::PI);
            while *heading < 0.0 {
                *heading += 360.0;
            }
            while *heading >= 360.0 {
                *heading -= 360.0;
            }
        }
        *position *= self.nav_map_scale.get();
    }
    fn get_base_position(
        &self,
        base: BaseId,
        system: Option<&Rc<dyn UniverseStarSystem>>,
    ) -> Vector {
        if self.cached_position_base.get() == Some(base) {
            return self.cached_base_position.get();
        }
        if let Some(system) = system {
            let mut position = Vector::default();
            if Self::find_docking_object(system, base, &mut position) {
                self.cached_base_position.set(position);
                self.cached_position_base.set(Some(base));
                return position;
            }
            let mut solar_infocard = StringId::None;
            if NeuroNetHelp::find_mission_solar(base, &mut position, &mut solar_infocard) {
                return position;
            }
        }
        Vector::new(0.0, 0.0, 0.0)
    }
    fn add_object(&self, spec: NavMapObjectSpec<'_>) -> Option<Rc<NeuroNetNavMapNavMapObject>> {
        let NavMapObjectSpec {
            kind,
            r#type,
            position,
            radius,
            model,
            ids,
            infocard_ids,
            angle,
            object_id,
            visit,
        } = spec;
        let object = NeuroNetNavMapNavMapObject::new();
        object.kind.set(kind);
        object.r#type.set(r#type);
        object.position.set(position);
        object.radius.set(radius);
        object.base_radius.set(radius);
        object.angle.set(angle);
        object.shown.set(true);
        object.name_ids.set(ids);
        object.infocard_ids.set(infocard_ids);
        object.mark_number.set(Some(0));
        object.waypoint_number.set(0);
        *object.system.borrow_mut() = None;
        object.object_id.set(object_id);
        object.visit.set(visit);
        if !Self::load_space_object(&object, model) {
            object.delete();
            return None;
        }
        self.objects.borrow_mut().push(object.clone());
        Some(object)
    }
    fn mouse_on_map(&self) -> bool {
        let mouse = Mouse::position();
        let corner = self.map_pixel_corner.get();
        let size = self.map_pixel_size.get();
        let pixel_x = mouse.x as f32 - corner.x;
        let pixel_y = mouse.y as f32 - corner.y;
        pixel_x >= 0.0 && pixel_y >= 0.0 && pixel_x < size.x && pixel_y < size.y
    }
    fn mouse_on_overlay(&self) -> Vector {
        let screen = Mouse::position();
        let mut mouse = Vector::default();
        self.map_camera
            .screen_to_point(&mut mouse, screen.x as f32, screen.y as f32);
        let depth = Self::OVERLAY_DEPTH / mouse.z;
        mouse.x *= depth;
        mouse.y *= depth;
        mouse
    }
    fn get_mouse_point(&self, point: &mut Vector) -> bool {
        if !self.mouse_on_map() {
            return false;
        }

        let mouse = self.mouse_on_overlay();
        let map_size = self.map_size;
        if self.view.get() == NavMapView::System || self.is_view_universe() {
            point.x = mouse.x / (map_size.x * 0.5) * Self::MAP_REACH;
            point.z = -(mouse.y / (map_size.y * 0.5)) * Self::MAP_REACH;
            point.y = 0.0;
            return true;
        }
        if self.is_view_zoomed() {
            let across = mouse.x / (map_size.x * 0.5) * 0.5 + 0.5;
            let down = -1.0 / (map_size.y * 0.5) * mouse.y * 0.5 + 0.5;
            let shown = map_size / self.zoom.get();
            let pan = self.pan.get();
            let mut offset = Vector::new(across * shown.x, down * shown.y, 0.0);
            offset -= shown * 0.5;
            offset -= Vector::new(pan.x, -pan.y, 0.0);
            offset += map_size * 0.5;
            point.x = (offset.x / map_size.x * 2.0 - 1.0) * Self::MAP_REACH;
            point.z = (offset.y / map_size.y * 2.0 - 1.0) * Self::MAP_REACH;
            point.y = 0.0;
            return true;
        }
        false
    }
    fn get_mouse_fraction(&self, across: &mut f32, down: &mut f32) -> bool {
        if !self.mouse_on_map() {
            return false;
        }

        let point = self.mouse_on_overlay();
        *across = point.x / (self.map_size.x * 0.5) * 0.5 + 0.5;
        *down = -(point.y / (self.map_size.y * 0.5)) * 0.5 + 0.5;
        true
    }
    fn get_window_point(&self, point: &mut Vector) -> bool {
        if !self.mouse_on_map() {
            return false;
        }

        let mouse = Mouse::position();
        let mut ray = MouseRay::pixel_to_world(&WindowManager::camera(), mouse.x, mouse.y);
        ray *= (self.base.offset.get().z + self.base.base.transform.get().translation.z) / ray.z;
        ray += Vector::new(0.0025, -0.001, 0.0);
        *point = ray - WindowControl::get_position(self);
        point.z = 0.0;
        true
    }
    fn draw_objects(&self) {
        let mut target = ObjectId::none();
        if !Player::is_docked()
            && let Some(player) = Space::get_player()
        {
            let ship = player.require_client::<ClientShip>();
            if let Some(targeted) = ship.common_ship().get_target() {
                target = targeted.get_id();
            }
        }

        let drawn = self.drawn.get();
        let blink = self.blink.get();
        for object in self.object_list() {
            if !object.shown.get() {
                continue;
            }
            if !self.moving.get() {
                if self.view.get() == NavMapView::System {
                    if object.radius.get() * self.nav_map_scale.get() < Self::SMALLEST_DRAWN_RADIUS
                    {
                        continue;
                    }
                } else if self.is_view_zoomed() {
                    let model_position = object
                        .model
                        .instance()
                        .map_or(Vector::default(), |instance| instance.position());
                    let delta_x = model_position.x - self.pan.get().x;
                    let delta_y = model_position.y - self.pan.get().y;
                    if delta_y * delta_y + delta_x * delta_x > 0.3 {
                        continue;
                    }
                }
            }
            let kind = object.kind.get();
            if drawn && blink && kind == NavMapObjectKind::Player {
                continue;
            }
            if drawn
                && blink
                && kind == NavMapObjectKind::Solar
                && target != ObjectId::none()
                && object.object_id.get() == target
            {
                continue;
            }
            if drawn && kind == NavMapObjectKind::Objective && object.mark_number.get().is_none() {
                continue;
            }

            let instance = object.model.instance();
            if !drawn || (kind != NavMapObjectKind::Waypoint && kind != NavMapObjectKind::Objective)
            {
                self.render(instance.as_ref(), Self::OBJECT_RENDER_OPTIONS);
                continue;
            }

            let number = object.mark_number.get().unwrap_or(0);
            if number == 0 {
                let saved = Self::model_transform(&object.model);
                let mut scaled = saved;
                scaled.orientation.scale(0.4);
                Self::set_model_transform(&object.model, scaled);
                Self::update_model_joints(&object.model);
                self.render(instance.as_ref(), Self::OBJECT_RENDER_OPTIONS);
                Self::set_model_transform(&object.model, saved);
                Self::update_model_joints(&object.model);
                continue;
            }

            self.render(instance.as_ref(), Self::OBJECT_RENDER_OPTIONS);
            let position = instance.map_or(Vector::default(), |instance| instance.position());
            if number < 10 {
                self.draw_digit(number, position);
            } else {
                self.draw_digit(
                    number / 10,
                    Vector::new(position.x - Self::DIGIT_OFFSET, position.y, position.z),
                );
                self.draw_digit(
                    number % 10,
                    Vector::new(position.x + Self::DIGIT_OFFSET, position.y, position.z),
                );
            }
        }
    }
    fn show_requested_system(&self) {
        if self.moving.get() {
            return;
        }
        let Some(requested) = self.requested_system.borrow().clone() else {
            return;
        };
        let is_requested = |system: Option<&Rc<dyn UniverseStarSystem>>| {
            system.is_some_and(|system| Rc::ptr_eq(system, &requested))
        };
        if !self.is_view_universe() {
            if is_requested(self.shown_system.borrow().as_ref()) {
                *self.requested_system.borrow_mut() = None;
                return;
            }
            self.set_mode(NavMapMode::Physical);
            *self.shown_system.borrow_mut() = Some(requested);
            self.show_system_title();
            self.zoom.set(1.0);
            self.fading.set(false);
            self.moving.set(false);
            self.to_system_view();
            self.next_view.set(self.view.get());
        } else if self
            .object_list()
            .iter()
            .any(|object| is_requested(object.system.borrow().as_ref()))
        {
            *self.shown_system.borrow_mut() = Some(requested);
            self.begin_fade(NavMapView::System);
            InterfaceSound::play_or_restart(InterfaceSoundId::NavMapFade);
        }
    }
    fn request_name_tip(name: StringId, item: Rc<dyn Any>) {
        let tip = ToolTipInfo::new();
        tip.text_id.set(name);
        tip.id.set(WindowControlBase::tool_tip_object_id(&item, 0));
        if name != StringId::None {
            Self::request_tip(&tip);
        }
        tip.dispose();
    }
    fn show_map_tip(&self) {
        let mut point = Vector::default();
        if !self.get_mouse_point(&mut point) {
            return;
        }
        if let Some(object) = self.find_object(point, false) {
            Self::request_name_tip(object.name_ids.get(), object);
            return;
        }
        if self.is_view_universe() {
            return;
        }
        let reputation = self.find_group_member(point);
        if reputation == -1 {
            if let Some(zone) = Self::find_zone(
                &self.shown_system(),
                point / self.nav_map_scale.get(),
                true,
                false,
            ) {
                Self::request_name_tip(zone.get_name(), zone);
            }
            return;
        }
        let mut affiliation = ReputationGroupId::default();
        if !ReputationVibe::get_affiliation(reputation, &mut affiliation, false)
            || affiliation == ReputationGroupId::none()
        {
            let first = FormattedText::new();
            let last = FormattedText::new();
            let mut name = None;
            if ReputationVibe::get_name(reputation, &first, &last, &mut name) {
                let tip = ToolTipInfo::new();
                tip.text.assign(name.as_deref(), !0);
                tip.id.set(reputation + 1);
                Self::request_tip(&tip);
                tip.dispose();
            }
        }
    }
    fn place_camera(&self) {
        let camera = WindowManager::camera();
        let mut corner_point = Vector::new(
            Self::PANE_OFFSET.x + self.map_first_corner.get().x,
            Self::PANE_OFFSET.y + self.map_third_corner.get().y,
            -1.25,
        );
        let mut corner = self.map_pixel_corner.get();
        camera.point_to_screen(&mut corner.x, &mut corner.y, &mut corner.z, corner_point);
        corner.x = corner.x.floor();
        corner.y = corner.y.floor();
        self.map_pixel_corner.set(corner);
        corner_point.x = Self::PANE_OFFSET.x + self.map_third_corner.get().x;
        corner_point.y = Self::PANE_OFFSET.y + self.map_first_corner.get().y;
        let mut end = Vector::default();
        camera.point_to_screen(&mut end.x, &mut end.y, &mut end.z, corner_point);
        end.x = end.x.floor();
        end.y = end.y.floor();
        let size = end - corner;
        self.map_pixel_size.set(size);
        let pane = ViewPane::new(
            FloatConversion::float_to_int(corner.x),
            FloatConversion::float_to_int(corner.y),
            FloatConversion::float_to_int(size.x + corner.x),
            FloatConversion::float_to_int(size.y + corner.y),
        );
        let base = camera.engine_camera_base();
        self.map_camera
            .set_clip(base.near_clip.get(), base.far_clip.get());
        self.map_camera.set_fov_x(base.half_fov_x.get());
        self.map_camera.set_pane(pane);
    }
    fn draw_digit(&self, digit: i32, position: Vector) {
        let model = &self.digit_models[digit as usize];
        Self::set_model_position(model, position);
        Self::update_model_joints(model);
        self.render(model.instance().as_ref(), Self::OBJECT_RENDER_OPTIONS);
    }
    fn set_view_text_color(&self, color: Rgba, used: bool) {
        let controls = self.controls();
        Self::set_text_color(&controls.system_title, color, used);
        for label in controls
            .house_labels
            .iter()
            .chain(&controls.grid_columns)
            .chain(&controls.grid_rows)
        {
            Self::set_text_color(label, color, used);
        }
    }
    fn handle_click(&self, control: Option<&Rc<dyn WindowControl>>) -> bool {
        let controls = self.controls();
        let is = |other: &Rc<dyn WindowControl>| same_object(control, Some(other));
        if is(&controls.universe_button) {
            if self.moving.get() {
                return false;
            }
            self.begin_fade(NavMapView::Universe);
            InterfaceSound::play_or_restart(InterfaceSoundId::NavMapFade);
            return false;
        }
        if is(&controls.abort_button) {
            self.show_abort_question();
            return false;
        }
        if is(&controls.abort_yes_button) {
            self.abort_mission();
            return false;
        }
        if is(&controls.abort_no_button) {
            Self::set_hidden_read_only_span_bool(
                &[
                    controls.abort_yes_button.clone(),
                    controls.abort_yes_text.clone(),
                    controls.abort_no_button.clone(),
                    controls.abort_no_text.clone(),
                ],
                true,
            );
            self.show_mission();
            return false;
        }
        if is(&controls.close_infocard_button) {
            self.set_mode(self.previous_mode.get());
            return false;
        }
        if is(&controls.label_button) {
            Self::set_labels_shown(!Self::labels_shown());
            controls.label_button.set_selected(Self::labels_shown());
            return false;
        }
        if is(&controls.info_button) {
            if let Some(object) = self.find_object(self.popup_system_point.get(), true) {
                self.show_information(&object);
            } else {
                self.show_zone_information(self.popup_system_point.get());
            }
            return true;
        }
        if is(&controls.set_waypoint_button) {
            if Player::has_mission_text() {
                return true;
            }
            if let Some(object) = self.find_object(self.popup_system_point.get(), false)
                && object.kind.get() != NavMapObjectKind::Waypoint
                && object.kind.get() != NavMapObjectKind::Objective
            {
                self.popup_system_point.set(object.position.get());
            }
            Player::add_waypoint(
                self.popup_system_point.get() / self.nav_map_scale.get(),
                self.shown_system().get_id(),
                ObjectId::none(),
            );
            InterfaceSound::play_or_restart(InterfaceSoundId::Waypoint);
            self.close_popup();
            if self.show_objectives.get() {
                self.show_objectives.set(false);
                self.first_row_entry.set(0);
            }
            self.update_route_buttons();
            self.list_rows();
            self.update_jumps();
            return true;
        }
        if is(&controls.best_path_button) {
            let mut target = ObjectId::none();
            if let Some(object) = self.find_object(self.popup_system_point.get(), false)
                && object.kind.get() != NavMapObjectKind::Waypoint
                && object.kind.get() != NavMapObjectKind::Objective
            {
                self.popup_system_point.set(object.position.get());
                target = object.object_id.get();
            }
            let shown_scale = self.nav_map_scale.get();
            self.nav_map_scale.set(1.0);
            if let Some(system) = Universe::get_system(Player::system()) {
                self.nav_map_scale.set(system.get_nav_map_scale());
            }
            let player_scale = self.nav_map_scale.get();
            let mut position = Vector::default();
            let mut heading = 0.0;
            self.get_player_place(&mut position, &mut heading);
            self.nav_map_scale.set(shown_scale);
            Player::request_best_path(
                position * (1.0 / player_scale),
                self.popup_system_point.get() / self.nav_map_scale.get(),
                target,
                self.shown_system().get_id(),
            );
            InterfaceSound::play_or_restart(InterfaceSoundId::Waypoint);
            self.close_popup();
            self.update_route_buttons();
            self.list_rows();
            self.update_jumps();
            return true;
        }
        if is(&controls.clear_waypoint_button) {
            if let Some(object) = self.find_object(self.popup_system_point.get(), false)
                && object.kind.get() == NavMapObjectKind::Waypoint
            {
                let count = Player::waypoint_count();
                let index = self.waypoint_marks.borrow()[..count as usize]
                    .iter()
                    .position(|mark| mark.as_ref().is_some_and(|mark| Rc::ptr_eq(mark, &object)));
                if let Some(waypoint_index) = index {
                    if waypoint_index as i32 <= self.first_row_entry.get() {
                        self.first_row_entry.set(0);
                    }
                    Player::remove_waypoint(waypoint_index as i32);
                    InterfaceSound::play_or_restart(InterfaceSoundId::Waypoint);
                }
            }
            self.close_popup();
            if Player::waypoint_count() == 0 {
                self.show_objectives.set(true);
            }
            self.update_route_buttons();
            self.list_rows();
            self.update_jumps();
            return true;
        }
        if is(&controls.clear_waypoints_button) {
            self.show_objectives.set(true);
            Player::clear_waypoints();
            self.update_route_buttons();
            self.list_rows();
            self.update_jumps();
            return false;
        }
        if is(&controls.close_button) {
            NeuroNet::close_window();
            return true;
        }
        if same_object(
            control,
            controls
                .briefing
                .as_ref()
                .map(|briefing| &briefing.continue_button),
        ) {
            MissionBriefing::set_done();
            self.handle_command(WindowCommand::Hide, None, 0);
            return true;
        }
        if is(&controls.ship_button) {
            *self.requested_system.borrow_mut() = Universe::get_system(Player::system());
            return false;
        }
        if is(&controls.bases_button) {
            self.build_list();
            self.list_entries();
            self.set_mode(NavMapMode::Bases);
            return false;
        }

        let modes = [
            (&controls.legend_button, NavMapMode::Legend),
            (&controls.physical_button, NavMapMode::Physical),
            (&controls.political_button, NavMapMode::Political),
            (&controls.patrol_button, NavMapMode::Patrol),
            (&controls.mission_button, NavMapMode::Missions),
            (&controls.mineable_button, NavMapMode::Mineable),
        ];
        for (button, mode) in modes {
            if is(button) {
                self.set_mode(mode);
                return false;
            }
        }
        for button_index in 0..Self::REPUTATION_FILTER_COUNT {
            if is(&controls.reputation_buttons[button_index as usize]) {
                self.select_reputation_filter(NavMapReputationFilter(button_index));
                return false;
            }
        }

        if is(&controls.select_object_button) {
            self.close_popup();
            if self.is_view_universe() {
                return false;
            }
            let Some(object) = self.find_object(self.popup_system_point.get(), false) else {
                return false;
            };
            if object.kind.get() == NavMapObjectKind::Waypoint {
                if object.mark_number.get() == Some(1) {
                    HudContactList::show_waypoint(0);
                }
                return true;
            }
            if object.kind.get() == NavMapObjectKind::Objective {
                if object.mark_number.get() == Some(1) {
                    HudContactList::show_objective(0);
                }
                return true;
            }
            Hud::target_object(object.object_id.get(), SubObjectIds::NONE);
            return true;
        }
        if is(&controls.jump_to_system_button) {
            self.close_popup();
            if self.is_view_universe() {
                return false;
            }
            let Some(object) = self.find_object(self.popup_system_point.get(), false) else {
                return false;
            };
            let system = object.system.borrow().clone();
            if object.kind.get() == NavMapObjectKind::Solar && system.is_some() {
                *self.requested_system.borrow_mut() = system;
                return true;
            }
            if object.kind.get() == NavMapObjectKind::Waypoint
                && let Some(waypoint) = Player::get_waypoint(object.waypoint_number.get() - 1)
                && waypoint.object_id.get() != ObjectId::none()
                && let Some(waypoint_object) = self.object_list().into_iter().find(|other| {
                    other.shown.get() && other.object_id.get() == waypoint.object_id.get()
                })
            {
                let system = waypoint_object.system.borrow().clone();
                if system.is_some() {
                    *self.requested_system.borrow_mut() = system;
                }
                return true;
            }
            if object.kind.get() != NavMapObjectKind::Objective {
                return false;
            }
            let Some(other) = self.find_object(self.popup_system_point.get(), true) else {
                return false;
            };
            let system = other.system.borrow().clone();
            if other.kind.get() != NavMapObjectKind::Solar || system.is_none() {
                return false;
            }
            *self.requested_system.borrow_mut() = system;
            return true;
        }
        if is(&controls.zoom_in_button) || is(&controls.zoom_out_button) {
            self.close_popup();
            match self.view.get() {
                NavMapView::Universe => {
                    let Some(object) = self.find_object(self.popup_system_point.get(), false)
                    else {
                        return true;
                    };
                    if object.kind.get() == NavMapObjectKind::Solar {
                        *self.shown_system.borrow_mut() = object.system.borrow().clone();
                        self.begin_fade(NavMapView::System);
                        InterfaceSound::play_or_restart(InterfaceSoundId::NavMapFade);
                    }
                }
                NavMapView::System => self.begin_pan(),
                NavMapView::Zoomed => {
                    if self.dragged.get() {
                        return true;
                    }
                    self.close_popup();
                    let reach = Self::MAP_REACH / self.zoom.get();
                    self.move_start_pan.set(self.pan.get());
                    self.move_start_reach.set(reach);
                    let mut move_delta = -self.pan.get();
                    move_delta.z = Self::MAP_REACH - reach;
                    self.move_delta.set(move_delta);
                    self.moving.set(true);
                    self.next_view.set(NavMapView::System);
                    self.move_time.set(0.0);
                    self.move_duration.set(Self::PAN_TIME);
                    ToolTip::hide_window();
                    InterfaceSound::play_or_restart(InterfaceSoundId::ZoomOut);
                }
            }
            return true;
        }
        let name_header = same_object(control, Some(&controls.list_headers[0]));
        if name_header || same_object(control, Some(&controls.list_headers[1])) {
            self.sort_list(name_header);
            self.list_entries();
            return true;
        }
        for row_index in 0..Self::INFO_ROW_COUNT {
            if !same_object(control, Some(&controls.row_frames[row_index as usize])) {
                continue;
            }
            let index = self.first_row_entry.get() + row_index;
            if self.show_objectives.get() {
                *self.requested_system.borrow_mut() = self.get_objective_system(index);
                return true;
            }
            if index >= 0 && index < Player::waypoint_count() {
                *self.requested_system.borrow_mut() =
                    Universe::get_system(Player::get_route_waypoint(index).system_id.get());
            }
            return true;
        }
        for row_index in 0..Self::LIST_ROW_COUNT as usize {
            if !same_object(control, Some(&controls.list_name_texts[row_index]))
                && !same_object(control, Some(&controls.list_system_texts[row_index]))
            {
                continue;
            }
            let entry =
                self.entries.borrow()[self.first_list_entry.get() as usize + row_index].clone();
            self.set_mode(NavMapMode::Physical);
            *self.shown_system.borrow_mut() = Universe::get_system(entry.system_id);
            self.show_system_title();
            self.zoom.set(1.0);
            self.fading.set(false);
            self.moving.set(false);
            self.to_system_view();
            self.zoom_to(entry.position * self.nav_map_scale.get());
            return true;
        }
        false
    }
    fn zoom_to(&self, position: Vector) {
        self.zoom_target_across
            .set((position.x + Self::MAP_REACH) / (Self::MAP_REACH + Self::MAP_REACH));
        self.zoom_target_down
            .set((position.z + Self::MAP_REACH) / (Self::MAP_REACH + Self::MAP_REACH));
        self.begin_pan();
    }
    fn begin_fade(&self, next: NavMapView) {
        self.fading.set(true);
        self.moving.set(true);
        self.next_view.set(next);
        self.move_time.set(0.0);
        self.move_duration.set(Self::FADE_TIME);
    }
    fn begin_pan(&self) {
        self.close_popup();
        let half = self.map_size * 0.5;
        let pan = self.pan.get();
        let mut move_delta = Vector::new(
            half.x - self.zoom_target_across.get() * self.map_size.x,
            half.y - (1.0 - self.zoom_target_down.get()) * self.map_size.y,
            0.0,
        );
        move_delta -= pan;
        self.move_time.set(0.0);
        self.moving.set(true);
        self.next_view.set(NavMapView::Zoomed);
        self.move_duration.set(Self::PAN_TIME);
        self.move_start_pan.set(pan);
        let reach = Self::MAP_REACH / self.zoom.get();
        move_delta.z = Self::MAP_REACH / Self::ZOOMED_SCALE - reach;
        self.move_delta.set(move_delta);
        self.move_start_reach.set(reach);
        InterfaceSound::play_or_restart(InterfaceSoundId::ZoomIn);
    }
    fn update_mode_buttons(&self, hidden: bool) {
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.label_button.clone(),
                controls.physical_button.clone(),
                controls.political_button.clone(),
                controls.patrol_button.clone(),
                controls.mineable_button.clone(),
                controls.mode_title.clone(),
                controls.legend_button.clone(),
                controls.bases_button.clone(),
            ],
            hidden,
        );
        controls
            .mission_button
            .set_shown(!(self.objective_zones.borrow().is_empty() || hidden));
        let filter =
            Self::map_mode() == NavMapMode::Political || Self::map_mode() == NavMapMode::Patrol;
        Self::set_hidden_read_only_span_bool(&controls.reputation_buttons, !filter || hidden);
    }
    fn to_system_view(&self) {
        if Self::map_mode() == NavMapMode::Infocard {
            self.set_mode(self.previous_mode.get());
        }
        self.view.set(NavMapView::System);
        self.cached_position_base.set(None);
        self.delete_objects();
        self.add_system_objects();
        self.add_player_marker();
        let controls = self.controls();
        controls.universe_button.show();
        let hidden = self.is_hidden(self.shown_system.borrow().as_ref());
        self.update_mode_buttons(hidden);
        Self::house_labels(&controls, true);
        self.pan.set(Vector::new(0.0, 0.0, 0.0));
        self.place_zoomed_map(self.view.get(), 1.0);
        self.place_objects();
        self.place_grid_labels();
        for label in controls.grid_columns.iter().chain(&controls.grid_rows) {
            label.show();
        }
    }
    fn to_universe_view(&self) {
        self.view.set(NavMapView::Universe);
        if Self::map_mode() == NavMapMode::Legend || Self::map_mode() == NavMapMode::Bases {
            self.set_mode(NavMapMode::Physical);
        } else if Self::map_mode() == NavMapMode::Infocard {
            self.set_mode(self.previous_mode.get());
        }
        self.delete_objects();
        self.add_systems();
        self.add_player_marker();
        let player_marker = self.player_marker.borrow().clone();
        if let Some(player_marker) = player_marker {
            for object in self.object_list() {
                if object.kind.get() == NavMapObjectKind::Solar
                    && object.required_system().get_id() == Player::system()
                {
                    player_marker.position.set(object.position.get());
                    break;
                }
            }
        }
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.label_button.clone(),
                controls.universe_button.clone(),
                controls.physical_button.clone(),
                controls.political_button.clone(),
                controls.patrol_button.clone(),
                controls.mission_button.clone(),
                controls.mineable_button.clone(),
                controls.legend_button.clone(),
                controls.bases_button.clone(),
                controls.reputation_buttons[0].clone(),
                controls.reputation_buttons[1].clone(),
                controls.reputation_buttons[2].clone(),
                controls.mode_title.clone(),
            ],
            true,
        );
        Self::house_labels(&controls, false);
        self.pan.set(Vector::new(0.0, 0.0, 0.0));
        self.place_objects();
        for label in controls.grid_columns.iter().chain(&controls.grid_rows) {
            label.hide();
        }
        controls.system_title.replace_text_ids(Self::IDS_UNIVERSE);
    }
    fn set_mode(&self, mode: NavMapMode) {
        let controls = self.controls();
        let list = mode == NavMapMode::Bases;
        for (name_text, system_text) in controls
            .list_name_texts
            .iter()
            .zip(&controls.list_system_texts)
        {
            name_text.set_clickable(list);
            system_text.set_clickable(list);
        }
        controls.list_headers[0].set_clickable(list);
        controls.list_headers[1].set_clickable(list);

        let mode_buttons = [
            &controls.physical_button,
            &controls.political_button,
            &controls.patrol_button,
            &controls.legend_button,
            &controls.bases_button,
            &controls.mineable_button,
            &controls.label_button,
        ];
        if Self::map_mode() == NavMapMode::Infocard || Self::map_mode() == NavMapMode::Bases {
            controls.infocard.hide();
            controls.close_infocard_button.hide();
            controls.close_infocard_text.hide();
            if self.is_view_universe() {
                Self::house_labels(&controls, false);
            } else {
                for button in mode_buttons {
                    button.show();
                }
                if !self.objective_zones.borrow().is_empty() {
                    controls.mission_button.show();
                }
            }
        }

        Self::set_map_mode(mode);
        controls
            .physical_button
            .set_selected(mode == NavMapMode::Physical);
        controls
            .political_button
            .set_selected(mode == NavMapMode::Political);
        controls
            .patrol_button
            .set_selected(mode == NavMapMode::Patrol);
        controls
            .mission_button
            .set_selected(mode == NavMapMode::Missions);
        controls
            .legend_button
            .set_selected(mode == NavMapMode::Legend);
        controls
            .bases_button
            .set_selected(mode == NavMapMode::Bases);
        controls
            .mineable_button
            .set_selected(mode == NavMapMode::Mineable);
        let filter = mode == NavMapMode::Political || mode == NavMapMode::Patrol;
        Self::set_hidden_read_only_span_bool(&controls.reputation_buttons, !filter);
        if mode == NavMapMode::Infocard {
            for button in mode_buttons {
                button.hide();
            }
            controls.mission_button.hide();
        }
        controls
            .mode_title
            .replace_text_ids(Self::MODE_TITLES[mode as usize]);
    }
    fn select_reputation_filter(&self, filter: NavMapReputationFilter) {
        Self::set_reputation_filter(filter);
        let controls = self.controls();
        for button_index in 0..Self::REPUTATION_FILTER_COUNT {
            controls.reputation_buttons[button_index as usize]
                .set_selected(filter == NavMapReputationFilter(button_index));
        }
    }
    fn update_route_buttons(&self) {
        let controls = self.controls();
        let hide = Player::waypoint_count() == 0 || self.show_objectives.get();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.clear_waypoints_button.clone(),
                controls.clear_waypoints_text.clone(),
            ],
            hide,
        );
    }
    fn close_popup(&self) {
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.zoom_in_button.clone(),
                controls.zoom_out_button.clone(),
                controls.info_button.clone(),
                controls.set_waypoint_button.clone(),
                controls.best_path_button.clone(),
                controls.jump_to_system_button.clone(),
                controls.select_object_button.clone(),
                controls.clear_waypoint_button.clone(),
                controls.popup_bridge.clone(),
            ],
            true,
        );
        self.popup_open.set(false);
    }
    fn open_popup(&self) {
        if self.moving.get() {
            return;
        }
        let mut point = Vector::default();
        if !self.get_mouse_point(&mut point) {
            return;
        }
        let mut place = Vector::default();
        if !self.get_window_point(&mut place) {
            return;
        }
        let mut across = 0.0;
        let mut down = 0.0;
        if !self.get_mouse_fraction(&mut across, &mut down) {
            return;
        }
        if (Self::map_mode() == NavMapMode::Political || Self::map_mode() == NavMapMode::Patrol)
            && across > 0.81
            && down < -0.0133
        {
            return;
        }

        let controls = self.controls();
        let mut button_place = place;
        button_place.x -= 0.038;
        controls.zoom_in_button.set_model_offset(button_place);
        controls.zoom_out_button.set_model_offset(button_place);
        controls
            .jump_to_system_button
            .set_model_offset(button_place);
        button_place = place;
        button_place.x += 0.038;
        controls.set_waypoint_button.set_model_offset(button_place);
        controls.select_object_button.set_model_offset(button_place);
        button_place = place;
        button_place.y += 0.038;
        controls.info_button.set_model_offset(button_place);
        button_place = place;
        button_place.y -= 0.038;
        controls
            .clear_waypoint_button
            .set_model_offset(button_place);
        controls.best_path_button.set_model_offset(button_place);

        let mut end_waypoint: Option<Rc<NeuroNetNavMapNavMapObject>> = None;
        let mut waypoint = false;
        let mut information = false;
        let mut jumpable = false;
        let object = self.find_object(point, false);
        if let Some(object) = &object {
            let kind = object.kind.get();
            if kind == NavMapObjectKind::Waypoint {
                waypoint = true;
                let mut last = -1;
                let mut first = i32::MAX;
                for waypoint_index in 0..Player::waypoint_count() {
                    let number = Player::get_route_waypoint(waypoint_index).number.get();
                    if number > last {
                        last = number;
                    }
                    if number < first {
                        first = number;
                    }
                }
                if object.mark_number.get() == Some(last) || object.mark_number.get() == Some(first)
                {
                    end_waypoint = Some(object.clone());
                }
                if let Some(mark) = Player::get_waypoint(object.waypoint_number.get() - 1)
                    && mark.object_id.get() != ObjectId::none()
                    && let Some(other) = self.object_list().into_iter().find(|other| {
                        other.shown.get() && other.object_id.get() == mark.object_id.get()
                    })
                    && other.system.borrow().is_some()
                {
                    jumpable = true;
                }
            } else if kind == NavMapObjectKind::Objective {
                if let Some(other) = self.find_object(point, true)
                    && !self.is_view_universe()
                    && other.system.borrow().is_some()
                {
                    information = true;
                    jumpable = true;
                }
            } else if kind == NavMapObjectKind::Solar {
                information = true;
                if !self.is_view_universe() && object.system.borrow().is_some() {
                    jumpable = true;
                }
            }
            if (kind == NavMapObjectKind::Waypoint || kind == NavMapObjectKind::Objective)
                && self
                    .find_object(point, true)
                    .is_some_and(|other| other.kind.get() == NavMapObjectKind::Solar)
            {
                information = true;
            }
        }
        if self.is_view_universe() && !information {
            return;
        }
        let mut zone = false;
        if !information
            && Self::find_zone(
                &self.shown_system(),
                point / self.nav_map_scale.get(),
                false,
                true,
            )
            .is_some()
        {
            information = true;
            zone = true;
        }

        self.popup_system_point.set(point);
        self.popup_window_point.set(place);
        self.zoom_target_across.set(across);
        self.zoom_target_down.set(down);
        self.popup_open.set(true);
        controls.popup_bridge.show();
        place += controls
            .popup_bridge
            .window_control_base()
            .hardpoint_transform
            .get()
            .translation;
        controls.popup_bridge.set_model_offset(place);
        if self.is_view_zoomed() {
            controls.zoom_out_button.set_shown(!jumpable);
        } else {
            controls.zoom_in_button.set_shown(!jumpable);
        }

        let full = Player::get_last_waypoint_number() >= Player::MAX_WAYPOINTS;
        let mut selectable = false;
        if information || end_waypoint.is_some() {
            selectable = true;
            if self.is_view_universe() || Player::is_docked() {
                selectable = false;
            }
            if self.shown_system().get_id() != Player::system() {
                selectable = false;
            }
            if self.view.get() == NavMapView::System
                && end_waypoint.is_none()
                && let Some(object) = &object
                && self.nav_map_scale.get() * object.radius.get() < 700.0
            {
                selectable = false;
            }
            if end_waypoint
                .as_ref()
                .is_some_and(|end_waypoint| end_waypoint.mark_number.get() != Some(1))
            {
                selectable = false;
            }
        }
        controls
            .clear_waypoint_button
            .set_shown(end_waypoint.is_some() && !self.is_view_universe());
        controls.info_button.set_shown(information);
        let mission = Player::get_objective_count() > 0 && Player::has_mission_text();
        if zone {
            selectable = false;
            information = false;
        }
        let blocked =
            full || end_waypoint.is_some() || self.is_view_universe() || waypoint || mission;
        controls
            .set_waypoint_button
            .set_shown(!(blocked || information));
        controls.best_path_button.set_shown(!blocked);
        controls.jump_to_system_button.set_shown(jumpable);
        controls.select_object_button.set_shown(selectable);
        InterfaceSound::play_or_restart(InterfaceSoundId::NavMapSubMenu);
    }
    fn show_information(&self, object: &Rc<NeuroNetNavMapNavMapObject>) {
        self.refresh_visit(object);
        let mut visit = VisitState::default();
        Player::get_visited_state(object.visit_id(), &mut visit);
        visit |= object.visit.get();
        self.show_information_panel(
            object.name_ids.get(),
            object.infocard_ids.get(),
            visit,
            self.get_object_base(object.object_id.get()),
        );
    }
    fn show_zone_information(&self, point: Vector) {
        if let Some(zone) = Self::find_zone(
            &self.shown_system(),
            point / self.nav_map_scale.get(),
            false,
            true,
        ) {
            self.show_information_panel(
                zone.get_name(),
                zone.get_ids_info(),
                Self::get_zone_visit(&zone),
                BaseId::none(),
            );
        }
    }
    fn show_information_panel(
        &self,
        title: StringId,
        infocard_ids: StringId,
        visit: VisitState,
        base: BaseId,
    ) {
        if title == StringId::None && infocard_ids == StringId::None {
            return;
        }

        let list = styled_list(TextStyle::Heading);
        if title != StringId::None {
            let text = to_upper_invariant(&ResourceStrings::load(title, NeuroNet::BUFFER_SIZE));
            read_rich_text(&list, &(text + "\n\n"));
        }
        append_style(&list, TextStyle::Text);
        if infocard_ids != StringId::None {
            RichText::read_infocard(infocard_ids, &list);
            let mut entry = None;
            InfocardMap::find(infocard_ids, &mut entry);
            if let Some(entry) = entry {
                if base != BaseId::none() {
                    let goods =
                        visit.contains(VisitState::Commodities) && entry.trades_goods.get() != 0;
                    let equipment =
                        visit.contains(VisitState::Equipment) && entry.trades_equipment.get() != 0;
                    let ships = visit.contains(VisitState::Ships) && entry.trades_ships.get() != 0;
                    NeuroNetHelp::append_base_trade(&list, base, goods, equipment, ships);
                }
                if visit.contains(VisitState::Infocard) && entry.infocard.get() != StringId::None {
                    read_rich_text(&list, RichText::PARAGRAPH);
                    RichText::read_infocard(entry.infocard.get(), &list);
                }
            }
        }
        let controls = self.controls();
        controls.infocard.show();
        controls.close_infocard_button.show();
        controls.close_infocard_text.show();
        Self::set_rich_text(&controls.infocard, &list);
        self.previous_mode.set(Self::map_mode());
        self.set_mode(NavMapMode::Infocard);
        Self::house_labels(&controls, true);
        self.close_popup();
        list.delete();
    }
    fn get_object_base(&self, id: ObjectId) -> BaseId {
        let system_object = UniverseStarSystemSystemObject::new();
        let shown_system = self.shown_system();
        for object_index in 0..shown_system.get_object_count() {
            if shown_system.get_object(object_index as i32, &system_object)
                && ObjectId::from_nickname(Some(&system_object.nickname.borrow())) == id
            {
                return system_object.base_id.get();
            }
        }
        BaseId::none()
    }
    fn find_object(
        &self,
        point: Vector,
        solars_only: bool,
    ) -> Option<Rc<NeuroNetNavMapNavMapObject>> {
        let objects = self.objects.borrow();
        for object in objects.iter() {
            let kind = object.kind.get();
            let is_mark = kind == NavMapObjectKind::Waypoint || kind == NavMapObjectKind::Objective;
            if solars_only && is_mark {
                continue;
            }
            if !object.shown.get() {
                continue;
            }
            let delta_x = point.x - object.position.get().x;
            let delta_z = point.z - object.position.get().z;
            let distance = delta_x * delta_x + delta_z * delta_z;
            let mut reach = object.radius.get();
            if object.r#type.get() == ObjectType::Sun {
                reach *= 1.5;
            }
            if kind != NavMapObjectKind::Player && !is_mark {
                reach *= self.nav_map_scale.get();
            } else {
                reach = Self::zoomed_reach(reach, self.zoom.get());
            }
            reach *= 1.05;
            if distance <= reach * reach {
                return Some(object.clone());
            }
        }
        None
    }
    fn find_group_member(&self, point: Vector) -> i32 {
        if GameMode::is_single_player() {
            return -1;
        }
        let reach = Self::zoomed_reach(self.marker_radius, self.zoom.get()) * 1.05;
        let reach_squared = reach * reach;
        let shown_system = self.shown_system().get_id();
        Self::with_static_group_positions(|positions| {
            positions
                .borrow()
                .iter()
                .find(|member| {
                    member.system == shown_system
                        && (point - member.position * self.nav_map_scale.get()).magnitude_squared()
                            <= reach_squared
                })
                .map_or(-1, |member| member.reputation)
        })
    }
    fn place_objects(&self) {
        let frame = self.get_frame();
        for object in self.object_list() {
            let kind = object.kind.get();
            if kind == NavMapObjectKind::Solar && !self.shown_types.contains(object.r#type.get()) {
                continue;
            }

            let mut position = object.position.get();
            if kind == NavMapObjectKind::Player {
                let held = self.marker_held.replace(false);
                if position.x > Self::MAP_REACH {
                    position.x = Self::MAP_REACH;
                    self.marker_held.set(true);
                    object.angle.set(0.0);
                }
                if position.x < -Self::MAP_REACH {
                    position.x = -Self::MAP_REACH;
                    self.marker_held.set(true);
                    object.angle.set(180.0);
                }
                if position.z > Self::MAP_REACH {
                    position.z = Self::MAP_REACH;
                    self.marker_held.set(true);
                    object.angle.set(270.0);
                }
                if position.z < -Self::MAP_REACH {
                    position.z = -Self::MAP_REACH;
                    self.marker_held.set(true);
                    object.angle.set(90.0);
                }
                if held != self.marker_held.get() {
                    object.model.release();
                    Self::load_space_object(
                        &object,
                        if self.marker_held.get() {
                            "NAV_offscreenarrow"
                        } else {
                            "NNM_SM_INFO_POSITION"
                        },
                    );
                }
            } else {
                position.x = position.x.clamp(-Self::MAP_REACH, Self::MAP_REACH);
                position.z = position.z.clamp(-Self::MAP_REACH, Self::MAP_REACH);
            }
            object.position.set(position);

            let mut place = self.to_map(&frame, position);
            place.z = Self::OVERLAY_DEPTH;
            let mut size = object.radius.get();
            if kind != NavMapObjectKind::Player
                && kind != NavMapObjectKind::Waypoint
                && kind != NavMapObjectKind::Objective
            {
                size *= self.nav_map_scale.get();
            } else {
                size = self.shown_marker_reach(size, self.moving.get() && !self.fading.get());
            }
            size = size / (Self::MAP_REACH + Self::MAP_REACH) * frame.size.get().x;
            if object.r#type.get() == ObjectType::Sun {
                size *= 1.2;
            }
            size *= 60.0;
            let mut model_transform = Self::model_transform(&object.model);
            model_transform
                .orientation
                .set_z_rotation(object.angle.get() * (MathConstants::PI / 180.0));
            model_transform.orientation.scale(size);
            Self::set_model_transform(&object.model, model_transform);
            Self::set_model_position(&object.model, place);
            Self::update_model_joints(&object.model);

            self.refresh_visit(&object);
        }
    }
    fn shown_marker_reach(&self, reach: f32, panning: bool) -> f32 {
        Self::marker_reach(
            reach,
            panning,
            self.zoom.get(),
            Self::MAP_REACH,
            self.move_start_reach.get(),
            self.move_delta.get().z,
            self.move_progress.get(),
        )
    }
    fn place_zoomed_map(&self, which: NavMapView, alpha: f32) {
        let zoomed = which == NavMapView::Zoomed;
        let map = if zoomed {
            &self.zoomed_view_map
        } else {
            &self.system_view_map
        };
        let mut position = if zoomed {
            self.zoomed_view_map_position
        } else {
            self.map_model_position
        };
        let zoom = self.zoom.get();
        let size = if zoomed {
            zoom * (1.0 / Self::ZOOMED_SCALE)
        } else {
            zoom * 1.5
        };
        let mut map_transform = Self::model_transform(map);
        map_transform.orientation.m00 = size;
        map_transform.orientation.m11 = size;
        let pan = self.pan.get();
        position += Vector::new(pan.x * zoom, pan.y * zoom, 0.0);
        map_transform.translation = position;
        Self::set_model_transform(map, map_transform);
        map.set_color(Rgba::new_u8_u8_u8_u8(
            0xFF,
            0xFF,
            0xFF,
            FloatConversion::float_to_int(alpha * 255.0) as u8,
        ));
    }
    fn add_route_mark(&self, kind: NavMapObjectKind) -> Option<Rc<NeuroNetNavMapNavMapObject>> {
        let radius = self.route_mark_half_radius + self.route_mark_half_radius;
        self.add_object(NavMapObjectSpec {
            kind,
            r#type: ObjectType::None,
            position: Vector::new(0.0, 0.0, 0.0),
            radius,
            model: "NAV_waypointdiamond",
            ids: Self::IDS_WAYPOINT_MARK,
            infocard_ids: StringId::None,
            angle: 0.0,
            object_id: ObjectId::none(),
            visit: VisitState::default(),
        })
    }
    fn update_route_marks(&self) -> bool {
        let mut changed = false;
        let shown_system = self.shown_system().get_id();
        let count = Player::waypoint_count();
        for waypoint_index in 0..count {
            let known = self.waypoint_marks.borrow()[waypoint_index as usize].clone();
            let mark = match known {
                Some(mark) => mark,
                None => {
                    let Some(mark) = self.add_route_mark(NavMapObjectKind::Waypoint) else {
                        continue;
                    };
                    mark.mark_number.set(Some(waypoint_index + 1));
                    mark.waypoint_number.set(waypoint_index + 1);
                    mark.shown.set(true);
                    mark.model.set_color(InterfaceColors::waypoint());
                    self.waypoint_marks.borrow_mut()[waypoint_index as usize] = Some(mark.clone());
                    mark
                }
            };
            let waypoint = Player::get_waypoint(waypoint_index)
                .filter(|waypoint| waypoint.system_id.get() == shown_system);
            let Some(waypoint) = waypoint else {
                mark.shown.set(false);
                continue;
            };
            let mut mark_number = waypoint.number.get();
            if waypoint_index > 0 && waypoint_index < count - 1 {
                mark_number = 0;
            }
            mark.shown.set(true);
            mark.waypoint_number.set(waypoint.number.get());
            let position = waypoint.position.get() * self.nav_map_scale.get();
            if mark.position.get() != position || mark.mark_number.get() != Some(mark_number) {
                mark.position.set(position);
                mark.mark_number.set(Some(mark_number));
                changed = true;
            }
        }
        for mark in self.waypoint_marks.borrow()[count as usize..]
            .iter()
            .flatten()
        {
            mark.shown.set(false);
        }

        let mut zones_changed = false;
        let count = Player::get_objective_count().min(Player::MAX_WAYPOINTS);
        let mut number = 1;
        for objective_index in 0..count {
            let known = self.objective_marks.borrow()[objective_index as usize].clone();
            let mark = match known {
                Some(mark) => mark,
                None => {
                    let Some(mark) = self.add_route_mark(NavMapObjectKind::Objective) else {
                        continue;
                    };
                    mark.shown.set(false);
                    mark.model.set_color(InterfaceColors::waypoint());
                    self.objective_marks.borrow_mut()[objective_index as usize] =
                        Some(mark.clone());
                    zones_changed = true;
                    mark
                }
            };
            let objective = Player::require_objective(objective_index);
            let kind = objective.state.get().kind;
            if kind == ObjectiveKind::Step {
                mark.mark_number.set(Some(number));
                number += 1;
            } else if kind == ObjectiveKind::Hidden {
                mark.mark_number.set(Some(0));
            } else {
                mark.mark_number.set(None);
            }

            let mut position = Vector::default();
            let mut system = SystemId::none();
            let mut found = objective.get_location(&mut position, &mut system);
            if !found {
                found = self.get_objective_location(objective_index, &mut position, &mut system);
            }
            if !found || system != shown_system {
                mark.shown.set(false);
                continue;
            }
            mark.shown.set(true);
            let place = position * self.nav_map_scale.get();
            if mark.position.get() != place {
                mark.position.set(place);
                changed = true;
                zones_changed = true;
            }
        }
        for mark in self.objective_marks.borrow()[count as usize..]
            .iter()
            .flatten()
        {
            mark.shown.set(false);
        }
        if zones_changed {
            self.collect_objective_zones();
        }

        if Player::waypoint_count() == 0 || !Player::has_mission_text() {
            if Player::waypoint_count() != 0 && self.show_objectives.get() {
                self.show_objectives.set(false);
                self.list_rows();
            } else if Player::has_mission_text() && !self.show_objectives.get() {
                self.show_objectives.set(true);
                self.list_rows();
            }
        }
        if Self::objectives_changed() {
            self.list_rows();
            self.show_mission();
        }
        if self.listed_waypoint_count.get() != Player::waypoint_count() {
            self.listed_waypoint_count.set(Player::waypoint_count());
            self.update_route_buttons();
            self.list_rows();
            self.update_jumps();
        }
        changed
    }
    fn update_pulse(&self) {
        let delta_time = FrameTiming::get_delta() as f32;
        self.unlit_pick_time
            .set(self.unlit_pick_time.get() - delta_time);
        if self.unlit_pick_time.get() <= 0.0 {
            self.unlit_pick_time
                .set(self.unlit_pick_time.get() + (GameRandom::next(2000) + 100) as f32 * 0.001);
            self.unlit_system_index
                .set(GameRandom::next(self.objects.borrow().len() as i32 * 3));
        }
        for (object_index, object) in self.objects.borrow().iter().enumerate() {
            if object.shown.get() && object.kind.get() == NavMapObjectKind::Solar {
                let mut pulse = object.pulse.get() + delta_time * object.pulse_speed.get();
                while pulse > 1.0 {
                    pulse -= 1.0;
                }
                object.pulse.set(pulse);
                let mut wave = if pulse < 0.5 { pulse } else { 1.0 - pulse };
                wave += wave;
                object.radius.set(1000.0 * wave + object.base_radius.get());
                let level = FloatConversion::float_to_int(wave * 64.0);
                let mut alpha = level * 4;
                if alpha > 255 {
                    alpha = 255;
                }
                let value = FloatConversion::float_to_int(level as f32 + 191.0);
                if self.unlit_system_index.get() != object_index as i32 {
                    alpha = 255;
                }
                object.set_pulse_color(value, alpha);
            }
        }
    }
    fn update_jumps(&self) {
        if !self.is_view_universe() {
            return;
        }
        self.jumps.borrow_mut().clear();
        let objects = self.object_list();
        let is_shown_sun = |object: &Rc<NeuroNetNavMapNavMapObject>| {
            object.shown.get() && object.r#type.get() == ObjectType::Sun
        };
        for object in &objects {
            if !is_shown_sun(object) {
                continue;
            }
            let system = object.required_system();
            for connection_index in 0..system.get_connection_count() {
                let connection = UniverseStarSystemConnection::new();
                system.get_connection(connection_index, &connection);
                let mut state = VisitState::default();
                Player::get_visited_state(connection.gate.get().value, &mut state);
                state |= connection.visit.get();
                if !state.contains(VisitState::Seen) {
                    continue;
                }
                for destination in &objects {
                    if is_shown_sun(destination)
                        && destination.required_system().get_id()
                            == connection.destination_system.get()
                    {
                        self.add_jump(object.clone(), destination.clone());
                    }
                }
            }
        }
    }
    fn on_objective_route(&self, object: &Rc<NeuroNetNavMapNavMapObject>) -> bool {
        if Self::is_player_system(object) {
            return true;
        }
        let system = object
            .system
            .borrow()
            .as_ref()
            .map(|system| system.get_id());
        (0..Player::get_objective_count()).any(|objective_index| {
            self.get_objective_system(objective_index)
                .map(|system| system.get_id())
                == system
        })
    }
    fn add_jump(
        &self,
        from: Rc<NeuroNetNavMapNavMapObject>,
        destination: Rc<NeuroNetNavMapNavMapObject>,
    ) {
        let known = self.jumps.borrow().iter().any(|existing| {
            (Rc::ptr_eq(&existing.from, &from) && Rc::ptr_eq(&existing.destination, &destination))
                || (Rc::ptr_eq(&existing.from, &destination)
                    && Rc::ptr_eq(&existing.destination, &from))
        });
        if known {
            return;
        }
        let route = if self.on_objective_route(&from) && self.on_objective_route(&destination) {
            JumpRoute::Objectives
        } else if Self::on_waypoint_route(&from) && Self::on_waypoint_route(&destination) {
            JumpRoute::Waypoints
        } else {
            JumpRoute::None
        };
        self.jumps
            .borrow_mut()
            .push(NeuroNetNavMapNavMapJump::new(from, destination, route));
    }
    fn get_objective_system(&self, objective: i32) -> Option<Rc<dyn UniverseStarSystem>> {
        let mut next = Player::require_objective(objective)
            .text
            .arguments
            .borrow()
            .clone();
        while let Some(text_value) = next {
            match text_value.r#type.get() {
                FormattedArgumentType::Base => {
                    let base = BaseId::new(text_value.number.get());
                    let mut position = Vector::default();
                    let found = Self::systems()
                        .find(|system| Self::find_docking_object(system, base, &mut position));
                    if found.is_some() {
                        return found;
                    }
                }
                FormattedArgumentType::NavigationMarker => {
                    return Universe::get_system(text_value.required_marker().system.get());
                }
                FormattedArgumentType::System => {
                    return Universe::get_system(SystemId::new(text_value.number.get()));
                }
                _ => {}
            }
            next = text_value.next.borrow().clone();
        }
        None
    }
    fn get_objective_location(
        &self,
        objective: i32,
        position: &mut Vector,
        system: &mut SystemId,
    ) -> bool {
        let key = Player::get_objective_hash(objective);
        if key == self.cached_objective_hash.get() {
            *position = self.cached_objective_position.get();
            *system = self.cached_objective_system.get();
            return true;
        }

        let mut named = false;
        let mut next = Player::require_objective(objective)
            .text
            .arguments
            .borrow()
            .clone();
        while let Some(text_value) = next {
            match text_value.r#type.get() {
                FormattedArgumentType::Base => {
                    let base = BaseId::new(text_value.number.get());
                    let mut candidate = if named {
                        Universe::get_system(*system)
                    } else {
                        None
                    };
                    if !candidate.as_ref().is_some_and(|candidate| {
                        Self::find_docking_object(candidate, base, position)
                    }) {
                        candidate = Self::systems()
                            .find(|candidate| Self::find_docking_object(candidate, base, position));
                    }
                    if let Some(candidate) = candidate {
                        *system = candidate.get_id();
                        self.cached_objective_position.set(*position);
                        self.cached_objective_system.set(*system);
                        self.cached_objective_hash.set(key);
                        return true;
                    }
                }
                FormattedArgumentType::NavigationMarker => {
                    let marker = text_value.required_marker();
                    *system = marker.system.get();
                    *position = marker.position.get();
                    self.cached_objective_position.set(marker.position.get());
                    self.cached_objective_system.set(*system);
                    self.cached_objective_hash.set(key);
                    return true;
                }
                FormattedArgumentType::System => {
                    named = true;
                    *system = SystemId::new(text_value.number.get());
                }
                _ => {}
            }
            next = text_value.next.borrow().clone();
        }
        false
    }
    fn collect_objective_zones(&self) {
        self.zone_shape_recount_time.set(Self::RECOUNT_TIME);
        let mut zones = Vec::new();
        for objective_index in 0..Player::get_objective_count() {
            let mut next = Player::require_objective(objective_index)
                .text
                .arguments
                .borrow()
                .clone();
            while let Some(text_value) = next {
                if text_value.r#type.get() == FormattedArgumentType::Zone {
                    zones.push(text_value.number.get());
                }
                next = text_value.next.borrow().clone();
            }
        }
        let none = zones.is_empty();
        *self.objective_zones.borrow_mut() = zones;
        if !self.is_view_universe() && !self.moving.get() {
            self.controls().mission_button.set_shown(!none);
            if none && Self::map_mode() == NavMapMode::Missions {
                self.set_mode(NavMapMode::Physical);
            }
        }
    }
    fn collect_zones(&self) {
        self.shown_field_count.set(0);
        self.field_recount_time.set(Self::RECOUNT_TIME);
        let mut nebulae = Vec::new();
        let mut textured = Vec::new();
        let mut exclusions = Vec::new();
        for entry in self.shown_system().get_zones() {
            let properties = entry.zone.get_properties();
            if properties.intersects(ZoneProperties::Nebula)
                && !properties.intersects(ZoneProperties::Exclusion)
            {
                nebulae.push(entry.zone.clone());
            }
            if !properties.intersects(ZoneProperties::Nebula | ZoneProperties::Exclusion)
                && properties.intersects(ZoneProperties::Density)
            {
                textured.push(entry.zone.clone());
            }
            if properties.intersects(ZoneProperties::Exclusion) {
                exclusions.push(entry.zone.clone());
            }
        }
        textured.sort_by_key(|zone| zone.get_properties().0 & ZoneProperties::Density.0);
        let mut zones = nebulae;
        zones.extend(textured);
        zones.extend(exclusions);
        *self.field_zones.borrow_mut() = zones;
    }
    fn has_visited_system(&self) -> bool {
        let system_object = UniverseStarSystemSystemObject::new();
        let shown_system = self.shown_system();
        for object_index in 0..shown_system.get_object_count() {
            if !shown_system.get_object(object_index as i32, &system_object) {
                continue;
            }
            let solar = Archetype::get_solar(system_object.archetype_id.get());
            if solar.is_some_and(|solar| {
                matches!(
                    solar.archetype_root_base().r#type.get(),
                    ObjectType::TradelaneRing | ObjectType::Sun
                )
            }) {
                continue;
            }
            let mut state = VisitState::default();
            Player::get_visited_state(
                NicknameId::create(Some(&system_object.nickname.borrow())),
                &mut state,
            );
            state |= system_object.visit.get();
            if state.contains(VisitState::Seen) {
                return true;
            }
        }
        self.field_zones
            .borrow()
            .iter()
            .any(|zone| Self::get_zone_visit(zone).contains(VisitState::Seen))
    }
    fn show_mission(&self) {
        let controls = self.controls();
        let abort = [controls.abort_button.clone(), controls.abort_text.clone()];
        let mission_text_visible = &controls.mission_text.window3_d_base().visible;
        let Some(first) = Player::get_objectives() else {
            Self::set_hidden_read_only_span_bool(&abort, true);
            controls.mission_title.replace_text(Some(" "));
            mission_text_visible.set(false);
            Self::set_rich_text_text(&controls.mission_text, " ");
            return;
        };
        let mut text = String::new();
        first.title.format(&mut text, NeuroNet::BUFFER_SIZE);
        controls.mission_title.replace_text(Some(&text));
        first.text.format(&mut text, NeuroNet::BUFFER_SIZE);
        mission_text_visible.set(true);
        Self::set_rich_text_text(&controls.mission_text, &text);
        let mission = Player::get_objectives();
        let hide = mission.is_none_or(|mission| mission.mission_type.get() == MissionKind::Story);
        Self::set_hidden_read_only_span_bool(&abort, hide);
    }
    fn show_abort_question(&self) {
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[controls.abort_button.clone(), controls.abort_text.clone()],
            true,
        );
        let Some(first) = Player::get_objectives() else {
            return;
        };
        let mut text = String::new();
        first.title.format(&mut text, NeuroNet::BUFFER_SIZE);
        text.push_str("\n\n");
        text.push_str(&ResourceStrings::load(
            if GameMode::is_single_player() {
                Self::IDS_ABORT_SINGLE
            } else {
                Self::IDS_ABORT_MULTI
            },
            NeuroNet::BUFFER_SIZE,
        ));
        controls.mission_text.window3_d_base().visible.set(true);
        Self::set_rich_text_text(&controls.mission_text, &text);
        Self::set_hidden_read_only_span_bool(
            &[
                controls.abort_yes_button.clone(),
                controls.abort_yes_text.clone(),
                controls.abort_no_button.clone(),
                controls.abort_no_text.clone(),
            ],
            false,
        );
    }
    fn abort_mission(&self) {
        let controls = self.controls();
        Self::set_hidden_read_only_span_bool(
            &[
                controls.abort_yes_button.clone(),
                controls.abort_yes_text.clone(),
                controls.abort_no_button.clone(),
                controls.abort_no_text.clone(),
            ],
            true,
        );
        Self::set_rich_text_text(&controls.mission_text, "");
        controls.mission_text.window3_d_base().visible.set(false);
        for row in &controls.row_texts {
            row.replace_text(Some(""));
        }
        controls.row_scroll.window3_d_base().active.set(false);

        let mission = Player::get_objectives();
        if mission.is_none_or(|mission| mission.mission_type.get() == MissionKind::Story) {
            return;
        }
        ClientMain::server().abort_mission(Player::client_id());
        NeuroNetStoryStar::clear_objectives();
        if self.is_briefing_map.get() {
            MissionBriefing::set_done();
            self.handle_command(WindowCommand::Hide, None, 0);
        } else {
            NeuroNet::close_window();
        }
    }
    fn list_rows(&self) {
        Self::set_objectives_changed(false);
        let controls = self.controls();
        let mut buffer = String::new();
        let mut row = 0;
        let mut listed = 0;
        let limit_scroll = |listed: i32| {
            controls.row_scroll.set_scroll_range(0, listed - 1);
            controls
                .row_scroll
                .window3_d_base()
                .active
                .set(listed > Self::INFO_ROW_COUNT);
            if self.first_row_entry.get() >= listed {
                self.first_row_entry.set(0);
            }
        };
        let row_count = Self::INFO_ROW_COUNT as usize;
        if !self.show_objectives.get() {
            listed = Player::waypoint_count();
            limit_scroll(listed);
            for waypoint_index in self.first_row_entry.get()..listed {
                if row >= row_count {
                    break;
                }
                let mut text = String::new();
                if let Some(waypoint) = Player::get_waypoint(waypoint_index) {
                    let format =
                        ResourceStrings::load(Self::IDS_WAYPOINT_NUMBER, NeuroNet::BUFFER_SIZE);
                    text = ResourceFormat::format_wide(&format, &[waypoint.number.get().into()]);
                    let mut square = String::new();
                    Self::get_grid_square(waypoint.position.get(), &mut square);
                    if let Some(system) = Universe::get_system(waypoint.system_id.get()) {
                        let format =
                            ResourceStrings::load(Self::IDS_WAYPOINT_SYSTEM, NeuroNet::BUFFER_SIZE);
                        let name = ResourceStrings::load(system.get_name(), 256);
                        text.push('\n');
                        text.push_str(&ResourceFormat::format_wide(&format, &[(&name).into()]));
                    }
                    text.push('\n');
                    text.push_str(&square);
                }
                controls.row_texts[row].replace_text(Some(&text));
                Self::set_text_color(
                    &controls.row_texts[row],
                    InterfaceColors::light_blue(),
                    true,
                );
                controls.row_texts[row].show();
                controls.row_frames[row].show();
                row += 1;
            }
            if row >= row_count {
                return;
            }
        } else {
            let count = Player::get_objective_count();
            let mut number = 1;
            for objective_index in 0..count * 5 {
                let Some(objective) = Player::get_objective(objective_index) else {
                    continue;
                };
                let kind = objective.state.get().kind;
                if kind != ObjectiveKind::Hidden {
                    listed += 1;
                }
                if objective_index < self.first_row_entry.get() {
                    if kind == ObjectiveKind::Step {
                        number += 1;
                    }
                    continue;
                }
                if kind == ObjectiveKind::Hidden || row >= row_count {
                    continue;
                }
                let mut text = if kind == ObjectiveKind::Step {
                    let format =
                        ResourceStrings::load(Self::IDS_OBJECTIVE_STEP, NeuroNet::BUFFER_SIZE);
                    let text = ResourceFormat::format_wide(&format, &[number.into()]);
                    number += 1;
                    text
                } else {
                    ResourceStrings::load(Self::IDS_OBJECTIVE, NeuroNet::BUFFER_SIZE)
                };
                objective.text.format(&mut buffer, NeuroNet::BUFFER_SIZE);
                text.push_str(&buffer);
                controls.row_texts[row].replace_text(Some(&text));
                controls.row_texts[row].show();
                controls.row_frames[row].show();
                row += 1;
            }
        }
        for row in row..row_count {
            controls.row_texts[row].hide();
            controls.row_frames[row].hide();
        }
        if self.show_objectives.get() {
            limit_scroll(listed);
        }
    }
    fn place_grid_labels(&self) {
        let mut from_scale = 1.0;
        let mut to_scale = 1.0;
        let mut progress = 0.0;
        let mut from_x = 0.0;
        let mut to_x = 0.0;
        let mut from_y = 0.0;
        let mut to_y = 0.0;
        if self.moving.get() {
            let move_delta = self.move_delta.get();
            progress = self.move_progress.get();
            if self.is_view_zoomed() {
                from_x = 0.027 - move_delta.x;
                from_y = -0.0115 - move_delta.y;
                from_scale = Self::ZOOMED_SCALE;
            } else {
                to_x = move_delta.x + 0.027;
                to_y = move_delta.y - 0.0115;
                from_x = 0.027;
                from_y = -0.0115;
                to_scale = Self::ZOOMED_SCALE;
            }
        } else if self.is_view_zoomed() {
            from_x = self.pan.get().x + 0.027;
            from_y = self.pan.get().y - 0.0115;
            from_scale = Self::ZOOMED_SCALE;
            to_scale = Self::ZOOMED_SCALE;
        }

        let controls = self.controls();
        for (column_index, label) in controls.grid_columns.iter().enumerate() {
            let step = column_index as f32 * 0.07;
            let from = (from_x + step - 0.279) * from_scale;
            let column_x = ((step + to_x - 0.279) * to_scale - from) * progress + from;
            if column_x > 0.23 || column_x < -0.31 {
                label.hide();
            } else {
                label.show();
                label.set_model_offset(Vector::new(column_x, -0.294, 0.0));
            }
        }
        for (row_index, label) in controls.grid_rows.iter().enumerate() {
            let step = 0.252 - row_index as f32 * 0.07;
            let from = (from_y + step) * from_scale;
            let row_y = ((step + to_y) * to_scale - from) * progress + from;
            if row_y > 0.274 || row_y < -0.257 {
                label.hide();
            } else {
                label.show();
                label.set_model_offset(Vector::new(-0.309, row_y, 0.0));
            }
        }
    }
    fn update_panels(&self) {
        if IButtonMover::is_active(self) {
            return;
        }
        let controls = self.controls();
        let buttons = [
            &controls.clear_waypoints_button,
            &controls.clear_waypoints_text,
            &controls.abort_button,
            &controls.abort_text,
            &controls.abort_yes_button,
            &controls.abort_yes_text,
            &controls.abort_no_button,
            &controls.abort_no_text,
        ];
        let shown = buttons
            .iter()
            .any(|button| button.window3_d_base().visible.get())
            || controls
                .row_frames
                .iter()
                .any(|frame| frame.window3_d_base().visible.get())
            || controls
                .row_texts
                .iter()
                .any(|text| text.window3_d_base().visible.get())
            || controls.mission_text.window3_d_base().visible.get();
        if shown != self.panels_shown.get() {
            self.slide_panels(shown);
        }
    }
    fn slide_panels(&self, shown: bool) {
        if shown == self.panels_shown.get() {
            return;
        }
        InterfaceSound::play_or_restart(InterfaceSoundId::NavMapExpand);
        IButtonMover::begin(self, 0.4);
        self.panels_shown.set(shown);

        let controls = self.controls();
        let slides: [(Rc<dyn WindowControl>, Vector, Vector); 19] = [
            (
                controls.left_window.clone(),
                Vector::new(1.045, -0.23, -0.22),
                Vector::new(0.657, -0.23, -0.22),
            ),
            (
                controls.right_window.clone(),
                Vector::new(0.19, -0.23, -0.22),
                Vector::new(0.585, -0.23, -0.22),
            ),
            (
                controls.clear_waypoints_button.clone(),
                Vector::new(Self::PANEL_RIGHT - 0.516, -0.237, 0.0),
                Vector::new(-0.516, -0.237, 0.0),
            ),
            (
                controls.clear_waypoints_text.clone(),
                Vector::new(Self::PANEL_RIGHT - 0.659, -0.209, 0.0),
                Vector::new(-0.659, -0.209, 0.0),
            ),
            (
                controls.mission_text.clone(),
                Vector::new(Self::PANEL_LEFT + 0.93, -0.06, 0.0),
                Vector::new(0.93 - 0.033, -0.06, 0.0),
            ),
            (
                controls.mission_title.clone(),
                Vector::new(Self::PANEL_LEFT + 0.36, 0.256, 0.0),
                Vector::new(0.36 - 0.033, 0.256, 0.0),
            ),
            (
                controls.abort_button.clone(),
                Vector::new(Self::PANEL_LEFT + 0.53, -0.23, 0.0),
                Vector::new(0.53 - 0.033, -0.23, 0.0),
            ),
            (
                controls.abort_text.clone(),
                Vector::new(Self::PANEL_LEFT + 0.397, -0.206, 0.0),
                Vector::new(0.397 - 0.033, -0.206, 0.0),
            ),
            (
                controls.abort_yes_button.clone(),
                Vector::new(Self::PANEL_LEFT + 0.447, -0.23, 0.0),
                Vector::new(0.447 - 0.033, -0.23, 0.0),
            ),
            (
                controls.abort_yes_text.clone(),
                Vector::new(Self::PANEL_LEFT + 0.381, -0.206, 0.0),
                Vector::new(0.381 - 0.033, -0.206, 0.0),
            ),
            (
                controls.abort_no_button.clone(),
                Vector::new(Self::PANEL_LEFT + 0.617, -0.23, 0.0),
                Vector::new(0.617 - 0.033, -0.23, 0.0),
            ),
            (
                controls.abort_no_text.clone(),
                Vector::new(Self::PANEL_LEFT + 0.55, -0.206, 0.0),
                Vector::new(0.55 - 0.033, -0.206, 0.0),
            ),
            (
                controls.row_frames[0].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.547, 0.181, 0.0),
                Vector::new(0.03 - 0.547, 0.181, 0.0),
            ),
            (
                controls.row_frames[1].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.547, 0.046, 0.0),
                Vector::new(0.03 - 0.547, 0.046, 0.0),
            ),
            (
                controls.row_frames[2].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.547, -0.089, 0.0),
                Vector::new(0.03 - 0.547, -0.089, 0.0),
            ),
            (
                controls.row_scroll.clone(),
                Vector::new(Self::PANEL_RIGHT + 0.3261, -0.058, 0.0),
                Vector::new(0.3261, -0.058, 0.0),
            ),
            (
                controls.row_texts[0].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.686, Self::ROW_TEXT_Y[0], 0.0),
                Vector::new(0.03 - 0.686, Self::ROW_TEXT_Y[0], 0.0),
            ),
            (
                controls.row_texts[1].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.686, Self::ROW_TEXT_Y[1], 0.0),
                Vector::new(0.03 - 0.686, Self::ROW_TEXT_Y[1], 0.0),
            ),
            (
                controls.row_texts[2].clone(),
                Vector::new(Self::PANEL_RIGHT - 0.686, Self::ROW_TEXT_Y[2], 0.0),
                Vector::new(0.03 - 0.686, Self::ROW_TEXT_Y[2], 0.0),
            ),
        ];
        for (window, out, inside) in &slides {
            if shown {
                IButtonMover::add(self, window, *out, *inside);
            } else {
                IButtonMover::add(self, window, *inside, *out);
            }
        }
    }
    fn build_list(&self) {
        if self.list_built.get() {
            return;
        }
        self.list_built.set(true);
        let mut entries = Vec::new();
        let mut entry_names = Vec::new();
        let mut entry_system_names = Vec::new();
        for system in Self::systems() {
            let mut state = VisitState::default();
            Player::get_visited_state(system.get_id().value, &mut state);
            state |= system.get_visit();
            if !state.contains(VisitState::Seen) {
                continue;
            }
            entry_system_names.push(WString::new_text(Some(&ResourceStrings::load(
                system.get_name(),
                NeuroNet::BUFFER_SIZE,
            ))));

            let system_object = UniverseStarSystemSystemObject::new();
            for object_index in 0..system.get_object_count() {
                if !system.get_object(object_index as i32, &system_object)
                    || system_object.base_id.get() == BaseId::none()
                {
                    continue;
                }
                let mut visit = VisitState::default();
                Player::get_visited_state(
                    NicknameId::create(Some(&system_object.nickname.borrow())),
                    &mut visit,
                );
                visit |= system_object.visit.get();
                if !visit.contains(VisitState::Seen) {
                    continue;
                }
                if !Self::is_listed_name(system_object.ids_name.get()) {
                    continue;
                }
                entries.push(Rc::new_cyclic(|this| NeuroNetNavMapNavMapEntry {
                    this: this.clone(),
                    system_id: system.get_id(),
                    position: system_object.position.get(),
                    name_index: entry_names.len() as i32,
                    system_name_index: entry_system_names.len() as i32 - 1,
                }));
                entry_names.push(WString::new_text(Some(&ResourceStrings::load(
                    system_object.ids_name.get(),
                    NeuroNet::BUFFER_SIZE,
                ))));
            }
        }
        *self.entries.borrow_mut() = entries;
        *self.entry_names.borrow_mut() = entry_names;
        *self.entry_system_names.borrow_mut() = entry_system_names;
        self.sort_list(true);
    }
    fn sort_list(&self, sort_by_name: bool) {
        self.list_sorted_by_name.set(sort_by_name);
        let names = self.entry_names.borrow();
        let system_names = self.entry_system_names.borrow();
        let compare = |names: &[Rc<WString>], left: i32, right: i32| {
            let left = names[left as usize].value.borrow();
            let right = names[right as usize].value.borrow();
            AsciiLowerCaseComparer::compare(
                left.as_deref().unwrap_or(""),
                right.as_deref().unwrap_or(""),
            )
        };
        self.entries.borrow_mut().sort_by(|left, right| {
            let mut order = 0;
            if !sort_by_name {
                order = compare(
                    &system_names,
                    left.system_name_index,
                    right.system_name_index,
                );
            }
            if order == 0 {
                order = compare(&names, left.name_index, right.name_index);
            }
            order.cmp(&0)
        });
    }
    fn list_entries(&self) {
        let controls = self.controls();
        let entries = self.entries.borrow().clone();
        for row_index in 0..Self::LIST_ROW_COUNT as usize {
            let name_text = &controls.list_name_texts[row_index];
            let system_text = &controls.list_system_texts[row_index];
            let Some(entry) = entries.get(self.first_list_entry.get() as usize + row_index) else {
                name_text.hide();
                system_text.hide();
                continue;
            };
            name_text.show();
            system_text.show();
            let name = self.entry_names.borrow()[entry.name_index as usize]
                .value
                .borrow()
                .clone();
            let system_name = self.entry_system_names.borrow()[entry.system_name_index as usize]
                .value
                .borrow()
                .clone();
            name_text.replace_text(name.as_deref());
            system_text.replace_text(system_name.as_deref());
        }
        let extra = entries.len() as i32 - Self::LIST_ROW_COUNT;
        let scroll = controls.list_scroll.window3_d_base();
        scroll.active.set(extra > 0);
        scroll.visible.set(extra > 0);
        if extra > 0 {
            controls.list_scroll.set_scroll_range(0, extra);
        }
    }
    pub fn get_frame(&self) -> Rc<NeuroNetNavMapMapFrame> {
        let frame = NeuroNetNavMapMapFrame::new();
        let half = self.map_size * 0.5;
        let zoom = self.zoom.get();
        frame
            .corner
            .set(-half - half * (zoom - 1.0) + self.pan.get() * zoom);
        frame.size.set(self.map_size * zoom);
        frame
    }
    pub fn to_map(&self, frame: &Rc<NeuroNetNavMapMapFrame>, point: Vector) -> Vector {
        let across = (point.x + Self::MAP_REACH) / (Self::MAP_REACH + Self::MAP_REACH);
        let down = 1.0 - (point.z + Self::MAP_REACH) / (Self::MAP_REACH + Self::MAP_REACH);
        let size = frame.size.get();
        frame.corner.get() + Vector::new(size.x * across, size.y * down, size.z)
    }
    fn draw_jumps(&self) {
        Self::set_overlay_transform(Matrix3::identity(), 0.0);
        Self::set_overlay_states();
        OpenGl::begin(PrimitiveMode::Triangles);
        let mut edge = InterfaceColors::waypoint();
        edge.a = 0;
        let jumps = self.jumps.borrow().clone();
        for jump in &jumps {
            let from = jump.from.model.get_position();
            let destination = jump.destination.model.get_position();
            if jump.route.get() == JumpRoute::None {
                Self::draw_band(
                    from,
                    destination,
                    Rgba::new_u8_u8_u8_u8(0x00, 0x40, 0x80, 0xFF),
                    Rgba::new_u8_u8_u8_u8(0x00, 0x10, 0x20, 0x00),
                    0.005,
                    false,
                );
            } else {
                Self::draw_band(
                    from,
                    destination,
                    InterfaceColors::waypoint(),
                    edge,
                    0.005,
                    false,
                );
            }
        }
        OpenGl::end();
    }
    fn draw_routes(&self) {
        if !self.drawn.get() || self.is_view_universe() {
            return;
        }
        Self::set_overlay_transform(Matrix3::identity(), 0.0);
        Self::set_overlay_states();
        OpenGl::bind_texture(
            Required::require(self.waypath_shape.borrow().as_ref()).get_pipeline_handle(0),
        );
        OpenGl::color3ub(0xFF, 0xFF, 0xFF);
        OpenGl::begin(PrimitiveMode::Triangles);
        let mut edge = InterfaceColors::waypoint();
        edge.a = 0;
        let player_marker = self.player_marker.borrow().clone();
        let routes = [
            (&self.waypoint_marks, Player::waypoint_count(), true, 0.0035),
            (
                &self.objective_marks,
                Player::get_objective_count().min(Player::MAX_WAYPOINTS),
                false,
                0.005,
            ),
        ];
        for (marks, count, player_system_only, width) in routes {
            let marks = marks.borrow().clone();
            let is_shown = |mark: &&Rc<NeuroNetNavMapNavMapObject>| mark.shown.get();
            for mark_index in -1..count - 1 {
                let start = if mark_index == -1 {
                    if player_system_only && Player::system() != self.shown_system().get_id() {
                        continue;
                    }
                    player_marker.as_ref()
                } else {
                    marks[mark_index as usize].as_ref().filter(is_shown)
                };
                let end = marks[(mark_index + 1) as usize].as_ref().filter(is_shown);
                if let (Some(start), Some(end)) = (start, end) {
                    Self::draw_band(
                        start.model.get_position(),
                        end.model.get_position(),
                        InterfaceColors::waypoint(),
                        edge,
                        width,
                        true,
                    );
                }
            }
        }
        OpenGl::end();
    }
    fn draw_lanes(&self) {
        self.lane_time
            .set(self.lane_time.get() + FrameTiming::get_delta() as f32);
        if self.lane_time.get() > 1.0 / 15.0 {
            self.lane_time.set(self.lane_time.get() - 1.0 / 15.0);
            self.lane_frame.set(self.lane_frame.get() + 1);
            if self.lane_frame.get() >= Self::LANE_FRAME_COUNT {
                self.lane_frame.set(0);
            }
        }
        let rebuilt = self.build_lanes_mesh();
        let vertices = self.lane_vertices.borrow();
        if vertices.is_empty() {
            return;
        }

        Self::set_overlay_transform(Matrix3::identity(), Self::OVERLAY_DEPTH);
        Self::set_overlay_states();
        let texture = Required::require(
            self.lane_frame_shapes.borrow()[self.lane_frame.get() as usize].as_ref(),
        )
        .get_pipeline_handle(0);
        let pipeline = RenderHost::pipeline();
        Self::set_map_texture(&pipeline, &texture);
        MaterialStates::vertex_color(pipeline.borrow_mut().states());
        let _lighting = ScopedState::new(&pipeline, |states| &mut states.lighting, false);
        let buffer = Self::with_lane_buffer(|buffer| {
            let mut buffer = buffer.borrow_mut();
            Self::prepare_mesh(&mut buffer, rebuilt, &vertices, true);
            buffer.clone()
        });
        if buffer == PipelineVertexBuffer::none() {
            return;
        }
        let indices = self.lane_indices.borrow();
        pipeline.borrow_mut().draw_indexed_vertex_buffer(
            PrimitiveType::TriangleList,
            &buffer,
            0,
            vertices.len() as u32,
            &indices,
            indices.len() as u32,
        );
        pipeline
            .borrow_mut()
            .set_texture(0, &PipelineTexture::none());
        pipeline.borrow_mut().states().color_vertex = false;
    }
    fn set_map_texture(pipeline: &RenderPipelineRef, texture: &PipelineTexture) {
        let mut pipeline = pipeline.borrow_mut();
        pipeline.set_texture(0, texture);
        pipeline.stage(0).texture_coordinate_index = 0;
        MaterialStates::modulate(pipeline.stage(0));
        MaterialStates::disable(pipeline.stage(1));
    }
    fn build_lanes_mesh(&self) -> bool {
        let lanes = self.lanes.borrow();
        let count = lanes.len() as i32;
        let shown_system = self.shown_system().get_id();
        if self.pan.get() == self.lane_pan.get()
            && self.lane_zoom.get() == self.zoom.get()
            && self.lane_system.get() == shown_system
            && self.lane_count.get() == count
        {
            return false;
        }
        self.lane_pan.set(self.pan.get());
        self.lane_zoom.set(self.zoom.get());
        self.lane_system.set(shown_system);
        self.lane_count.set(count);
        let mut vertices = self.lane_vertices.borrow_mut();
        let mut indices = self.lane_indices.borrow_mut();
        vertices.clear();
        indices.clear();

        let frame = self.get_frame();
        let width = (self.zoom.get() - 1.0) * (1.0 / 7.6) * 0.002 + 0.003;
        for lane in lanes.iter() {
            if vertices.len() + 8 > Self::MAX_LANE_VERTICES as usize {
                break;
            }
            let from = self.to_map(&frame, lane.start);
            let destination = self.to_map(&frame, lane.end);
            let (mut side_x, mut side_y) = Self::band_side(from, destination, width);

            let first_vertex = vertices.len() as u16;
            indices.extend(
                Self::LANE_QUAD_CORNERS
                    .iter()
                    .map(|corner| first_vertex + corner),
            );

            for _ in 0..2 {
                let from_edge = Vector::new(from.x + side_x, from.y + side_y, from.z);
                let destination_edge = Vector::new(
                    destination.x + side_x,
                    destination.y + side_y,
                    destination.z,
                );
                vertices.push(NeuroNetNavMapNavMapVertex {
                    position: from,
                    color: 0xFFFFFFFF,
                    texture_u: 0.5,
                    texture_v: 0.0,
                });
                vertices.push(NeuroNetNavMapNavMapVertex {
                    position: from_edge,
                    color: 0x00FFFFFF,
                    texture_u: 1.0,
                    texture_v: 0.0,
                });
                vertices.push(NeuroNetNavMapNavMapVertex {
                    position: destination,
                    color: 0xFFFFFFFF,
                    texture_u: 0.5,
                    texture_v: 1.0,
                });
                vertices.push(NeuroNetNavMapNavMapVertex {
                    position: destination_edge,
                    color: 0x00FFFFFF,
                    texture_u: 1.0,
                    texture_v: 1.0,
                });
                side_x = -side_x;
                side_y = -side_y;
            }
        }
        true
    }
    fn band_side(from: Vector, destination: Vector, width: f32) -> (f32, f32) {
        let angle = ((destination.x - from.x).atan2(destination.y - from.y)
            + MathConstants::PI / 2.0) as f64;
        (angle.sin() as f32 * width, angle.cos() as f32 * width)
    }
    fn draw_fields(&self) {
        let rebuilt = self.build_fields();
        let vertices = self.field_vertices.borrow();
        if vertices.is_empty() {
            return;
        }
        Self::set_overlay_transform(Matrix3::identity(), Self::OVERLAY_DEPTH);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        let pipeline = RenderHost::pipeline();
        MaterialStates::vertex_color(pipeline.borrow_mut().states());
        let _lighting = ScopedState::new(&pipeline, |states| &mut states.lighting, false);
        let buffer = Self::with_field_buffer(|buffer| {
            let mut buffer = buffer.borrow_mut();
            Self::prepare_mesh(&mut buffer, rebuilt, &vertices, true);
            buffer.clone()
        });
        if buffer == PipelineVertexBuffer::none() {
            return;
        }
        let indices = self.field_indices.borrow();
        for batch in self.field_batches.borrow().iter() {
            let texture =
                Required::require(self.field_shapes.borrow()[batch.texture as usize].as_ref())
                    .get_pipeline_handle(0);
            Self::set_map_texture(&pipeline, &texture);
            pipeline.borrow_mut().draw_indexed_vertex_buffer(
                PrimitiveType::TriangleList,
                &buffer,
                0,
                vertices.len() as u32,
                &indices[batch.start..],
                batch.index_count,
            );
        }
        pipeline
            .borrow_mut()
            .set_texture(0, &PipelineTexture::none());
        pipeline.borrow_mut().states().color_vertex = false;
    }
    fn build_fields(&self) -> bool {
        let zones = self.field_zones.borrow().clone();
        let shown_system = self.shown_system().get_id();
        let is_visible = |zone: &Rc<dyn UniverseZone>| {
            zone.get_properties().intersects(ZoneProperties::Fields)
                && Self::get_zone_visit(zone).contains(VisitState::Seen)
        };
        if self.pan.get() == self.field_pan.get()
            && self.field_zoom.get() == self.zoom.get()
            && self.field_system.get() == shown_system
        {
            self.field_recount_time
                .set(self.field_recount_time.get() + FrameTiming::get_delta() as f32);
            if self.field_recount_time.get() < Self::RECOUNT_TIME {
                return false;
            }
            self.field_recount_time
                .set(self.field_recount_time.get() - Self::RECOUNT_TIME);
            let visible = zones.iter().filter(|zone| is_visible(zone)).count() as i32;
            if visible == self.shown_field_count.get() {
                return false;
            }
            self.shown_field_count.set(visible);
        }
        self.field_pan.set(self.pan.get());
        self.field_zoom.set(self.zoom.get());
        self.field_system.set(shown_system);
        let mut vertices = self.field_vertices.borrow_mut();
        let mut indices = self.field_indices.borrow_mut();
        let mut batches = self.field_batches.borrow_mut();
        vertices.clear();
        indices.clear();
        batches.clear();

        let scale = self.nav_map_scale.get();
        let zoom = self.zoom.get();
        let frame = self.get_frame();
        let mut last_texture = -1;
        let mut points = [Vector::default(); 33];
        for zone in &zones {
            if !is_visible(zone) {
                continue;
            }

            let properties = zone.get_properties();
            let mut texture = Self::FIELD_TEXTURES
                .iter()
                .find(|field| properties.intersects(field.property))
                .map_or(-1, |field| field.texture);
            let mut plain = false;
            let mut color = Vector::new(0.0, 0.0, 0.0);
            if texture == Self::NEBULA_FIELD_TEXTURE {
                color = zone.get_fog_color() * 1.5;
                if color.x > 1.0 {
                    color.x = 1.0;
                }
                if color.y > 1.0 {
                    color.y = 1.0;
                }
                if color.z > 1.0 {
                    color.z = 1.0;
                }
            }
            if properties.intersects(ZoneProperties::Exclusion) {
                texture = Self::NEBULA_FIELD_TEXTURE;
                color = Vector::new(0.0, 0.0, 0.0);
                plain = true;
            } else if texture == -1 {
                continue;
            }
            if self.field_shapes.borrow()[texture as usize].is_none() {
                continue;
            }
            let shape = zone.get_shape();
            if shape != ZoneShape::Ellipsoid && shape != ZoneShape::Sphere {
                continue;
            }

            let mut alpha = 0xFF;
            if self.moving.get() {
                alpha = FloatConversion::float_to_int(191.0 / zoom + 64.0);
            } else if self.is_view_zoomed() {
                alpha = 0x56;
            }
            if vertices.len() + 33 > Self::MAX_FIELD_VERTICES as usize
                || (texture != last_texture && batches.len() == Self::MAX_FIELD_BATCHES as usize)
            {
                break;
            }
            if texture != last_texture {
                batches.push(NeuroNetNavMapFieldBatch {
                    texture,
                    start: indices.len(),
                    index_count: 0,
                });
                last_texture = texture;
            }
            let mut rgba = (alpha as u32) << 24 | 0xFFFFFF;
            if texture == Self::NEBULA_FIELD_TEXTURE {
                let component =
                    |value: f32| (FloatConversion::float_to_int(value * 255.0) & 0xFF) as u32;
                rgba = (alpha as u32) << 24
                    | component(color.x) << 16
                    | component(color.y) << 8
                    | component(color.z);
            }

            let size = zone.get_size() * scale;
            let zone_transform = Self::get_zone_transform(zone, scale);
            let mut angle = 0.0;
            for point in &mut points[..32] {
                *point = if shape == ZoneShape::Ellipsoid {
                    Self::edge_point(zone, zone_transform, scale, angle)
                } else {
                    Self::circle_point(zone_transform, size.x, angle)
                };
                angle += MathConstants::PI / 16.0;
            }
            points[32] = zone_transform.translation;
            if !plain {
                for point in &mut points {
                    Self::scatter_point(point);
                }
            }
            for point in &mut points {
                *point = self.to_map(&frame, *point);
            }

            let texels = 1.0 / (zoom * 0.09);
            let base = vertices.len() as u16;
            let center = points[32];
            for point in &points[..32] {
                vertices.push(NeuroNetNavMapNavMapVertex {
                    position: *point,
                    color: rgba,
                    texture_u: (point.x - center.x) * texels + 0.5,
                    texture_v: (point.y - center.y) * texels + 0.5,
                });
            }
            vertices.push(NeuroNetNavMapNavMapVertex {
                position: center,
                color: rgba,
                texture_u: 0.5,
                texture_v: 0.5,
            });

            if let Some(batch) = batches.last_mut() {
                batch.index_count += 96;
            }
            for point_index in 0..32 {
                indices.extend([base + point_index, base + (point_index + 1) % 32, base + 32]);
            }
        }
        true
    }
    fn draw_zone_shapes(&self) {
        if !matches!(
            Self::map_mode(),
            NavMapMode::Political
                | NavMapMode::Patrol
                | NavMapMode::Missions
                | NavMapMode::Mineable
        ) {
            return;
        }
        let rebuilt = self.build_zone_shapes();
        let vertices = self.zone_shape_vertices.borrow();
        if vertices.is_empty() {
            return;
        }
        Self::set_overlay_transform(Matrix3::identity(), Self::OVERLAY_DEPTH);
        Self::set_overlay_states();
        let pipeline = RenderHost::pipeline();
        {
            let mut pipeline = pipeline.borrow_mut();
            MaterialStates::vertex_color(pipeline.states());
            MaterialStates::disable(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
        }
        let _lighting = ScopedState::new(&pipeline, |states| &mut states.lighting, false);
        let buffer = Self::with_zone_shape_buffer(|buffer| {
            let mut buffer = buffer.borrow_mut();
            Self::prepare_mesh(&mut buffer, rebuilt, &vertices, false);
            buffer.clone()
        });
        if buffer == PipelineVertexBuffer::none() {
            return;
        }
        let indices = self.zone_shape_indices.borrow();
        pipeline.borrow_mut().draw_indexed_vertex_buffer(
            PrimitiveType::TriangleList,
            &buffer,
            0,
            vertices.len() as u32,
            &indices,
            indices.len() as u32,
        );
        pipeline.borrow_mut().states().color_vertex = false;
    }
    fn is_zone_shown(&self, zone: &Rc<dyn UniverseZone>, objective_zone_count: i32) -> bool {
        let factions = zone.get_faction_count();
        let listed = match Self::map_mode() {
            NavMapMode::Political => factions != 0 && !zone.has_path_label(),
            NavMapMode::Patrol => factions != 0 && zone.has_path_label(),
            NavMapMode::Mineable => Self::get_zone_visit(zone).contains(VisitState::ZoneMineable),
            _ => {
                factions != 0
                    && self.objective_zones.borrow()[..objective_zone_count as usize]
                        .contains(&zone.get_id())
            }
        };
        listed && Self::get_zone_visit(zone).contains(VisitState::Seen)
    }
    fn build_zone_shapes(&self) -> bool {
        let objective_zone_count = self.objective_zones.borrow().len() as i32;
        let shown_system = self.shown_system();
        let system_zones = shown_system.get_zones();
        if self.pan.get() == self.zone_shape_pan.get()
            && self.zone_shape_zoom.get() == self.zoom.get()
            && self.zone_shape_system.get() == shown_system.get_id()
            && self.zone_shape_filter.get() == Self::reputation_filter()
            && self.zone_shape_mode.get() == Self::map_mode()
        {
            self.zone_shape_recount_time
                .set(self.zone_shape_recount_time.get() + FrameTiming::get_delta() as f32);
            if self.zone_shape_recount_time.get() < Self::RECOUNT_TIME {
                return false;
            }
            self.zone_shape_recount_time
                .set(self.zone_shape_recount_time.get() - Self::RECOUNT_TIME);
            let shown = system_zones
                .iter()
                .filter(|entry| self.is_zone_shown(&entry.zone, objective_zone_count))
                .count() as i32;
            if shown == self.shown_zone_shape_count.get() {
                return false;
            }
            self.shown_zone_shape_count.set(shown);
        }
        self.zone_shape_pan.set(self.pan.get());
        self.zone_shape_zoom.set(self.zoom.get());
        self.zone_shape_system.set(shown_system.get_id());
        self.zone_shape_filter.set(Self::reputation_filter());
        self.zone_shape_mode.set(Self::map_mode());
        let mut vertices = self.zone_shape_vertices.borrow_mut();
        let mut indices = self.zone_shape_indices.borrow_mut();
        vertices.clear();
        indices.clear();

        let mode = Self::map_mode();
        let filtered = mode == NavMapMode::Political || mode == NavMapMode::Patrol;
        let scale = self.nav_map_scale.get();
        let frame = self.get_frame();
        let reputation = Player::reputation();
        let mut points = [Vector::default(); 38];
        for entry in &system_zones {
            let zone = &entry.zone;
            if !self.is_zone_shown(zone, objective_zone_count) {
                continue;
            }

            let mut attitude = 0.0;
            let mut total = 0.0;
            for faction_index in 0..zone.get_faction_count() {
                let mut faction = ReputationGroupId::default();
                let mut weight = 0.0;
                if !zone.get_faction(faction_index as i32, &mut faction, &mut weight) {
                    continue;
                }
                let mut feeling = 0.0;
                if ReputationVibe::get_group_feelings_towards(reputation, faction, &mut feeling) {
                    attitude += feeling * weight;
                    total += weight;
                }
            }
            if total == 0.0 {
                total = 1.0;
            }
            attitude /= total;
            if filtered {
                let shown = match Self::reputation_filter() {
                    NavMapReputationFilter::All => {
                        attitude > Reputation::HOSTILE_REPUTATION
                            && attitude < Reputation::FRIENDLY_REPUTATION
                    }
                    NavMapReputationFilter::Hostile => attitude
                        .partial_cmp(&Reputation::HOSTILE_REPUTATION)
                        .is_none_or(Ordering::is_le),
                    NavMapReputationFilter::Friendly => attitude
                        .partial_cmp(&Reputation::FRIENDLY_REPUTATION)
                        .is_none_or(Ordering::is_ge),
                    _ => true,
                };
                if !shown {
                    continue;
                }
            }
            let mut color = NeuroNet::get_reputation_color(attitude);
            if mode == NavMapMode::Mineable {
                color = InterfaceColors::yellow();
            }
            if !filtered {
                color.a = FloatConversion::float_to_int(color.a as f32 * 0.5) as u8;
            }

            let mut size = zone.get_size() * scale;
            let zone_transform = Self::get_zone_transform(zone, scale);
            let count;
            let shape = zone.get_shape();
            match shape {
                ZoneShape::Box => {
                    count = 4;
                    Self::box_corners(zone_transform, size, &mut points);
                }
                ZoneShape::Sphere | ZoneShape::Ellipsoid => {
                    let mut angle = 0.0;
                    for point in &mut points[..16] {
                        *point = if shape == ZoneShape::Sphere {
                            Self::circle_point(zone_transform, size.x, angle)
                        } else {
                            Self::edge_point(zone, zone_transform, scale, angle)
                        };
                        angle += MathConstants::PI / 8.0;
                    }
                    points[16] = zone_transform.translation;
                    count = 17;
                }
                ZoneShape::Cylinder => {
                    size.y *= 0.5;
                    if self.moving.get() || self.is_view_zoomed() {
                        let fraction = (self.zoom.get() - 1.0) * (1.0 / 7.6);
                        size.x /= fraction * 2.0 + 1.0;
                    }
                    Self::cylinder_corners(zone_transform, size, &mut points);
                    let mut first = Transform::identity();
                    let mut second = Transform::identity();
                    let offset = zone_transform.orientation.get_j() * size.y;
                    first.translation = zone_transform.translation + offset;
                    second.translation = zone_transform.translation - offset;
                    let mut angle = 0.0;
                    for segment_index in 0..16 {
                        points[4 + segment_index] = Self::circle_point(first, size.x, angle);
                        points[21 + segment_index] = Self::circle_point(second, size.x, angle);
                        angle += MathConstants::PI / 8.0;
                    }
                    points[20] = first.translation;
                    points[37] = second.translation;
                    count = 38;
                }
                _ => continue,
            }
            for point in &mut points[..count] {
                *point = self.to_map(&frame, *point);
            }

            let rgba = Rgba::to_argb(color);
            if vertices.len() + count >= Self::MAX_ZONE_SHAPE_VERTICES as usize {
                break;
            }
            let base = vertices.len() as u16;
            vertices.extend(points[..count].iter().map(|&position| {
                NeuroNetNavMapNavMapColorVertex {
                    position,
                    color: rgba,
                }
            }));

            let has_quad = count == 4 || shape == ZoneShape::Cylinder;
            if has_quad {
                indices.extend(
                    Self::ZONE_SHAPE_QUAD_CORNERS
                        .iter()
                        .map(|corner| base + corner),
                );
            }
            let mut add_triangle_fan = |first_point: u16, point_count: u16, center_point: u16| {
                for point_index in 0..point_count {
                    indices.extend([
                        base + first_point + point_index,
                        base + first_point + (point_index + 1) % point_count,
                        base + center_point,
                    ]);
                }
            };
            if shape == ZoneShape::Cylinder {
                add_triangle_fan(4, 16, 20);
                add_triangle_fan(21, 16, 37);
            } else if !has_quad {
                add_triangle_fan(0, count as u16 - 1, count as u16 - 1);
            }
        }
        true
    }
    fn draw_group(&self) {
        if self.is_view_universe() || GameMode::is_single_player() {
            return;
        }
        let positions = Self::with_static_group_positions(|positions| positions.borrow().clone());
        if positions.is_empty() {
            return;
        }
        if self.group_marker.instance().is_none() {
            self.group_marker.load(
                Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\NAV_playership.3db"),
                None,
                false,
            );
            self.group_marker.set_color(InterfaceColors::green());
        }
        let frame = self.get_frame();
        let reach = self.shown_marker_reach(self.marker_radius, self.moving.get());
        let marker_scale = reach / (Self::MAP_REACH + Self::MAP_REACH) * frame.size.get().x * 60.0;
        for member in &positions {
            if member.system != self.shown_system().get_id() {
                continue;
            }
            let mut position = self.to_map(&frame, member.position * self.nav_map_scale.get());
            position.z = Self::OVERLAY_DEPTH;
            let mut marker_transform = Transform::identity();
            marker_transform.orientation.set_z_rotation(0.0);
            marker_transform.orientation.scale(marker_scale);
            marker_transform.translation = position;
            Self::set_model_transform(&self.group_marker, marker_transform);
            Self::update_model_joints(&self.group_marker);
            self.render(
                self.group_marker.instance().as_ref(),
                Self::OBJECT_RENDER_OPTIONS,
            );
        }
    }
    fn label_font(&self) -> Rc<dyn IFont> {
        self.label_font
            .borrow()
            .clone()
            .expect("The map's label font is missing.")
    }
    fn set_label_font(&self, value: Option<Rc<dyn IFont>>) {
        *self.label_font.borrow_mut() = value;
    }
    fn draw_labels(&self) {
        if matches!(
            Self::map_mode(),
            NavMapMode::Legend | NavMapMode::Infocard | NavMapMode::Bases
        ) {
            return;
        }
        self.labels.borrow_mut().clear();
        OpenGl::disable(GlCapability::Lighting);
        OpenGl::disable(GlCapability::DepthTest);

        self.set_label_font(Font::find_font(Some(Self::LABEL_FONT)));

        let mut color = InterfaceColors::light_blue();
        if self.moving.get()
            && (self.next_view.get() == NavMapView::Universe
                || self.view.get() == self.next_view.get())
        {
            color.a =
                FloatConversion::double_to_int((1.0 - self.move_progress.get() as f64) * 255.0)
                    as u8;
        }
        Font::set_color(color);

        if self.labels_zoomed() {
            for object in self.objects.borrow().iter() {
                object.marked.set(false);
            }
        }

        self.label_objects(ObjectTypeSet::create(&[ObjectType::Planet]));
        self.label_objects(ObjectTypeSet::gates());
        self.label_objects(ObjectTypeSet::create(&[
            ObjectType::Moon,
            ObjectType::Station,
            ObjectType::Capital,
        ]));
    }
    fn labels_zoomed(&self) -> bool {
        self.is_view_zoomed() || (self.moving.get() && self.next_view.get() == NavMapView::Zoomed)
    }
    fn label_objects(&self, types: ObjectTypeSet) {
        for object in self.object_list() {
            if object.name_ids.get() != StringId::None
                && object.shown.get()
                && object.kind.get() == NavMapObjectKind::Solar
                && types.contains(object.r#type.get())
            {
                self.make_label(&object);
                self.draw_label(&object);
            }
        }
    }
    fn make_label(&self, object: &Rc<NeuroNetNavMapNavMapObject>) {
        let known = object.label.borrow().clone();
        let label = match known {
            Some(label) => {
                if object.marked.get() == object.label_marked.get() {
                    return;
                }
                object.label_marked.set(object.marked.get());
                label
            }
            None => {
                let label = TextBlock::new();
                *object.label.borrow_mut() = Some(label.clone());
                label.set_font(Some(self.label_font()));
                label.set_size(1.0, self.label_place.get().z);
                label
            }
        };
        let name = ResourceStrings::load(object.name_ids.get(), 128);
        let text = if object.label_marked.get() {
            format!("*{name}")
        } else {
            name
        };
        label.set_text(Some(&text));
        object
            .label_width
            .set(self.label_font().get_size(Some(&text), -1).width as f32);
    }
    fn draw_label(&self, object: &Rc<NeuroNetNavMapNavMapObject>) {
        let height = self.label_font().get_fixed_height() * Self::LABEL_HEIGHT_SCALE * 0.018;
        let zoomed = self.labels_zoomed();
        let mut position = Vector::default();
        if zoomed {
            let place = self.to_map(&self.get_frame(), object.position.get());
            let half = self.map_size * 0.5;
            position.x = place.x / half.x;
            position.z = -(place.y / half.y);
        } else {
            position.x = object.position.get().x / Self::MAP_REACH;
            position.z = object.position.get().z / Self::MAP_REACH;
        }
        position.x *= Self::LABEL_SCALE_X;
        position.z *= Self::LABEL_SCALE_Y;
        let width = object.label_width.get() / DisplayManager::layout_width() as f32;
        let mut label_x = position.x - width * 0.5;
        let mut label_y = -position.z;
        if !self.place_label(&mut label_x, &mut label_y, width, height, object.clone()) {
            if zoomed {
                return;
            }
            let left = label_x * 0.9;
            let scaled_width = width * 1.2;
            for label in self.labels.borrow().iter() {
                if label.x + label.width < left
                    || left + scaled_width < label.x
                    || label.height + label.y < label_y
                    || label_y + height < label.y
                {
                    continue;
                }
                label.object.marked.set(true);
            }
            return;
        }

        let label_z = self.label_place.get().z;
        let mut point = Vector::new(label_x, label_y + 0.05, label_z);
        let text_box = TextBox::new();
        text_box.x.set(0.0);
        text_box.y.set(0.0);
        text_box.horizontal_align.set(TextAlignment::Near);
        text_box.vertical_align.set(TextAlignment::Near);
        let extent = Font::size_to_screen(1.0, 0.03, label_z);
        text_box.width.set(extent.x);
        text_box.height.set(extent.y);
        if zoomed {
            let mut front = point;
            front.z -= 0.05;
            let left = Font::to_screen(front);
            point.z += 0.1;
            let top = Font::to_screen(point);
            text_box.x.set(left.x);
            text_box.y.set(top.y);
        } else {
            let place = Font::to_screen(point);
            text_box.x.set(place.x);
            text_box.y.set(place.y);
        }
        text_box.draw_text(object.label.borrow().as_ref(), 0.0, 0.0);
    }
    fn label_fits(&self, label_x: f32, label_y: f32, width: f32, height: f32) -> bool {
        let label_x = label_x * 0.9;
        let width = width * 1.2;
        if label_x + width > 0.21
            || label_x < -0.21
            || height - label_y > 0.192
            || -label_y < -0.198
        {
            return false;
        }
        self.labels.borrow().iter().all(|label| {
            label.x + label.width < label_x
                || label.x > label_x + width
                || label.height + label.y < label_y
                || label_y + height < label.y
        })
    }
    fn place_label(
        &self,
        label_x: &mut f32,
        label_y: &mut f32,
        width: f32,
        height: f32,
        object: Rc<NeuroNetNavMapNavMapObject>,
    ) -> bool {
        let mut fits = self.label_fits(*label_x, *label_y, width, height);
        if !fits {
            let step_x = 1.0 / DisplayManager::layout_width() as f32;
            let step_y = 1.0 / DisplayManager::layout_height() as f32;
            for pixel_distance in 0..15 {
                let delta_x = pixel_distance as f32 * step_x;
                let delta_y = pixel_distance as f32 * step_y;
                let moves = [
                    (0.0, delta_y),
                    (0.0, -delta_y),
                    (delta_x, 0.0),
                    (-delta_x, 0.0),
                    (delta_x, delta_y),
                    (-delta_x, -delta_y),
                    (delta_x, -delta_y),
                    (-delta_x, delta_y),
                ];
                for (move_x, move_y) in moves {
                    if self.label_fits(*label_x + move_x, *label_y + move_y, width, height) {
                        *label_x += move_x;
                        *label_y += move_y;
                        fits = true;
                        break;
                    }
                }
                if fits {
                    break;
                }
            }
            if !fits {
                return false;
            }
        }
        self.labels
            .borrow_mut()
            .push(NeuroNetNavMapNavMapLabel::new(
                *label_x,
                *label_y,
                width * 1.4,
                height * 1.4,
                object,
            ));
        true
    }
    pub fn set_group_positions(positions: &[GroupPosition]) {
        let mut members = Vec::new();
        for element in positions {
            let mut member = *element;
            if member.base_2 != BaseId::none() {
                member.position = Self::get_base_position_system_id(member.base_2, member.system);
            }
            if !Self::is_near_origin(member.position) {
                members.push(member);
            }
        }
        Self::with_static_group_positions(|positions| *positions.borrow_mut() = members);
    }
    pub fn get_grid_square(position: Vector, text: &mut String) {
        let scale =
            Universe::get_system(Player::system()).map_or(1.0, |system| system.get_nav_map_scale());
        let scaled_z = scale * position.z + 2700.0;
        let scaled_x = scale * position.x;

        let format = ResourceStrings::load(Self::IDS_GRID_SQUARE, 64);

        let cell = |scaled: f32| {
            let mut index = 0;
            let mut line = -99999.0;
            while index < Self::GRID_SIZE && scaled >= line {
                index += 1;
                line += 33333.0;
            }
            index as u32
        };
        let row = cell(scaled_z);
        let column = cell(scaled_x);

        let row_text =
            ResourceStrings::load(StringId(FormattedStringIds::IDS_DIGITS.0 + 1 + row), 16);
        let column_text = ResourceStrings::load(
            StringId(FormattedStringIds::IDS_GRID_LETTERS.0 + column),
            16,
        );
        *text = ResourceFormat::format_wide(&format, &[(&row_text).into(), (&column_text).into()]);
    }
    pub fn find_zone(
        system: &Rc<dyn UniverseStarSystem>,
        position: Vector,
        require_name: bool,
        require_infocard: bool,
    ) -> Option<Rc<dyn UniverseZone>> {
        let mut best = None;
        let found = SpatialPartitionQueryResult::<dyn UniverseZone>::new();
        if system.get_zone_tree().query(
            GeometrySphere::new_sphere_center_sphere_radius(position, 0.1),
            &found,
        ) > 0
        {
            let mut smallest = 1e20;
            for result_index in 0..found.count.get() {
                let zone = found.require(result_index);
                if require_name && zone.get_name() == StringId::None {
                    continue;
                }
                if require_infocard && zone.get_ids_info() == StringId::None {
                    continue;
                }
                let visit = Self::get_zone_visit(&zone);
                if !visit.contains(VisitState::Seen) {
                    continue;
                }
                if require_infocard && !visit.contains(VisitState::ZoneDescribed) {
                    continue;
                }
                if !zone.in_zone_xz(position, 0.0) {
                    continue;
                }
                let radius = zone.get_radius();
                if radius < smallest {
                    smallest = radius;
                    best = Some(zone);
                }
            }
        }
        best
    }
    pub fn is_listed_name(name: StringId) -> bool {
        !Self::UNLISTED_NAMES.contains(&name)
    }
    pub fn open_pending() {
        if Self::static_pending_system() != SystemId::none() {
            KeyMap::send_event(UserCommand::NavMap, false);
        }
    }
    pub fn set_pending_system(object: ObjectId) {
        Self::set_pending_system_nickname_id_is_zone(object.value, false);
    }
    pub fn set_pending_system_nickname_id_is_zone(nickname_id: u32, is_zone: bool) {
        for system in Self::systems() {
            if is_zone {
                if let Some(entry) = system
                    .get_zones()
                    .iter()
                    .find(|entry| entry.zone.get_id() == nickname_id)
                {
                    Self::set_pending_position(entry.zone.get_position());
                    Self::set_has_pending_position(true);
                    Self::set_static_pending_system(system.get_id());
                    return;
                }
                continue;
            }

            if system.get_id().value == nickname_id {
                Self::set_static_pending_system(system.get_id());
                return;
            }
            let system_object = UniverseStarSystemSystemObject::new();
            for object_index in 0..system.get_object_count() {
                if system.get_object(object_index as i32, &system_object)
                    && NicknameId::create(Some(&system_object.nickname.borrow())) == nickname_id
                {
                    Self::set_pending_position(system_object.position.get());
                    Self::set_has_pending_position(true);
                    Self::set_static_pending_system(system.get_id());
                    return;
                }
            }
        }
    }
    pub fn is_open() -> bool {
        WindowManager::find(Some("NeuroNetNavMap")).is_some()
    }
    pub fn get_zone_visit(zone: &Rc<dyn UniverseZone>) -> VisitState {
        let mut state = VisitState::default();
        Player::get_visited_state(zone.get_id(), &mut state);
        state | zone.get_visit()
    }
    pub fn set_text_color<T: WindowControl + ?Sized>(text: &Rc<T>, color: Rgba, used: bool) {
        text.set_custom_color(color, used);
    }
    pub fn set_hidden_read_only_span_bool(controls: &[Rc<dyn WindowControl>], hidden: bool) {
        for control in controls {
            control.set_shown(!hidden);
        }
    }
    pub fn scale_model<T: WindowControl + ?Sized>(control: &Rc<T>, factor: f32) {
        let model = &control.window_control_base().object;
        let mut model_transform = Self::model_transform(model);
        model_transform.orientation.scale(factor);
        Self::set_model_transform(model, model_transform);
    }
    pub fn set_rich_text(window: &Rc<dyn RichTextWindow>, list: &Rc<dyn RenderDisplayList>) {
        window.clear();
        window.append(list);
        window.set_scroll(0, 0);
    }
    pub fn set_rich_text_text(window: &Rc<dyn RichTextWindow>, text: &str) {
        let list = styled_list(TextStyle::Text);
        read_rich_text(&list, text);
        Self::set_rich_text(window, &list);
        list.delete();
    }
    pub fn request_tip(tip: &Rc<ToolTipInfo>) {
        tip.position
            .set(WindowManager::mouse_position() - Vector::new(0.0, 0.03, 0.0));
        tip.offset.set(Vector::new(0.0, 0.0, 0.0));
        tip.has_position.set(true);
        let current = ToolTipInfo::new();
        if ToolTip::get_shown_tip(&current) && current.text_id.get() == tip.text_id.get() {
            tip.position.set(current.position.get());
        }
        ToolTip::request_tip(tip);
        current.dispose();
    }
    pub fn space_object_file(model: &str) -> String {
        format!("{}{model}.3db", Self::SPACE_OBJECTS_FOLDER)
    }
    pub fn load_space_object(object: &Rc<NeuroNetNavMapNavMapObject>, model: &str) -> bool {
        let file = Self::space_object_file(model);
        if !DataFolder::exists(&file) {
            return false;
        }
        object
            .model
            .load(Some(&file), Some(Self::SPACE_OBJECTS_MATERIAL), true);
        true
    }
    pub fn center_angle(r#type: ObjectType, point_x: f32, point_z: f32) -> f32 {
        if r#type != ObjectType::Moon && r#type != ObjectType::Planet {
            return 0.0;
        }
        let mut delta_x = -point_x;
        let mut delta_z = -point_z;
        let length = (delta_x * delta_x + delta_z * delta_z).sqrt();
        if length <= 0.0 {
            return 0.0;
        }
        delta_x /= length;
        delta_z /= length;
        let mut angle = delta_x.acos() * (180.0 / MathConstants::PI);
        if delta_z > 0.0 {
            angle = 360.0 - angle;
        }
        angle
    }
    pub fn zoomed_reach(reach: f32, zoom: f32) -> f32 {
        let mut divisor = zoom * 0.5;
        if divisor < 1.0 {
            divisor = 1.0;
        }
        reach / divisor
    }
    pub fn draw_band(
        from: Vector,
        destination: Vector,
        center: Rgba,
        edge: Rgba,
        width: f32,
        textured: bool,
    ) {
        let (mut side_x, mut side_y) = Self::band_side(from, destination, width);
        let vertex = |color: Option<Rgba>, u: f32, v: f32, position: Vector| {
            if let Some(color) = color {
                OpenGl::color4ub(color.r, color.g, color.b, color.a);
            }
            if textured {
                OpenGl::tex_coord2f(u, v);
            }
            OpenGl::vertex3fv(position);
        };
        for _ in 0..2 {
            let mut from_edge = from;
            let mut destination_edge = destination;
            from_edge.x += side_x;
            from_edge.y += side_y;
            destination_edge.x += side_x;
            destination_edge.y += side_y;

            vertex(Some(center), 0.5, 0.0, from);
            vertex(Some(edge), 1.0, 0.0, from_edge);
            vertex(Some(center), 0.5, 1.0, destination);
            vertex(None, 0.5, 1.0, destination);
            vertex(Some(edge), 1.0, 1.0, destination_edge);
            vertex(None, 1.0, 0.0, from_edge);

            side_x = -side_x;
            side_y = -side_y;
        }
    }
    pub fn prepare_mesh<T: Pod>(
        buffer: &mut PipelineVertexBuffer,
        rebuilt: bool,
        vertices: &[T],
        textured: bool,
    ) {
        if !rebuilt && *buffer != PipelineVertexBuffer::none() {
            return;
        }
        buffer.dispose();
        let mut format = VertexFormat::Xyz | VertexFormat::Diffuse;
        if textured {
            format |= VertexFormat::Texture1;
        }
        let position_size = size_of::<Vector>() as i32;
        let color_size = size_of::<u32>() as i32;
        let stride = size_of::<T>() as i32;
        let mut description = VertexBufferDescription::default();
        description.is_array_of_structures = true;
        description.format = format;
        description.vertex_count = vertices.len() as i32;
        let data = VertexItem::bytes(vertices, 0);
        description.colors = VertexItem {
            data: data.slice(position_size as usize),
            size: color_size,
            stride,
            ..Default::default()
        };
        if textured {
            description.map_coordinates_mut()[0] = VertexItem {
                data: data.slice((position_size + color_size) as usize),
                size: 2 * size_of::<f32>() as i32,
                stride,
                ..Default::default()
            };
        }
        description.positions = VertexItem {
            data,
            size: position_size,
            stride,
            ..Default::default()
        };
        let mut packed = vec![0u8; vertices.len() * format.size() as usize];
        description.copy_to(&mut packed, format, 0, vertices.len() as i32);
        *buffer = RenderHost::pipeline()
            .borrow_mut()
            .create_vertex_buffer(format, &packed);
    }
    pub fn find_docking_object(
        system: &Rc<dyn UniverseStarSystem>,
        base: BaseId,
        position: &mut Vector,
    ) -> bool {
        let system_object = UniverseStarSystemSystemObject::new();
        for object_index in 0..system.get_object_count() {
            if system.get_object(object_index as i32, &system_object)
                && system_object.dock_with.get() == base
            {
                *position = system_object.position.get();
                return true;
            }
        }
        false
    }
    pub fn get_base_position_system_id(base: BaseId, system_id: SystemId) -> Vector {
        if let Some(system) = Universe::get_system(system_id) {
            let mut position = Vector::default();
            if Self::find_docking_object(&system, base, &mut position) {
                return position;
            }
            let mut infocard = StringId::None;
            if NeuroNetHelp::find_mission_solar(base, &mut position, &mut infocard) {
                return position;
            }
        }
        Vector::new(0.0, 0.0, 0.0)
    }
    pub fn is_near_origin(position: Vector) -> bool {
        position.x.abs() < 128.0 && position.y.abs() < 128.0 && position.z.abs() < 128.0
    }
    pub fn request_group_positions() {
        ClientMain::server().request_group_positions(Player::client_id());
    }
    pub fn marker_reach(
        reach: f32,
        panning: bool,
        zoom: f32,
        map_reach: f32,
        move_start_reach: f32,
        move_reach_change: f32,
        move_progress: f32,
    ) -> f32 {
        if !panning {
            return Self::zoomed_reach(reach, zoom);
        }
        let from = Self::zoomed_reach(reach, map_reach / move_start_reach);
        let end_reach =
            Self::zoomed_reach(reach, map_reach / (move_reach_change + move_start_reach));
        (end_reach - from) * move_progress + from
    }
    pub fn is_player_system(object: &Rc<NeuroNetNavMapNavMapObject>) -> bool {
        Player::system() == object.required_system().get_id()
    }
    pub fn on_waypoint_route(object: &Rc<NeuroNetNavMapNavMapObject>) -> bool {
        if Self::is_player_system(object) {
            return true;
        }
        let system = object.required_system().get_id();
        (0..Player::waypoint_count()).any(|waypoint_index| {
            Player::get_route_waypoint(waypoint_index).system_id.get() == system
        })
    }
    pub fn set_overlay_states() {
        OpenGl::disable(GlCapability::Lighting);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
    }
    pub fn set_overlay_transform(orientation: Matrix3, depth: f32) {
        OpenGl::world_transform(
            None,
            Transform::new(orientation, Vector::new(0.0, 0.0, depth)),
        );
    }
    pub fn get_zone_transform(zone: &Rc<dyn UniverseZone>, scale: f32) -> Transform {
        let mut zone_transform = zone.get_transform();
        zone_transform.translation.x *= scale;
        zone_transform.translation.z *= scale;
        zone_transform.translation.y = 0.0;
        zone_transform
    }
    pub fn circle_point(circle_transform: Transform, radius: f32, angle: f32) -> Vector {
        circle_transform * Vector::new(angle.sin() * radius, 0.0, angle.cos() * radius)
    }
    pub fn edge_point(
        zone: &Rc<dyn UniverseZone>,
        zone_transform: Transform,
        scale: f32,
        angle: f32,
    ) -> Vector {
        let mut direction = Vector::new(angle.sin(), 0.0, angle.cos());
        direction *= zone.get_edge_distance(direction) * scale;
        direction + zone_transform.translation
    }
    pub fn box_corners(zone_transform: Transform, size: Vector, points: &mut [Vector]) {
        let size = size * 0.5;
        points[0] = zone_transform * size;
        points[1] = zone_transform * Vector::new(-size.x, size.y, size.z);
        points[2] = zone_transform * Vector::new(-size.x, size.y, -size.z);
        points[3] = zone_transform * Vector::new(size.x, size.y, -size.z);
    }
    pub fn cylinder_corners(zone_transform: Transform, size: Vector, points: &mut [Vector]) {
        points[0] = zone_transform * Vector::new(size.x, size.y, 0.0);
        points[1] = zone_transform * Vector::new(-size.x, size.y, 0.0);
        points[2] = zone_transform * Vector::new(-size.x, -size.y, 0.0);
        points[3] = zone_transform * Vector::new(size.x, -size.y, 0.0);
    }
    pub fn scatter_point(point: &mut Vector) {
        let bits = FloatConversion::float_to_int(point.x);
        point.x += (((bits & 0xFF) - 0x80) * 32) as f32;
        point.y += ((((bits >> 8) & 0xFF) - 0x80) * 32) as f32;
    }
}

impl LinkTree<dyn Window3D> for NeuroNetNavMap {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetNavMap {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.system_view_map.release();
        self.zoomed_view_map.release();
        self.universe_map.release();
        self.group_marker.release();
        self.legend_model.release();
        for digit in &self.digit_models {
            digit.release();
        }
        self.delete_objects();
        self.shapes.unload();

        for buffer in [
            &NEURO_NET_NAV_MAP_FIELD_BUFFER,
            &NEURO_NET_NAV_MAP_ZONE_SHAPE_BUFFER,
            &NEURO_NET_NAV_MAP_LANE_BUFFER,
        ] {
            buffer.with(|buffer| buffer.replace(PipelineVertexBuffer::none()).dispose());
        }

        for name in self
            .entry_system_names
            .borrow()
            .iter()
            .chain(self.entry_names.borrow().iter())
        {
            name.delete();
        }
        self.legend_model.delete();
        for digit in self.digit_models.iter().rev() {
            digit.delete();
        }
        self.group_marker.delete();
        self.universe_map.delete();
        self.zoomed_view_map.delete();
        self.system_view_map.delete();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        if window_control_hit_test(self, mouse) {
            return true;
        }
        if !self.panels_shown.get() {
            return false;
        }
        let mut model = Transform::identity();
        if self.base.object.is_valid() {
            model = Self::model_transform(&self.base.object);
        }
        let window_size = WindowSize::new_x_y_z(0.19, 0.28, 0.0);
        let mut panel = model;
        panel.translation += Vector::new(0.54, 0.0, 0.0);
        if window_size.hit(panel, mouse) {
            return true;
        }
        panel = model;
        panel.translation -= Vector::new(0.536, 0.0, 0.0);
        window_size.hit(panel, mouse)
    }
    fn move_to(&self, position: Vector) {
        window_control_move_to(self, position);
        self.label_place
            .set(Vector::new(position.x + 0.2, position.y - 0.25, position.z));
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.is_briefing_map.set(MissionBriefing::is_opening_map());
        self.set_model(
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp".to_string(),
            None,
        );
        self.set_controls(NeuroNetNavMapControlSet::new(&self.rc()));
        self.update_route_buttons();
        self.list_rows();
        self.update_jumps();
        self.close_popup();
        self.show_mission();
        self.list_rows();
        if Player::get_objective_count() > 0 {
            Self::set_map_mode(NavMapMode::Missions);
        } else if Self::map_mode() == NavMapMode::Infocard || Self::map_mode() == NavMapMode::Bases
        {
            Self::set_map_mode(NavMapMode::Physical);
        }
        self.controls()
            .label_button
            .set_selected(Self::labels_shown());
        self.set_mode(Self::map_mode());
        self.select_reputation_filter(Self::reputation_filter());
        self.hide();
        self.set_offset(Vector::new(0.624, -0.23, -0.22));
        self.move_to(self.base.base.transform.get().translation);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3_d_update(self);
        self.update_moves();
        self.update_panels();

        let controls = self.controls();
        let mut shown = self.shown_system().get_id() != Player::system() || self.is_view_universe();
        if self.moving.get() {
            shown = false;
        }
        if shown != controls.ship_button.window3_d_base().visible.get() {
            controls.ship_button.set_shown(shown);
        }

        if self.popup_open.get() {
            let mut place = Vector::default();
            if self.get_window_point(&mut place) {
                place -= self.popup_window_point.get();
                if place.x * place.x + place.y * place.y > 0.005 {
                    self.popup_open.set(false);
                    self.close_popup();
                }
            }
        }

        self.map_first_corner.set(self.map_corner);
        self.map_third_corner.set(self.map_corner + self.map_size);

        if self.layout_pending.get() && self.drawn.get() {
            self.layout_pending.set(false);
            self.add_system_objects();
            self.add_player_marker();
            self.place_objects();
            if Self::has_pending_position() {
                Self::set_has_pending_position(false);
                Self::set_pending_position(Self::pending_position() * self.nav_map_scale.get());
                self.zoom_to(Self::pending_position());
            }
        }

        self.show_requested_system();

        let mut moved = false;
        let delta_time = FrameTiming::get_delta() as f32;

        let mode = Self::map_mode();
        if !ToolTip::is_requested()
            && mode != NavMapMode::Legend
            && mode != NavMapMode::Infocard
            && mode != NavMapMode::Bases
        {
            self.show_map_tip();
        }

        if self.dragging.get() {
            let mouse = Mouse::position();
            if !self.moving.get() && Mouse::left_down() {
                if !self.dragged.get()
                    && (self.drag_x.get() - mouse.x).abs() + (self.drag_y.get() - mouse.y).abs() > 4
                {
                    self.dragged.set(true);
                }
            } else {
                self.dragging.set(false);
                self.dragged.set(false);
            }
            if self.dragged.get() {
                let delta_x = mouse.x - self.drag_x.get();
                let delta_y = self.drag_y.get() - mouse.y;
                let size = self.map_pixel_size.get();
                let movement = Vector::new(
                    delta_x as f32 * 2.0 / size.x,
                    delta_y as f32 * 2.0 / size.y,
                    0.0,
                );
                let mut pan = self.pan.get();
                pan += movement * (self.map_size.x / (self.zoom.get() + self.zoom.get()));
                let half = self.map_size * 0.5;
                if pan.x < -half.x {
                    pan.x = -half.x;
                } else if pan.x > half.x {
                    pan.x = half.x;
                }
                if pan.y < -half.y {
                    pan.y = -half.y;
                } else if pan.y > half.y {
                    pan.y = half.y;
                }
                self.pan.set(pan);
                self.place_zoomed_map(self.view.get(), 1.0);
                self.drag_x.set(mouse.x);
                self.drag_y.set(mouse.y);
                moved = true;
                self.place_grid_labels();
            }
        }

        self.place_camera();

        if !self.is_view_universe() {
            let player_marker = self.player_marker.borrow().clone();
            if let Some(player_marker) = player_marker {
                let mut position = Vector::default();
                let mut heading = 0.0;
                self.get_player_place(&mut position, &mut heading);
                if position != player_marker.position.get() || player_marker.angle.get() != heading
                {
                    player_marker.position.set(position);
                    player_marker.angle.set(heading);
                    moved = true;
                }
            }
            if self.update_route_marks() {
                moved = true;
            }
        } else {
            self.update_pulse();
            moved = true;
        }

        self.blink_time
            .set(self.blink_time.get() + FrameTiming::get_delta() as f32);
        while self.blink_time.get() > 1.0 {
            self.blink_time.set(self.blink_time.get() - 1.0);
            self.blink.set(!self.blink.get());
        }

        if self.moving.get() {
            self.move_time.set(self.move_time.get() + delta_time);
            if self.move_time.get() >= self.move_duration.get() {
                self.move_time.set(self.move_duration.get());
                self.moving.set(false);
                if self.next_view.get() == NavMapView::Universe {
                    self.fading.set(false);
                    if self.is_view_universe() {
                        self.set_view_text_color(InterfaceColors::light_blue(), false);
                        self.show_mission();
                    } else {
                        self.zoom.set(1.0);
                        self.to_universe_view();
                        self.begin_fade(NavMapView::Universe);
                    }
                    return;
                }
                if self.next_view.get() == NavMapView::System && !self.is_view_zoomed() {
                    self.fading.set(false);
                    if self.view.get() == NavMapView::System {
                        self.set_view_text_color(InterfaceColors::light_blue(), false);
                        self.show_mission();
                    } else {
                        self.to_system_view();
                        self.show_system_title();
                        self.begin_fade(NavMapView::System);
                    }
                    return;
                }
                self.view.set(self.next_view.get());
                self.system_view_map
                    .set_color(Rgba::new_u8_u8_u8_u8(255, 255, 255, 255));
                self.zoomed_view_map
                    .set_color(Rgba::new_u8_u8_u8_u8(255, 255, 255, 255));
            }

            let eased_progress = 1.0
                - ((self.move_time.get() / self.move_duration.get() * MathConstants::PI).cos()
                    + 1.0)
                    * 0.5;
            self.move_progress.set(eased_progress);
            if self.fading.get() {
                if self.next_view.get() == self.view.get() {
                    self.move_progress.set(1.0 - eased_progress);
                }
                let mut color = InterfaceColors::light_blue();
                color.a = FloatConversion::float_to_int(
                    (1.0 - self.move_progress.get()) * color.a as f32,
                ) as u8;
                self.set_view_text_color(color, true);
            } else {
                let mut pan = self.move_delta.get() * eased_progress;
                moved = true;
                self.zoom
                    .set(Self::MAP_REACH / (self.move_start_reach.get() + pan.z));
                pan.z = 0.0;
                pan += self.move_start_pan.get();
                self.pan.set(pan);
                if self.next_view.get() != NavMapView::Universe {
                    if self.is_view_zoomed() {
                        self.place_zoomed_map(self.view.get(), 1.0 - eased_progress);
                        self.place_zoomed_map(self.next_view.get(), eased_progress);
                    } else if self.view.get() == NavMapView::System {
                        self.place_zoomed_map(self.next_view.get(), eased_progress);
                        self.place_zoomed_map(self.view.get(), 1.0);
                    }
                }
                self.place_grid_labels();
            }
        }

        if Self::best_path_failed() {
            Self::set_best_path_failed(false);
            controls.no_best_path_text.show();
            self.no_best_path_time.set(8.0);
        }
        if self.no_best_path_time.get() > 0.0 {
            self.no_best_path_time
                .set(self.no_best_path_time.get() - FrameTiming::get_delta() as f32);
            if self.no_best_path_time.get() <= 0.0 {
                controls.no_best_path_text.hide();
                self.no_best_path_time.set(0.0);
            }
        }

        self.group_request_time
            .set(self.group_request_time.get() + FrameTiming::get_delta() as f32);
        if self.group_request_time.get() > 30.0 {
            self.group_request_time
                .set(self.group_request_time.get() - 30.0);
            if !GameMode::is_single_player() {
                Self::request_group_positions();
            }
        }

        if moved {
            self.place_objects();
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.key.get() != KeyMap::KEY_BUTTON0
            && mouse_event.key.get() != KeyMap::KEY_BUTTON1
        {
            return false;
        }
        ToolTip::hide_window();
        if matches!(
            Self::map_mode(),
            NavMapMode::Legend | NavMapMode::Infocard | NavMapMode::Bases
        ) {
            return true;
        }
        if !self.mouse_on_map() {
            return true;
        }

        let kind = mouse_event.r#type.get();
        if kind == WindowEventType::Pressed && self.is_view_zoomed() {
            self.dragging.set(true);
            self.dragged.set(false);
            self.drag_x.set(Mouse::position().x);
            self.drag_y.set(Mouse::position().y);
        }

        if kind == WindowEventType::DoubleClicked {
            let mut point = Vector::default();
            if !self.get_mouse_point(&mut point) {
                return true;
            }
            if let Some(object) = self.find_object(point, false) {
                if object.kind.get() == NavMapObjectKind::Solar {
                    self.show_information(&object);
                }
                return true;
            }
            self.show_zone_information(point);
            return true;
        }

        if kind == WindowEventType::Released && !self.dragged.get() {
            self.open_popup();
        }
        true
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
            self.open();
            self.move_time.set(self.move_duration.get());
            self.show();
            let controls = self.controls();
            if !self.is_view_universe() {
                controls.universe_button.show();
                self.update_mode_buttons(false);
                if self.objective_zones.borrow().is_empty()
                    && Self::map_mode() == NavMapMode::Missions
                {
                    self.set_mode(NavMapMode::Physical);
                }
                Self::house_labels(&controls, true);
            }
            controls.no_best_path_text.hide();
            return false;
        }
        if command == WindowCommand::Hide {
            self.hide();
            let window = self.window3_d_rc();
            WindowManager::set_parent(Some(&window), None);
            WindowManager::destroy(Some(&window));
            return true;
        }
        false
    }
    fn draw(&self) {
        let controls = self.controls();
        let panels: [Rc<dyn WindowControl>; 13] = [
            controls.right_window.clone(),
            controls.left_window.clone(),
            controls.mission_title.clone(),
            controls.mission_text.clone(),
            controls.clear_waypoints_button.clone(),
            controls.clear_waypoints_text.clone(),
            controls.abort_button.clone(),
            controls.abort_text.clone(),
            controls.abort_yes_button.clone(),
            controls.abort_yes_text.clone(),
            controls.abort_no_button.clone(),
            controls.abort_no_text.clone(),
            controls.row_scroll.clone(),
        ];
        for window in &panels {
            draw_visible(window);
        }
        if let Some(briefing) = &controls.briefing {
            briefing.text.draw();
            briefing.continue_button.draw();
            briefing.continue_text.draw();
        }
        for row_index in 0..Self::INFO_ROW_COUNT {
            if row_index != self.hovered_row.get() {
                draw_visible(&controls.row_frames[row_index as usize]);
            }
            draw_visible(&controls.row_texts[row_index as usize]);
        }
        for row_index in 0..Self::INFO_ROW_COUNT {
            if row_index == self.hovered_row.get() {
                draw_visible(&controls.row_frames[row_index as usize]);
            }
        }
        let row_frames: Vec<Option<Rc<dyn WireStaticControl>>> =
            controls.row_frames.iter().cloned().map(Some).collect();
        WireControls::share_sides(&row_frames, Self::INFO_ROW_COUNT);
        if IButtonMover::is_active(self)
            || (!self.panels_shown.get()
                && controls
                    .clear_waypoints_button
                    .window3_d_base()
                    .visible
                    .get())
        {
            NeuroNet::flush_controls();
        }
        self.draw_model();

        let mut viewport = [0; 4];
        OpenGl::get_viewport(&mut viewport);
        let mut width = FloatConversion::float_to_int(self.map_pixel_size.get().x);
        let mut height = FloatConversion::float_to_int(self.map_pixel_size.get().y);
        let mut top = FloatConversion::float_to_int(self.map_pixel_corner.get().y);
        let mut left = FloatConversion::float_to_int(self.map_pixel_corner.get().x);
        if top + height > DisplayManager::screen_height() {
            height = DisplayManager::screen_height() - top;
        }
        if left + width > DisplayManager::screen_width() {
            width = DisplayManager::screen_width() - left;
        }
        if top < 0 {
            top = 0;
        }
        if left < 0 {
            left = 0;
        }
        OpenGl::set_viewport(
            left,
            DisplayManager::screen_height() - top - height,
            width,
            height,
        );
        OpenGl::set_camera(Some(&self.camera()));

        let mode = Self::map_mode();
        if mode != NavMapMode::Infocard && mode != NavMapMode::Bases && mode != NavMapMode::Legend {
            if self.is_view_universe() {
                self.render_model(&self.universe_map);
            }
            if self.view.get() == NavMapView::System
                || (self.next_view.get() == NavMapView::System && !self.is_view_universe())
            {
                self.render_model(&self.system_view_map);
            }
            if self.is_view_zoomed() || self.next_view.get() == NavMapView::Zoomed {
                self.render_model(&self.zoomed_view_map);
            }
            if self.is_view_universe() {
                self.draw_jumps();
            } else {
                self.draw_zone_shapes();
                self.draw_fields();
                self.draw_lanes();
            }
            self.draw_routes();
            if ClientConfig::is_option_on(ConfigOption::Objects) {
                self.draw_objects();
            }
            self.draw_group();
        } else {
            let saved = Self::model_transform(&self.system_view_map);
            let mut full = Transform::identity();
            full.translation.z = Self::MAP_DEPTH;
            Self::set_model_transform(&self.system_view_map, full);
            Self::update_model_joints(&self.system_view_map);
            self.render_model(&self.system_view_map);
            Self::set_model_transform(&self.system_view_map, saved);
            Self::update_model_joints(&self.system_view_map);
            if mode == NavMapMode::Legend {
                if self.legend_model.instance().is_none() {
                    self.legend_model.load(
                        Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legend.3db"),
                        None,
                        false,
                    );
                    Self::set_model_position(&self.legend_model, self.map_model_position);
                    Self::stretch_model(&self.legend_model);
                }
                self.render_model(&self.legend_model);
            }
        }
        if self.fading.get() {
            self.system_view_map.set_color(Rgba::new_u8_u8_u8_u8(
                255,
                255,
                255,
                FloatConversion::float_to_int(self.move_progress.get() * 255.0) as u8,
            ));
            self.render_model(&self.system_view_map);
            self.system_view_map
                .set_color(Rgba::new_u8_u8_u8_u8(255, 255, 255, 255));
        }

        OpenGl::set_viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
        OpenGl::set_camera(Some(&WindowManager::get_camera()));
        if !self.is_view_universe() && Self::labels_shown() {
            self.draw_labels();
        }
        if controls.popup_bridge.window3_d_base().visible.get() {
            NeuroNet::flush_controls();
        }
        self.drawn.set(true);

        let windows: [Rc<dyn WindowControl>; 32] = [
            controls.universe_button.clone(),
            controls.label_button.clone(),
            controls.ship_button.clone(),
            controls.close_button.clone(),
            controls.no_best_path_text.clone(),
            controls.physical_button.clone(),
            controls.legend_button.clone(),
            controls.bases_button.clone(),
            controls.political_button.clone(),
            controls.house_labels[0].clone(),
            controls.house_labels[1].clone(),
            controls.house_labels[2].clone(),
            controls.house_labels[3].clone(),
            controls.patrol_button.clone(),
            controls.mission_button.clone(),
            controls.mineable_button.clone(),
            controls.mode_title.clone(),
            controls.reputation_buttons[0].clone(),
            controls.reputation_buttons[1].clone(),
            controls.reputation_buttons[2].clone(),
            controls.zoom_in_button.clone(),
            controls.zoom_out_button.clone(),
            controls.info_button.clone(),
            controls.clear_waypoint_button.clone(),
            controls.popup_bridge.clone(),
            controls.set_waypoint_button.clone(),
            controls.best_path_button.clone(),
            controls.jump_to_system_button.clone(),
            controls.select_object_button.clone(),
            controls.infocard.clone(),
            controls.close_infocard_button.clone(),
            controls.close_infocard_text.clone(),
        ];
        for window in windows
            .iter()
            .chain(&controls.grid_columns)
            .chain(&controls.grid_rows)
        {
            draw_visible(window);
        }

        let is_visible = |text: &Rc<dyn TextControl>| text.window3_d_base().visible.get();
        if mode == NavMapMode::Bases {
            let mouse = Mouse::position();
            let mut direction =
                MouseRay::pixel_to_world(&WindowManager::camera(), mouse.x, mouse.y);
            direction.normalize();
            for (name_text, system_text) in controls
                .list_name_texts
                .iter()
                .zip(&controls.list_system_texts)
            {
                if !is_visible(name_text) || !is_visible(system_text) {
                    continue;
                }
                let mut color = InterfaceColors::light_blue();
                if name_text.hit_test(direction) || system_text.hit_test(direction) {
                    color = InterfaceColors::blink();
                }
                Self::set_text_color(name_text, color, true);
                Self::set_text_color(system_text, color, true);
                name_text.draw();
                system_text.draw();
            }
            draw_visible(&controls.list_scroll);
            for (header_index, header) in controls.list_headers.iter().enumerate() {
                if !is_visible(header) {
                    continue;
                }
                let mut color = InterfaceColors::light_blue();
                if self.list_sorted_by_name.get() == (header_index == 0) {
                    color = InterfaceColors::yellow();
                } else if header.hit_test(direction) {
                    color = InterfaceColors::blink();
                }
                Self::set_text_color(header, color, true);
                header.draw();
            }
        }
        if mode == NavMapMode::Legend {
            for label in &controls.legend_labels {
                label.draw();
            }
        } else if mode != NavMapMode::Infocard && mode != NavMapMode::Bases {
            draw_visible(&controls.system_title);
        }
    }
}

impl WindowControl for NeuroNetNavMap {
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
        let controls = self.controls();
        match message {
            ControlNotification::ScrollChanged | ControlNotification::Clicked => {
                if message == ControlNotification::ScrollChanged {
                    if same_object(sender, Some(&controls.row_scroll)) {
                        self.first_row_entry.set(value);
                        self.list_rows();
                        return true;
                    }
                    if same_object(sender, Some(&controls.list_scroll)) {
                        self.first_list_entry.set(value);
                        self.list_entries();
                        return true;
                    }
                }
                if IButtonMover::is_active(self) {
                    return false;
                }
                self.handle_click(sender)
            }
            ControlNotification::MouseEnter | ControlNotification::MouseLeave => {
                for row_index in 0..Self::INFO_ROW_COUNT {
                    if same_object(sender, Some(&controls.row_frames[row_index as usize])) {
                        if message == ControlNotification::MouseEnter {
                            self.hovered_row.set(row_index);
                        } else if self.hovered_row.get() == row_index {
                            self.hovered_row.set(-1);
                        }
                        return false;
                    }
                }
                false
            }
            _ => false,
        }
    }
}

impl IDataViewOwner for NeuroNetNavMap {}

impl EventIHandler for NeuroNetNavMap {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::Cancel && self.is_briefing_map.get() {
            MissionBriefing::set_done();
            self.handle_command(WindowCommand::Hide, None, 0);
            return true;
        }
        false
    }
}

impl IButtonMover for NeuroNetNavMap {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        self.button_mover_state.clone()
    }
}

pub struct NeuroNetNavMapControlSet {
    pub this: Weak<Self>,
    pub right_window: Rc<dyn WindowControl>,
    pub left_window: Rc<dyn WindowControl>,
    pub universe_button: Rc<dyn WindowControl>,
    pub label_button: Rc<dyn WindowControl>,
    pub close_button: Rc<dyn WindowControl>,
    pub ship_button: Rc<dyn WindowControl>,
    pub system_title: Rc<dyn WindowControl>,
    pub no_best_path_text: Rc<dyn TextControl>,
    pub legend_button: Rc<dyn WindowControl>,
    pub bases_button: Rc<dyn WindowControl>,
    pub physical_button: Rc<dyn WindowControl>,
    pub political_button: Rc<dyn WindowControl>,
    pub patrol_button: Rc<dyn WindowControl>,
    pub mineable_button: Rc<dyn WindowControl>,
    pub mission_button: Rc<dyn WindowControl>,
    pub zoom_in_button: Rc<dyn WindowControl>,
    pub zoom_out_button: Rc<dyn WindowControl>,
    pub set_waypoint_button: Rc<dyn WindowControl>,
    pub best_path_button: Rc<dyn WindowControl>,
    pub jump_to_system_button: Rc<dyn WindowControl>,
    pub select_object_button: Rc<dyn WindowControl>,
    pub info_button: Rc<dyn WindowControl>,
    pub clear_waypoint_button: Rc<dyn WindowControl>,
    pub mission_text: Rc<dyn RichTextWindow>,
    pub infocard: Rc<dyn RichTextWindow>,
    pub mission_title: Rc<dyn TextControl>,
    pub clear_waypoints_button: Rc<dyn WindowControl>,
    pub clear_waypoints_text: Rc<dyn WindowControl>,
    pub abort_button: Rc<dyn WindowControl>,
    pub abort_text: Rc<dyn WindowControl>,
    pub abort_yes_button: Rc<dyn WindowControl>,
    pub abort_yes_text: Rc<dyn WindowControl>,
    pub abort_no_button: Rc<dyn WindowControl>,
    pub abort_no_text: Rc<dyn WindowControl>,
    pub popup_bridge: Rc<dyn WindowControl>,
    pub row_scroll: Rc<dyn UIScroll>,
    pub mode_title: Rc<dyn WindowControl>,
    pub close_infocard_button: Rc<dyn WindowControl>,
    pub close_infocard_text: Rc<dyn WindowControl>,
    pub list_scroll: Rc<dyn UIScroll>,
    pub row_frames: Vec<Rc<dyn WireStaticControl>>,
    pub row_texts: Vec<Rc<dyn TextControl>>,
    pub house_labels: Vec<Rc<dyn WindowControl>>,
    pub grid_columns: Vec<Rc<dyn WindowControl>>,
    pub grid_rows: Vec<Rc<dyn WindowControl>>,
    pub legend_labels: Vec<Rc<dyn TextControl>>,
    pub reputation_buttons: Vec<Rc<dyn WindowControl>>,
    pub list_name_texts: Vec<Rc<dyn TextControl>>,
    pub list_system_texts: Vec<Rc<dyn TextControl>>,
    pub list_headers: Vec<Rc<dyn TextControl>>,
    pub briefing: Option<Rc<NeuroNetNavMapBriefingControls>>,
}

impl NeuroNetNavMapControlSet {
    pub fn new(window: &Rc<NeuroNetNavMap>) -> Rc<Self> {
        let right_window = window.create_static(
            Some("NavMapRightWindow"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_right.cmp"),
                position: Vector::new(0.19, -0.23, -0.22),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let left_window = window.create_static(
            Some("NavMapLeftWindow"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_left.cmp"),
                position: Vector::new(1.045, -0.23, -0.22),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        window.base.size.set(Vector::new(0.35, 0.33, 0.0).into());

        let button_size = Vector::new(0.018, 0.018, 0.0);
        let universe_button = window.create_button_control(
            Some("NavMapUniverseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_universebutton.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(-0.26, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_UNIVERSE_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let label_button = window.create_button_control(
            Some("NavMapLabelButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_labels.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(-0.214, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_TOGGLE_LABELS_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let close_button = window.create_button_control(
            Some("NavMapCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.258, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let briefing = if window.is_briefing_map.get() {
            close_button.hide();
            let briefing_text = window.create_text(
                Some("MissionBriefingText"),
                TextSpec {
                    font: Some("MissionObjective"),
                    position: Vector::new(-0.76, 0.47, 0.0),
                    hardpoint: None,
                    width: 1.48,
                    height: 0.06,
                    ids: NeuroNetNavMap::IDS_MISSION_BRIEFING,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            let continue_button: Rc<dyn WindowControl> = window.create_button(
                Some("NavMapContinueButton"),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(-0.004, -0.443, 0.0),
                    size: Vector::new(0.153, 0.036, 0.0),
                    white: false,
                    tool_tip: NeuroNetNavMap::IDS_CONTINUE_MISSION_TIP,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            let continue_text: Rc<dyn WindowControl> = window.create_text(
                Some("NavMapContinueText"),
                TextSpec {
                    font: Some("ButtonText"),
                    position: Vector::new(-0.76, -0.418, 0.0),
                    hardpoint: None,
                    width: 1.51,
                    height: 0.03,
                    ids: NeuroNetDealer::IDS_CONTINUE,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            );
            EventIHandler::add(&**window, UserCommand::Cancel);
            Some(NeuroNetNavMapBriefingControls::new(
                &briefing_text,
                &continue_button,
                &continue_text,
            ))
        } else {
            None
        };
        let ship_button = window.create_button_control(
            Some("NavMapShipButton"),
            ButtonSpec {
                model: Some("Interface\\neuronet\\inventory\\gotoship.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.212, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_PLAYER_LOCATION_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let system_title = window.create_text(
            Some("NavMapSystemName"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(-0.274, -0.252, 0.0),
                hardpoint: None,
                width: 0.549,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let no_best_path_text = window.create_text(
            Some("NavMapNoBestPathText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.314, -0.222, 0.0),
                hardpoint: None,
                width: 0.64,
                height: 0.06,
                ids: NeuroNetNavMap::IDS_NO_BEST_PATH,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        NeuroNetNavMap::set_text_color(&no_best_path_text, InterfaceColors::yellow(), true);
        let legend_button = window.create_button_control(
            Some("NavMapLegendFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legendtoggle.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(0.092, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_LEGEND_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let bases_button = window.create_button_control(
            Some("NavMapBaseListFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_knownbases.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(0.138, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_BASE_LIST_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let physical_button = window.create_button_control(
            Some("NavMapPhysicalFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_physical.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(-0.092, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_PHYSICAL_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        physical_button.set_selected(true);
        let political_button = window.create_button_control(
            Some("NavMapPoliticalFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_political.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(-0.046, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_POLITICAL_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let patrol_button = window.create_button_control(
            Some("NavMapPatrolFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_patrol.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(0.0, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_PATROL_PATH_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let mineable_button = window.create_button_control(
            Some("NavMapmineableFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_minablezonefilter.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(0.046, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_MINEABLE_ZONES_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let mission_button = window.create_button_control(
            Some("NavMapMissionFilter"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_missions.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: Vector::new(-0.018, 0.295, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_MISSION_ZONES_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );

        let reputation_buttons: Vec<Rc<dyn WindowControl>> = vec![
            window.create_button_control(
                Some("NavMapAllFilter"),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_allzonefilter.3db"),
                    toggled_model: None,
                    sound: Some("ui_filter_select"),
                    event_name: None,
                    offset: Vector::new(0.161, 0.246, 0.0),
                    hardpoint: None,
                    size: button_size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: NeuroNetNavMap::IDS_NEUTRAL_TIP,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            ),
            window.create_button_control(
                Some("NavMapHostileFilter"),
                ButtonSpec {
                    model: Some(
                        "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_hostilezonefilter.3db",
                    ),
                    toggled_model: None,
                    sound: Some("ui_filter_select"),
                    event_name: None,
                    offset: Vector::new(0.207, 0.246, 0.0),
                    hardpoint: None,
                    size: button_size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: NeuroNetNavMap::IDS_HOSTILE_TIP,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            ),
            window.create_button_control(
                Some("NavMapFriendlyFilter"),
                ButtonSpec {
                    model: Some(
                        "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_friendlyzonefilter.3db",
                    ),
                    toggled_model: None,
                    sound: Some("ui_filter_select"),
                    event_name: None,
                    offset: Vector::new(0.253, 0.246, 0.0),
                    hardpoint: None,
                    size: button_size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: NeuroNetNavMap::IDS_FRIENDLY_TIP,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            ),
        ];
        NeuroNetNavMap::set_hidden_read_only_span_bool(&reputation_buttons, true);

        let popup_size = Vector::new(0.02, 0.02, 0.0);
        let top_right = Vector::new(0.25, 0.298, 0.0);
        let top_left = Vector::new(-0.68, 0.228, 0.0);
        let zoom_in_button = window.create_button_control(
            Some("NavMapInZoom"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomin.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_right,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_ZOOM_IN_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&zoom_in_button, 1.7);
        let zoom_out_button = window.create_button_control(
            Some("NavMapOutZoom"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomout.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_right,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_ZOOM_OUT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&zoom_out_button, 1.7);
        let set_waypoint_button = window.create_button_control(
            Some("NavMapSetWaypointButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_addwaypoint.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_left,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_SET_WAYPOINT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&set_waypoint_button, 1.7);
        let best_path_button = window.create_button_control(
            Some("NavMapBestPathButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_shortestpath.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_left,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_SET_BEST_PATH_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&best_path_button, 1.7);
        let jump_to_system_button = window.create_button_control(
            Some("NavMapJumpGateButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_jumptosystem.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_left,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_SYSTEM_MAP_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&jump_to_system_button, 1.7);
        let select_object_button = window.create_button_control(
            Some("NavMapSelectObjectButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selectorhand.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_left,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_TARGET_OBJECT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&select_object_button, 1.7);
        let info_button = window.create_button_control(
            Some("NavMapInfo"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_info.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_right,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_INFORMATION_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&info_button, 1.7);
        let clear_waypoint_button = window.create_button_control(
            Some("NavMapClearWaypointButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_subtractwaypoint.cmp"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: top_left,
                hardpoint: None,
                size: popup_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetNavMap::IDS_CLEAR_WAYPOINT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        NeuroNetNavMap::scale_model(&clear_waypoint_button, 1.7);

        let mission_text = window.create_rich_text(
            Some("NavMapInfoText"),
            0.27,
            0.33,
            Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.93, -0.06, 0.0),
            true,
        );
        mission_text.window3_d_base().visible.set(false);
        let infocard = window.create_rich_text(
            Some("NavMapInfoCard"),
            0.43,
            0.41,
            Vector::new(0.4, -0.02, 0.0),
            true,
        );
        infocard.window3_d_base().visible.set(false);
        let mission_title = window.create_text(
            Some("NavMapInfoTitle"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.36, 0.256, 0.0),
                hardpoint: None,
                width: 0.32,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let clear_waypoints_button = window.create_button(
            Some("NavMapClearAllWaypointsButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(NeuroNetNavMap::PANEL_RIGHT - 0.516, -0.237, 0.0),
                size: Vector::new(0.146, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetNavMap::IDS_CLEAR_ALL_WAYPOINTS_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let clear_waypoints_text = window.create_text(
            Some("NavMapClearAllWaypointsText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(NeuroNetNavMap::PANEL_RIGHT - 0.659, -0.209, 0.0),
                hardpoint: None,
                width: 0.288,
                height: 0.03,
                ids: NeuroNetNavMap::IDS_CLEAR_ALL_WAYPOINTS,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let abort_button = window.create_button(
            Some("NavMapAbortMissionButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.53, -0.23, 0.0),
                size: Vector::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetNavMap::IDS_ABORT_MISSION_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let abort_text = window.create_text(
            Some("NavMapAbortMissionText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.397, -0.206, 0.0),
                hardpoint: None,
                width: 0.266,
                height: 0.03,
                ids: NeuroNetNavMap::IDS_ABORT_MISSION,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        NeuroNetNavMap::set_hidden_read_only_span_bool(
            &[abort_button.clone(), abort_text.clone()],
            true,
        );
        let abort_yes_button = window.create_button(
            Some("NavMapAbortYesButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.447, -0.23, 0.0),
                size: Vector::new(0.067, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetNavMap::IDS_CONFIRM_ABORT_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let abort_yes_text = window.create_text(
            Some("NavMapAbortYesText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.381, -0.206, 0.0),
                hardpoint: None,
                width: 0.132,
                height: 0.03,
                ids: ResourceStrings::IDS_YES,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let abort_no_button = window.create_button(
            Some("NavMapAbortNoButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.617, -0.23, 0.0),
                size: Vector::new(0.067, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetNavMap::IDS_CANCEL_ABORT_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let abort_no_text = window.create_text(
            Some("NavMapAbortNoText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(NeuroNetNavMap::PANEL_LEFT + 0.55, -0.206, 0.0),
                hardpoint: None,
                width: 0.132,
                height: 0.03,
                ids: ResourceStrings::IDS_NO,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        NeuroNetNavMap::set_hidden_read_only_span_bool(
            &[
                abort_yes_button.clone(),
                abort_yes_text.clone(),
                abort_no_button.clone(),
                abort_no_text.clone(),
            ],
            true,
        );
        let popup_bridge = window.create_static(
            Some("NavMapOptionBridge"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selector.3db"),
                position: Vector::new(0.0, 0.0, 0.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        popup_bridge.hide();

        let mut row_frames: Vec<Rc<dyn WireStaticControl>> = Vec::new();
        let mut row_texts: Vec<Rc<dyn TextControl>> = Vec::new();
        for row_index in 0..NeuroNetNavMap::INFO_ROW_COUNT {
            let row_frame_name = format!("NavMapMissionObjective{}", row_index + 1);
            row_frames.push(window.create_wire_static(
                Some(&row_frame_name),
                Vector::new(
                    NeuroNetNavMap::PANEL_RIGHT - 0.547,
                    NeuroNetNavMap::ROW_FRAME_Y[row_index as usize],
                    0.0,
                ),
                Vector::new(0.146, 0.068, 0.0),
                false,
                StringId::None,
                None,
            ));
        }
        let row_scroll = window.create_scroll(
            Some("NavMapMissionObjectiveScroll"),
            Vector::new(NeuroNetNavMap::PANEL_RIGHT + 0.3261, -0.058, 0.0),
            0.019,
            0.285,
            ScrollRange {
                first: 0,
                last: 5,
                page: NeuroNetNavMap::INFO_ROW_COUNT,
            },
            false,
        );
        for row_index in 0..NeuroNetNavMap::INFO_ROW_COUNT {
            let row_text_name = format!("NavMapMissionObjectiveText{}", row_index + 1);
            row_texts.push(window.create_text(
                Some(&row_text_name),
                TextSpec {
                    font: Some("NewsMission"),
                    position: Vector::new(
                        NeuroNetNavMap::PANEL_RIGHT - 0.686,
                        NeuroNetNavMap::ROW_TEXT_Y[row_index as usize],
                        0.0,
                    ),
                    hardpoint: None,
                    width: 0.285,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
            row_texts[row_index as usize].block().set_wrap(true);
        }

        let house_labels: Vec<Rc<dyn WindowControl>> = vec![
            window.create_text(
                Some("NavMapLibertyLabel"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(-0.055, -0.09, 0.0),
                    hardpoint: None,
                    width: 0.132,
                    height: 0.03,
                    ids: NeuroNetArrivalText::IDS_LIBERTY,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ),
            window.create_text(
                Some("NavMapBretoniaLabel"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(-0.245, -0.123, 0.0),
                    hardpoint: None,
                    width: 0.132,
                    height: 0.03,
                    ids: NeuroNetArrivalText::IDS_BRETONIA,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ),
            window.create_text(
                Some("NavMapKusariLabel"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(0.005, 0.121, 0.0),
                    hardpoint: None,
                    width: 0.132,
                    height: 0.03,
                    ids: NeuroNetArrivalText::IDS_KUSARI,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ),
            window.create_text(
                Some("NavMapRheinlandLabel"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(0.065, -0.15, 0.0),
                    hardpoint: None,
                    width: 0.132,
                    height: 0.03,
                    ids: NeuroNetArrivalText::IDS_RHEINLAND,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ),
        ];
        NeuroNetNavMap::set_hidden_read_only_span_bool(&house_labels, true);
        let mode_title = window.create_text(
            Some("NavMapFilterTitle"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.274, 0.266, 0.0),
                hardpoint: None,
                width: 0.547,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );

        let mut grid_columns: Vec<Rc<dyn WindowControl>> = Vec::new();
        let mut grid_rows: Vec<Rc<dyn WindowControl>> = Vec::new();
        for column_index in 0..NeuroNetNavMap::GRID_SIZE {
            let name = format!("NavMapGridLetter{}", (b'A' + column_index as u8) as char);
            let ids = StringId(FormattedStringIds::IDS_GRID_LETTERS.0 + column_index as u32);
            grid_columns.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("Normal"),
                    position: Vector::new(column_index as f32 * 0.07 - 0.279, -0.294, 0.0),
                    hardpoint: None,
                    width: 0.08,
                    height: 0.03,
                    ids,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            ));
        }
        for row_index in 0..NeuroNetNavMap::GRID_SIZE {
            let name = format!("NavMapGridNumber{}", row_index + 1);
            let ids = StringId(FormattedStringIds::IDS_DIGITS.0 + 1 + row_index as u32);
            grid_rows.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("Normal"),
                    position: Vector::new(-0.309, 0.252 - row_index as f32 * 0.07, 0.0),
                    hardpoint: None,
                    width: 0.032,
                    height: 0.03,
                    ids,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            ));
        }

        let mut legend_labels: Vec<Rc<dyn TextControl>> = Vec::new();
        for label_index in 0..NeuroNetNavMap::LEGEND_LABEL_COUNT as usize {
            let label = window.create_text(
                Some(NeuroNetNavMap::LEGEND_LABEL_NAMES[label_index]),
                TextSpec {
                    font: Some("Normal"),
                    position: Vector::new(-0.159, NeuroNetNavMap::LEGEND_LABEL_Y[label_index], 0.0),
                    hardpoint: None,
                    width: 0.53,
                    height: 0.03,
                    ids: NeuroNetNavMap::LEGEND_LABEL_IDS[label_index],
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            label.hide();
            NeuroNetNavMap::set_text_color(&label, InterfaceColors::light_blue(), true);
            legend_labels.push(label);
        }

        let close_infocard_button = window.create_button(
            Some("NavMapCloseInfocardButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(0.0, -0.254, 0.0),
                size: Vector::new(0.133, 0.026, 0.0),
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
                position: Vector::new(-0.133, -0.229, 0.0),
                hardpoint: None,
                width: 0.266,
                height: 0.03,
                ids: ResourceStrings::IDS_CLOSE_BUTTON,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        close_infocard_button.hide();
        close_infocard_text.hide();

        let mut list_name_texts: Vec<Rc<dyn TextControl>> = Vec::new();
        let mut list_system_texts: Vec<Rc<dyn TextControl>> = Vec::new();
        for row_index in 0..NeuroNetNavMap::LIST_ROW_COUNT {
            let row_y = 0.171 - row_index as f32 * 0.03;
            let name = format!("NavMapBaseText{row_index}");
            list_name_texts.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(-0.259, row_y, 0.0),
                    hardpoint: None,
                    width: 0.39,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
            let name = format!("NavMapBaseSystemText{row_index}");
            list_system_texts.push(window.create_text(
                Some(&name),
                TextSpec {
                    font: Some("ItemName"),
                    position: Vector::new(0.019, row_y, 0.0),
                    hardpoint: None,
                    width: 0.21,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            ));
        }
        let mut list_headers: Vec<Rc<dyn TextControl>> = Vec::new();
        let list_scroll = window.create_scroll(
            Some("NavMapBaseListScroll"),
            Vector::new(0.829, -0.058, 0.0),
            0.019,
            0.406,
            ScrollRange {
                first: 0,
                last: 5,
                page: 3,
            },
            false,
        );
        list_headers.push(window.create_text(
            Some("NavMapBaseTitleText"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(-0.261, 0.219, 0.0),
                hardpoint: None,
                width: 0.279,
                height: 0.03,
                ids: NeuroNetCommodityByBase::IDS_BASE_TITLE,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        ));
        list_headers.push(window.create_text(
            Some("NavMapSystemTitleText"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.016, 0.219, 0.0),
                hardpoint: None,
                width: 0.219,
                height: 0.03,
                ids: NeuroNetCommodityByBase::IDS_SYSTEM_TITLE,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        ));

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            right_window,
            left_window,
            universe_button,
            label_button,
            close_button,
            ship_button,
            system_title,
            no_best_path_text,
            legend_button,
            bases_button,
            physical_button,
            political_button,
            patrol_button,
            mineable_button,
            mission_button,
            zoom_in_button,
            zoom_out_button,
            set_waypoint_button,
            best_path_button,
            jump_to_system_button,
            select_object_button,
            info_button,
            clear_waypoint_button,
            mission_text,
            infocard,
            mission_title,
            clear_waypoints_button,
            clear_waypoints_text,
            abort_button,
            abort_text,
            abort_yes_button,
            abort_yes_text,
            abort_no_button,
            abort_no_text,
            popup_bridge,
            row_scroll,
            mode_title,
            close_infocard_button,
            close_infocard_text,
            list_scroll,
            row_frames,
            row_texts,
            house_labels,
            grid_columns,
            grid_rows,
            legend_labels,
            reputation_buttons,
            list_name_texts,
            list_system_texts,
            list_headers,
            briefing,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetNavMapBriefingControls {
    pub this: Weak<Self>,
    pub text: Rc<dyn TextControl>,
    pub continue_button: Rc<dyn WindowControl>,
    pub continue_text: Rc<dyn WindowControl>,
}

impl NeuroNetNavMapBriefingControls {
    pub fn new(
        text: &Rc<dyn TextControl>,
        continue_button: &Rc<dyn WindowControl>,
        continue_text: &Rc<dyn WindowControl>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text: text.clone(),
            continue_button: continue_button.clone(),
            continue_text: continue_text.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn text(&self) -> Rc<dyn TextControl> {
        self.text.clone()
    }
    pub fn continue_button(&self) -> Rc<dyn WindowControl> {
        self.continue_button.clone()
    }
    pub fn continue_text(&self) -> Rc<dyn WindowControl> {
        self.continue_text.clone()
    }
}

#[derive(Clone, Copy, Default)]
pub struct NeuroNetNavMapFieldTexture {
    pub property: ZoneProperties,
    pub texture: i32,
}

impl NeuroNetNavMapFieldTexture {
    pub fn new(property: ZoneProperties, texture: i32) -> Self {
        Self { property, texture }
    }
}

pub struct NeuroNetNavMapFieldBatch {
    pub texture: i32,
    pub start: usize,
    pub index_count: u32,
}

pub struct NeuroNetNavMapNavMapObject {
    pub this: Weak<Self>,
    pub kind: Cell<NavMapObjectKind>,
    pub r#type: Cell<ObjectType>,
    pub model: Rc<Object3D>,
    pub position: Cell<Vector>,
    pub radius: Cell<f32>,
    pub base_radius: Cell<f32>,
    pub angle: Cell<f32>,
    pub shown: Cell<bool>,
    pub name_ids: Cell<StringId>,
    pub infocard_ids: Cell<StringId>,
    pub pulse_color: Cell<PulseColor>,
    pub mark_number: Cell<Option<i32>>,
    pub waypoint_number: Cell<i32>,
    pub system: RefCell<Option<Rc<dyn UniverseStarSystem>>>,
    pub pulse_speed: Cell<f32>,
    pub pulse: Cell<f32>,
    pub object_id: Cell<ObjectId>,
    pub visit: Cell<VisitState>,
    pub label: RefCell<Option<Rc<TextBlock>>>,
    pub label_width: Cell<f32>,
    pub label_marked: Cell<bool>,
    pub marked: Cell<bool>,
}

impl NeuroNetNavMapNavMapObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind: Cell::new(NavMapObjectKind::Solar),
            r#type: Cell::new(ObjectType::default()),
            model: Object3D::new(),
            position: Cell::new(Vector::default()),
            radius: Cell::new(0.0),
            base_radius: Cell::new(0.0),
            angle: Cell::new(0.0),
            shown: Cell::new(false),
            name_ids: Cell::new(StringId::None),
            infocard_ids: Cell::new(StringId::None),
            pulse_color: Cell::new(PulseColor::default()),
            mark_number: Cell::new(None),
            waypoint_number: Cell::new(0),
            system: RefCell::new(None),
            pulse_speed: Cell::new(0.0),
            pulse: Cell::new(0.0),
            object_id: Cell::new(ObjectId::default()),
            visit: Cell::new(VisitState::default()),
            label: RefCell::new(None),
            label_width: Cell::new(0.0),
            label_marked: Cell::new(false),
            marked: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        if let Some(label) = self.label.borrow().as_ref() {
            label.delete();
        }
        self.model.delete();
    }
    pub fn required_system(&self) -> Rc<dyn UniverseStarSystem> {
        self.system
            .borrow()
            .clone()
            .expect("The map object has no star system.")
    }
    pub fn visit_id(&self) -> u32 {
        if self.object_id.get() != ObjectId::none() {
            return self.object_id.get().value;
        }
        self.system
            .borrow()
            .as_ref()
            .map_or(0, |system| system.get_id().value)
    }
    pub fn set_pulse_color(&self, value: i32, alpha: i32) {
        let level = value as u8 as f32 * (1.0 / 255.0);
        let opacity = alpha as u8 as f32 * (1.0 / 255.0);
        let set = |red: f32, green: f32, blue: f32| {
            self.model.color.r.set(red);
            self.model.color.g.set(green);
            self.model.color.b.set(blue);
            self.model.color.alpha.set(opacity);
        };
        match self.pulse_color.get() {
            PulseColor::Red => set(1.0, level, level),
            PulseColor::Green => set(level, 1.0, level),
            PulseColor::Blue => set(level, level, 1.0),
            PulseColor::Cyan => set(level, 1.0, 1.0),
            PulseColor::Magenta => {
                self.model
                    .set_color(Rgba::new_u8_u8_u8_u8(0xFF, value as u8, 0xFF, alpha as u8))
            }
            PulseColor::Yellow => {
                self.model
                    .set_color(Rgba::new_u8_u8_u8_u8(0xFF, 0xFF, value as u8, alpha as u8))
            }
            PulseColor::Gray => self.model.set_color(Rgba::new_u8_u8_u8_u8(
                value as u8,
                value as u8,
                value as u8,
                alpha as u8,
            )),
            _ => {}
        }
    }
}

#[derive(Default)]
pub struct NeuroNetNavMapNavMapEntry {
    pub this: Weak<Self>,
    pub system_id: SystemId,
    pub position: Vector,
    pub name_index: i32,
    pub system_name_index: i32,
}

impl NeuroNetNavMapNavMapEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system_id: Default::default(),
            position: Default::default(),
            name_index: Default::default(),
            system_name_index: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetNavMapNavMapLabel {
    pub this: Weak<Self>,
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
    pub object: Rc<NeuroNetNavMapNavMapObject>,
}

impl NeuroNetNavMapNavMapLabel {
    pub fn new(
        x: f32,
        y: f32,
        width: f32,
        height: f32,
        object: Rc<NeuroNetNavMapNavMapObject>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            x,
            y,
            width,
            height,
            object,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NeuroNetNavMapNavMapRing {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub position: Cell<Vector>,
    pub next_ring: RefCell<String>,
    pub previous_ring: RefCell<String>,
}

impl NeuroNetNavMapNavMapRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            position: Cell::new(Default::default()),
            next_ring: RefCell::new("".to_string()),
            previous_ring: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct NeuroNetNavMapNavMapLane {
    pub this: Weak<Self>,
    pub start: Vector,
    pub end: Vector,
}

impl NeuroNetNavMapNavMapLane {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: Default::default(),
            end: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetNavMapNavMapJump {
    pub this: Weak<Self>,
    pub from: Rc<NeuroNetNavMapNavMapObject>,
    pub destination: Rc<NeuroNetNavMapNavMapObject>,
    pub route: Cell<JumpRoute>,
}

impl NeuroNetNavMapNavMapJump {
    pub fn new(
        from: Rc<NeuroNetNavMapNavMapObject>,
        destination: Rc<NeuroNetNavMapNavMapObject>,
        route: JumpRoute,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            from,
            destination,
            route: Cell::new(route),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct NeuroNetNavMapNavMapVertex {
    pub position: Vector,
    pub color: u32,
    pub texture_u: f32,
    pub texture_v: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct NeuroNetNavMapNavMapColorVertex {
    pub position: Vector,
    pub color: u32,
}

#[derive(Default)]
pub struct NeuroNetNavMapMapFrame {
    pub this: Weak<Self>,
    pub corner: Cell<Vector>,
    pub size: Cell<Vector>,
}

impl NeuroNetNavMapMapFrame {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            corner: Cell::new(Default::default()),
            size: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
