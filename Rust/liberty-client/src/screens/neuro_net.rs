use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::common::Font;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::Rgba;
use crate::common::utf16_length;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::ClientSimple;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::Standing;
use crate::interface::ButtonIcons;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireControls;
use crate::interface::WireStaticControl;
use crate::screens::InfocardMap;
use crate::screens::KnowledgeMap;
use crate::screens::Messaging;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetMainButton;
use crate::screens::NeuroNetMissionMessage;
use crate::screens::NeuroNetStoryStar;
use crate::screens::NeuroNetTrade;
use crate::screens::Player;
use crate::screens::ReputationLevel;
use crate::screens::Rollover;
use crate::screens::ToolTipInfo;
use crate::screens::WatchedObject;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseData;
use liberty_game::common::CollisionGroupType;
use liberty_game::common::FormattedText;
use liberty_game::common::JustifyNode;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectResult;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::Reputation;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextStyle;
use liberty_platform::FloatConversion;
use liberty_platform::WindowMessage;
use liberty_platform::to_upper_ordinal;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

thread_local! {
    static NEURO_NET_CLICK_SOUND: Cell<u32> = Cell::new(Default::default());
    static NEURO_NET_CLICK_SOUND_INITIALIZED: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_WATCHED_OBJECTS: RefCell<Vec<Rc<WatchedObject>>> = RefCell::new(Default::default());
    static NEURO_NET_INTERFACE_MOVING: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_KEEP_STORY_OBJECTIVES: Cell<bool> = Cell::new(Default::default());
    static NEURO_NET_BUFFER_CHARACTERS: RefCell<Vec<u16>> = RefCell::new(vec![0; NeuroNet::BUFFER_SIZE as usize]);
    static NEURO_NET_TEXT_CHARACTERS: RefCell<Vec<u16>> = RefCell::new(vec![0; NeuroNet::BUFFER_SIZE as usize]);
}

pub(crate) fn append_style(list: &Rc<dyn RenderDisplayList>, style: TextStyle) {
    let node: Rc<dyn RdlNode> = StyleNode::new_new_style_id(style);
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

pub(crate) fn styled_list(style: TextStyle) -> Rc<dyn RenderDisplayList> {
    let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
    append_style(&list, style);
    list
}

pub(crate) fn read_rich_text(list: &Rc<dyn RenderDisplayList>, text: &str) {
    RichText::read(text, utf16_length(text), list, false);
}

pub(crate) fn write_neuro_net_text(text: &str) {
    NeuroNet::with_text_characters(|characters| {
        NeuroNet::write(
            &mut characters.borrow_mut(),
            0,
            NeuroNet::BUFFER_SIZE,
            Some(text),
        )
    });
}

pub(crate) fn formatted_text_list(text: &Rc<FormattedText>) -> Rc<dyn RenderDisplayList> {
    let mut formatted = String::new();
    text.format(&mut formatted, NeuroNet::BUFFER_SIZE);
    write_neuro_net_text(&formatted);
    let list = styled_list(TextStyle::Text);
    read_rich_text(&list, &NeuroNet::text());
    list
}

pub(crate) fn share_button_sides(buttons: &[Rc<dyn WireButtonControl>]) {
    let buttons: Vec<Option<Rc<dyn WireStaticControl>>> = buttons
        .iter()
        .map(|button| Some(button.clone() as Rc<dyn WireStaticControl>))
        .collect();
    WireControls::share_sides(&buttons, buttons.len() as i32);
}

pub(crate) fn current<T: Clone>(cell: &RefCell<T>) -> T {
    cell.borrow().clone()
}

pub(crate) fn element<T: Clone>(cell: &RefCell<Vec<T>>, index: i32) -> T {
    cell.borrow()[index as usize].clone()
}

pub(crate) fn same_object<A: ?Sized, B: ?Sized>(a: Option<&Rc<A>>, b: Option<&Rc<B>>) -> bool {
    match (a, b) {
        (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
        (None, None) => true,
        _ => false,
    }
}

pub(crate) fn size_to_model<This: WindowControl + ?Sized>(this: &This) {
    let base = this.window_control_base();
    let mut size = base.size.get();
    size.set(&base.object);
    base.size.set(size);
}

pub(crate) fn to_upper_invariant(text: &str) -> String {
    text.chars().map(to_upper_ordinal).collect()
}

pub(crate) fn as_window<T: WindowCast + ?Sized>(control: &Rc<dyn WindowControl>) -> Option<Rc<T>> {
    T::cast_window(&control.window3_d_rc())
}

pub(crate) fn cast_window_to<T: WindowCast + ?Sized>(control: &Rc<dyn WindowControl>) -> Rc<T> {
    as_window(control).expect("Specified cast is not valid.")
}

pub(crate) fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

pub(crate) fn show_node<T: RichTextWindow + ?Sized>(window: &Rc<T>, node: Rc<dyn RdlNode>) {
    window.append_node(&node);
}

pub(crate) fn reference_node(list: &Rc<dyn RenderDisplayList>) -> Rc<dyn RdlNode> {
    RdlReferenceNode::new(list.clone())
}

pub(crate) fn style_node(style: TextStyle) -> Rc<dyn RdlNode> {
    StyleNode::new_new_style_id(style)
}

pub(crate) fn justify_node(justify: TextJustify) -> Rc<dyn RdlNode> {
    JustifyNode::new(justify)
}

pub(crate) fn text_node(text: &str) -> Rc<dyn RdlNode> {
    TextNode::new_new_text_length(text, -1)
}

pub(crate) fn create_window<T: WindowCast + ?Sized>(
    name: &str,
    r#type: &str,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> Option<Rc<T>> {
    WindowManager::create_window(
        Some(name.to_string()),
        Some(r#type.to_string()),
        parent,
        setup,
    )
    .map(|window| T::cast_window(&window).expect("Specified cast is not valid."))
}

pub(crate) fn find_window<T: WindowCast + ?Sized>(name: &str) -> Option<Rc<T>> {
    WindowManager::find(Some(name))
        .map(|window| T::cast_window(&window).expect("Specified cast is not valid."))
}

pub(crate) fn find_window_by_type<T: WindowCast + ?Sized>(r#type: &str) -> Option<Rc<T>> {
    WindowManager::find_by_type(Some(r#type))
        .map(|window| T::cast_window(&window).expect("Specified cast is not valid."))
}

pub struct NeuroNet;

impl NeuroNet {
    pub fn click_sound() -> u32 {
        NEURO_NET_CLICK_SOUND.with(Cell::get)
    }
    pub fn set_click_sound(value: u32) {
        NEURO_NET_CLICK_SOUND.with(|cell| cell.set(value));
    }
    pub fn click_sound_initialized() -> bool {
        NEURO_NET_CLICK_SOUND_INITIALIZED.with(Cell::get)
    }
    pub fn set_click_sound_initialized(value: bool) {
        NEURO_NET_CLICK_SOUND_INITIALIZED.with(|cell| cell.set(value));
    }
    pub fn with_watched_objects<R>(f: impl FnOnce(&RefCell<Vec<Rc<WatchedObject>>>) -> R) -> R {
        NEURO_NET_WATCHED_OBJECTS.with(f)
    }
    pub fn interface_moving() -> bool {
        NEURO_NET_INTERFACE_MOVING.with(Cell::get)
    }
    pub fn set_interface_moving(value: bool) {
        NEURO_NET_INTERFACE_MOVING.with(|cell| cell.set(value));
    }
    pub fn keep_story_objectives() -> bool {
        NEURO_NET_KEEP_STORY_OBJECTIVES.with(Cell::get)
    }
    pub fn set_keep_story_objectives(value: bool) {
        NEURO_NET_KEEP_STORY_OBJECTIVES.with(|cell| cell.set(value));
    }
    pub const BUFFER_SIZE: i32 = 4096;
    pub fn with_buffer_characters<R>(f: impl FnOnce(&RefCell<Vec<u16>>) -> R) -> R {
        NEURO_NET_BUFFER_CHARACTERS.with(f)
    }
    pub fn with_text_characters<R>(f: impl FnOnce(&RefCell<Vec<u16>>) -> R) -> R {
        NEURO_NET_TEXT_CHARACTERS.with(f)
    }
    pub const UNFRIENDLY_REPUTATION: f32 = -0.2;
    pub const LIKED_REPUTATION: f32 = 0.2;
    pub const IDS_CLICK_TIP: StringId = StringId(1118);
    pub const IDS_CLICK_TIP_CITYSCAPE: StringId = StringId(928);
    pub const TOP_LAYER: u32 = 7;
    pub const ORDER_BACKGROUND: u32 = 99;
    pub const ORDER_CONTROLS: u32 = 100;
    pub const ORDER_HOVER: u32 = 101;
    pub const ORDER_SELECTED: u32 = 102;
    pub const ORDER_TEXT: u32 = 103;
    pub fn destroy() {
        if let Some(button) = NeuroNetMainButton::opened() {
            button.on_close();
            button.delete();
        }
        if let Some(trade) = NeuroNetTrade::with_open_window(current) {
            trade.close_trade();
        }
        KnowledgeMap::destroy();
        InfocardMap::destroy();
        NeuroNetArrivalText::close_window();
        NeuroNetStoryStar::clear_objectives();
        NeuroNetMissionMessage::close_window();
    }
    pub fn is_unavailable() -> bool {
        if WindowManager::neuro_net_dialog_open()
            || !Mouse::is_enabled()
            || FrameTiming::is_suspended()
            || LocationController::instance().changing_location.get()
        {
            return true;
        }
        if Player::is_docked() {
            return false;
        }
        Space::get_player().is_none()
    }
    pub fn is_window_open() -> bool {
        NeuroNetMainButton::opened().is_some_and(|button| button.is_window_open())
    }
    pub fn close_window() {
        if let Some(button) = NeuroNetMainButton::opened() {
            button.close_window();
        }
    }
    pub fn set_window_position(id: UserCommand, position: Vector) {
        if let Some(button) = NeuroNetMainButton::opened() {
            button.set_window_position(id, position);
        }
    }
    pub fn get_button(id: UserCommand) -> Option<Rc<dyn Window3D>> {
        NeuroNetMainButton::opened()?.get_button(id)
    }
    pub fn on_click(message: WindowMessage) {
        if !Mouse::is_enabled() || WindowManager::neuro_net_dialog_open() {
            return;
        }
        if !Player::is_docked() {
            Hud::window_message(message);
            return;
        }
        let Some(button) = NeuroNetMainButton::opened() else {
            return;
        };
        if NavBar::is_vendor_open() || button.is_window_open() {
            return;
        }
        if !Self::click_sound_initialized() {
            Self::set_click_sound(NicknameId::create(Some("click_on_characters_and_buttons")));
            Self::set_click_sound_initialized(true);
        }
        let tip = ToolTipInfo::new();
        tip.text_id.set(if Self::in_cityscape() {
            Self::IDS_CLICK_TIP_CITYSCAPE
        } else {
            Self::IDS_CLICK_TIP
        });
        tip.id.set(tip.text_id.get().0 as i32);
        Rollover::show_tip(&tip, 8.0);
        Messaging::say(Self::click_sound());
        tip.dispose();
    }
    pub fn flush_controls() {
        WireControls::flush();
        WireControls::begin();
        ButtonIcons::flush();
        ButtonIcons::load();
        Font::flush();
    }
    pub fn get_gauge_color(share: f32) -> Rgba {
        if share < 0.25 {
            return InterfaceColors::light_blue_alpha();
        }
        if share < 0.5 {
            return Rgba::new_u8_u8_u8_u8(0xFF, 0x80, 0x40, 0xFF);
        }
        if share.partial_cmp(&0.75).is_none_or(Ordering::is_le) {
            return Rgba::new_u8_u8_u8_u8(0xFF, 0x40, 0x40, 0xFF);
        }
        let phase = WindowManager::get_blink_time();
        let level = if WindowManager::blink() {
            1.0 - phase
        } else {
            phase
        };
        let mut color = Rgba::new();
        color.a = 0xFF;
        color.r = FloatConversion::float_to_int(255.0 * level) as u8;
        color.g = FloatConversion::float_to_int(color.r as f32 * level) as u8;
        color.b = color.g;
        color
    }
    pub fn get_standing(
        player: Option<&Rc<dyn ClientGameObject>>,
        object: Option<&Rc<dyn ClientGameObject>>,
    ) -> Standing {
        if let (Some(player), Some(object)) = (player, object) {
            let mut attitude = 0.0;
            if object.get_attitude_towards(
                &mut attitude,
                Some(&(player.clone() as Rc<dyn ReadOnlySpaceObject>)),
            ) == ObjectResult::Ok
            {
                if attitude <= Reputation::HOSTILE_REPUTATION {
                    return Standing::Hostile;
                }
                if attitude >= Reputation::FRIENDLY_REPUTATION {
                    return Standing::Friendly;
                }
            }
        }
        Standing::Neutral
    }
    pub fn create(create_buttons: bool) {
        if NeuroNetMainButton::opened().is_some() {
            return;
        }
        Self::set_keep_story_objectives(false);
        KnowledgeMap::create();
        InfocardMap::create();
        if create_buttons {
            create_window::<NeuroNetMainButton>("NN_MainButton", "NN_MainButton", None, None);
        }
        Messaging::initialize();
    }
    pub fn get_object_color(
        player: Option<&Rc<dyn ClientGameObject>>,
        object: Option<&Rc<dyn ClientGameObject>>,
    ) -> Rgba {
        let (Some(object), Some(player)) = (object, player) else {
            return InterfaceColors::white();
        };
        if let Some(found) = ObjectDatabase::find_object_kind(
            Some(&(object.clone() as Rc<dyn ReadOnlySpaceObject>)),
            ObjectKind::Ship,
        ) {
            let ship = found.require_client::<ClientShip>();
            if ship.trade_requested.get() {
                return InterfaceColors::purple();
            }
            if found.is_player() {
                let group = ship.common_ship().player_group_id.get();
                if group != 0
                    && let Some(player_ship) = Space::get_player()
                    && player_ship
                        .require_client::<ClientShip>()
                        .common_ship()
                        .player_group_id
                        .get()
                        == group
                {
                    return InterfaceColors::pink();
                }
            }
        }
        let mut attitude = 0.0;
        if object.get_attitude_towards(
            &mut attitude,
            Some(&(player.clone() as Rc<dyn ReadOnlySpaceObject>)),
        ) != ObjectResult::Ok
        {
            return InterfaceColors::white();
        }
        Self::get_reputation_color(attitude)
    }
    pub fn get_reputation_color(reputation: f32) -> Rgba {
        if reputation <= Reputation::HOSTILE_REPUTATION {
            return InterfaceColors::red();
        }
        if reputation >= Reputation::FRIENDLY_REPUTATION {
            return InterfaceColors::green();
        }
        InterfaceColors::white()
    }
    pub fn get_reputation_level(reputation: f32) -> ReputationLevel {
        if reputation <= Reputation::HOSTILE_REPUTATION {
            return ReputationLevel::Hostile;
        }
        if reputation <= Self::UNFRIENDLY_REPUTATION {
            return ReputationLevel::Unfriendly;
        }
        if reputation >= Reputation::FRIENDLY_REPUTATION {
            return ReputationLevel::Ally;
        }
        if reputation > Self::LIKED_REPUTATION {
            return ReputationLevel::Friendly;
        }
        ReputationLevel::Neutral
    }
    pub fn get_part_name(r#type: CollisionGroupType) -> StringId {
        match r#type {
            CollisionGroupType::None | CollisionGroupType::Component => StringId(0x708),
            CollisionGroupType::Fin => StringId(0x709),
            CollisionGroupType::TopFin => StringId(0x70A),
            CollisionGroupType::PortFin => StringId(0x70B),
            CollisionGroupType::StarboardFin => StringId(0x70C),
            CollisionGroupType::PortWing => StringId(0x70D),
            CollisionGroupType::StarboardWing => StringId(0x70E),
            CollisionGroupType::MiddleWing => StringId(0x70F),
            CollisionGroupType::Engine => StringId(0x710),
            CollisionGroupType::PortEngine => StringId(0x711),
            CollisionGroupType::MiddleEngine => StringId(0x712),
            CollisionGroupType::StarboardEngine => StringId(0x713),
            CollisionGroupType::TopEngine => StringId(0x714),
            CollisionGroupType::BottomEngine => StringId(0x715),
            CollisionGroupType::Spoiler => StringId(0x716),
            CollisionGroupType::Tail => StringId(0x717),
            CollisionGroupType::PortSidePanel => StringId(0x718),
            CollisionGroupType::StarboardSidePanel => StringId(0x719),
            CollisionGroupType::PortArm => StringId(0x71A),
            CollisionGroupType::StarboardArm => StringId(0x71B),
        }
    }
    pub fn watch(object: Option<&Rc<dyn ClientSimple>>) {
        let key = WatchedObject::new(object);
        let missing = !Self::with_watched_objects(|watched| {
            watched.borrow().iter().any(|watched| watched.equal(&key))
        });
        key.delete();
        if missing {
            let watched = WatchedObject::new(object);
            Self::with_watched_objects(|list| list.borrow_mut().push(watched));
        }
    }
    pub fn unwatch(object: Option<&Rc<dyn ClientSimple>>) {
        let key = WatchedObject::new(object);
        let index = Self::with_watched_objects(|watched| {
            watched
                .borrow()
                .iter()
                .position(|watched| watched.equal(&key))
        });
        key.delete();
        if let Some(index) = index {
            let watched = Self::with_watched_objects(|list| list.borrow_mut().remove(index));
            watched.delete();
        }
    }
    pub fn buffer() -> Option<String> {
        Some(Self::with_buffer_characters(|buffer| {
            Self::read(&buffer.borrow(), 0)
        }))
    }
    pub fn text() -> String {
        Self::with_text_characters(|buffer| Self::read(&buffer.borrow(), 0))
    }
    pub fn read(buffer: &[u16], offset: i32) -> String {
        let text = &buffer[offset as usize..];
        let end = text
            .iter()
            .position(|&character| character == 0)
            .unwrap_or(text.len());
        String::from_utf16_lossy(&text[..end])
    }
    pub fn write(buffer: &mut [u16], offset: i32, capacity: i32, text: Option<&str>) {
        let offset = offset as usize;
        let mut length = 0;
        for character in text
            .unwrap_or_default()
            .encode_utf16()
            .take((capacity - 1).max(0) as usize)
        {
            buffer[offset + length] = character;
            length += 1;
        }
        buffer[offset + length] = 0;
    }
    pub fn in_cityscape() -> bool {
        let controller = LocationController::instance();
        let room = controller.get_current_room();
        let base = controller.get_current_base_data();
        match (room, base) {
            (Some(room), Some(base)) => {
                room.room.get() == BaseData::make_location_id(base.get_base_id(), Some("Cityscape"))
            }
            _ => false,
        }
    }
}
