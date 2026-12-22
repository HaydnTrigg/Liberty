use crate::ClientConfig;
use crate::ConfigOption;
use crate::bases::LocationController;
use crate::bases::LocationMarket;
use crate::bases::LocationMarketGood;
use crate::bases::NavBar;
use crate::bases::ShipObject;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientRoot;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::utf16_length;
use crate::common::utf16_prefix;
use crate::flight::RepairItems;
use crate::flight::Space;
use crate::flight::WeaponGroups;
use crate::interface::ButtonSpec;
use crate::interface::CargoBarControl;
use crate::interface::CargoBarSpec;
use crate::interface::ControlNotification;
use crate::interface::HardpointKind;
use crate::interface::HardpointTypes;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::ScrollRange;
use crate::interface::ShipViewControl;
use crate::interface::ShipViewControlBase;
use crate::interface::ShipViewSpec;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::TextSpec;
use crate::interface::ToggleButtonControl;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::WireButtonControlBase;
use crate::interface::WireButtonSpec;
use crate::interface::WireControls;
use crate::interface::WireStaticControl;
use crate::interface::window_cast;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window_control_handle_command;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_update;
use crate::screens::CommoditySetup;
use crate::screens::DealIcon;
use crate::screens::DealerKind;
use crate::screens::InventoryCategory;
use crate::screens::InventoryItems;
use crate::screens::KnowledgeMap;
use crate::screens::Messaging;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetCommodityByBase;
use crate::screens::NeuroNetDealer;
use crate::screens::NeuroNetMainButton;
use crate::screens::NeuroNetRepair;
use crate::screens::Player;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use crate::screens::append_style;
use crate::screens::as_window;
use crate::screens::cast_window_to;
use crate::screens::current;
use crate::screens::element;
use crate::screens::same_object;
use crate::screens::size_to_model;
use crate::screens::styled_list;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeCounterMeasure;
use liberty_game::common::ArchetypeCounterMeasureDropper;
use liberty_game::common::ArchetypeEquipment;
use liberty_game::common::ArchetypeGun;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeMine;
use liberty_game::common::ArchetypeMineDropper;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ArchetypeShieldGenerator;
use liberty_game::common::ArchetypeThruster;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GameConstants;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::HardpointType;
use liberty_game::common::IdString;
use liberty_game::common::NicknameId;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ShieldConstants;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::TextStyle;
use liberty_game::common::TransactionType;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::equipment_archetype_as;
use liberty_game::common::launcher_archetype_of;
use liberty_game::server::ReputationRelation;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderOptions;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct InventoryRow {
    pub archetype_id: ArchetypeId,
    pub category: InventoryCategory,
    pub item_count: i32,
    pub price: i32,
    pub health: i32,
    pub mountable: bool,
    pub mounted: bool,
    pub no_price: bool,
    pub highlighted: u8,
    pub ids: StringId,
    pub show_count: bool,
}

thread_local! {
    static NEURO_NET_INVENTORY_INVENTORY_TAB: Cell<InventoryCategory> = const { Cell::new(InventoryCategory::Weapons) };
}

pub(crate) fn cargo_bay_hardpoint() -> CacheString {
    EquipmentItem::with_cargo_bay_hardpoint_name(|name| name.borrow().clone())
}

pub(crate) fn first_material_library(equipment: &Rc<dyn ArchetypeEquipment>) -> Option<String> {
    let client_object = current(&equipment.archetype_root_base().client_object)?;
    let client_archetype = ArchetypeClient::cast_object::<dyn ArchetypeClientRoot>(&client_object)
        .expect("Specified cast is not valid.");
    let libraries = client_archetype
        .archetype_client_root_base()
        .material_libraries
        .borrow();
    libraries.first().map(|library| library.file.value())
}

pub(crate) fn control_world<This: WindowControl + ?Sized>(this: &This) -> Transform {
    let transform = this.window3_d_base().transform.get();
    Transform::new(
        transform.orientation,
        transform.translation + this.window_control_base().offset.get(),
    )
}

pub(crate) fn dim_box(world: Transform, from: f32, to: f32, height: f32, depth: f32) {
    let pipeline = RenderHost::pipeline();
    pipeline.borrow_mut().states().z_enable = true;
    pipeline.borrow_mut().states().z_function = CompareFunction::Always;
    pipeline.borrow_mut().states().z_write_enable = true;
    OpenGl::world_transform(None, world);
    OpenGl::disable(GlCapability::Texture2D);
    OpenGl::enable(GlCapability::Blend);
    OpenGl::blend_function(BlendFactor::One, BlendFactor::InverseSourceColor);
    OpenGl::color4ub(0, 0, 0, 10);
    OpenGl::begin(PrimitiveMode::Quads);
    OpenGl::vertex3f(from, height, depth);
    OpenGl::vertex3f(from, -height, depth);
    OpenGl::vertex3f(to, -height, depth);
    OpenGl::vertex3f(to, height, depth);
    OpenGl::end();
    pipeline.borrow_mut().states().z_function = CompareFunction::LessEqual;
}

pub(crate) fn draw_model_instance<This: WindowControl + ?Sized>(this: &This) {
    let camera: Rc<dyn IRenderCamera> = WindowManager::camera();
    let instance = this.window_control_base().object.instance();
    RenderHost::renderer().render_instance(
        camera.as_ref(),
        instance.as_ref(),
        1.0,
        RenderOptions::default(),
        None,
        None,
    );
}

pub struct NeuroNetInventoryBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub shown_category: Cell<InventoryCategory>,
    pub items: Rc<InventoryItems>,
    pub is_dealer: Cell<bool>,
    pub dealer: RefCell<Option<Rc<NeuroNetDealer>>>,
    pub transfer_row: RefCell<Option<Vec<Rc<dyn WindowControl>>>>,
    pub title: RefCell<Option<Rc<dyn TextControl>>>,
    pub chosen_price: Cell<i32>,
    pub chosen_count: Cell<i32>,
    pub chosen_archetype_id: Cell<ArchetypeId>,
    pub free_hardpoint: RefCell<CacheString>,
    pub panes: RefCell<Option<Rc<NeuroNetInventoryInformationPanes>>>,
    pub selected_row: Cell<i32>,
    pub opening_equipment: Rc<EquipmentItemList>,
    pub cash_text: RefCell<Option<Rc<dyn WindowControl>>>,
    pub traded: Cell<bool>,
    pub bought_mountable: Cell<bool>,
    pub last_bought_good_id: Cell<GoodId>,
    pub bought_cargo: Cell<bool>,
    pub bought_cargo_listed: Cell<bool>,
    pub first_shown_row: Cell<u32>,
    pub listed_row_count: Cell<u32>,
    pub hover_row: Cell<i32>,
    pub scroll_bar: RefCell<Option<Rc<dyn WindowControl>>>,
    pub tabs: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_names: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_views: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_prices: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_counts: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_buttons: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_meshes: RefCell<Vec<Option<Rc<StaticControl>>>>,
    pub row_deals: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub row_damage: RefCell<Vec<Option<Rc<CargoBarControl>>>>,
    pub row_mount_toggles: RefCell<Vec<Option<Rc<ToggleButtonControl>>>>,
    pub row_mission_texts: RefCell<Vec<Option<Rc<dyn WindowControl>>>>,
    pub jettison_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub information_text: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub empty_cargo_bar: RefCell<Option<Rc<dyn WindowControl>>>,
    pub full_cargo_bar: RefCell<Option<Rc<dyn WindowControl>>>,
    pub selected_cargo_bar: RefCell<Option<Rc<dyn WindowControl>>>,
    pub close_button: RefCell<Option<Rc<dyn WindowControl>>>,
    pub cargo_label: RefCell<Option<Rc<dyn WindowControl>>>,
    pub show_ship: Cell<bool>,
    pub refresh_pending: Cell<bool>,
    pub shown_archetype_id: Cell<ArchetypeId>,
    pub shown_infocard_ids: Cell<StringId>,
    pub selected_item: RefCell<Option<Rc<EquipmentItem>>>,
    pub scratch_text: RefCell<String>,
    pub cargo_tool_tip_format: RefCell<String>,
    pub listed_equipment_version: Cell<i32>,
    pub shown_collision_groups_version: Cell<i32>,
    pub pending_volume: Cell<i32>,
    pub jettison_timer: Cell<f32>,
    jettison_dialog: RefCell<Option<Vec<Rc<dyn WindowControl>>>>,
    pub jettison_count: Cell<i32>,
    pub jettison_maximum: Cell<i32>,
    pub infocard_title: RefCell<Option<Rc<dyn WindowControl>>>,
    pub item_id_to_choose: Cell<u16>,
    pub missing_ammo_item: Rc<EquipmentItem>,
    pub trade_route_text: RefCell<Option<Rc<dyn WindowControl>>>,
    pub trade_route_button: RefCell<Option<Rc<dyn WindowControl>>>,
}

impl NeuroNetInventoryBase {
    pub const ROWS_PER_PAGE: i32 = 5;
    pub fn inventory_tab() -> InventoryCategory {
        NEURO_NET_INVENTORY_INVENTORY_TAB.with(Cell::get)
    }
    pub fn set_inventory_tab(value: InventoryCategory) {
        NEURO_NET_INVENTORY_INVENTORY_TAB.with(|cell| cell.set(value));
    }
    pub const DEAL_ICONS: [&str; 6] = [
        "Interface\\NeuroNet\\Inventory\\INV_green_circle.3db",
        "Interface\\NeuroNet\\Inventory\\INV_red_circle.3db",
        "Interface\\NeuroNet\\Inventory\\INV_yellow_circle.3db",
        "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
        "Interface\\NeuroNet\\Inventory\\INV_red_square.3db",
        "Interface\\NeuroNet\\Inventory\\INV_yellow_square.3db",
    ];
    pub const EMPTY_HARDPOINT_INFOCARD_IDS: [StringId; 10] = [
        StringId(0x38B),
        StringId(0x38C),
        StringId(0x394),
        StringId(0x38F),
        StringId(0x38D),
        StringId(0x38E),
        StringId(0x390),
        StringId(0x391),
        StringId(0x392),
        StringId(0x393),
    ];
    pub const TRANSFER_BUTTON_SLOT: i32 = 0;
    pub const TRANSFER_VIEW_SLOT: i32 = 1;
    pub const TRANSFER_MESH_SLOT: i32 = 2;
    pub const TRANSFER_NAME_SLOT: i32 = 3;
    pub const TRANSFER_HEALTH_SLOT: i32 = 4;
    pub const TRANSFER_PRICE_SLOT: i32 = 5;
    pub const TRANSFER_DEAL_SLOT: i32 = 6;
    pub const TRANSFER_SLOT_COUNT: i32 = 7;
    pub const JETTISON_TITLE_SLOT: i32 = 0;
    pub const JETTISON_SLIDER_SLOT: i32 = 1;
    pub const JETTISON_QUANTITY_TEXT_SLOT: i32 = 2;
    pub const JETTISON_QUANTITY_EDIT_SLOT: i32 = 3;
    pub const JETTISON_CANCEL_BUTTON_SLOT: i32 = 4;
    pub const JETTISON_CANCEL_TEXT_SLOT: i32 = 5;
    pub const JETTISON_ACCEPT_BUTTON_SLOT: i32 = 6;
    pub const JETTISON_ACCEPT_TEXT_SLOT: i32 = 7;
    pub const JETTISON_SLOT_COUNT: i32 = 8;
    pub const WEAPONS_TAB: i32 = 0;
    pub const CARGO_BAY_TAB: i32 = 1;
    pub const EQUIPMENT_TAB: i32 = 2;
    pub const COMMODITY_TAB: i32 = 3;
    pub const AMMO_TAB: i32 = 4;
    pub const TAB_COUNT: i32 = 5;
    pub const IDS_CARGO_SPACE: StringId = StringId(1083);
    pub const IDS_QUANTITY_TIP: StringId = StringId(3023);
    pub const IDS_UNIT_SELL_PRICE: StringId = StringId(3028);
    pub const IDS_QUANTITY_LABEL: StringId = StringId(1146);
    pub const IDS_INVENTORY_TITLE: StringId = StringId(8511);
    pub const IDS_WEAPONS_TIP: StringId = StringId(8501);
    pub const IDS_AMMUNITION_TIP: StringId = StringId(8522);
    pub const IDS_EXTERNAL_EQUIPMENT_TIP: StringId = StringId(8514);
    pub const IDS_INTERNAL_EQUIPMENT_TIP: StringId = StringId(8513);
    pub const IDS_COMMODITIES_TIP: StringId = StringId(8504);
    pub const IDS_TRADE_ROUTES_TIP: StringId = StringId(980);
    pub const IDS_TRADE_ROUTES: StringId = StringId(988);
    pub const IDS_SHIP_INFOCARD_TIP: StringId = StringId(3012);
    pub const IDS_JETTISON_TIP: StringId = StringId(3014);
    pub const IDS_JETTISON_QUESTION: StringId = StringId(1592);
    pub const IDS_CANCEL_JETTISON_TIP: StringId = StringId(1593);
    pub const IDS_ACCEPT_JETTISON_TIP: StringId = StringId(1594);
    pub const IDS_JETTISON: StringId = StringId(8518);
    pub const IDS_MOUNTED_TIP: StringId = StringId(1061);
    pub const IDS_UNMOUNTED_TIP: StringId = StringId(1062);
    pub const IDS_SHIP_INFOCARD: StringId = StringId(903);
    pub const IDS_ITEM_INFOCARD: StringId = StringId(904);
    pub const IDS_BLANK_NAME: StringId = StringId(906);
    pub const IDS_MISSION_CARGO: StringId = StringId(1398);
    pub const IDS_CARGO_SPACE_FORMAT: StringId = StringId(1179);
    pub const IDS_MOUNTED: StringId = StringId(1322);
    pub const IDS_IN_CARGO: StringId = StringId(1323);
    pub const IDS_MOVED_CARGO: StringId = StringId(1159);
    pub const IDS_STATISTICS: StringId = StringId(1761);
    pub const IDS_CLASS_PREFIX: StringId = StringId(991);
    pub const IDS_CLASS_SUFFIX: StringId = StringId(992);
    pub const IDS_GOOD_BUY_PRICE_TIP: StringId = StringId(1047);
    pub const IDS_BAD_BUY_PRICE_TIP: StringId = StringId(1048);
    pub const IDS_AVERAGE_BUY_PRICE_TIP: StringId = StringId(1049);
    pub const IDS_GOOD_SELL_PRICE_TIP: StringId = StringId(1050);
    pub const IDS_BAD_SELL_PRICE_TIP: StringId = StringId(1051);
    pub const IDS_AVERAGE_SELL_PRICE_TIP: StringId = StringId(1052);
    pub const IDS_GUN_CLASS: StringId = StringId(917);
    pub const IDS_TURRET_CLASS: StringId = StringId(918);
    pub const IDS_FIGHTER_SHIELD_CLASS: StringId = StringId(919);
    pub const IDS_ELITE_SHIELD_CLASS: StringId = StringId(920);
    pub const IDS_FREIGHTER_SHIELD_CLASS: StringId = StringId(921);
    pub const IDS_HULL_DAMAGE: StringId = StringId(1743);
    pub const IDS_SHIELD_DAMAGE: StringId = StringId(1744);
    pub const IDS_RANGE: StringId = StringId(1745);
    pub const IDS_PROJECTILE_SPEED: StringId = StringId(1746);
    pub const IDS_REFIRE_RATE: StringId = StringId(1747);
    pub const IDS_ENERGY_USAGE: StringId = StringId(1748);
    pub const IDS_EXPLOSION_RANGE: StringId = StringId(1749);
    pub const IDS_DECOY_RANGE: StringId = StringId(1750);
    pub const IDS_DECOY_EFFECTIVENESS: StringId = StringId(1751);
    pub const IDS_SHIELD_CAPACITY: StringId = StringId(1752);
    pub const IDS_REGENERATION_RATE: StringId = StringId(1753);
    pub const IDS_REGENERATION_POWER_DRAIN: StringId = StringId(1754);
    pub const IDS_THRUSTER_TOP_SPEED: StringId = StringId(1756);
    pub const IDS_REPAIR_CAPACITY: StringId = StringId(1757);
    pub const IDS_ENERGY_CAPACITY: StringId = StringId(1758);
    pub const IDS_THRUSTER_DRAIN: StringId = StringId(966);
    pub const IDS_TURN_RATE: StringId = StringId(977);
    pub const IDS_TOP_SPEED: StringId = StringId(945);
    pub const IDS_METERS: StringId = StringId(1759);
    pub const IDS_METERS_PER_SECOND: StringId = StringId(1760);
    pub const IDS_CURRENCY_SYMBOL: StringId = StringId(8512);
    pub fn new() -> Self {
        let rows = Self::ROWS_PER_PAGE as usize;
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            shown_category: Cell::new(InventoryCategory::Weapons),
            items: InventoryItems::new(),
            is_dealer: Cell::new(false),
            dealer: RefCell::new(None),
            transfer_row: RefCell::new(None),
            title: RefCell::new(None),
            chosen_price: Cell::new(0),
            chosen_count: Cell::new(0),
            chosen_archetype_id: Cell::new(ArchetypeId::none()),
            free_hardpoint: RefCell::new(CacheString::new()),
            panes: RefCell::new(None),
            selected_row: Cell::new(-1),
            opening_equipment: EquipmentItemList::new(),
            cash_text: RefCell::new(None),
            traded: Cell::new(false),
            bought_mountable: Cell::new(false),
            last_bought_good_id: Cell::new(GoodId::none()),
            bought_cargo: Cell::new(false),
            bought_cargo_listed: Cell::new(false),
            first_shown_row: Cell::new(0),
            listed_row_count: Cell::new(u32::MAX),
            hover_row: Cell::new(-1),
            scroll_bar: RefCell::new(None),
            tabs: RefCell::new(vec![None; Self::TAB_COUNT as usize]),
            row_names: RefCell::new(vec![None; rows]),
            row_views: RefCell::new(vec![None; rows]),
            row_prices: RefCell::new(vec![None; rows]),
            row_counts: RefCell::new(vec![None; rows]),
            row_buttons: RefCell::new(vec![None; rows]),
            row_meshes: RefCell::new(vec![None; rows]),
            row_deals: RefCell::new(vec![None; rows]),
            row_damage: RefCell::new(vec![None; rows]),
            row_mount_toggles: RefCell::new(vec![None; rows]),
            row_mission_texts: RefCell::new(vec![None; rows]),
            jettison_button: RefCell::new(None),
            information_text: RefCell::new(None),
            empty_cargo_bar: RefCell::new(None),
            full_cargo_bar: RefCell::new(None),
            selected_cargo_bar: RefCell::new(None),
            close_button: RefCell::new(None),
            cargo_label: RefCell::new(None),
            show_ship: Cell::new(false),
            refresh_pending: Cell::new(false),
            shown_archetype_id: Cell::new(ArchetypeId::none()),
            shown_infocard_ids: Cell::new(StringId::None),
            selected_item: RefCell::new(None),
            scratch_text: RefCell::new(String::new()),
            cargo_tool_tip_format: RefCell::new(String::new()),
            listed_equipment_version: Cell::new(-1),
            shown_collision_groups_version: Cell::new(-1),
            pending_volume: Cell::new(0),
            jettison_timer: Cell::new(0.0),
            jettison_dialog: RefCell::new(None),
            jettison_count: Cell::new(1),
            jettison_maximum: Cell::new(1),
            infocard_title: RefCell::new(None),
            item_id_to_choose: Cell::new(SubObjectIds::NONE),
            missing_ammo_item: EquipmentItem::new(),
            trade_route_text: RefCell::new(None),
            trade_route_button: RefCell::new(None),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn dealer(&self) -> Option<Rc<NeuroNetDealer>> {
        current(&self.dealer)
    }
    fn dealer_mode(&self) -> DealerKind {
        self.dealer()
            .map_or(DealerKind::None, |dealer| dealer.mode.get())
    }
    fn clear_shown_information(&self) {
        self.shown_archetype_id.set(ArchetypeId::none());
        self.shown_infocard_ids.set(StringId::None);
    }
    fn dialog_control(&self, slot: i32) -> Option<Rc<dyn WindowControl>> {
        self.jettison_dialog
            .borrow()
            .as_ref()
            .map(|dialog| dialog[slot as usize].clone())
    }
    fn is_jettison_dialog_shown(&self) -> bool {
        self.dialog_control(Self::JETTISON_TITLE_SLOT)
            .is_some_and(|title| title.window3_d_base().visible.get())
    }
    pub fn set_scratch_text(&self, text: String) {
        *self.scratch_text.borrow_mut() = text;
    }
    fn market() -> Option<Rc<LocationMarket>> {
        let locations = LocationController::instance();
        if locations.current_base.get() != BaseId::none() {
            locations.get_market(locations.current_base.get())
        } else {
            None
        }
    }
    fn require_market() -> Rc<LocationMarket> {
        let locations = LocationController::instance();
        locations.require_market(locations.current_base.get())
    }
    pub fn format_number(buffer: &mut String, value: i32, prefix: StringId) -> Option<String> {
        *buffer = ResourceStrings::load(prefix, 255);
        if value == 0 {
            buffer.push('0');
            return Some(buffer.clone());
        }
        if value < 0 {
            buffer.push('-');
        }

        let mut remaining = value.unsigned_abs();
        let mut divisor = 1000000u32;
        let mut started = false;
        while divisor > 0 {
            if remaining >= divisor || started {
                let thousands_group = remaining / divisor;
                buffer.push_str(&if started {
                    format!("{thousands_group:03}")
                } else {
                    thousands_group.to_string()
                });
                if divisor > 1 {
                    buffer.push(',');
                }
                remaining -= thousands_group * divisor;
                started = true;
            }
            divisor /= 1000;
        }

        Some(buffer.clone())
    }
    pub fn open_dealer(mode: DealerKind, good: GoodId) {
        if WindowManager::find(Some("NN_Dealer")).is_some() {
            return;
        }

        let mut window = WindowManager::find(Some("NN_Inventory"));
        let mut created = false;
        if window
            .as_ref()
            .is_none_or(|window| window.window3_d_base().is_closed.get())
        {
            let parent = NeuroNet::get_button(UserCommand::Inventory);
            window = WindowManager::create_window(
                Some("NN_Inventory".to_string()),
                Some("NN_Inventory".to_string()),
                parent.as_ref(),
                None,
            );
            let Some(window) = &window else {
                return;
            };
            window.hide();
            created = true;
        }
        NeuroNet::set_window_position(UserCommand::Inventory, Vector::new(-0.64, 0.33, -1.288));
        NeuroNetMainButton::required().use_big_infocard();

        let inventory = window
            .as_ref()
            .and_then(<dyn NeuroNetInventory>::cast_window)
            .expect("Specified cast is not valid.");
        let inventory_parent = inventory.window3_d_base().parent();
        if let Some(dealer) = WindowManager::create_window(
            Some("NN_Dealer".to_string()),
            Some("NN_Dealer".to_string()),
            inventory_parent.as_ref(),
            None,
        ) {
            dealer.hide();
            let dealer_window =
                NeuroNetDealer::cast_window(&dealer).expect("Specified cast is not valid.");
            *inventory.neuro_net_inventory_base().dealer.borrow_mut() = Some(dealer_window.clone());
            inventory.set_dealer_mode(mode);
            dealer_window.find_controls();
            if created {
                inventory.find_controls();
            }
            if let Some(dealer) = inventory.neuro_net_inventory_base().dealer() {
                *dealer.inventory.borrow_mut() = Some(inventory.clone());
                dealer.hide();
            }
        }
        inventory.open_with_dealer();
        inventory.show_dealer_package(good);
    }
    pub fn open_ship_dealer(index: u32) {
        let market = Self::require_market();
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Ship);
        if goods.is_empty() {
            return;
        }

        let good = goods.get(index as usize).unwrap_or(&goods[0]);
        Self::open_dealer(DealerKind::Ships, good.entry.good_id.get());
    }
    pub fn get_category_archetype_id(archetype_id: ArchetypeId) -> InventoryCategory {
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return InventoryCategory::NotTraded;
        };
        if archetype.archetype_root_base().ids_name.get() == StringId::None {
            return InventoryCategory::NotTraded;
        }

        if Self::market()
            .is_some_and(|market| market.get_price(GoodList::get_good_id(archetype_id)) == 0.0)
        {
            return InventoryCategory::NotTraded;
        }
        if GoodList::find_by_id(GoodList::get_good_id(archetype_id)).is_none() {
            return InventoryCategory::NotTraded;
        }

        match archetype.get_hardpoint_type() {
            HardpointType::Gun
            | HardpointType::Torpedo
            | HardpointType::MineDropper
            | HardpointType::CountermeasureDropper
            | HardpointType::Turret
            | HardpointType::GunSpecial1
            | HardpointType::GunSpecial2
            | HardpointType::GunSpecial3
            | HardpointType::GunSpecial4
            | HardpointType::GunSpecial5
            | HardpointType::GunSpecial6
            | HardpointType::GunSpecial7
            | HardpointType::GunSpecial8
            | HardpointType::GunSpecial9
            | HardpointType::GunSpecial10
            | HardpointType::TurretSpecial1
            | HardpointType::TurretSpecial2
            | HardpointType::TurretSpecial3
            | HardpointType::TurretSpecial4
            | HardpointType::TurretSpecial5
            | HardpointType::TurretSpecial6
            | HardpointType::TurretSpecial7
            | HardpointType::TurretSpecial8
            | HardpointType::TurretSpecial9
            | HardpointType::TurretSpecial10
            | HardpointType::TorpedoSpecial1
            | HardpointType::TorpedoSpecial2 => InventoryCategory::Weapons,
            HardpointType::Ammo => InventoryCategory::Ammo,
            HardpointType::ShieldGenerator
            | HardpointType::FighterShieldGenerator
            | HardpointType::EliteShieldGenerator
            | HardpointType::FreighterShieldGenerator
            | HardpointType::Thruster
            | HardpointType::FighterShieldSpecial1
            | HardpointType::FighterShieldSpecial2
            | HardpointType::FighterShieldSpecial3
            | HardpointType::FighterShieldSpecial4
            | HardpointType::FighterShieldSpecial5
            | HardpointType::FighterShieldSpecial6
            | HardpointType::FighterShieldSpecial7
            | HardpointType::FighterShieldSpecial8
            | HardpointType::FighterShieldSpecial9
            | HardpointType::FighterShieldSpecial10
            | HardpointType::EliteShieldSpecial1
            | HardpointType::EliteShieldSpecial2
            | HardpointType::EliteShieldSpecial3
            | HardpointType::EliteShieldSpecial4
            | HardpointType::EliteShieldSpecial5
            | HardpointType::EliteShieldSpecial6
            | HardpointType::EliteShieldSpecial7
            | HardpointType::EliteShieldSpecial8
            | HardpointType::EliteShieldSpecial9
            | HardpointType::EliteShieldSpecial10
            | HardpointType::FreighterShieldSpecial1
            | HardpointType::FreighterShieldSpecial2
            | HardpointType::FreighterShieldSpecial3
            | HardpointType::FreighterShieldSpecial4
            | HardpointType::FreighterShieldSpecial5
            | HardpointType::FreighterShieldSpecial6
            | HardpointType::FreighterShieldSpecial7
            | HardpointType::FreighterShieldSpecial8
            | HardpointType::FreighterShieldSpecial9
            | HardpointType::FreighterShieldSpecial10 => InventoryCategory::Equipment,
            HardpointType::Internal => InventoryCategory::Internal,
            _ => InventoryCategory::Commodities,
        }
    }
    pub fn has_launcher_for(list: &Rc<EquipmentItemList>, ammo_id: ArchetypeId) -> bool {
        for item in &current(&list.equip) {
            let Some(archetype) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            let Some(projectile) = Self::launcher_projectile(&archetype) else {
                continue;
            };
            if projectile.is_empty() {
                continue;
            }
            if Archetype::get_equipment_by_name(projectile)
                .is_some_and(|ammo| ammo.get_id() == ammo_id)
            {
                return true;
            }
        }
        false
    }
    pub fn get_base_feeling() -> f32 {
        let mut faction = ReputationGroupId::default();
        if !Self::get_base_faction(&mut faction) {
            return 1.0;
        }

        let reputation = Player::reputation();
        let mut feeling = 0.0;
        if ReputationVibe::get_group_feelings_towards(reputation, faction, &mut feeling) {
            return feeling;
        }
        1.0
    }
    pub fn set_dealer_reputation(feelings: &[ReputationRelation]) {
        let Some(dealer) = WindowManager::find(Some("NN_Dealer")) else {
            return;
        };
        let dealer = NeuroNetDealer::cast_window(&dealer).expect("Specified cast is not valid.");

        let mut faction = ReputationGroupId::default();
        if !Self::get_base_faction(&mut faction) || faction == ReputationGroupId::none() {
            return;
        }
        if let Some(feeling) = feelings.iter().find(|feeling| feeling.group == faction) {
            dealer.reputation.set(feeling.feeling);
        }
    }
    pub fn voice_line(name: Option<&str>) -> u32 {
        NicknameId::create(name)
    }
    fn launcher_projectile(archetype: &Rc<dyn ArchetypeEquipment>) -> Option<IdString> {
        matches!(
            archetype.get_class_type(),
            ArchetypeClassType::Gun
                | ArchetypeClassType::MineDropper
                | ArchetypeClassType::CounterMeasureDropper
        )
        .then(|| {
            launcher_archetype_of(archetype)
                .expect("Specified cast is not valid.")
                .archetype_launcher_base()
                .projectile_archetype
                .get()
        })
    }
    pub fn get_best_hardpoint_type(archetype: &Rc<dyn ArchetypeEquipment>) -> HardpointType {
        let mut best = archetype.get_hardpoint_type();
        if archetype.get_class_type() == ArchetypeClassType::Gun {
            let gun = equipment_archetype_as::<ArchetypeGun>(archetype);
            let type_count = gun.get_hardpoint_type_count();
            for type_index in 0..type_count {
                let gun_type = gun.get_hardpoint_type_by_index(type_index);
                if gun_type > best {
                    best = gun_type;
                }
            }
        }
        best
    }
    pub fn get_hardpoint_class(r#type: HardpointType) -> i32 {
        if (HardpointType::GunSpecial1..=HardpointType::TurretSpecial10).contains(&r#type) {
            (r#type as i32 - HardpointType::GunSpecial1 as i32) % 10 + 1
        } else if (HardpointType::FighterShieldSpecial1..=HardpointType::FreighterShieldSpecial10)
            .contains(&r#type)
        {
            (r#type as i32 - HardpointType::FighterShieldSpecial1 as i32) % 10 + 1
        } else {
            0
        }
    }
    pub fn get_hardpoint_class_name(r#type: HardpointType) -> StringId {
        if (HardpointType::GunSpecial1..=HardpointType::GunSpecial10).contains(&r#type) {
            Self::IDS_GUN_CLASS
        } else if (HardpointType::TurretSpecial1..=HardpointType::TurretSpecial10).contains(&r#type)
        {
            Self::IDS_TURRET_CLASS
        } else if (HardpointType::FighterShieldSpecial1..=HardpointType::FighterShieldSpecial10)
            .contains(&r#type)
        {
            Self::IDS_FIGHTER_SHIELD_CLASS
        } else if (HardpointType::EliteShieldSpecial1..=HardpointType::EliteShieldSpecial10)
            .contains(&r#type)
        {
            Self::IDS_ELITE_SHIELD_CLASS
        } else if (HardpointType::FreighterShieldSpecial1..=HardpointType::FreighterShieldSpecial10)
            .contains(&r#type)
        {
            Self::IDS_FREIGHTER_SHIELD_CLASS
        } else {
            StringId::None
        }
    }
    pub fn get_launcher_ammo(archetype_id: ArchetypeId) -> ArchetypeId {
        match Archetype::get_equipment(archetype_id)
            .and_then(|archetype| Self::launcher_projectile(&archetype))
        {
            Some(projectile) if !projectile.is_empty() => ArchetypeId::new(projectile.get_id()),
            _ => ArchetypeId::none(),
        }
    }
    pub fn fires_without_ammo(archetype_id: ArchetypeId) -> bool {
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return false;
        };
        if archetype.get_class_type() != ArchetypeClassType::Gun {
            return false;
        }
        let projectile = equipment_archetype_as::<ArchetypeGun>(&archetype)
            .base
            .projectile_archetype
            .get();
        if projectile.is_empty() {
            return false;
        }
        Archetype::get_equipment_by_name(projectile).is_some_and(|ammo| {
            !equipment_archetype_as::<ArchetypeMunition>(&ammo)
                .base
                .requires_ammo
                .get()
        })
    }
    pub fn get_archetype_volume(archetype_id: ArchetypeId) -> f32 {
        Archetype::get_equipment(archetype_id).map_or(0.0, |archetype| {
            archetype.archetype_equipment_base().volume.get()
        })
    }
    pub fn get_good_volume(good: GoodId) -> f32 {
        let archetype_id = GoodList::get_archetype_id(good);
        if archetype_id != ArchetypeId::none() {
            Self::get_archetype_volume(archetype_id)
        } else {
            0.0
        }
    }
    pub fn used_price(price: i32) -> i32 {
        FloatConversion::float_to_int(price as f32 * 0.3 + 0.49999)
    }
    pub fn send_equipment(equipment: &Rc<EquipmentItemList>) {
        if !Player::is_docked() {
            return;
        }
        Player::request_equipment(equipment);
        if let Some(ship) = ShipObject::get_player() {
            ship.set_equipment(equipment);
            ship.load();
        }
    }
    pub fn set_rich_text(window: &Rc<dyn RichTextWindow>, list: &Rc<dyn RenderDisplayList>) {
        Self::clear_rich_text(window);
        window.append(list);
    }
    pub fn get_base_faction(faction: &mut ReputationGroupId) -> bool {
        let Some(system) = Universe::get_system(Player::system()) else {
            return false;
        };

        let base = Player::get_base();
        let system_object = UniverseStarSystemSystemObject::new();
        for object_index in 0..system.get_object_count() {
            if system.get_object(object_index as i32, &system_object)
                && system_object.dock_with.get() == base
            {
                let reputation = current(&system_object.reputation);
                *faction = Reputation::get_id(&utf16_prefix(
                    &reputation,
                    KnowledgeMap::REPUTATION_NAME_LENGTH as usize,
                ));
                return true;
            }
        }
        false
    }
    pub fn jettison_chosen(inventory: &Rc<dyn NeuroNetInventory>) {
        let base = inventory.neuro_net_inventory_base();
        if base.selected_row.get() == -1 {
            return;
        }

        let Some(item) = inventory.get_selected_item() else {
            return;
        };
        if item.is_equipped() {
            return;
        }
        let Some(player) = Space::get_player() else {
            return;
        };
        player.jettison_cargo(
            item.get_id(),
            base.jettison_count.get() as u32,
            Player::client_id(),
        );
        base.jettison_timer.set(1.0);
        Messaging::say(Self::voice_line(Some("cargo_jettisoned")));
    }
    pub fn forget_other_information(inventory: &Rc<dyn NeuroNetInventory>) {
        if let Some(dealer) = inventory.neuro_net_inventory_base().dealer() {
            dealer.base.clear_shown_information();
        }
        if inventory.neuro_net_inventory_base().is_dealer.get() {
            own_dealer(&**inventory)
                .required_inventory()
                .neuro_net_inventory_base()
                .clear_shown_information();
        }
    }
    pub fn infocard_text(ids: StringId) -> Rc<dyn RenderDisplayList> {
        let list = styled_list(TextStyle::Text);
        RichText::read_infocard(ids, &list);
        list
    }
    pub fn clear_rich_text(window: &Rc<dyn RichTextWindow>) {
        window.set_scroll(0, 0);
        window.clear();
    }
    pub fn scan_integer(text: &str, number: &mut i32) -> bool {
        let rest = text.trim_start_matches([' ', '\t', '\n', '\x0B', '\x0C', '\r']);
        let bytes = rest.as_bytes();
        let sign_length = usize::from(matches!(bytes.first(), Some(b'+' | b'-')));
        let end = sign_length
            + bytes[sign_length..]
                .iter()
                .take_while(|byte| byte.is_ascii_digit())
                .count();
        if end == sign_length {
            return false;
        }
        *number = rest[..end]
            .parse()
            .unwrap_or(if bytes[0] == b'-' { i32::MIN } else { i32::MAX });
        true
    }
    pub fn append_statistic_line(
        list: &Rc<dyn RenderDisplayList>,
        labels: bool,
        label: StringId,
        value: Option<&str>,
    ) {
        let mut line = String::new();
        if labels {
            line = ResourceStrings::load(label, 255);
        }
        line.push_str(value.unwrap_or("\n"));
        RichText::read(&line, utf16_length(&line), list, false);
    }
    pub fn integer_value_line(text: &mut String, value: i32) -> Option<String> {
        *text = format!("{value}\n");
        Some(text.clone())
    }
    pub fn decimal_value_line(text: &mut String, value: f32) -> Option<String> {
        *text = format!("{value:.2}\n");
        Some(text.clone())
    }
    pub fn unit_value_line(text: &mut String, value: i32, unit: StringId) -> Option<String> {
        *text = format!("{value}{}\n", ResourceStrings::load(unit, 255));
        Some(text.clone())
    }
    pub fn append_class_line(
        list: &Rc<dyn RenderDisplayList>,
        r#type: HardpointType,
        labels: bool,
        values: bool,
        text: &mut String,
    ) {
        let label = Self::get_hardpoint_class_name(r#type);
        if label != StringId::None {
            let value = if values {
                Self::integer_value_line(text, Self::get_hardpoint_class(r#type))
            } else {
                None
            };
            Self::append_statistic_line(list, labels, label, value.as_deref());
        }
    }
    pub fn append_equipment_statistics(
        list: &Rc<dyn RenderDisplayList>,
        archetype_id: ArchetypeId,
        labels: bool,
        values: bool,
    ) {
        let mut text = String::new();
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return;
        };
        let integer_line = |label: StringId, value: f32| {
            let value = if values {
                Self::integer_value_line(&mut String::new(), FloatConversion::float_to_int(value))
            } else {
                None
            };
            Self::append_statistic_line(list, labels, label, value.as_deref());
        };
        let decimal_line = |label: StringId, value: f32| {
            let value = if values {
                Self::decimal_value_line(&mut String::new(), value)
            } else {
                None
            };
            Self::append_statistic_line(list, labels, label, value.as_deref());
        };
        let unit_line = |label: StringId, value: f32, unit: StringId| {
            let value = if values {
                Self::unit_value_line(
                    &mut String::new(),
                    FloatConversion::float_to_int(value),
                    unit,
                )
            } else {
                None
            };
            Self::append_statistic_line(list, labels, label, value.as_deref());
        };
        let explosion_damage = |explosion: IdString| {
            if explosion.is_empty() {
                return (0.0, 0.0);
            }
            Archetype::get_explosion(explosion).map_or((0.0, 0.0), |explosion| {
                (explosion.hull_damage.get(), explosion.energy_damage.get())
            })
        };

        match archetype.get_class_type() {
            ArchetypeClassType::MineDropper => {
                let projectile = equipment_archetype_as::<ArchetypeMineDropper>(&archetype)
                    .base
                    .projectile_archetype
                    .get();
                if projectile.is_empty() {
                    return;
                }
                let Some(mine_archetype) = Archetype::get_equipment_by_name(projectile) else {
                    return;
                };
                if mine_archetype.get_class_type() != ArchetypeClassType::Mine {
                    return;
                }
                let mine = equipment_archetype_as::<ArchetypeMine>(&mine_archetype);
                let (hull_damage, energy_damage) =
                    explosion_damage(mine.archetype_root_base().explosion_archetype.get());
                integer_line(Self::IDS_HULL_DAMAGE, hull_damage);
                integer_line(
                    Self::IDS_SHIELD_DAMAGE,
                    hull_damage * ShieldConstants::hull_damage_factor() + energy_damage,
                );
                unit_line(
                    Self::IDS_TOP_SPEED,
                    mine.top_speed.get(),
                    Self::IDS_METERS_PER_SECOND,
                );
            }

            ArchetypeClassType::Gun => {
                let gun = equipment_archetype_as::<ArchetypeGun>(&archetype);
                Self::append_class_line(
                    list,
                    Self::get_best_hardpoint_type(&archetype),
                    labels,
                    values,
                    &mut text,
                );
                if gun.base.projectile_archetype.get().is_empty() {
                    return;
                }
                let Some(munition_archetype) =
                    Archetype::get_equipment_by_name(gun.base.projectile_archetype.get())
                else {
                    return;
                };
                if munition_archetype.get_class_type() != ArchetypeClassType::Munition {
                    return;
                }
                let munition = equipment_archetype_as::<ArchetypeMunition>(&munition_archetype);
                let (hull_damage, energy_damage) =
                    explosion_damage(munition.archetype_root_base().explosion_archetype.get());
                let total_hull_damage = hull_damage + munition.hull_damage.get();
                integer_line(Self::IDS_HULL_DAMAGE, total_hull_damage);
                integer_line(
                    Self::IDS_SHIELD_DAMAGE,
                    (energy_damage + munition.energy_damage.get())
                        + total_hull_damage * ShieldConstants::hull_damage_factor(),
                );

                let mut range = munition.base.life_time.get() * gun.base.muzzle_velocity.get();
                let mut speed = gun.base.muzzle_velocity.get();
                if !munition.motor_id.get().is_empty()
                    && let Some(motor) =
                        Archetype::get_motor(ArchetypeId::new(munition.motor_id.get().get_id()))
                    && motor.lifetime.get() > 0.0
                {
                    range = munition.seeker_range.get();
                    speed += (motor.lifetime.get() - motor.delay.get()) * motor.acceleration.get();
                }
                unit_line(Self::IDS_RANGE, range, Self::IDS_METERS);
                unit_line(
                    Self::IDS_PROJECTILE_SPEED,
                    speed,
                    Self::IDS_METERS_PER_SECOND,
                );
                let refire_rate = if gun.base.refire_delay.get() > 0.0 {
                    1.0 / gun.base.refire_delay.get()
                } else {
                    0.0
                };
                decimal_line(Self::IDS_REFIRE_RATE, refire_rate);
                if munition.seeker.get() != ArchetypeMunitionSeekerType::None {
                    decimal_line(Self::IDS_TURN_RATE, munition.max_angular_velocity.get());
                } else {
                    integer_line(Self::IDS_ENERGY_USAGE, gun.base.power_usage.get());
                }
            }

            ArchetypeClassType::Munition | ArchetypeClassType::Mine => {
                let explosion_archetype = archetype.archetype_root_base().explosion_archetype.get();
                if explosion_archetype.is_empty() {
                    return;
                }
                let Some(explosion) = Archetype::get_explosion(explosion_archetype) else {
                    return;
                };
                let hull_damage = explosion.hull_damage.get();
                integer_line(Self::IDS_HULL_DAMAGE, hull_damage);
                integer_line(
                    Self::IDS_SHIELD_DAMAGE,
                    hull_damage * ShieldConstants::hull_damage_factor()
                        + explosion.energy_damage.get(),
                );
                unit_line(
                    Self::IDS_EXPLOSION_RANGE,
                    explosion.radius.get(),
                    Self::IDS_METERS,
                );
            }

            ArchetypeClassType::RepairKit => integer_line(
                Self::IDS_REPAIR_CAPACITY,
                archetype.archetype_root_base().hit_points.get(),
            ),
            ArchetypeClassType::ShieldBattery => integer_line(
                Self::IDS_ENERGY_CAPACITY,
                archetype.archetype_root_base().hit_points.get(),
            ),

            ArchetypeClassType::Thruster => {
                let thruster = equipment_archetype_as::<ArchetypeThruster>(&archetype);
                integer_line(Self::IDS_THRUSTER_DRAIN, thruster.power_usage.get());
                decimal_line(
                    Self::IDS_THRUSTER_TOP_SPEED,
                    (thruster.max_force.get() + 48000.0) * (1.0 / 600.0),
                );
            }

            ArchetypeClassType::ShieldGenerator => {
                let shield = equipment_archetype_as::<ArchetypeShieldGenerator>(&archetype);
                Self::append_class_line(
                    list,
                    archetype.get_hardpoint_type(),
                    labels,
                    values,
                    &mut text,
                );
                integer_line(Self::IDS_SHIELD_CAPACITY, shield.max_capacity.get());
                integer_line(Self::IDS_REGENERATION_RATE, shield.regeneration_rate.get());
                integer_line(
                    Self::IDS_REGENERATION_POWER_DRAIN,
                    shield.rebuild_power_draw.get(),
                );
            }

            class @ (ArchetypeClassType::CounterMeasure
            | ArchetypeClassType::CounterMeasureDropper) => {
                let countermeasure = if class == ArchetypeClassType::CounterMeasureDropper {
                    let projectile =
                        equipment_archetype_as::<ArchetypeCounterMeasureDropper>(&archetype)
                            .base
                            .projectile_archetype
                            .get();
                    let Some(countermeasure_archetype) =
                        Archetype::get_equipment_by_name(projectile)
                    else {
                        return;
                    };
                    if countermeasure_archetype.get_class_type()
                        != ArchetypeClassType::CounterMeasure
                    {
                        return;
                    }
                    equipment_archetype_as::<ArchetypeCounterMeasure>(&countermeasure_archetype)
                } else {
                    equipment_archetype_as::<ArchetypeCounterMeasure>(&archetype)
                };
                unit_line(
                    Self::IDS_DECOY_RANGE,
                    countermeasure.range.get(),
                    Self::IDS_METERS,
                );
                let effectiveness = format!("{}%\n", countermeasure.diversion_percentage.get());
                Self::append_statistic_line(
                    list,
                    labels,
                    Self::IDS_DECOY_EFFECTIVENESS,
                    values.then_some(&*effectiveness),
                );
            }

            _ => Self::append_statistic_line(list, false, StringId::None, None),
        }
    }
}

impl Default for NeuroNetInventoryBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait NeuroNetInventory: WindowControl {
    fn neuro_net_inventory_base(&self) -> &NeuroNetInventoryBase;
    fn neuro_net_inventory_rc(&self) -> Rc<dyn NeuroNetInventory>;
    fn required_information_text(&self) -> Rc<dyn RichTextWindow> {
        current(&self.neuro_net_inventory_base().information_text)
            .expect("The window has no information text.")
    }
    fn jettison_dialog(&self) -> Vec<Rc<dyn WindowControl>> {
        current(&self.neuro_net_inventory_base().jettison_dialog)
            .expect("The window has no jettison dialog.")
    }
    fn reset(&self) {
        let base = self.neuro_net_inventory_base();
        base.first_shown_row.set(0);
        base.listed_row_count.set(u32::MAX);
        base.selected_row.set(-1);
        base.hover_row.set(-1);
        *base.selected_item.borrow_mut() = None;
        *base.scroll_bar.borrow_mut() = None;
        *base.cash_text.borrow_mut() = None;
        base.tabs.borrow_mut().fill(None);
        *base.jettison_button.borrow_mut() = None;
        *base.information_text.borrow_mut() = None;
        *base.empty_cargo_bar.borrow_mut() = None;
        *base.selected_cargo_bar.borrow_mut() = None;
        *base.full_cargo_bar.borrow_mut() = None;
        *base.close_button.borrow_mut() = None;
        for rows in [
            &base.row_names,
            &base.row_views,
            &base.row_prices,
            &base.row_counts,
            &base.row_buttons,
            &base.row_deals,
            &base.row_mission_texts,
        ] {
            rows.borrow_mut().fill(None);
        }
        base.row_meshes.borrow_mut().fill(None);
        base.row_damage.borrow_mut().fill(None);
        base.row_mount_toggles.borrow_mut().fill(None);
        base.listed_equipment_version.set(-1);
        base.shown_collision_groups_version.set(-1);
        base.show_ship.set(false);
        base.refresh_pending.set(false);
        base.is_dealer.set(false);
        *base.dealer.borrow_mut() = None;
        *base.transfer_row.borrow_mut() = None;
        base.chosen_price.set(0);
        base.chosen_count.set(0);
        base.pending_volume.set(0);
        base.chosen_archetype_id.set(ArchetypeId::none());
        *base.cargo_label.borrow_mut() = None;
        base.jettison_timer.set(0.0);
        *base.panes.borrow_mut() = None;
        *base.jettison_dialog.borrow_mut() = None;
        base.jettison_count.set(1);
        base.jettison_maximum.set(1);
        *base.infocard_title.borrow_mut() = None;
        base.item_id_to_choose.set(SubObjectIds::NONE);
        base.bought_mountable.set(false);
        base.traded.set(false);
        base.bought_cargo.set(false);
        base.bought_cargo_listed.set(false);
        base.clear_shown_information();
        *base.trade_route_button.borrow_mut() = None;
        *base.trade_route_text.borrow_mut() = None;
    }
    fn create_controls(&self) {
        neuro_net_inventory_create_controls(self)
    }
    fn deselect(&self) {
        let base = self.neuro_net_inventory_base();
        base.selected_row.set(-1);
        *base.selected_item.borrow_mut() = None;
        base.items.show(None);
        self.show_jettison_dialog(false);
        if let Some(dealer) = base.dealer() {
            dealer.base.clear_shown_information();
        }
    }
    fn show_jettison_dialog(&self, show: bool) {
        let base = self.neuro_net_inventory_base();
        let Some(dialog) = current(&base.jettison_dialog) else {
            return;
        };

        for control in &dialog {
            control.set_shown(show);
        }
        if let (Some(information_text), Some(infocard_title)) = (
            current(&base.information_text),
            current(&base.infocard_title),
        ) {
            information_text.set_shown(!show);
            infocard_title.set_shown(!show);
        }
    }
    fn is_scanner(&self) -> bool {
        neuro_net_inventory_is_scanner(self)
    }
    fn follow_dealer_ship(&self) {
        let base = self.neuro_net_inventory_base();
        if let Some(dealer) = base.dealer()
            && dealer.mode.get() == DealerKind::Ships
            && let Some(ship_view) = dealer.base.items.ship_view()
            && self.get_selected_item().is_some()
        {
            dealer.deselect();
            ship_view.deselect();
            ship_view.select(current(
                &base
                    .items
                    .required_ship_view()
                    .ship_view_control_base()
                    .selected,
            ));
        }
    }
    fn show_dealer_package(&self, good: GoodId) {
        if let Some(dealer) = self.neuro_net_inventory_base().dealer() {
            dealer.show_package(good);
        }
        self.follow_dealer_ship();
    }
    fn set_dealer_mode(&self, mode: DealerKind) {
        if let Some(dealer) = self.neuro_net_inventory_base().dealer() {
            dealer.mode.set(mode);
        }
        self.follow_dealer_ship();
    }
    fn open_with_dealer(&self) {
        let base = self.neuro_net_inventory_base();
        let mode = base.dealer_mode();
        if let Some(dealer) = base.dealer() {
            dealer.handle_command(WindowCommand::Show, None, 0);
        }
        match mode {
            DealerKind::Commodities => self.select_category(InventoryCategory::Commodities, true),
            DealerKind::Ships | DealerKind::Equipment => {
                self.select_category(InventoryCategory::Weapons, true)
            }
            DealerKind::None => {}
        }
        base.opening_equipment.copy_from(&Player::equipment());
        base.items.ship_archetype_id.set(Player::ship_archetype());
        base.items.set_ship(&Player::equipment(), true);
        if let Some(dealer) = base.dealer() {
            *base.transfer_row.borrow_mut() = current(&dealer.base.transfer_row);
        }
        self.fill_list(&base.items.equipment, true);
        if self.window3_d_base().parent().is_some() {
            KeyMap::send_event(UserCommand::Inventory, false);
        }
        self.follow_dealer_ship();
    }
    fn goods_changed(&self) {
        self.follow_dealer_ship();
    }
    fn close(&self) {
        let base = self.neuro_net_inventory_base();
        if let Some(dealer) = base.dealer()
            && dealer.window3_d_base().visible.get()
        {
            dealer.hide();
            dealer.mode.set(DealerKind::None);
        }
        base.items.set_ship(&Player::equipment(), true);
        let window = self.window3_d_rc();
        WindowManager::set_parent(Some(&window), None);
        WindowManager::destroy(Some(&window));
    }
    fn transfer_equipment(&self) {
        let base = self.neuro_net_inventory_base();
        let Some(dealer) = base.dealer() else {
            return;
        };
        let Some(ship) = Archetype::get_ship(base.items.ship_archetype_id.get()) else {
            return;
        };

        dealer.base.items.set_ship(&Player::equipment(), false);
        let old_equipment = dealer.base.items.equipment.clone();
        let market = NeuroNetInventoryBase::market();
        let mut priced_items = Vec::new();
        for item in &current(&old_equipment.equip) {
            let entry = NeuroNetInventoryPricedItem::new();
            entry.id.set(item.id.get());
            entry.price.set(1e8);
            if let Some(market) = &market {
                let good_id = GoodList::get_good_id(item.get_archetype_id());
                let class = Archetype::require_equipment(item.get_archetype_id()).get_class_type();
                if good_id == GoodId::none()
                    || matches!(
                        class,
                        ArchetypeClassType::Engine
                            | ArchetypeClassType::Scanner
                            | ArchetypeClassType::Tractor
                            | ArchetypeClassType::Power
                    )
                {
                    entry.id.set(0);
                    entry.price.set(0.0);
                } else {
                    entry.price.set(market.get_price(good_id));
                    if entry.price.get() == 0.0 {
                        entry.price.set(1e8);
                    }
                }
            }
            priced_items.push(entry);
        }
        priced_items.sort_by(|left, right| compare_floats(right.price.get(), left.price.get()));

        for entry in &priced_items {
            if entry.id.get() == 0 {
                continue;
            }
            let Some(item) = old_equipment.find_equipment_item_id(entry.id.get()) else {
                continue;
            };

            let mut hardpoint = CacheString::new_text(
                base.items
                    .required_ship_view()
                    .find_free_hardpoint(Some(&item), false)
                    .as_deref(),
            );
            if hardpoint.value.is_empty() {
                hardpoint = cargo_bay_hardpoint();
            }
            let mut move_count = item.count.get();
            if item.get_archetype_id() == RepairItems::nanobots_id() {
                if move_count > ship.nanobot_limit.get() && ship.nanobot_limit.get() >= 0 {
                    move_count = ship.nanobot_limit.get();
                }
            } else if item.get_archetype_id() == RepairItems::batteries_id()
                && move_count > ship.shield_battery_limit.get()
                && ship.shield_battery_limit.get() >= 0
            {
                move_count = ship.shield_battery_limit.get();
            }
            if base
                .items
                .install(Some(&item), &hardpoint, move_count, false)
            {
                dealer.base.items.remove(&item, move_count);
            } else if item.count.get() > 1 {
                let mut capacity = 0.0;
                let mut used = 0.0;
                base.items.get_cargo(&mut capacity, &mut used);
                let volume = if item.get_archetype_id() != ArchetypeId::none() {
                    NeuroNetInventoryBase::get_archetype_volume(item.get_archetype_id())
                } else {
                    0.0
                };
                if volume > 0.0 {
                    let mut fit_count = FloatConversion::float_to_int((capacity - used) / volume);
                    if fit_count > move_count {
                        fit_count = move_count;
                    }
                    if fit_count > 0
                        && base
                            .items
                            .install(Some(&item), &hardpoint, fit_count, false)
                    {
                        dealer.base.items.remove(&item, fit_count);
                    }
                }
            }
        }
        *dealer.base.selected_item.borrow_mut() = None;
        self.deselect();
        dealer.deselect();
    }
    fn find_controls(&self) {
        let base = self.neuro_net_inventory_base();
        base.refresh_pending.set(false);
        self.create_controls();
        *base.scroll_bar.borrow_mut() = self.find_child(Some("Inventory_Scroll"));
        *base.cash_text.borrow_mut() = self.find_child(Some("PlayerCash"));

        for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE as usize {
            let row = row_index + 1;
            base.row_names.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemName0{row}")));
            base.row_views.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemView0{row}")));
            base.row_prices.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemPrice0{row}")));
            base.row_counts.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemQuantity0{row}")));
            base.row_buttons.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemButton{row}")));
            base.row_meshes.borrow_mut()[row_index] = self
                .find_child(Some(&format!("ItemMesh{row}")))
                .and_then(|control| as_window(&control));
            base.row_deals.borrow_mut()[row_index] =
                self.find_child(Some(&format!("ItemGoodDeal0{row}")));
            base.row_damage.borrow_mut()[row_index] = self
                .find_child(Some(&format!("ItemDamage{row}")))
                .and_then(|control| as_window(&control));
            base.row_mount_toggles.borrow_mut()[row_index] = self
                .find_child(Some(&format!("EquipToggle{row}")))
                .and_then(|control| as_window(&control));
        }
        for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE {
            if let Some(deal) = element(&base.row_deals, row_index) {
                deal.window3_d_base().pick_order.set(100);
            }
            if let Some(mission_text) = element(&base.row_mission_texts, row_index) {
                mission_text.window3_d_base().pick_order.set(100);
            }
            if let Some(damage) = element(&base.row_damage, row_index) {
                damage.frame.set(false);
            }
            if let Some(mount_toggle) = element(&base.row_mount_toggles, row_index) {
                mount_toggle.window3_d_base().pick_order.set(100);
                mount_toggle.set_draw_disabled(true);
            }
            if let Some(button) = element(&base.row_buttons, row_index) {
                button.set_draw_wire(true);
            }
        }

        *base.information_text.borrow_mut() = self
            .find_child(Some("InfoCard_Info"))
            .map(|control| cast_window_to(&control));

        for (tab, name) in [
            (NeuroNetInventoryBase::WEAPONS_TAB, "Filter_Weapons"),
            (NeuroNetInventoryBase::CARGO_BAY_TAB, "Filter_CargoBay"),
            (NeuroNetInventoryBase::EQUIPMENT_TAB, "Filter_Equipment"),
            (NeuroNetInventoryBase::COMMODITY_TAB, "Filter_Commodity"),
            (NeuroNetInventoryBase::AMMO_TAB, "Filter_Ammo"),
        ] {
            base.tabs.borrow_mut()[tab as usize] = self.find_child(Some(name));
        }

        *base.items.information_button.borrow_mut() = self.find_child(Some("ShipView_Info"));
        let ship_view = self.find_child(Some("ShipView_Control")).map(|control| {
            cast_window_to::<ShipViewControlBase>(&control) as Rc<dyn ShipViewControl>
        });
        *base.items.ship_view.borrow_mut() = ship_view;
        self.select_category(NeuroNetInventoryBase::inventory_tab(), true);
        *base.jettison_button.borrow_mut() = self.find_child(Some("JettisonButton"));

        base.items.ship_archetype_id.set(Player::ship_archetype());
        base.items.set_ship(&Player::equipment(), true);
        if !base.is_dealer.get() {
            base.items.required_ship_view().list_hardpoints();
        }
        self.fill_list(&base.items.equipment, true);
        let title = self
            .find_child(Some("PlayerTitle"))
            .map(|control| cast_window_to::<TextControlBase>(&control) as Rc<dyn TextControl>);
        *base.title.borrow_mut() = title;
        if !base.is_dealer.get() && base.dealer().is_none() {
            base.show_ship.set(true);
        }
    }
    fn show_information(&self, archetype_id: ArchetypeId, ids: StringId) {
        let base = self.neuro_net_inventory_base();
        if base.is_jettison_dialog_shown() {
            return;
        }
        if current(&base.information_text).is_none()
            && let Some(dealer) = base.dealer()
        {
            *base.information_text.borrow_mut() = current(&dealer.base.information_text);
        }

        let this = self.neuro_net_inventory_rc();
        let panes = current(&base.panes);
        if archetype_id == ArchetypeId::none() {
            base.shown_archetype_id.set(ArchetypeId::none());
            if ids == StringId::None {
                base.shown_infocard_ids.set(StringId::None);
                NeuroNetInventoryBase::forget_other_information(&this);
                return;
            }
            NeuroNetInventoryBase::forget_other_information(&this);
            if base.shown_infocard_ids.get() == ids {
                return;
            }
            base.shown_infocard_ids.set(ids);
            let infocard = NeuroNetInventoryBase::infocard_text(ids);
            if let Some(panes) = &panes {
                panes.set_shown(false);
                self.required_information_text().show();
            } else if let Some(infocard_title) = current(&base.infocard_title) {
                infocard_title.replace_text_ids(NeuroNetInventoryBase::IDS_ITEM_INFOCARD);
            }
            NeuroNetInventoryBase::set_rich_text(&self.required_information_text(), &infocard);
            return;
        }

        if base.shown_archetype_id.get() == archetype_id {
            return;
        }
        base.shown_archetype_id.set(archetype_id);
        base.shown_infocard_ids.set(StringId::None);
        NeuroNetInventoryBase::forget_other_information(&this);

        let trading = base.is_dealer.get() || base.dealer().is_some();
        let mut text_ids = StringId::None;
        let mut more_ids = StringId::None;
        let mut cargo = false;
        if base.show_ship.get() {
            if let Some(ship) = Archetype::get_ship(archetype_id) {
                text_ids = ship.ids_info1.get();
                more_ids = ship.archetype_root_base().ids_info.get();
                if trading && let Some(panes) = &panes {
                    panes.set_shown(true);
                    self.required_information_text().hide();
                    NeuroNetInventoryBase::set_rich_text(
                        &panes.facts,
                        &NeuroNetInventoryBase::infocard_text(ship.ids_info1.get()),
                    );
                    NeuroNetInventoryBase::set_rich_text(
                        &panes.statistic_names,
                        &NeuroNetInventoryBase::infocard_text(ship.ids_info2.get()),
                    );
                    NeuroNetInventoryBase::set_rich_text(
                        &panes.statistic_values,
                        &NeuroNetInventoryBase::infocard_text(ship.ids_info3.get()),
                    );
                    return;
                }
            }
        } else {
            let archetype = Archetype::get_equipment(archetype_id);
            if let Some(good) = GoodList::find_by_archetype(archetype_id) {
                cargo = HardpointTypes::of_equipment(archetype_id, &mut None, &mut None)
                    == HardpointType::Cargo;
                text_ids = good.ids_info.get();
            } else if let Some(archetype) = archetype {
                text_ids = archetype.archetype_root_base().ids_info.get();
            }
        }
        let Some(information_text) = current(&base.information_text) else {
            return;
        };

        let list = styled_list(TextStyle::Text);
        if text_ids != StringId::None {
            RichText::read_infocard(text_ids, &list);
        }
        if more_ids != StringId::None {
            RichText::read_infocard(more_ids, &list);
        }

        let show_panes = !base.show_ship.get()
            && Archetype::get_equipment(archetype_id).is_some_and(|archetype| {
                matches!(
                    archetype.get_class_type(),
                    ArchetypeClassType::ShieldGenerator
                        | ArchetypeClassType::Thruster
                        | ArchetypeClassType::Gun
                        | ArchetypeClassType::MineDropper
                        | ArchetypeClassType::CounterMeasureDropper
                        | ArchetypeClassType::RepairKit
                        | ArchetypeClassType::ShieldBattery
                        | ArchetypeClassType::Munition
                        | ArchetypeClassType::Mine
                        | ArchetypeClassType::CounterMeasure
                )
            });

        if show_panes && let Some(panes) = &panes {
            panes.set_shown(true);
            information_text.hide();
            NeuroNetInventoryBase::set_rich_text(&panes.facts, &list);

            let statistic_name_lines = styled_list(TextStyle::Heading);
            RichText::read_infocard(NeuroNetInventoryBase::IDS_STATISTICS, &statistic_name_lines);
            RichText::read("\n", 1, &statistic_name_lines, false);
            append_style(&statistic_name_lines, TextStyle::Text);
            NeuroNetInventoryBase::append_equipment_statistics(
                &statistic_name_lines,
                archetype_id,
                true,
                false,
            );
            NeuroNetInventoryBase::set_rich_text(&panes.statistic_names, &statistic_name_lines);

            let statistic_value_lines = styled_list(TextStyle::Text);
            RichText::read("\n", 1, &statistic_value_lines, false);
            NeuroNetInventoryBase::append_equipment_statistics(
                &statistic_value_lines,
                archetype_id,
                false,
                true,
            );
            NeuroNetInventoryBase::set_rich_text(&panes.statistic_values, &statistic_value_lines);
        } else {
            if let Some(panes) = &panes {
                panes.set_shown(false);
                information_text.show();
            } else if let Some(infocard_title) = current(&base.infocard_title) {
                infocard_title.replace_text_ids(if base.show_ship.get() {
                    NeuroNetInventoryBase::IDS_SHIP_INFOCARD
                } else {
                    NeuroNetInventoryBase::IDS_ITEM_INFOCARD
                });
            }
            if cargo && trading {
                NeuroNetCommodityByBase::append_bases(&list, archetype_id);
            } else if !base.show_ship.get() {
                NeuroNetInventoryBase::append_equipment_statistics(&list, archetype_id, true, true);
            }
            NeuroNetInventoryBase::set_rich_text(&information_text, &list);
        }
    }
    fn add_row(&self, listed_count: &mut u32, row: InventoryRow) -> bool {
        let InventoryRow {
            archetype_id,
            category,
            item_count,
            price,
            health,
            mountable,
            mounted,
            no_price,
            highlighted,
            ids,
            show_count,
        } = row;
        type Inventory = NeuroNetInventoryBase;
        if archetype_id == ArchetypeId::none() && ids == StringId::None {
            return false;
        }

        let base = self.neuro_net_inventory_base();
        let shown_category = base.shown_category.get();
        let is_dealer = base.is_dealer.get();
        let dealer = base.dealer();
        if category != shown_category && category != InventoryCategory::All {
            return false;
        }

        let chosen = *listed_count == base.selected_row.get() as u32;
        let mut transfer = if chosen && (is_dealer || dealer.is_some()) {
            current(&base.transfer_row)
        } else {
            None
        };
        let keeper = dealer.as_ref().map_or(base, |dealer| &dealer.base);
        if archetype_id == ArchetypeId::none() {
            transfer = None;
            if chosen {
                keeper.chosen_archetype_id.set(ArchetypeId::none());
            }
        } else if transfer.is_some() {
            keeper.chosen_count.set(item_count);
            keeper.chosen_archetype_id.set(archetype_id);
            keeper.chosen_price.set(price);
        }

        let good = if archetype_id != ArchetypeId::none() {
            GoodList::find_by_archetype(archetype_id)
        } else {
            None
        };
        if good.is_none() && ids == StringId::None {
            return false;
        }
        let slot = |index: i32| {
            transfer
                .as_ref()
                .map(|transfer| transfer[index as usize].clone())
        };

        let page_row = listed_count.wrapping_sub(base.first_shown_row.get());
        if page_row < Inventory::ROWS_PER_PAGE as u32 {
            let page_row = page_row as i32;
            let name = element(&base.row_names, page_row);
            let counts = element(&base.row_counts, page_row);
            let price_text = element(&base.row_prices, page_row);
            let deal = element(&base.row_deals, page_row);
            let mission_text = element(&base.row_mission_texts, page_row);
            let damage = element(&base.row_damage, page_row);
            let mount_toggle = element(&base.row_mount_toggles, page_row);
            let view = element(&base.row_views, page_row);
            let button = element(&base.row_buttons, page_row);
            let on_hardpoints = shown_category == InventoryCategory::Weapons
                || shown_category == InventoryCategory::Equipment;
            if let Some(name) = &name {
                if archetype_id == ArchetypeId::none() {
                    if ids != StringId::None {
                        name.replace_text_ids(Inventory::IDS_BLANK_NAME);
                    }
                } else if let Some(archetype) = Archetype::get_equipment(archetype_id) {
                    let ids_name = archetype.archetype_root_base().ids_name.get();
                    let mut hardpoint_class = 0;
                    if on_hardpoints {
                        hardpoint_class = Inventory::get_hardpoint_class(
                            Inventory::get_best_hardpoint_type(&archetype),
                        );
                    }
                    if hardpoint_class == 0 {
                        name.replace_text_ids(ids_name);
                        if let Some(transfer_name) = slot(Inventory::TRANSFER_NAME_SLOT) {
                            transfer_name.replace_text_ids(ids_name);
                        }
                    } else {
                        let mut name_text = ResourceStrings::load(ids_name, NeuroNet::BUFFER_SIZE);
                        name_text.push_str(&ResourceStrings::load(
                            Inventory::IDS_CLASS_PREFIX,
                            NeuroNet::BUFFER_SIZE,
                        ));
                        name_text.push_str(&hardpoint_class.to_string());
                        name_text.push_str(&ResourceStrings::load(
                            Inventory::IDS_CLASS_SUFFIX,
                            NeuroNet::BUFFER_SIZE,
                        ));
                        name.replace_text(Some(&name_text));
                        if let Some(transfer_name) = slot(Inventory::TRANSFER_NAME_SLOT) {
                            transfer_name.replace_text(Some(&name_text));
                        }
                    }
                } else {
                    name.replace_text_ids(StringId::None);
                }
                name.set_selected(chosen);
            }

            if let Some(counts) = &counts {
                let mut item_count = item_count;
                if is_dealer
                    && (own_dealer(self).mode.get() != DealerKind::Ships
                        || good.as_ref().is_some_and(|good| !good.multi_count.get()))
                {
                    item_count = 0;
                }
                if item_count > 0 || show_count {
                    base.set_scratch_text(item_count.to_string());
                    counts.replace_text(Some(&current(&base.scratch_text)));
                    counts.set_selected(chosen);
                    counts.show();
                } else {
                    counts.replace_text(Some(""));
                }
                if shown_category == InventoryCategory::Internal {
                    let hide_count = !(archetype_id == RepairItems::nanobots_id()
                        || archetype_id == RepairItems::batteries_id()
                        || is_dealer);
                    counts.set_shown(!hide_count);
                }
                if ids != StringId::None {
                    counts.replace_text_ids(ids);
                    counts.show();
                    counts.set_selected(chosen);
                } else if !is_dealer && on_hardpoints {
                    counts.hide();
                }
            }

            if let Some(price_text) = &price_text {
                if price > 0 && !no_price {
                    let mut text = String::new();
                    Inventory::format_number(&mut text, price, Inventory::IDS_CURRENCY_SYMBOL);
                    base.set_scratch_text(text.clone());
                    price_text.replace_text(Some(&text));
                    price_text.set_selected(chosen);
                    if let (Some(transfer_price), Some(transfer_deal)) = (
                        slot(Inventory::TRANSFER_PRICE_SLOT),
                        slot(Inventory::TRANSFER_DEAL_SLOT),
                    ) {
                        transfer_price.replace_text(Some(&text));
                        let other_dealer = if is_dealer {
                            own_dealer(self).mode.get() != DealerKind::Commodities
                        } else {
                            dealer
                                .as_ref()
                                .is_some_and(|dealer| dealer.mode.get() != DealerKind::Commodities)
                        };
                        transfer_deal.set_shown(!other_dealer);
                    }
                    if let Some(deal) = &deal {
                        deal.window3_d_base().active.set(true);
                    }
                } else {
                    price_text.replace_text(Some(""));
                    if let Some(deal) = &deal {
                        deal.window3_d_base().active.set(false);
                    }
                    if let (Some(transfer_price), Some(transfer_deal)) = (
                        slot(Inventory::TRANSFER_PRICE_SLOT),
                        slot(Inventory::TRANSFER_DEAL_SLOT),
                    ) {
                        transfer_price.replace_text(Some(""));
                        transfer_deal.window3_d_base().active.set(false);
                    }
                }
            }
            if let Some(mission_text) = &mission_text {
                if no_price {
                    mission_text.replace_text_ids(Inventory::IDS_MISSION_CARGO);
                } else {
                    mission_text.replace_text(Some(""));
                }
            }

            if let Some(damage) = &damage {
                damage.set_amount(100, health);
                let color = if health >= NeuroNetRepair::GOOD_HEALTH_PERCENT {
                    Rgba::new_u8_u8_u8_u8(0x4B, 0xC2, 0x30, 0xFF)
                } else if health >= NeuroNetRepair::DAMAGED_HEALTH_PERCENT {
                    Rgba::new_u8_u8_u8_u8(0xF5, 0xEA, 0x26, 0xFF)
                } else {
                    Rgba::new_u8_u8_u8_u8(0xFF, 0x26, 0x26, 0xFF)
                };
                damage.color.set(color);
                if let Some(transfer_health) = slot(Inventory::TRANSFER_HEALTH_SLOT) {
                    let transfer_damage = cast_window_to::<CargoBarControl>(&transfer_health);
                    transfer_damage.set_amount(100, health);
                    transfer_damage.color.set(color);
                }
            }

            if let Some(mount_toggle) = &mount_toggle {
                let mut mountable = mountable;
                if archetype_id == RepairItems::nanobots_id()
                    || archetype_id == RepairItems::batteries_id()
                {
                    mountable = false;
                } else if !mounted && on_hardpoints {
                    let fits = good.as_ref().is_some_and(|good| {
                        base.items
                            .required_ship_view()
                            .find_free_hardpoint_good(good.good_id.get(), false)
                            .is_some()
                    });
                    if !fits {
                        mountable = false;
                    }
                }
                mount_toggle.set_shown(mountable);
                if mountable {
                    mount_toggle.state.set(mounted);
                }
            }

            if let (Some(deal), Some(good)) = (&deal, &good) {
                let mut deal_icon = DealIcon::SellGood;
                let mut tool_tip_ids = StringId::None;
                if LocationController::instance().current_base.get() != BaseId::none() {
                    let market = Inventory::require_market();
                    if dealer.is_some() {
                        let value = market.get_price(good.good_id.get());
                        (tool_tip_ids, deal_icon) = if value >= good.good_sell_price.get() {
                            (Inventory::IDS_GOOD_SELL_PRICE_TIP, DealIcon::SellGood)
                        } else if value > good.bad_sell_price.get() {
                            (Inventory::IDS_AVERAGE_SELL_PRICE_TIP, DealIcon::SellAverage)
                        } else {
                            (Inventory::IDS_BAD_SELL_PRICE_TIP, DealIcon::SellBad)
                        };
                    } else {
                        let value = market.get_price(GoodList::get_good_id(archetype_id));
                        (tool_tip_ids, deal_icon) = if value <= good.good_buy_price.get() {
                            (Inventory::IDS_GOOD_BUY_PRICE_TIP, DealIcon::BuyGood)
                        } else if value < good.bad_buy_price.get() {
                            (Inventory::IDS_AVERAGE_BUY_PRICE_TIP, DealIcon::BuyAverage)
                        } else {
                            (Inventory::IDS_BAD_BUY_PRICE_TIP, DealIcon::BuyBad)
                        };
                    }
                }
                let model = Inventory::DEAL_ICONS[deal_icon as usize];
                deal.set_model(model.to_string(), None);
                deal.set_tool_tip(tool_tip_ids);
                if let Some(transfer_deal) = slot(Inventory::TRANSFER_DEAL_SLOT) {
                    transfer_deal.set_tool_tip(tool_tip_ids);
                    transfer_deal.set_model(model.to_string(), None);
                }
            }
            if let Some(view) = &view {
                view.set_selected(chosen);
            }

            if let (Some(mesh), Some(button)) = (element(&base.row_meshes, page_row), &button) {
                let mut tool_tip_ids = StringId::None;
                if let Some(good) = &good {
                    let icon = good.item_icon.borrow().value();
                    mesh.set_model(icon.clone(), None);
                    if let Some(transfer_mesh) = slot(Inventory::TRANSFER_MESH_SLOT) {
                        transfer_mesh.set_model(icon, None);
                    }
                    tool_tip_ids = good.ids_name.get();
                } else {
                    mesh.set_instance(None);
                }
                mesh.set_render_flags(false, true, false, true);
                mesh.set_selected(chosen);
                button.set_selected(chosen);
                button.set_tool_tip(tool_tip_ids);
            }

            if let (Some(button), Some(view), Some(name), Some(price_text), Some(counts)) =
                (&button, &view, &name, &price_text, &counts)
            {
                let mut dimmed = highlighted == 0 && !chosen;
                let gray_color = Rgba::new_u8_u8_u8_u8(0x80, 0x80, 0x80, 0xFF);
                button.set_custom_color(gray_color, dimmed);
                view.set_custom_color(gray_color, dimmed);
                let light_gray_color = Rgba::new_u8_u8_u8_u8(0xC0, 0xC0, 0xC0, 0xFF);
                price_text.set_custom_color(light_gray_color, dimmed);
                if archetype_id == ArchetypeId::none() {
                    dimmed = true;
                }
                name.set_custom_color(light_gray_color, dimmed);
                if ids != StringId::None {
                    dimmed = true;
                }
                counts.set_custom_color(light_gray_color, dimmed);
            }
        }
        *listed_count += 1;
        chosen
    }
    fn fill_list(&self, list: &Rc<EquipmentItemList>, own_ship: bool) {
        type Inventory = NeuroNetInventoryBase;
        let base = self.neuro_net_inventory_base();
        let is_dealer = base.is_dealer.get();
        let mode = base.dealer_mode();
        if own_ship && Player::ship_archetype() != ArchetypeId::none() {
            if base.listed_equipment_version.get() != Player::equipment_version() {
                base.traded.set(false);
                base.listed_equipment_version
                    .set(Player::equipment_version());
                if let Some(ship_view) = base.items.ship_view() {
                    ship_view.set_equipment(Some(&Player::equipment()));
                }
                base.items.sort(&Player::equipment());
                *base.selected_item.borrow_mut() = None;
                if let Some(dealer) = base.dealer()
                    && dealer.mode.get() == DealerKind::Equipment
                    && current(&dealer.inventory).is_some()
                {
                    dealer.update_free_hardpoint();
                }
                if base.bought_mountable.get() {
                    base.bought_mountable.set(false);
                    if base
                        .items
                        .required_ship_view()
                        .find_free_hardpoint_good(base.last_bought_good_id.get(), false)
                        .is_none()
                        && let Some(dealer) = base.dealer()
                    {
                        dealer.deselect();
                    }
                }
                if base.bought_cargo.get() {
                    base.bought_cargo.set(false);
                    base.bought_cargo_listed.set(true);
                }
            }
            if base.shown_collision_groups_version.get() != Player::collision_groups_version() {
                base.shown_collision_groups_version
                    .set(Player::collision_groups_version());
                let ship = Archetype::get_ship(base.items.ship_archetype_id.get());
                let ship_view = base.items.ship_view();
                if let (Some(ship), Some(ship_view)) = (&ship, &ship_view) {
                    ship_view.set_equipment(None);
                    ship_view.set_instance(None, true);
                    ship_view.set_ship(ship.get_id(), true, true);
                }
                if let Some(ship_view) = &ship_view {
                    ship_view.set_equipment(Some(&Player::equipment()));
                }
                base.items.sort(&Player::equipment());
                if mode == DealerKind::Equipment
                    && let Some(object) = ShipObject::get_player()
                {
                    object.set_equipment(&base.items.equipment);
                    object.load();
                }
            }
        }
        if let Some(cash_text) = current(&base.cash_text) {
            let mut text = String::new();
            Inventory::format_number(
                &mut text,
                Player::cash(),
                ResourceStrings::IDS_CREDITS_PREFIX,
            );
            base.set_scratch_text(text.clone());
            cash_text.replace_text(Some(&text));
        }

        let shown_category = base.shown_category.get();
        let on_hardpoints = shown_category == InventoryCategory::Weapons
            || shown_category == InventoryCategory::Equipment;
        let mut row_count = 0u32;
        let mut chosen_item: Option<Rc<EquipmentItem>> = None;
        let mut hovered_item: Option<Rc<EquipmentItem>> = None;
        let market = Inventory::market();
        let ship_mode = is_dealer && own_dealer(self).mode.get() == DealerKind::Ships;
        let mut row_to_choose = -1;
        let mut empty_hardpoint_group = -1;
        let is_opening_item = |list: &Rc<EquipmentItemList>, item: &Rc<EquipmentItem>| {
            list.find_equipment_item_id(item.get_id()).is_some()
        };
        let buys = |transaction: Option<TransactionType>| {
            transaction == Some(TransactionType::BuysAndSells)
                || transaction == Some(TransactionType::BuysOnly)
        };

        if !is_dealer {
            let ship_view = base.items.required_ship_view();
            let hardpoint_count = ship_view.get_hardpoint_count();
            for hardpoint_index in 0..hardpoint_count {
                let Some(hardpoint) = ship_view.get_hardpoint(hardpoint_index) else {
                    continue;
                };

                let mut archetype_id = ArchetypeId::none();
                let mut price = 0;
                let mut health = 0;
                let mut mounted = false;
                let mut temporary = false;
                let category = if hardpoint.kind == HardpointKind::Equipment {
                    InventoryCategory::Equipment
                } else {
                    InventoryCategory::Weapons
                };
                let item = list.find_equipment_item(&CacheString::from(hardpoint.name.as_str()));
                if let Some(item) = &item {
                    archetype_id = item.get_archetype_id();
                    temporary = item.temporary.get();
                    mounted = true;
                    health = FloatConversion::float_to_int(item.status.get() * 100.0);
                    let good = GoodList::find_by_archetype(archetype_id);
                    if (category == shown_category || ship_mode)
                        && row_count == base.hover_row.get() as u32
                        && hovered_item.is_none()
                    {
                        hovered_item = Some(item.clone());
                    }
                    if let (Some(good), Some(market)) = (&good, &market) {
                        let transaction_type = market.get_transaction_type(good.good_id.get());
                        if buys(transaction_type) {
                            price = FloatConversion::float_to_int(
                                market.get_price(good.good_id.get()) * item.get_status(),
                            );
                            if transaction_type == Some(TransactionType::BuysAndSells)
                                && !good.multi_count.get()
                                && is_opening_item(&base.opening_equipment, item)
                            {
                                price = Inventory::used_price(price);
                            }
                        }
                    }
                    if base.item_id_to_choose.get() != SubObjectIds::NONE
                        && item.get_id() == base.item_id_to_choose.get()
                    {
                        row_to_choose = row_count as i32;
                    }
                }
                let added = self.add_row(
                    &mut row_count,
                    InventoryRow {
                        archetype_id,
                        category,
                        item_count: 1,
                        price,
                        health,
                        mountable: mounted,
                        mounted,
                        no_price: temporary,
                        highlighted: 1,
                        ids: hardpoint.ids,
                        show_count: false,
                    },
                );
                if chosen_item.is_none() && added {
                    chosen_item = item;
                    if archetype_id == ArchetypeId::none() {
                        empty_hardpoint_group = hardpoint.group;
                    }
                }
            }
        }

        for item in &current(&list.equip) {
            let good = GoodList::find_by_archetype(item.get_archetype_id());
            let mut category = Inventory::get_category_archetype_id(item.get_archetype_id());
            let mut price = 0;
            if let (Some(good), Some(market)) = (&good, &market) {
                let transaction_type = market.get_transaction_type(good.good_id.get());
                if buys(transaction_type) {
                    price = if category == InventoryCategory::Commodities {
                        FloatConversion::float_to_int(market.get_price(good.good_id.get()))
                    } else {
                        FloatConversion::float_to_int(
                            market.get_price(good.good_id.get()) * item.get_status(),
                        )
                    };
                    let depreciates =
                        category != InventoryCategory::Commodities && !good.multi_count.get();
                    if (transaction_type == Some(TransactionType::BuysAndSells)
                        && depreciates
                        && is_opening_item(&base.opening_equipment, item))
                        || (ship_mode
                            && depreciates
                            && current(&own_dealer(self).inventory).is_some_and(|partner| {
                                is_opening_item(
                                    &partner.neuro_net_inventory_base().opening_equipment,
                                    item,
                                )
                            }))
                    {
                        price = Inventory::used_price(price);
                    }
                }
            }
            let health = FloatConversion::float_to_int(item.status.get() * 100.0);
            let mut mountable = false;
            let mut mounted = false;
            if good.is_some()
                && category != InventoryCategory::Ammo
                && category != InventoryCategory::Commodities
            {
                mountable = true;
                mounted = item.is_equipped();
            }
            if ship_mode {
                category = InventoryCategory::All;
            }

            let mut added = false;
            if (category != InventoryCategory::Weapons && category != InventoryCategory::Equipment)
                || !mounted
            {
                if base.item_id_to_choose.get() != SubObjectIds::NONE
                    && item.get_id() == base.item_id_to_choose.get()
                {
                    row_to_choose = row_count as i32;
                }
                let mut unusable = false;
                if let Some(good) = good
                    .as_ref()
                    .filter(|_| !mounted && !is_dealer && on_hardpoints)
                {
                    if base
                        .items
                        .required_ship_view()
                        .find_free_hardpoint_good(good.good_id.get(), true)
                        .is_none()
                    {
                        unusable = true;
                    }
                } else if shown_category == InventoryCategory::Ammo {
                    unusable = !Inventory::has_launcher_for(list, item.get_archetype_id());
                }
                if (category == shown_category || ship_mode)
                    && row_count == base.hover_row.get() as u32
                    && hovered_item.is_none()
                {
                    hovered_item = Some(item.clone());
                }
                added = self.add_row(
                    &mut row_count,
                    InventoryRow {
                        archetype_id: item.get_archetype_id(),
                        category,
                        item_count: item.get_count(),
                        price,
                        health,
                        mountable,
                        mounted,
                        no_price: item.temporary.get(),
                        highlighted: u8::from(!unusable),
                        ids: StringId::None,
                        show_count: false,
                    },
                );
            }
            if chosen_item.is_none() && added {
                chosen_item = Some(item.clone());
            }
        }

        let mut listed_ammo: Vec<ArchetypeId> = Vec::new();
        for item in &current(&list.equip) {
            let ammo_id = Inventory::get_launcher_ammo(item.get_archetype_id());
            if ammo_id == ArchetypeId::none() || list.find_matching_cargo(ammo_id, 0, 1.0).is_some()
            {
                continue;
            }
            if listed_ammo.contains(&ammo_id) {
                continue;
            }
            if (shown_category == InventoryCategory::Ammo || ship_mode)
                && row_count == base.hover_row.get() as u32
                && hovered_item.is_none()
            {
                hovered_item = Some(item.clone());
            }
            let added = self.add_row(
                &mut row_count,
                InventoryRow {
                    archetype_id: ammo_id,
                    category: InventoryCategory::Ammo,
                    item_count: 0,
                    price: 0,
                    health: 100,
                    mountable: false,
                    mounted: false,
                    no_price: false,
                    highlighted: 0,
                    ids: StringId::None,
                    show_count: true,
                },
            );
            listed_ammo.push(ammo_id);
            if chosen_item.is_none() && added {
                base.missing_ammo_item.archetype_id.set(ammo_id);
                chosen_item = Some(base.missing_ammo_item.clone());
            }
        }

        base.pending_volume.set(0);
        if let Some(hovered_item) = &hovered_item {
            base.pending_volume.set(FloatConversion::float_to_int(
                hovered_item.get_cargo_space_occupied(),
            ));
            if on_hardpoints && (is_dealer || hovered_item.is_equipped()) {
                base.pending_volume.set(0);
            }
        }
        self.update_rows(row_count);

        if let Some(jettison_button) = current(&base.jettison_button) {
            let mut mounted = false;
            let mut temporary = false;
            let mut lootable = false;
            if let Some(chosen_item) = &chosen_item {
                mounted = chosen_item.is_equipped();
                temporary = chosen_item.temporary.get();
                if let Some(archetype) = Archetype::get_equipment(chosen_item.get_archetype_id()) {
                    lootable = archetype.archetype_equipment_base().lootable.get();
                }
            }
            let blocked = base.selected_row.get() == -1
                || mounted
                || base.jettison_timer.get() > 0.0
                || temporary
                || !lootable
                || same_object(chosen_item.as_ref(), Some(&base.missing_ammo_item));
            jettison_button.window3_d_base().active.set(!blocked);
        }
        if row_count != base.listed_row_count.get() {
            let rows_per_page = Inventory::ROWS_PER_PAGE as u32;
            let scroll_bar = current(&base.scroll_bar);
            base.selected_row.set(row_to_choose);
            if let Some(scroll_bar) = &scroll_bar {
                scroll_bar.set_scroll_range(0, row_count.wrapping_sub(1) as i32);
            }
            if row_to_choose != -1 {
                let row = row_to_choose as u32;
                if row > base.first_shown_row.get() + rows_per_page - 1 {
                    base.first_shown_row.set(row - (rows_per_page - 1));
                }
                if base.first_shown_row.get() > row {
                    base.first_shown_row.set(row);
                }
                if let Some(scroll_bar) = &scroll_bar {
                    scroll_bar.set_scroll_position(base.first_shown_row.get() as i32);
                }
            }
            if base.first_shown_row.get() != 0
                && base.first_shown_row.get() + rows_per_page > row_count
            {
                base.first_shown_row
                    .set(row_count.saturating_sub(rows_per_page));
                if let Some(scroll_bar) = &scroll_bar {
                    scroll_bar.set_scroll_position(base.first_shown_row.get() as i32);
                }
            }
            base.listed_row_count.set(row_count);
            self.fill_list(list, own_ship);
        }

        let dealer = base.dealer();
        if base.selected_row.get() != -1
            || dealer
                .as_ref()
                .is_some_and(|dealer| dealer.base.selected_row.get() != -1)
        {
            base.show_ship.set(false);
            if let Some(dealer) = &dealer {
                dealer.base.show_ship.set(false);
            }
            if is_dealer {
                own_dealer(self)
                    .required_inventory()
                    .neuro_net_inventory_base()
                    .show_ship
                    .set(false);
            }
        }
        if !is_dealer && dealer.is_none() && base.selected_row.get() == -1 {
            base.show_ship.set(true);
        }
        if base.show_ship.get() {
            self.show_information(base.items.ship_archetype_id.get(), StringId::None);
        } else if !ship_mode && base.selected_row.get() != -1 {
            if empty_hardpoint_group != -1 {
                self.show_information(
                    ArchetypeId::none(),
                    Inventory::EMPTY_HARDPOINT_INFOCARD_IDS[empty_hardpoint_group as usize],
                );
            } else {
                self.show_information(
                    chosen_item.map_or(ArchetypeId::none(), |item| item.get_archetype_id()),
                    StringId::None,
                );
            }
        } else if base.selected_row.get() == -1
            && let Some(dealer) = &dealer
            && dealer.base.selected_row.get() == -1
        {
            if dealer.mode.get() == DealerKind::Ships {
                self.show_information(ArchetypeId::none(), Inventory::IDS_MOVED_CARGO);
            } else {
                self.clear_information();
            }
        }
        base.item_id_to_choose.set(SubObjectIds::NONE);
    }
    fn select_row(&self, row: i32) {
        let base = self.neuro_net_inventory_base();
        self.show_jettison_dialog(false);
        if row == -1 {
            base.first_shown_row.set(0);
            if let Some(scroll_bar) = current(&base.scroll_bar) {
                scroll_bar.set_scroll_position(0);
            }
        }
        *base.selected_item.borrow_mut() = None;
        base.selected_row
            .set((base.first_shown_row.get() as i32).wrapping_add(row));
        if let Some(dealer) = base.dealer() {
            let quantity = self.get_selected_item().map_or(1, |item| item.count.get());
            dealer.select_quantity(quantity);
        }
        let item = self.get_selected_item();
        base.items.show(item.as_ref());
        if let Some(dealer) = base.dealer() {
            dealer.deselect();
            dealer.base.clear_shown_information();
        }
    }
    fn get_category(&self, item: Option<&Rc<EquipmentItem>>) -> InventoryCategory {
        match item {
            Some(item) => NeuroNetInventoryBase::get_category_archetype_id(item.get_archetype_id()),
            None => InventoryCategory::NotTraded,
        }
    }
    fn update_tabs(&self) {
        let base = self.neuro_net_inventory_base();
        for (tab, category) in TAB_CATEGORIES {
            if let Some(control) = element(&base.tabs, tab) {
                control.set_selected(base.shown_category.get() == category);
            }
        }
    }
    fn jettison(&self) {
        let base = self.neuro_net_inventory_base();
        if base.selected_row.get() == -1 {
            return;
        }
        let Some(item) = self.get_selected_item() else {
            return;
        };
        if item.is_equipped() {
            return;
        }

        base.jettison_count.set(1);
        base.jettison_maximum.set(item.count.get());
        if base.jettison_maximum.get() == 1 {
            self.show_jettison_dialog(false);
            NeuroNetInventoryBase::jettison_chosen(&self.neuro_net_inventory_rc());
        } else {
            self.show_jettison_dialog(true);
            let slider = self.jettison_dialog()
                [NeuroNetInventoryBase::JETTISON_SLIDER_SLOT as usize]
                .clone();
            slider.set_scroll_range(1, base.jettison_maximum.get());
            slider.set_scroll_position(base.jettison_count.get());
            base.set_scratch_text(base.jettison_count.get().to_string());
            self.jettison_dialog()[NeuroNetInventoryBase::JETTISON_QUANTITY_EDIT_SLOT as usize]
                .replace_text(Some(&current(&base.scratch_text)));
        }
    }
    fn get_selected_item(&self) -> Option<Rc<EquipmentItem>> {
        let base = self.neuro_net_inventory_base();
        if base.selected_row.get() == -1 {
            *base.selected_item.borrow_mut() = None;
            return None;
        }
        if let Some(selected_item) = current(&base.selected_item) {
            if base
                .items
                .equipment
                .equip
                .borrow()
                .iter()
                .any(|item| Rc::ptr_eq(item, &selected_item))
            {
                return Some(selected_item);
            }
            *base.selected_item.borrow_mut() = None;
        }

        let shown_category = base.shown_category.get();
        let all_categories =
            base.is_dealer.get() && own_dealer(self).mode.get() == DealerKind::Ships;
        let mut row = 0;
        if !base.is_dealer.get() {
            let ship_view = base.items.required_ship_view();
            let hardpoint_count = ship_view.get_hardpoint_count();
            for hardpoint_index in 0..hardpoint_count {
                let Some(hardpoint) = ship_view.get_hardpoint(hardpoint_index) else {
                    continue;
                };
                let category = if hardpoint.kind == HardpointKind::Equipment {
                    InventoryCategory::Equipment
                } else {
                    InventoryCategory::Weapons
                };
                if all_categories || category == shown_category {
                    let item = base
                        .items
                        .equipment
                        .find_equipment_item(&CacheString::from(hardpoint.name.as_str()));
                    if row == base.selected_row.get() {
                        *base.selected_item.borrow_mut() = item.clone();
                        return item;
                    }
                    row += 1;
                }
            }
        }
        for item in &current(&base.items.equipment.equip) {
            let category = self.get_category(Some(item));
            if category == InventoryCategory::NotTraded
                || (!all_categories && category != shown_category)
            {
                continue;
            }
            if !item.is_equipped()
                || (shown_category != InventoryCategory::Weapons
                    && shown_category != InventoryCategory::Equipment)
            {
                if row == base.selected_row.get() {
                    *base.selected_item.borrow_mut() = Some(item.clone());
                    return Some(item.clone());
                }
                row += 1;
            }
        }
        current(&base.selected_item)
    }
    fn take_dealer_item(&self) {
        let base = self.neuro_net_inventory_base();
        let Some(dealer) = base.dealer() else {
            return;
        };
        let Some(item) = dealer.get_selected_item() else {
            return;
        };
        let quantity = dealer.quantity.get();
        if quantity == 0 {
            return;
        }

        item.make_internal();
        item.equipped.set(false);
        let hardpoint = base
            .items
            .required_ship_view()
            .find_free_hardpoint(Some(&item), false)
            .unwrap_or_else(|| cargo_bay_hardpoint().value);
        if base.items.install(
            Some(&item),
            &CacheString::from(hardpoint.as_str()),
            quantity,
            true,
        ) {
            dealer.base.items.remove(&item, quantity);
        }
        *base.selected_item.borrow_mut() = None;
        *dealer.base.selected_item.borrow_mut() = None;
    }
    fn clear_information(&self) {
        let base = self.neuro_net_inventory_base();
        if base.is_dealer.get()
            && let Some(information_text) = current(&base.information_text)
        {
            NeuroNetInventoryBase::clear_rich_text(&information_text);
        }
        if let Some(information_text) = base
            .dealer()
            .and_then(|dealer| current(&dealer.base.information_text))
        {
            NeuroNetInventoryBase::clear_rich_text(&information_text);
        }
        if let Some(panes) = current(&base.panes) {
            NeuroNetInventoryBase::clear_rich_text(&panes.facts);
            NeuroNetInventoryBase::clear_rich_text(&panes.statistic_names);
            NeuroNetInventoryBase::clear_rich_text(&panes.statistic_values);
        }
        base.shown_archetype_id.set(ArchetypeId::none());
        if let Some(dealer) = base.dealer() {
            dealer.base.shown_archetype_id.set(ArchetypeId::none());
        }
    }
    fn buy(&self, amount: u32) {
        type Inventory = NeuroNetInventoryBase;
        let base = self.neuro_net_inventory_base();
        let mut amount = amount;
        if amount == 0 {
            return;
        }
        let Some(dealer) = base.dealer() else {
            return;
        };
        let good_id = dealer.get_chosen_good();
        let Some(good_info) = GoodList::find_by_id(good_id) else {
            return;
        };

        let market = Inventory::require_market();
        if let Some(stock) = market.find_good(good_id)
            && stock.count.get() > 0
        {
            if (stock.count.get() as u32) < amount {
                amount = stock.count.get() as u32;
            }
            stock.count.set(stock.count.get() - amount as i32);
            if stock.count.get() == 0 && current(&base.panes).is_some() {
                self.clear_information();
            }

            let archetype_id = good_info.archetype_id.get();
            let mut carried = true;
            if dealer.mode.get() == DealerKind::Equipment {
                let free_hardpoint = current(&base.free_hardpoint);
                if !free_hardpoint.value.is_empty() {
                    Player::request_mount_item(archetype_id, &free_hardpoint, 1.0);
                    carried = false;
                    if Inventory::fires_without_ammo(archetype_id) {
                        WeaponGroups::instance()
                            .add_weapon(0, &current(&base.free_hardpoint).value);
                    }
                    Messaging::say(Inventory::voice_line(Some("mounted")));
                    base.items.play_sound(archetype_id);
                } else if Inventory::get_category_archetype_id(archetype_id)
                    != InventoryCategory::Internal
                    || amount != 1
                    || archetype_id == RepairItems::nanobots_id()
                    || archetype_id == RepairItems::batteries_id()
                    || self.is_class_mounted(archetype_id)
                {
                    Player::request_add_cargo(archetype_id, amount as i32, 1.0);
                    Messaging::say(Inventory::voice_line(Some("loaded_into_cargo_hold")));
                } else {
                    Player::request_add_internal_item(archetype_id, 1.0);
                    Messaging::say(Inventory::voice_line(Some("mounted")));
                }
            } else {
                Player::request_add_cargo(archetype_id, amount as i32, 1.0);
            }
            Player::request_remove_cash(
                (self.get_price_with_ammo(stock.entry.good_id.get()) as u32).wrapping_mul(amount)
                    as i32,
            );
            base.traded.set(true);

            let free_ammo_archetype = good_info.free_ammo_archetype.get();
            if free_ammo_archetype != ArchetypeId::none() && good_info.free_ammo_count.get() > 0 {
                let volume = if carried {
                    Inventory::get_archetype_volume(archetype_id)
                } else {
                    0.0
                };
                let mut ammo_volume = 0.0;
                let mut ammo_count = good_info.free_ammo_count.get();
                let ammo_good = GoodList::get_good_id(free_ammo_archetype);
                let mut ammo_stock = None;
                if let Some(ammo_archetype) = Archetype::get_equipment(free_ammo_archetype) {
                    ammo_volume = ammo_archetype.archetype_equipment_base().volume.get();
                    ammo_stock = market.find_good(ammo_good);
                    ammo_count = stocked_count(ammo_stock.as_ref(), ammo_count);
                }
                let free_space = Player::get_cargo_capacity()
                    - Player::get_cargo_space_occupied()
                    - amount as f32 * volume;
                let mut fit_count = ammo_count;
                if ammo_volume != 0.0 {
                    fit_count = FloatConversion::float_to_int(free_space / ammo_volume);
                    if fit_count > ammo_count {
                        fit_count = ammo_count;
                    }
                }
                let mut ammo_room = GameConstants::max_player_ammo();
                if let Some(held_ammo) =
                    base.items
                        .equipment
                        .find_matching_cargo(free_ammo_archetype, 0, 1.0)
                {
                    ammo_room -= held_ammo.count.get();
                }
                if fit_count > ammo_room {
                    fit_count = ammo_room;
                }
                if fit_count > 0 {
                    if let Some(ammo_stock) = &ammo_stock {
                        ammo_stock.count.set(ammo_stock.count.get() - fit_count);
                    }
                    Player::request_add_cargo(free_ammo_archetype, fit_count, 1.0);
                }
            }
        }
        if dealer.mode.get() != DealerKind::Ships {
            base.last_bought_good_id.set(good_id);
            if base.shown_category.get() == InventoryCategory::Weapons
                || base.shown_category.get() == InventoryCategory::Equipment
            {
                base.bought_mountable.set(true);
            } else {
                base.bought_cargo.set(true);
            }
        }
    }
    fn sell(&self, amount: u32) {
        let base = self.neuro_net_inventory_base();
        let mut amount = amount;
        if amount == 0 {
            return;
        }
        let Some(item) = self.get_selected_item() else {
            return;
        };

        if base.shown_category.get() == InventoryCategory::Weapons {
            WeaponGroups::instance().remove_weapon(Some(&item.get_hardpoint().value));
        }
        let market = NeuroNetInventoryBase::require_market();
        let good_id = GoodList::get_good_id(item.get_archetype_id());
        if let Some(market_good) = market.find_good(good_id) {
            let held_count = item.count.get() as u32;
            if held_count < amount {
                amount = held_count;
            }
            market_good
                .count
                .set(market_good.count.get() + amount as i32);
            let price = market.get_price(market_good.entry.good_id.get());
            let paid = if NeuroNetInventoryBase::get_category_archetype_id(item.get_archetype_id())
                != InventoryCategory::Commodities
                && !GoodList::is_combinable(item.get_archetype_id())
                && base
                    .opening_equipment
                    .find_equipment_item_id(item.get_id())
                    .is_some()
            {
                (NeuroNetInventoryBase::used_price(FloatConversion::float_to_int(
                    price * item.get_status(),
                )) as u32)
                    .wrapping_mul(amount) as i32
            } else {
                FloatConversion::float_to_int(price * amount as f32)
            };
            Player::request_add_cash(paid);
            base.traded.set(true);
            Player::request_remove_item(item.get_id(), amount as i32);
            base.items.set_ship(&Player::equipment(), true);
            if amount == held_count && current(&base.panes).is_some() {
                self.clear_information();
            }
        }
        NavBar::set_repair_disabled(false);
    }
    fn get_price_with_ammo(&self, good_id: GoodId) -> i32 {
        type Inventory = NeuroNetInventoryBase;
        let locations = LocationController::instance();
        let Some(market) = locations.get_market(locations.current_base.get()) else {
            return 0;
        };

        let mut price = FloatConversion::float_to_int(market.get_price(good_id));
        if let Some(good_info) = GoodList::find_by_id(good_id)
            && good_info.free_ammo_archetype.get() != ArchetypeId::none()
            && good_info.free_ammo_count.get() > 0
        {
            let free_ammo_archetype = good_info.free_ammo_archetype.get();
            let ammo_good_id = GoodList::get_good_id(free_ammo_archetype);
            let ammo_price = FloatConversion::float_to_int(market.get_price(ammo_good_id));
            let mut ammo_count = stocked_count(
                market.find_good(ammo_good_id).as_ref(),
                good_info.free_ammo_count.get(),
            );

            let base = self.neuro_net_inventory_base();
            let player_items = if base.is_dealer.get() {
                own_dealer(self)
                    .required_inventory()
                    .neuro_net_inventory_base()
                    .items
                    .clone()
            } else {
                base.items.clone()
            };
            let volume = Inventory::get_good_volume(good_id);
            let ammo_volume = Inventory::get_good_volume(ammo_good_id);
            if volume > 0.0 && ammo_volume > 0.0 {
                let mut capacity = 0.0;
                let mut used = 0.0;
                player_items.get_cargo(&mut capacity, &mut used);
                let mut fit_count =
                    FloatConversion::float_to_int((capacity - used - volume) / ammo_volume);
                if fit_count < 0 {
                    fit_count = 0;
                }
                if ammo_count > fit_count {
                    ammo_count = fit_count;
                }
            }
            let mut ammo_room = GameConstants::max_player_ammo();
            if let Some(held_ammo) =
                player_items
                    .equipment
                    .find_matching_cargo(free_ammo_archetype, 0, 1.0)
            {
                ammo_room -= held_ammo.count.get();
            }
            if ammo_count > ammo_room {
                ammo_count = ammo_room;
            }
            price = price.wrapping_add(ammo_count.wrapping_mul(ammo_price));
        }
        price
    }
    fn select_category(&self, category: InventoryCategory, dealer_too: bool) {
        let base = self.neuro_net_inventory_base();
        base.shown_category.set(category);
        if base.dealer().is_none() && !base.is_dealer.get() {
            NeuroNetInventoryBase::set_inventory_tab(category);
        }
        base.first_shown_row.set(0);
        base.selected_row.set(-1);
        self.update_tabs();
        self.show_jettison_dialog(false);
        self.deselect();
        if let Some(scroll_bar) = current(&base.scroll_bar) {
            scroll_bar.set_scroll_position(0);
        }
        if let Some(dealer) = base.dealer()
            && dealer_too
            && dealer.mode.get() != DealerKind::Commodities
        {
            dealer.select_category(base.shown_category.get(), true);
            dealer.deselect();
        }
    }
    fn update_rows(&self, row_count: u32) {
        let base = self.neuro_net_inventory_base();
        let shown_category = base.shown_category.get();
        let is_dealer = base.is_dealer.get();
        let dealer = base.dealer();
        let trade_in_pending = is_dealer && own_dealer(self).trade_in_pending.get();
        for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE {
            let empty = base.first_shown_row.get().wrapping_add(row_index as u32) >= row_count
                || trade_in_pending;
            let no_dealer = empty
                || dealer
                    .as_ref()
                    .is_some_and(|dealer| !dealer.window3_d_base().visible.get());
            let mut no_trade = true;
            if let Some(dealer) = &dealer {
                if dealer.mode.get() == DealerKind::Equipment {
                    if shown_category != InventoryCategory::Commodities {
                        no_trade = false;
                    }
                } else if dealer.mode.get() == DealerKind::Commodities
                    && shown_category == InventoryCategory::Commodities
                {
                    no_trade = false;
                }
                if dealer.mode.get() == DealerKind::Ships {
                    no_trade = false;
                }
            }
            if is_dealer {
                no_trade = false;
            }

            if let Some(name) = element(&base.row_names, row_index) {
                name.set_shown(!empty);
            }
            if let Some(price) = element(&base.row_prices, row_index) {
                price.set_shown(!(no_dealer || no_trade));
            }
            if empty && let Some(counts) = element(&base.row_counts, row_index) {
                counts.hide();
            }
            if let Some(deal) = element(&base.row_deals, row_index) {
                deal.set_shown(!(no_dealer || no_trade));
            }
            if let Some(damage) = element(&base.row_damage, row_index) {
                damage.set_shown(!empty);
            }
            if let Some(mission_text) = element(&base.row_mission_texts, row_index) {
                mission_text.set_shown(!empty);
            }
            if let Some(mount_toggle) = element(&base.row_mount_toggles, row_index) {
                if empty
                    || shown_category == InventoryCategory::Commodities
                    || shown_category == InventoryCategory::Ammo
                {
                    mount_toggle.hide();
                }
                if is_dealer {
                    if own_dealer(self).mode.get() != DealerKind::Ships {
                        mount_toggle.window3_d_base().active.set(false);
                    }
                } else if !Player::is_docked() {
                    mount_toggle.window3_d_base().active.set(false);
                }
            }
            let row = (
                element(&base.row_views, row_index),
                element(&base.row_buttons, row_index),
                element(&base.row_meshes, row_index),
            );
            if let (Some(view), Some(button), Some(mesh)) = row {
                button.show();
                mesh.set_shown(!empty);
                view.show();
                view.window3_d_base().active.set(!empty);
                button.window3_d_base().active.set(!empty);
                if empty {
                    view.set_tool_tip(StringId::None);
                    button.set_tool_tip(StringId::None);
                }
            }
        }

        if let (Some(trade_route_button), Some(trade_route_text)) = (
            current(&base.trade_route_button),
            current(&base.trade_route_text),
        ) {
            let temporary = self
                .get_selected_item()
                .is_some_and(|item| item.temporary.get());
            let shown = shown_category == InventoryCategory::Commodities
                && base.selected_row.get() != -1
                && !temporary
                && !self.is_scanner()
                && !base.is_jettison_dialog_shown();
            trade_route_button.set_shown(shown);
            trade_route_text.set_shown(shown);
        }
    }
    fn mount_item(&self, item: &Rc<EquipmentItem>, unmount: bool) {
        type Inventory = NeuroNetInventoryBase;
        let base = self.neuro_net_inventory_base();
        let dealer = base.dealer();
        let category = self.get_category(Some(item));
        if category != InventoryCategory::Weapons && category != InventoryCategory::Equipment {
            let through_server =
                dealer.is_some_and(|dealer| dealer.mode.get() == DealerKind::Equipment);
            let set_equipped = |item: &Rc<EquipmentItem>, equipped: bool| {
                if through_server {
                    Player::request_modify_item(
                        item.id.get(),
                        &item.get_hardpoint(),
                        item.count.get(),
                        item.get_status(),
                        equipped,
                    );
                } else {
                    item.equipped.set(equipped);
                }
            };
            if !unmount && let Some(archetype) = Archetype::get_equipment(item.get_archetype_id()) {
                let class = archetype.get_class_type();
                for other in &current(&base.items.equipment.equip) {
                    if Rc::ptr_eq(other, item) {
                        continue;
                    }
                    if Archetype::get_equipment(other.get_archetype_id())
                        .is_none_or(|other_archetype| other_archetype.get_class_type() != class)
                    {
                        continue;
                    }
                    set_equipped(other, false);
                }
            }
            set_equipped(item, !unmount);
            return;
        }

        base.item_id_to_choose.set(item.id.get());
        if unmount {
            let volume = if item.get_archetype_id() != ArchetypeId::none() {
                Inventory::get_archetype_volume(item.get_archetype_id())
            } else {
                0.0
            };
            let item_count = item.count.get().max(1);
            let mut capacity = 0.0;
            let mut used = 0.0;
            base.items.get_cargo(&mut capacity, &mut used);
            let needed_space = FloatConversion::float_to_int(item_count as f32 * volume);
            if needed_space > 0 && needed_space > FloatConversion::float_to_int(capacity - used) {
                Messaging::say(Inventory::voice_line(Some("insufficient_cargo_space")));
                return;
            }
            InterfaceSound::play_or_restart(InterfaceSoundId::EquipDetach);
            if category == InventoryCategory::Weapons {
                WeaponGroups::instance().remove_weapon(Some(&item.get_hardpoint().value));
            }
            item.make_internal();
            item.equipped.set(false);
        } else {
            let Some(hardpoint) = base
                .items
                .required_ship_view()
                .find_free_hardpoint(Some(item), false)
            else {
                Messaging::say(Inventory::voice_line(Some("no_place_to_mount")));
                return;
            };
            item.set_hardpoint(&CacheString::from(hardpoint.as_str()));
            item.equipped.set(true);
            Messaging::say(Inventory::voice_line(Some("mounted")));
            base.items.play_sound(item.get_archetype_id());
            if Inventory::fires_without_ammo(item.get_archetype_id()) {
                WeaponGroups::instance().add_weapon(0, &hardpoint);
            }
        }

        base.items.show(Some(item));
        if let Some(dealer) = &dealer {
            if dealer.mode.get() != DealerKind::Equipment {
                base.items.update_view();
            } else {
                Inventory::send_equipment(&base.items.equipment);
            }
        } else if unmount && base.is_dealer.get() {
            if own_dealer(self).mode.get() == DealerKind::Ships {
                base.items.update_view();
            }
        } else {
            Inventory::send_equipment(&base.items.equipment);
        }
    }
    fn is_class_mounted(&self, archetype_id: ArchetypeId) -> bool {
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return false;
        };

        let class = archetype.get_class_type();
        current(&self.neuro_net_inventory_base().items.equipment.equip)
            .iter()
            .any(|item| {
                Archetype::get_equipment(item.get_archetype_id())
                    .is_some_and(|other| other.get_class_type() == class)
                    && item.is_equipped()
            })
    }
}

window_cast!(NeuroNetInventory: NeuroNetInventoryBase, NeuroNetDealer, crate::screens::NeuroNetScanner);

const TAB_CATEGORIES: [(i32, InventoryCategory); 5] = [
    (
        NeuroNetInventoryBase::CARGO_BAY_TAB,
        InventoryCategory::Internal,
    ),
    (
        NeuroNetInventoryBase::WEAPONS_TAB,
        InventoryCategory::Weapons,
    ),
    (
        NeuroNetInventoryBase::EQUIPMENT_TAB,
        InventoryCategory::Equipment,
    ),
    (
        NeuroNetInventoryBase::COMMODITY_TAB,
        InventoryCategory::Commodities,
    ),
    (NeuroNetInventoryBase::AMMO_TAB, InventoryCategory::Ammo),
];

pub(crate) fn compare_floats(left: f32, right: f32) -> Ordering {
    left.partial_cmp(&right).unwrap_or(Ordering::Equal)
}

pub(crate) fn tab_category(
    base: &NeuroNetInventoryBase,
    control: Option<&Rc<dyn WindowControl>>,
) -> Option<InventoryCategory> {
    TAB_CATEGORIES
        .into_iter()
        .find(|(tab, _)| same_object(control, element(&base.tabs, *tab).as_ref()))
        .map(|(_, category)| category)
}

fn own_dealer<This: NeuroNetInventory + ?Sized>(this: &This) -> Rc<NeuroNetDealer> {
    NeuroNetDealer::cast_window(&this.window3_d_rc()).expect("Specified cast is not valid.")
}

fn stocked_count(stock: Option<&Rc<LocationMarketGood>>, count: i32) -> i32 {
    match stock {
        Some(stock) if stock.count.get() > 0 => stock.count.get().min(count),
        _ => 0,
    }
}

pub fn neuro_net_inventory_delete<This: NeuroNetInventory + ?Sized>(this: &This) {
    let base = this.neuro_net_inventory_base();
    if let Some(dealer) = base.dealer() {
        let dealer: Rc<dyn Window3D> = dealer;
        WindowManager::set_parent(Some(&dealer), None);
        WindowManager::destroy(Some(&dealer));
        *base.dealer.borrow_mut() = None;
        NavBar::restore_entries();
    }
    NeuroNet::set_window_position(UserCommand::Inventory, Vector::new(0.0, 0.076, -1.288));
    base.opening_equipment.delete();
    base.items.delete();
    window_control_delete(this);
}

pub fn neuro_net_inventory_create_controls<This: NeuroNetInventory + ?Sized>(this: &This) {
    let base = this.neuro_net_inventory_base();
    let dealer = base.dealer();
    let mut show_tabs = true;
    let mut commodity_tab = true;
    let mut origin = Vector::new(0.0, 0.0, 0.0);
    let mut tab_origin = Vector::new(0.0, 0.0, 0.0);
    let mut standalone = false;
    let mut price_offset = 0.025;
    if let Some(dealer) = &dealer {
        this.set_model(
            "Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp".to_string(),
            None,
        );
        base.base.size.set(WindowSize::new_x_y_z(0.66, 0.397, 0.0));
        base.base
            .mouse_area_offset
            .set(Vector::new(0.64, -0.398, 0.0));
        if dealer.mode.get() == DealerKind::Commodities {
            show_tabs = false;
            commodity_tab = false;
            price_offset = 0.0;
        } else if dealer.mode.get() == DealerKind::Equipment {
            commodity_tab = false;
        }
    } else if !base.is_dealer.get() {
        this.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        *base.close_button.borrow_mut() = Some(this.create_button_control(
            Some("Inventory_Close"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.401, 0.237, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        ));
        size_to_model(this);
        origin = Vector::new(-0.43, 0.258, 0.0);
        tab_origin = Vector::new(-0.43, 0.244, 0.0);
        standalone = true;
    }
    if Player::ship_archetype() == ArchetypeId::none() && dealer.is_none() {
        show_tabs = false;
        commodity_tab = false;
    }
    if standalone {
        this.create_text(
            Some("PlayerTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.42, 0.261, 0.0),
                hardpoint: None,
                width: 0.839,
                height: 0.03,
                ids: NeuroNetInventoryBase::IDS_INVENTORY_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
    } else {
        this.create_text(
            Some("PlayerTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: origin + Vector::new(0.219, -0.039, 0.0),
                hardpoint: None,
                width: 0.394,
                height: 0.03,
                ids: NeuroNetInventoryBase::IDS_INVENTORY_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
    }
    this.create_text(
        Some("PlayerCash"),
        TextSpec {
            font: Some("SubHeader"),
            position: origin + Vector::new(0.219, -0.072, 0.0),
            hardpoint: None,
            width: 0.394,
            height: 0.03,
            ids: StringId::None,
            justification: TextAlignment::Center,
            tool_tip: StringId::None,
        },
        false,
    );
    for row_index in 0..NeuroNetInventoryBase::ROWS_PER_PAGE {
        let row = row_index + 1;
        let row_offset = row_index as f32 * -0.068;
        let name = format!("ItemButton{row}");
        this.create_button(
            Some(&name),
            WireButtonSpec {
                sound: Some("ui_item_select"),
                position: origin + Vector::new(0.067, row_offset - 0.131, 0.0),
                size: Vector::new(0.035, 0.0335, 0.0),
                white: false,
                tool_tip: StringId::None,
                command: UserCommand::None,
                sides: None,
            },
        );
        let name = format!("ItemView0{row}");
        this.create_button(
            Some(&name),
            WireButtonSpec {
                sound: Some("ui_item_select"),
                position: origin + Vector::new(0.248, row_offset - 0.131, 0.0),
                size: Vector::new(0.138, 0.034, 0.0),
                white: false,
                tool_tip: StringId::None,
                command: UserCommand::None,
                sides: None,
            },
        );
        let name = format!("ItemMesh{row}");
        this.create_static(
            Some(&name),
            StaticSpec {
                model: Some("equipment\\models\\weapons\\li_rad_launcher.cmp"),
                position: origin + Vector::new(0.067, row_offset - 0.131, 0.0),
                hardpoint: None,
                size: Vector::new(0.036, 0.041, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: true,
                force_radius: 0x50,
            },
        );
        let name = format!("ItemName0{row}");
        this.create_text(
            Some(&name),
            TextSpec {
                font: Some("ItemName"),
                position: origin + Vector::new(0.256, row_offset - 0.118, 0.0),
                hardpoint: None,
                width: 0.27,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let name = format!("ItemQuantity0{row}");
        this.create_text(
            Some(&name),
            TextSpec {
                font: Some("ItemName"),
                position: origin + Vector::new(0.171, row_offset - 0.148, 0.0),
                hardpoint: None,
                width: 0.1,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: NeuroNetInventoryBase::IDS_QUANTITY_TIP,
            },
            false,
        );
        let name = format!("EquipToggle{row}");
        this.create_toggle_button(
            Some(&name),
            ButtonSpec {
                model: Some("Interface\\neuronet\\inventory\\unmount.3db"),
                toggled_model: Some("Interface\\neuronet\\inventory\\mount.3db"),
                sound: None,
                event_name: None,
                offset: origin + Vector::new(0.047, row_offset - 0.11, 0.001),
                hardpoint: None,
                size: Vector::new(0.012, 0.012, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_UNMOUNTED_TIP,
                toggled_tool_tip: NeuroNetInventoryBase::IDS_MOUNTED_TIP,
            },
        );
        let name = format!("ItemDamage{row}");
        this.create_cargobar(
            Some(&name),
            CargoBarSpec {
                model: "",
                offset: origin + Vector::new(0.067, row_offset - 0.158, 0.001),
                hardpoint_name: None,
                mouse_size: Vector::new(0.03, 0.003, 0.0),
                label_ids: NeuroNetRepair::IDS_HEALTH_TIP,
                color: InterfaceColors::green(),
            },
        );
        let name = format!("ItemPrice0{row}");
        this.create_text(
            Some(&name),
            TextSpec {
                font: Some("ItemName"),
                position: origin + Vector::new(price_offset + 0.293, row_offset - 0.152, 0.0),
                hardpoint: None,
                width: 0.12,
                height: 0.04,
                ids: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
                justification: TextAlignment::Far,
                tool_tip: NeuroNetInventoryBase::IDS_UNIT_SELL_PRICE,
            },
            false,
        );
        if dealer
            .as_ref()
            .is_some_and(|dealer| dealer.mode.get() == DealerKind::Commodities)
        {
            let name = format!("ItemGoodDeal0{row}");
            this.create_static(
                Some(&name),
                StaticSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\INV_green_square.3db"),
                    position: origin + Vector::new(0.365, row_offset - 0.148, 0.001),
                    hardpoint: None,
                    size: Vector::new(0.012, 0.012, 0.0),
                    z_enable: false,
                    z_clear: false,
                    no_mesh_render: false,
                    no_wire_render: true,
                    no_coloring: false,
                    render_to_window: false,
                    force_radius: 0,
                },
            );
        }
        let name = format!("CargoMissionText{row}");
        let mission_text = this.create_text(
            Some(&name),
            TextSpec {
                font: Some("ItemName"),
                position: origin + Vector::new(0.183, row_offset - 0.131, 0.0),
                hardpoint: None,
                width: 0.17,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Far,
                tool_tip: StringId::None,
            },
            true,
        );
        base.row_mission_texts.borrow_mut()[row_index as usize] = Some(mission_text);
    }
    if standalone {
        this.create_rich_text(
            Some("InfoCard_Info"),
            0.36,
            0.31,
            Vector::new(0.027, 0.151, 0.0),
            true,
        );
    }
    this.create_scroll(
        Some("Inventory_Scroll"),
        origin + Vector::new(0.3989, -0.099, 0.0),
        0.019,
        0.335,
        ScrollRange {
            first: 0,
            last: NeuroNetInventoryBase::ROWS_PER_PAGE,
            page: NeuroNetInventoryBase::ROWS_PER_PAGE,
        },
        false,
    );
    if show_tabs {
        this.create_button_control(
            Some("Filter_Weapons"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\weaponsicon.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: tab_origin + Vector::new(0.226, -0.463, 0.0),
                hardpoint: None,
                size: Vector::new(0.017, 0.017, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_WEAPONS_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        this.create_button_control(
            Some("Filter_Ammo"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\ammo.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: tab_origin + Vector::new(0.26, -0.463, 0.0),
                hardpoint: None,
                size: Vector::new(0.017, 0.017, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_AMMUNITION_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        this.create_button_control(
            Some("Filter_Equipment"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\equipmenticon.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: tab_origin + Vector::new(0.294, -0.463, 0.0),
                hardpoint: None,
                size: Vector::new(0.017, 0.017, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_EXTERNAL_EQUIPMENT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        this.create_button_control(
            Some("Filter_CargoBay"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\cargobay.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: tab_origin + Vector::new(0.33, -0.463, 0.0),
                hardpoint: None,
                size: Vector::new(0.017, 0.017, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_INTERNAL_EQUIPMENT_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
    }
    if commodity_tab {
        this.create_button_control(
            Some("Filter_Commodity"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\commodities.3db"),
                toggled_model: None,
                sound: Some("ui_filter_select"),
                event_name: None,
                offset: tab_origin + Vector::new(0.364, -0.463, 0.0),
                hardpoint: None,
                size: Vector::new(0.017, 0.017, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: NeuroNetInventoryBase::IDS_COMMODITIES_TIP,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
    }
    if standalone {
        *base.trade_route_button.borrow_mut() = Some(this.create_button(
            Some("TradeRouteButton"),
            WireButtonSpec {
                sound: Some("ui_item_select"),
                position: origin + Vector::new(0.641, -0.455, 0.0),
                size: Vector::new(0.146, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetInventoryBase::IDS_TRADE_ROUTES_TIP,
                command: UserCommand::None,
                sides: None,
            },
        ));
        *base.trade_route_text.borrow_mut() = Some(this.create_text(
            Some("TradeRouteText"),
            TextSpec {
                font: Some("ButtonText"),
                position: origin + Vector::new(0.54, -0.433, 0.0),
                hardpoint: None,
                width: 0.201,
                height: 0.06,
                ids: NeuroNetInventoryBase::IDS_TRADE_ROUTES,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        ));
    }
    if Player::ship_archetype() != ArchetypeId::none() {
        let bar_position = tab_origin + Vector::new(0.0984, -0.453, 0.0);
        let full_cargo_bar = this.create_static(
            Some("Full_Cargobar"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\cargofull.3db"),
                position: bar_position,
                hardpoint: None,
                size: Vector::new(0.06, 0.014, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        full_cargo_bar
            .base
            .tool_tip
            .set(NeuroNetInventoryBase::IDS_CARGO_SPACE);
        *base.full_cargo_bar.borrow_mut() = Some(full_cargo_bar);
        let empty_cargo_bar = this.create_static(
            Some("Empty_Cargobar"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\cargoempty.3db"),
                position: bar_position,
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
        empty_cargo_bar.hide();
        *base.empty_cargo_bar.borrow_mut() = Some(empty_cargo_bar);
        let selected_cargo_bar = this.create_static(
            Some("SelectedCargobar"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\cargoselected.3db"),
                position: bar_position,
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
        selected_cargo_bar.hide();
        *base.selected_cargo_bar.borrow_mut() = Some(selected_cargo_bar);
        *base.cargo_label.borrow_mut() = Some(this.create_text(
            Some("CargoLabel"),
            TextSpec {
                font: Some("Normal"),
                position: tab_origin + Vector::new(0.166, -0.489, 0.0),
                hardpoint: None,
                width: 0.26,
                height: 0.06,
                ids: NeuroNetInventoryBase::IDS_CARGO_SPACE,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        ));
    }
    this.create_ship_view(
        Some("ShipView_Control"),
        ShipViewSpec {
            rotation_speed: Vector::new(0.0, 0.0, 0.0),
            offset: origin + Vector::new(0.25, -0.245, 0.0),
            ypr: Vector::new(0.0, 0.0, 0.0),
            view_size: Vector::new(0.13, -0.147, 0.0),
            hardpoint: None,
            rectangle_color: InterfaceColors::light_blue_alpha(),
            wire_color: Rgba::new_u8_u8_u8_u8(0xFF, 0xFF, 0xFF, 0xFF),
        },
    )
    .hide();
    if Player::ship_archetype() != ArchetypeId::none() {
        if standalone {
            *base.infocard_title.borrow_mut() = Some(this.create_text(
                Some("Infocard_Title"),
                TextSpec {
                    font: Some("SubHeader"),
                    position: Vector::new(0.027, 0.202, 0.0),
                    hardpoint: None,
                    width: 0.364,
                    height: 0.016,
                    ids: NeuroNetInventoryBase::IDS_SHIP_INFOCARD,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                true,
            ));
        } else if dealer
            .as_ref()
            .is_some_and(|dealer| dealer.mode.get() != DealerKind::Commodities)
        {
            this.create_button_control(
                Some("ShipView_Info"),
                ButtonSpec {
                    model: Some("Interface\\NeuroNet\\Inventory\\question.3db"),
                    toggled_model: None,
                    sound: Some("ui_open_infocard"),
                    event_name: None,
                    offset: Vector::new(0.478, -0.424, 0.388),
                    hardpoint: None,
                    size: Vector::new(0.012, 0.012, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: NeuroNetInventoryBase::IDS_SHIP_INFOCARD_TIP,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            );
        }
    }
    if LocationController::instance().current_base.get() != BaseId::none() {
        return;
    }
    this.create_button_control(
        Some("JettisonButton"),
        ButtonSpec {
            model: Some("Interface\\NeuroNet\\Inventory\\INV_dump.3db"),
            toggled_model: None,
            sound: Some("ui_item_select"),
            event_name: None,
            offset: origin + Vector::new(0.42, -0.076, 0.0),
            hardpoint: None,
            size: Vector::new(0.014, 0.014, 0.0),
            no_mesh_render: false,
            no_color_change: false,
            tool_tip: NeuroNetInventoryBase::IDS_JETTISON_TIP,
            toggled_tool_tip: StringId::None,
        },
        UserCommand::None,
    );
    let mut dialog: Vec<Rc<dyn WindowControl>> = Vec::new();
    dialog.push(this.create_text(
        Some("Inv_Jettison_Title"),
        TextSpec {
            font: Some("SubHeader"),
            position: origin + Vector::new(0.62, -0.121, 0.0),
            hardpoint: None,
            width: 0.26,
            height: 0.016,
            ids: NeuroNetInventoryBase::IDS_JETTISON_QUESTION,
            justification: TextAlignment::Center,
            tool_tip: StringId::None,
        },
        false,
    ));
    let slider = this.create_scroll(
        Some("JettisonQuantitySlider"),
        origin + Vector::new(0.494, -0.182, 0.0),
        0.253,
        0.019,
        ScrollRange {
            first: 0,
            last: NeuroNetInventoryBase::ROWS_PER_PAGE,
            page: 1,
        },
        true,
    );
    dialog.push(slider.clone());
    slider.ui_scroll_base().discrete.set(true);
    slider.ui_scroll_base().page.set(1.0);
    dialog.push(this.create_text(
        Some("JettisonQuantityText"),
        TextSpec {
            font: Some("Normal"),
            position: origin + Vector::new(0.706, -0.258, 0.0),
            hardpoint: None,
            width: 0.384,
            height: 0.06,
            ids: NeuroNetInventoryBase::IDS_QUANTITY_LABEL,
            justification: TextAlignment::Near,
            tool_tip: StringId::None,
        },
        false,
    ));
    let jettison_edit = this.create_edit(
        Some("JettisonQuantityEdit"),
        TextSpec {
            font: Some("Normal"),
            position: origin + Vector::new(0.864, -0.258, 0.0),
            hardpoint: None,
            width: 0.384,
            height: 0.06,
            ids: StringId::None,
            justification: TextAlignment::Near,
            tool_tip: StringId::None,
        },
    );
    dialog.push(jettison_edit.clone());
    jettison_edit.start_editing(8);
    jettison_edit.set_digits_only();
    dialog.push(this.create_button(
        Some("JettisonCancelButton"),
        WireButtonSpec {
            sound: Some("ui_item_select"),
            position: origin + Vector::new(0.621, -0.319, 0.0),
            size: Vector::new(0.104, 0.026, 0.0),
            white: false,
            tool_tip: NeuroNetInventoryBase::IDS_CANCEL_JETTISON_TIP,
            command: UserCommand::None,
            sides: None,
        },
    ));
    dialog.push(this.create_text(
        Some("JettisonCancelText"),
        TextSpec {
            font: Some("ButtonText"),
            position: origin + Vector::new(0.52, -0.297, 0.0),
            hardpoint: None,
            width: 0.201,
            height: 0.06,
            ids: ResourceStrings::IDS_CANCEL,
            justification: TextAlignment::Center,
            tool_tip: StringId::None,
        },
        true,
    ));
    dialog.push(this.create_button(
        Some("JettisonAcceptButton"),
        WireButtonSpec {
            sound: Some("ui_item_select"),
            position: origin + Vector::new(0.621, -0.391, 0.0),
            size: Vector::new(0.104, 0.026, 0.0),
            white: false,
            tool_tip: NeuroNetInventoryBase::IDS_ACCEPT_JETTISON_TIP,
            command: UserCommand::None,
            sides: None,
        },
    ));
    dialog.push(this.create_text(
        Some("JettisonAcceptText"),
        TextSpec {
            font: Some("ButtonText"),
            position: origin + Vector::new(0.52, -0.369, 0.0),
            hardpoint: None,
            width: 0.201,
            height: 0.06,
            ids: NeuroNetInventoryBase::IDS_JETTISON,
            justification: TextAlignment::Center,
            tool_tip: StringId::None,
        },
        true,
    ));
    *base.jettison_dialog.borrow_mut() = Some(dialog);
    base.jettison_count.set(1);
    base.jettison_maximum.set(100);
    this.show_jettison_dialog(false);
}

pub fn neuro_net_inventory_is_scanner<This: NeuroNetInventory + ?Sized>(_this: &This) -> bool {
    false
}

pub fn neuro_net_inventory_draw<This: NeuroNetInventory + ?Sized>(this: &This) {
    let base = this.neuro_net_inventory_base();
    if !ClientConfig::is_option_on(ConfigOption::Hud) || base.refresh_pending.get() {
        return;
    }

    let page_row_of = |row: i32| {
        let page_row = (row as u32).wrapping_sub(base.first_shown_row.get()) as i32;
        if row >= 0 && (0..NeuroNetInventoryBase::ROWS_PER_PAGE).contains(&page_row) {
            page_row
        } else {
            -1
        }
    };
    let is_row_control = |control: Option<&Rc<dyn WindowControl>>, row: i32| {
        same_object(control, element(&base.row_buttons, row).as_ref())
            || same_object(control, element(&base.row_views, row).as_ref())
            || same_object(control, element(&base.row_damage, row).as_ref())
            || same_object(control, element(&base.row_mount_toggles, row).as_ref())
            || same_object(control, element(&base.row_meshes, row).as_ref())
    };
    let hovered_page_row = page_row_of(base.hover_row.get());
    let chosen_page_row = page_row_of(base.selected_row.get());
    for window in this.window3_d_base().children() {
        window.window3_d_base().z_order.set(0);
        if hovered_page_row >= 0 && is_row_control(window.as_control().as_ref(), hovered_page_row) {
            window.window3_d_base().z_order.set(1);
        }
        if chosen_page_row >= 0 && is_row_control(window.as_control().as_ref(), chosen_page_row) {
            window.window3_d_base().z_order.set(2);
        }
    }
    for controls in [&base.row_buttons, &base.row_views] {
        let wires: Vec<Option<Rc<dyn WireStaticControl>>> = current(controls)
            .iter()
            .map(|control| {
                control.as_ref().map(|control| {
                    cast_window_to::<WireButtonControlBase>(control) as Rc<dyn WireStaticControl>
                })
            })
            .collect();
        WireControls::share_sides(&wires, NeuroNetInventoryBase::ROWS_PER_PAGE);
    }
    window_control_draw(this);

    let bars = (
        current(&base.empty_cargo_bar),
        current(&base.full_cargo_bar),
        current(&base.selected_cargo_bar),
    );
    let (Some(empty_cargo_bar), Some(full_cargo_bar), Some(selected_cargo_bar)) = bars else {
        return;
    };

    let mut freed_volume = 0;
    if base.pending_volume.get() == 0
        && let Some(dealer) = base.dealer()
        && dealer.base.chosen_archetype_id.get() != ArchetypeId::none()
        && let Some(archetype) = Archetype::get_equipment(dealer.base.chosen_archetype_id.get())
    {
        let volume = FloatConversion::float_to_int(
            dealer.quantity.get() as f32 * archetype.archetype_equipment_base().volume.get(),
        );
        let shown_category = base.shown_category.get();
        let on_hardpoints = shown_category == InventoryCategory::Weapons
            || shown_category == InventoryCategory::Equipment;
        if base.selected_row.get() != -1 {
            base.pending_volume.set(volume);
            if on_hardpoints {
                let item = this.get_selected_item();
                if base.is_dealer.get() || item.is_some_and(|item| item.is_equipped()) {
                    base.pending_volume.set(0);
                }
            }
        } else {
            base.pending_volume.set(0);
            if base.free_hardpoint.borrow().value.is_empty() {
                freed_volume = volume;
            }
            if on_hardpoints {
                freed_volume = 0;
            }
        }
    }

    let pending_volume = base.pending_volume.get();
    let mut capacity = 0.0;
    let mut used = 0.0;
    base.items.get_cargo(&mut capacity, &mut used);
    let mut free_share = 0.0;
    let mut pending_volume_share = 0.0;
    let mut freed_volume_share = 0.0;
    if capacity > 0.0 {
        let scale = 1.0 / capacity;
        free_share = (capacity - used) * scale;
        pending_volume_share = pending_volume as f32 * scale;
        freed_volume_share = freed_volume as f32 * scale;
    }

    let mut bar = full_cargo_bar;
    let size = bar.window_control_base().size.get();
    let width = size.x + size.x;
    let mut free_edge = size.x - width * free_share;
    if pending_volume > 0 || freed_volume > 0 {
        let end;
        if pending_volume > 0 {
            if pending_volume_share < 0.025 {
                pending_volume_share = 0.025;
            }
            end = free_edge - width * pending_volume_share;
        } else {
            end = free_edge;
            free_edge += width * freed_volume_share;
        }
        dim_box(control_world(&*bar), end, -size.x, size.y, 0.001);
        RenderHost::pipeline().borrow_mut().states().z_write_enable = false;
        bar = selected_cargo_bar;
        draw_model_instance(&*bar);
    }

    dim_box(control_world(&*bar), free_edge, -size.x, size.y, 0.001);
    draw_model_instance(&*empty_cargo_bar);
}

pub fn neuro_net_inventory_handle_message<This: NeuroNetInventory + ?Sized>(
    this: &This,
    message: ControlNotification,
    sender: Option<&Rc<dyn WindowControl>>,
    value: i32,
) -> bool {
    type Inventory = NeuroNetInventoryBase;
    let base = this.neuro_net_inventory_base();
    match message {
        ControlNotification::HandlesToolTip => {
            let request_tip = |text: &str, id: StringId, position: Vector, offset: WindowSize| {
                let tip = ToolTipInfo::new();
                tip.text.copy_from_text(Some(text));
                tip.id.set(id.0 as i32);
                tip.text_id.set(id);
                tip.position.set(position);
                tip.offset.set(offset.into());
                tip.has_position.set(true);
                ToolTip::request_tip(&tip);
                tip.dispose();
            };
            if let Some(cargo_bar) = current(&base.full_cargo_bar)
                && same_object(sender, Some(&cargo_bar))
            {
                let mut capacity = 0.0;
                let mut used = 0.0;
                base.items.get_cargo(&mut capacity, &mut used);
                let format = ResourceStrings::load(Inventory::IDS_CARGO_SPACE_FORMAT, 255);
                *base.cargo_tool_tip_format.borrow_mut() = format.clone();
                let free = FloatConversion::float_to_int(capacity - used);
                let text = ResourceFormat::format_wide(
                    &format,
                    &[free.into(), FloatConversion::float_to_int(capacity).into()],
                );
                base.set_scratch_text(text.clone());
                let bar_base = cargo_bar.window_control_base();
                let position = bar_base
                    .object
                    .instance()
                    .map_or(Transform::identity(), |instance| instance.transform())
                    .translation;
                request_tip(
                    &text,
                    Inventory::IDS_CARGO_SPACE,
                    position,
                    bar_base.size.get(),
                );
                return true;
            }
            for row_index in 0..Inventory::ROWS_PER_PAGE {
                let Some(button) = element(&base.row_buttons, row_index) else {
                    continue;
                };
                if !same_object(sender, Some(&button)) {
                    continue;
                }
                let button_tip = button.window_control_base().tool_tip.get();
                let Some(mount_toggle) = element(&base.row_mount_toggles, row_index) else {
                    return false;
                };
                if !mount_toggle.window3_d_base().visible.get() || button_tip == StringId::None {
                    return false;
                }

                let mount_state = if mount_toggle.state.get() {
                    Inventory::IDS_MOUNTED
                } else {
                    Inventory::IDS_IN_CARGO
                };
                let mut tool_tip_text = ResourceStrings::load(button_tip, NeuroNet::BUFFER_SIZE);
                tool_tip_text.push_str(&ResourceStrings::load(mount_state, NeuroNet::BUFFER_SIZE));
                let center = cast_window_to::<WireButtonControlBase>(&button)
                    .wire_static_control_base()
                    .center
                    .get();
                request_tip(
                    &tool_tip_text,
                    StringId::None,
                    center.translation,
                    button.window_control_base().size.get(),
                );
                return true;
            }
            return false;
        }

        ControlNotification::MouseLeave | ControlNotification::MouseEnter => {
            for row_index in 0..Inventory::ROWS_PER_PAGE {
                let button = element(&base.row_buttons, row_index);
                let view = element(&base.row_views, row_index);
                if same_object(sender, button.as_ref())
                    || same_object(sender, view.as_ref())
                    || same_object(sender, element(&base.row_deals, row_index).as_ref())
                    || same_object(sender, element(&base.row_damage, row_index).as_ref())
                    || same_object(sender, element(&base.row_mount_toggles, row_index).as_ref())
                {
                    let row = base.first_shown_row.get().wrapping_add(row_index as u32) as i32;
                    if message == ControlNotification::MouseEnter {
                        base.hover_row.set(row);
                    } else if base.hover_row.get() == row {
                        base.hover_row.set(-1);
                    }
                    if !same_object(sender, button.as_ref()) {
                        Required::require(button.as_ref()).handle_message(message, None, 0);
                    }
                    if !same_object(sender, view.as_ref()) {
                        Required::require(view.as_ref()).handle_message(message, None, 0);
                    }
                    break;
                }
            }
        }

        ControlNotification::ScrollChanged => {
            if same_object(sender, current(&base.scroll_bar).as_ref()) {
                base.first_shown_row.set(value as u32);
            } else if same_object(
                sender,
                base.dialog_control(Inventory::JETTISON_SLIDER_SLOT)
                    .as_ref(),
            ) {
                base.jettison_count.set(value.max(0));
                base.set_scratch_text(base.jettison_count.get().to_string());
                this.jettison_dialog()[Inventory::JETTISON_QUANTITY_EDIT_SLOT as usize]
                    .replace_text(Some(&current(&base.scratch_text)));
            }
        }

        ControlNotification::StaticClicked | ControlNotification::Clicked => {
            if same_object(sender, current(&base.close_button).as_ref()) {
                NeuroNet::close_window();
                return true;
            }
            if same_object(sender, current(&base.trade_route_button).as_ref()) {
                if base.shown_category.get() == InventoryCategory::Commodities
                    && base.selected_row.get() != -1
                    && let Some(item) = this.get_selected_item()
                {
                    let archetype_id = item.get_archetype_id();
                    NeuroNet::close_window();
                    let setup: Rc<dyn IWindowSetup> = CommoditySetup::new(archetype_id);
                    WindowManager::create_window(
                        Some("NN_CommodityByBase".to_string()),
                        Some("NN_CommodityByBase".to_string()),
                        None,
                        Some(&setup),
                    );
                }
                return true;
            }
            if same_object(
                sender,
                base.dialog_control(Inventory::JETTISON_CANCEL_BUTTON_SLOT)
                    .as_ref(),
            ) {
                this.show_jettison_dialog(false);
                return true;
            }
            if same_object(
                sender,
                base.dialog_control(Inventory::JETTISON_ACCEPT_BUTTON_SLOT)
                    .as_ref(),
            ) {
                this.show_jettison_dialog(false);
                Inventory::jettison_chosen(&this.neuro_net_inventory_rc());
                return true;
            }

            for row_index in 0..Inventory::ROWS_PER_PAGE {
                if same_object(sender, element(&base.row_buttons, row_index).as_ref())
                    || same_object(sender, element(&base.row_views, row_index).as_ref())
                    || same_object(sender, element(&base.row_deals, row_index).as_ref())
                {
                    this.select_row(row_index);
                    base.show_ship.set(false);
                    if let Some(dealer) = base.dealer() {
                        dealer.deselect();
                    }
                    break;
                }
                if let Some(mount_toggle) = element(&base.row_mount_toggles, row_index)
                    && same_object(sender, Some(&mount_toggle))
                {
                    this.select_row(row_index);
                    let state = mount_toggle.state.get();
                    if let Some(item) = this.get_selected_item() {
                        this.mount_item(&item, state);
                    }
                    break;
                }
            }
            if let Some(category) = tab_category(base, sender) {
                this.select_category(category, true);
            } else if same_object(sender, current(&base.jettison_button).as_ref()) {
                this.jettison();
            } else if same_object(sender, current(&base.items.information_button).as_ref()) {
                this.select_row(-1);
                base.show_ship.set(true);
            }
        }
        _ => {}
    }

    this.follow_dealer_ship();
    false
}

pub fn neuro_net_inventory_on_edit_changed<This: NeuroNetInventory + ?Sized>(
    this: &This,
    text: Option<&str>,
) {
    let base = this.neuro_net_inventory_base();
    let slider =
        this.jettison_dialog()[NeuroNetInventoryBase::JETTISON_SLIDER_SLOT as usize].clone();
    if let Some(text) = text {
        let mut typed_count = 0;
        NeuroNetInventoryBase::scan_integer(text, &mut typed_count);
        if typed_count >= 1 && typed_count <= base.jettison_maximum.get() {
            base.jettison_count.set(typed_count);
        } else if typed_count < 1 {
            base.jettison_count.set(1);
        } else {
            base.jettison_count.set(base.jettison_maximum.get());
        }
        let count_text = base.jettison_count.get().to_string();
        base.set_scratch_text(count_text.clone());
        if !eq_ignore_case(text, &count_text) {
            this.jettison_dialog()[NeuroNetInventoryBase::JETTISON_QUANTITY_EDIT_SLOT as usize]
                .replace_text(Some(&count_text));
        }
        slider.set_scroll_position(base.jettison_count.get());
    } else {
        slider.set_scroll_position(1);
    }
    this.follow_dealer_ship();
}

pub fn neuro_net_inventory_handle_command<This: NeuroNetInventory + ?Sized>(
    this: &This,
    command: WindowCommand,
    sender: Option<&Rc<dyn WindowControl>>,
    value: i32,
) -> bool {
    let base = this.neuro_net_inventory_base();
    if command == WindowCommand::Hide {
        this.close();
        return true;
    }
    if command == WindowCommand::Show {
        window_control_handle_command(this, command, sender, value);
        if let Some(dealer) = base.dealer() {
            dealer.show();
        }
        this.update();
        if let Some(dealer) = base.dealer() {
            dealer.update();
            if dealer.mode.get() == DealerKind::Ships {
                dealer.reset_trade_in();
                this.update();
                dealer.update();
            }
        }
        return true;
    }
    window_control_handle_command(this, command, sender, value)
}

pub fn neuro_net_inventory_update<This: NeuroNetInventory + ?Sized>(this: &This) {
    let base = this.neuro_net_inventory_base();
    window3_d_update(this);
    if base.refresh_pending.get() {
        this.find_controls();
        NeuroNetMainButton::required().destroy_background();
    }
    this.fill_list(&base.items.equipment, true);
    if Player::ship_archetype() == ArchetypeId::none()
        && let Some(scroll_bar) = current(&base.scroll_bar)
    {
        scroll_bar.set_scroll_range(0, 0);
    }
    if base.jettison_timer.get() > 0.0 {
        base.jettison_timer
            .set(base.jettison_timer.get() - FrameTiming::get_delta() as f32);
        if base.jettison_timer.get() < 0.0 {
            base.jettison_timer.set(0.0);
        }
    }
}

pub fn neuro_net_inventory_setup<This: NeuroNetInventory + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    _setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let window = this.window3_d_rc();
    WindowManager::set_parent(Some(&window), parent.cloned());
    WindowManager::open(Some(&window));
    let base = this.window3_d_base();
    base.is_closed.set(false);
    base.active.set(false);
    base.visible.set(false);
    this.neuro_net_inventory_base().refresh_pending.set(true);
    true
}

pub fn neuro_net_inventory_move_to<This: NeuroNetInventory + ?Sized>(
    this: &This,
    position: Vector,
) {
    window_control_move_to(this, position);
    if let Some(dealer) = this.neuro_net_inventory_base().dealer() {
        dealer.move_to(position);
    }
}

impl LinkTree<dyn Window3D> for NeuroNetInventoryBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetInventoryBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        neuro_net_inventory_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        neuro_net_inventory_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        neuro_net_inventory_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        neuro_net_inventory_update(self)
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
        neuro_net_inventory_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        neuro_net_inventory_draw(self)
    }
}

impl WindowControl for NeuroNetInventoryBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn on_edit_changed(&self, text: Option<&str>) {
        neuro_net_inventory_on_edit_changed(self, text)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        neuro_net_inventory_handle_message(self, message, sender, value)
    }
}

impl NeuroNetInventory for NeuroNetInventoryBase {
    fn neuro_net_inventory_base(&self) -> &NeuroNetInventoryBase {
        self
    }
    fn neuro_net_inventory_rc(&self) -> Rc<dyn NeuroNetInventory> {
        self.rc()
    }
}

impl IDataViewOwner for NeuroNetInventoryBase {}

pub struct NeuroNetInventoryInformationPanes {
    pub this: Weak<Self>,
    pub facts: Rc<dyn RichTextWindow>,
    pub statistic_names: Rc<dyn RichTextWindow>,
    pub statistic_values: Rc<dyn RichTextWindow>,
}

impl NeuroNetInventoryInformationPanes {
    pub fn new(
        facts: &Rc<dyn RichTextWindow>,
        statistic_names: &Rc<dyn RichTextWindow>,
        statistic_values: &Rc<dyn RichTextWindow>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            facts: facts.clone(),
            statistic_names: statistic_names.clone(),
            statistic_values: statistic_values.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn facts(&self) -> Rc<dyn RichTextWindow> {
        self.facts.clone()
    }
    pub fn statistic_names(&self) -> Rc<dyn RichTextWindow> {
        self.statistic_names.clone()
    }
    pub fn statistic_values(&self) -> Rc<dyn RichTextWindow> {
        self.statistic_values.clone()
    }
    fn set_shown(&self, shown: bool) {
        self.facts.set_shown(shown);
        self.statistic_names.set_shown(shown);
        self.statistic_values.set_shown(shown);
    }
}

#[derive(Default)]
pub struct NeuroNetInventoryPricedItem {
    pub this: Weak<Self>,
    pub id: Cell<u16>,
    pub price: Cell<f32>,
}

impl NeuroNetInventoryPricedItem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            price: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
