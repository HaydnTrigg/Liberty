use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::Font;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::FrameTiming;
use crate::common::IFont;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use crate::common::WString;
use crate::common::utf16_length;
use crate::common::utf16_prefix;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ContactEntry;
use crate::flight::ContactFilter;
use crate::flight::ContactKind;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::HudObjectInfo;
use crate::flight::HudObjectText;
use crate::flight::HudReceiver;
use crate::flight::HudTarget;
use crate::flight::HudWaypoint;
use crate::flight::IHudItem;
use crate::flight::LargeObjects;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::ObjectTextLines;
use crate::flight::Space;
use crate::flight::Standing;
use crate::flight::TargetWindowMode;
use crate::flight::is_sender;
use crate::flight::same_client_object;
use crate::interface::ButtonControl;
use crate::interface::ButtonIcon;
use crate::interface::ButtonIcons;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::ModelCache;
use crate::interface::MouseRay;
use crate::interface::ScrollRange;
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
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_update_disabled;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::ResourceFormat;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::GameMode;
use liberty_game::common::GeometrySphere;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_CONTACT_LIST_OBJECTIVES_CHANGED: Cell<bool> = Cell::new(Default::default());

    static HUD_CONTACT_LIST_LAST_FIRST_ROW: Cell<i32> = const { Cell::new(-1) };
}

pub struct HudContactList {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub icons: RefCell<Vec<Option<Rc<ButtonIcon>>>>,
    pub chat_icon: RefCell<Option<Rc<ButtonIcon>>>,
    pub icon_buttons: RefCell<Vec<Rc<dyn ButtonControl>>>,
    pub range_texts: RefCell<Vec<Rc<dyn TextControl>>>,
    pub name_texts: RefCell<Vec<Rc<dyn TextControl>>>,
    pub scroll: OnceCell<Rc<dyn UIScroll>>,
    pub entries: RefCell<Vec<Rc<ContactEntry>>>,
    pub first_row: Cell<i32>,
    pub seconds_since_refresh: Cell<f32>,
    pub important_button: OnceCell<Rc<dyn ButtonControl>>,
    pub ships_button: OnceCell<Rc<dyn ButtonControl>>,
    pub solar_button: OnceCell<Rc<dyn ButtonControl>>,
    pub loot_button: OnceCell<Rc<dyn ButtonControl>>,
    pub all_button: OnceCell<Rc<dyn ButtonControl>>,
    pub filter: Cell<ContactFilter>,
    pub rebuild_pending: Cell<bool>,
    pub scanner: RefCell<Option<Rc<ScannerEquip>>>,
    pub shown_target_mode: Cell<TargetWindowMode>,
    pub formation_title: OnceCell<Rc<dyn TextControl>>,
    pub small_font: RefCell<Option<Rc<dyn IFont>>>,
    pub player_name_font: RefCell<Option<Rc<dyn IFont>>>,
    pub object_name_blocks: RefCell<Vec<Option<Rc<TextBlock>>>>,
    pub seconds_since_name_refresh: Cell<f32>,
    pub item_state: Rc<HudItemState>,
}

impl HudContactList {
    pub fn objectives_changed() -> bool {
        HUD_CONTACT_LIST_OBJECTIVES_CHANGED.with(Cell::get)
    }
    pub fn set_objectives_changed(value: bool) {
        HUD_CONTACT_LIST_OBJECTIVES_CHANGED.with(|cell| cell.set(value));
    }
    pub const DEFAULT_SCANNER_RANGE: f32 = 2500.0;
    pub const IDS_FORMATION: StringId = StringId(1549);
    pub const IDS_IMPORTANT: StringId = StringId(1571);
    pub const IDS_SHIPS: StringId = StringId(1276);
    pub const IDS_SOLARS: StringId = StringId(1277);
    pub const IDS_LOOT: StringId = StringId(1312);
    pub const IDS_ALL: StringId = StringId(1572);
    pub const IDS_FAR: StringId = StringId(974);
    pub const IDS_PLAYER_WAYPOINT: StringId = StringId(1092);
    pub const IDS_MISSION_WAYPOINT: StringId = StringId(1091);
    pub const CONTACT_KIND_COUNT: i32 = 16;
    pub const NEAR_RANGE: f32 = 14000.0;
    pub const NEAR_RANGE_SQUARED: f32 = 196000000.0;
    pub const REFRESH_INTERVAL: f32 = 3.0;
    pub const NAME_REFRESH_INTERVAL: f32 = 30.0;
    pub const ROW_COUNT: i32 = 8;
    pub const ROW_HEIGHT: f32 = 0.018;
    pub const NAME_SIZE: f32 = 0.16;
    pub const NAME_WIDTH: f32 = 125.0;
    pub const CHAT_MODEL: &str = "interface\\HUD\\HUD_chat.3db";
    pub const CONTACT_MODELS: [&str; Self::CONTACT_KIND_COUNT as usize] = [
        "interface\\HUD\\HUD_contactship.3db",
        "interface\\HUD\\HUD_contactplanet.3db",
        "interface\\HUD\\HUD_contactstation.3db",
        "interface\\HUD\\HUD_contactwaypoint.3db",
        "interface\\HUD\\HUD_contactwaypoint.3db",
        "interface\\HUD\\HUD_contactbattleship.3db",
        "interface\\HUD\\HUD_contactjumpgate.3db",
        "interface\\HUD\\HUD_contacttradelane.3db",
        "interface\\HUD\\HUD_contactfrieghter.3db",
        "interface\\HUD\\HUD_contacttransport.3db",
        "interface\\HUD\\HUD_contactnomad.3db",
        "interface\\HUD\\HUD_contactloot.3db",
        "interface\\HUD\\HUD_contactweaponplat.3db",
        "interface\\HUD\\HUD_contactlootabledepot.3db",
        "interface\\HUD\\HUD_contactotherplayers.3db",
        "interface\\HUD\\HUD_contactgroup.3db",
    ];
    pub const CONTACT_TOOL_TIPS: [StringId; Self::CONTACT_KIND_COUNT as usize] = [
        StringId(1098),
        StringId(1099),
        StringId(1100),
        StringId(1101),
        StringId(1102),
        StringId(1134),
        StringId(1135),
        StringId(1274),
        StringId(1282),
        StringId(1283),
        StringId(1284),
        Self::IDS_LOOT,
        StringId(1388),
        StringId(1389),
        StringId(1550),
        StringId(1551),
    ];
    pub fn last_first_row() -> i32 {
        HUD_CONTACT_LIST_LAST_FIRST_ROW.with(Cell::get)
    }
    pub fn set_last_first_row(value: i32) {
        HUD_CONTACT_LIST_LAST_FIRST_ROW.with(|cell| cell.set(value));
    }
    fn add_entry(&self, kind: ContactKind, object: &Rc<dyn SpaceObject>) {
        self.entries.borrow_mut().push(ContactEntry::new(
            kind,
            Some(object),
            0.0,
            ObjectId::none(),
            0,
        ));
    }
    fn is_row(&self, row: i32, sender: Option<&Rc<dyn WindowControl>>) -> bool {
        let row = row as usize;
        is_sender(sender, &self.icon_buttons.borrow()[row])
            || is_sender(sender, &self.range_texts.borrow()[row])
            || is_sender(sender, &self.name_texts.borrow()[row])
    }
    fn filter_buttons(&self) -> [(&Rc<dyn ButtonControl>, ContactFilter); 5] {
        [
            (
                self.important_button.get().unwrap(),
                ContactFilter::Important,
            ),
            (self.ships_button.get().unwrap(), ContactFilter::Ships),
            (self.solar_button.get().unwrap(), ContactFilter::Solars),
            (self.all_button.get().unwrap(), ContactFilter::All),
            (self.loot_button.get().unwrap(), ContactFilter::Loot),
        ]
    }
    fn scan(player: &Rc<dyn ClientGameObject>) -> Option<Rc<ScannerEquip>> {
        let ship = player
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");
        let scanner = ship
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner);
        scanner.map(|scanner| {
            scanner
                .downcast::<ScannerEquip>()
                .expect("Specified cast is not valid.")
        })
    }
    pub fn new() -> Rc<Self> {
        let list = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            icons: RefCell::new(vec![None; Self::CONTACT_KIND_COUNT as usize]),
            chat_icon: RefCell::new(None),
            icon_buttons: RefCell::new(Vec::new()),
            range_texts: RefCell::new(Vec::new()),
            name_texts: RefCell::new(Vec::new()),
            scroll: OnceCell::new(),
            entries: RefCell::new(Vec::new()),
            first_row: Cell::new(0),
            seconds_since_refresh: Cell::new(0.0),
            important_button: OnceCell::new(),
            ships_button: OnceCell::new(),
            solar_button: OnceCell::new(),
            loot_button: OnceCell::new(),
            all_button: OnceCell::new(),
            filter: Cell::new(ContactFilter::default()),
            rebuild_pending: Cell::new(false),
            scanner: RefCell::new(None),
            shown_target_mode: Cell::new(TargetWindowMode::default()),
            formation_title: OnceCell::new(),
            small_font: RefCell::new(None),
            player_name_font: RefCell::new(None),
            object_name_blocks: RefCell::new(vec![None; Self::ROW_COUNT as usize]),
            seconds_since_name_refresh: Cell::new(0.0),
            item_state: HudItemState::new(),
        });
        list.setup(None, None);
        list.base.base.set_name(Some("HUD_ContactList".to_string()));
        *list.base.base.r#type.borrow_mut() = Some("HUD_ContactList".to_string());
        list.first_row.set(0);
        list.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
        list.filter.set(ContactFilter::Important);
        list.rebuild_pending.set(false);
        list.shown_target_mode.set(TargetWindowMode::None);
        *list.scanner.borrow_mut() = Space::get_player().and_then(|player| Self::scan(&player));
        *list.small_font.borrow_mut() = Font::find_font(Some("HudSmall"));
        *list.player_name_font.borrow_mut() = Font::find_font(Some("PlayerName"));
        list.seconds_since_name_refresh.set(0.0);
        Self::set_objectives_changed(false);
        list
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn show_waypoint(index: i32) {
        if let Some(waypoint) = Player::get_waypoint(index) {
            if waypoint.object_id.get() != ObjectId::none() {
                Hud::target_object(waypoint.object_id.get(), SubObjectIds::NONE);
                return;
            }
            HudWaypoint::required().set_waypoint(
                waypoint.position.get(),
                true,
                index,
                waypoint.number.get(),
            );
        }
    }
    pub fn show_objective(index: i32) {
        if index < Player::get_objective_count() {
            let objective = Player::require_objective(index);
            if let Some(object) = objective.get_object() {
                Hud::target_object(object.get_id(), SubObjectIds::NONE);
                return;
            }
            let mut position = Vector::default();
            let mut system = SystemId::none();
            if objective.get_location(&mut position, &mut system) {
                HudWaypoint::required().set_waypoint(position, false, index, index);
            }
        }
    }
    pub fn is_waypoint_or_objective(id: ObjectId) -> bool {
        if let Some(waypoint) = Player::get_waypoint(0)
            && waypoint.system_id.get() == Player::system()
        {
            if HudWaypoint::required().is_at(waypoint.position.get()) {
                return true;
            }
            if waypoint.object_id.get() != ObjectId::none() && waypoint.object_id.get() == id {
                return true;
            }
        }
        if Player::get_objective_count() > 0 {
            let objective = Player::require_objective(0);
            let mut position = Vector::default();
            let mut system = SystemId::none();
            if objective.get_location(&mut position, &mut system)
                && HudWaypoint::required().is_at(position)
            {
                return true;
            }
            if objective
                .get_object()
                .is_some_and(|object| object.get_id() == id)
            {
                return true;
            }
        }
        false
    }
    pub fn is_nomad(object: Option<&Rc<dyn SimpleObject>>) -> bool {
        EquippedObjectBase::cast_game_object(object.map(|object| object.game_object_rc()).as_ref())
            .is_some_and(|object| {
                object.game_object_base().archetype.borrow().is_some()
                    && object
                        .equipped_archetype()
                        .archetype_equipped_object_base()
                        .nomad
                        .get()
            })
    }
    pub fn append_resource(name: &mut String, string_id: StringId) {
        name.push_str(&ResourceStrings::load(string_id, 128));
    }
    pub fn append_faction(name: &mut String, short_name: StringId) -> bool {
        if !HudObjectText::is_shown_faction(short_name) {
            return false;
        }
        Self::append_resource(name, short_name);
        if name == " " {
            name.clear();
            return false;
        }
        true
    }
    pub fn faction_short_name(vibe: i32) -> StringId {
        let mut affiliation = ReputationGroupId::default();
        if !ReputationVibe::get_affiliation(vibe, &mut affiliation, false) {
            return StringId::None;
        }
        Reputation::get_short_name(affiliation)
    }
    pub fn set_name(block: &Rc<TextBlock>, name: &mut String) {
        block.set_size(Self::NAME_SIZE, -1.0);
        let font = block
            .font
            .borrow()
            .clone()
            .expect("A required object is missing.");
        let mut size = font.get_size(Some(name), -1);
        let limit = DisplayManager::layout_width() as f32 / 800.0 * Self::NAME_WIDTH;
        while size.width as f32 > limit {
            let length = utf16_length(name) as i32 - 1;
            if length <= 0 {
                break;
            }
            *name = utf16_prefix(name, length as usize);
            size = font.get_size(Some(name), length);
        }
        block.set_text(Some(name));
    }
    pub fn get_entry(&self, index: i32) -> Option<Rc<ContactEntry>> {
        self.entries.borrow().get(index as usize).cloned()
    }
    pub fn choose_entry(&self, index: i32) {
        let count = self.entries.borrow().len() as i32;
        if count <= 0 || index >= count {
            return;
        }
        let Some(chosen) = self.get_entry(index) else {
            return;
        };
        if chosen.kind == ContactKind::Waypoint {
            Self::show_waypoint(chosen.waypoint_or_objective_index);
        } else if chosen.kind == ContactKind::Objective {
            Self::show_objective(chosen.waypoint_or_objective_index);
        } else {
            if Space::get_player().is_some_and(|player| chosen.object_id.get() == player.get_id()) {
                return;
            }
            Hud::target_object(chosen.object_id.get(), SubObjectIds::NONE);
        }
    }
    pub fn add_ship(&self, simple: &Rc<dyn SimpleObject>, object: Option<&Rc<dyn SpaceObject>>) {
        let r#type = simple.simple_object_base().r#type.get();
        let Some(object) = object else {
            return;
        };
        let ship = simple
            .game_object_rc()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");
        if ship.is_player() {
            if ship.player_group_id.get() != 0
                && let Some(own) = Space::get_player()
                && own
                    .required_common_object()
                    .downcast::<Ship>()
                    .expect("Specified cast is not valid.")
                    .player_group_id
                    .get()
                    == ship.player_group_id.get()
            {
                self.add_entry(ContactKind::GroupPlayer, object);
                return;
            }
            self.add_entry(ContactKind::Player, object);
        } else if matches!(r#type, ObjectType::Freighter | ObjectType::Mining) {
            self.add_entry(ContactKind::Freighter, object);
        } else if Self::is_nomad(Some(simple)) {
            self.add_entry(ContactKind::Nomad, object);
        } else if r#type == ObjectType::Transport {
            self.add_entry(ContactKind::Transport, object);
        } else if r#type == ObjectType::Capital {
            self.add_entry(ContactKind::Battleship, object);
        } else {
            self.add_entry(ContactKind::Ship, object);
        }
    }
    pub fn add_solar(
        &self,
        object: &Rc<dyn ClientGameObject>,
        simple: &Rc<dyn SimpleObject>,
        short_scanner_range: bool,
        max_range: f32,
    ) {
        let position = ContactEntry::list_position();

        if short_scanner_range {
            let mut center = Vector::default();
            let radius = object
                .required_common_object()
                .get_physical_radius(&mut center);
            if ((center - position).magnitude() - radius).abs() > max_range {
                return;
            }
        }

        let filter = self.filter.get();
        let hostile = object.get_standing() == Standing::Hostile;
        let hostile_nearby = hostile
            && filter == ContactFilter::Important
            && (simple.get_position() - position).magnitude_squared() < Self::NEAR_RANGE_SQUARED;

        let list_solars =
            filter == ContactFilter::Solars || filter == ContactFilter::All || hostile_nearby;
        let r#type = simple.get_object_type();
        let add = |kind| self.add_entry(kind, &object.space_object_rc());
        if matches!(r#type, ObjectType::Moon | ObjectType::Planet) || r#type.is_dockable() {
            if HudObjectInfo::is_unvisited_solar(simple) {
                return;
            }
            if r#type == ObjectType::TradelaneRing {
                if (simple.get_position() - position)
                    .magnitude_squared()
                    .partial_cmp(&Self::NEAR_RANGE_SQUARED)
                    .is_none_or(Ordering::is_ge)
                {
                    return;
                }
                if list_solars {
                    add(ContactKind::TradeLane);
                }
            } else if matches!(r#type, ObjectType::Moon | ObjectType::Planet) {
                if list_solars {
                    add(ContactKind::Planet);
                }
            } else if r#type != ObjectType::Capital {
                if r#type.is_gate() {
                    if list_solars {
                        add(ContactKind::JumpGate);
                    }
                } else if list_solars {
                    add(ContactKind::Station);
                }
            }
        } else {
            if (simple.get_position() - position)
                .magnitude_squared()
                .partial_cmp(&Self::NEAR_RANGE_SQUARED)
                .is_none_or(Ordering::is_ge)
            {
                return;
            }
            if Self::is_nomad(Some(simple)) && filter != ContactFilter::Loot {
                if hostile || filter == ContactFilter::Solars || filter == ContactFilter::All {
                    add(ContactKind::Nomad);
                }
            } else if matches!(
                r#type,
                ObjectType::Satellite | ObjectType::WeaponsPlatform | ObjectType::MissionSatellite
            ) {
                if HudObjectInfo::is_unvisited_solar(simple) {
                    return;
                }
                if list_solars {
                    add(ContactKind::WeaponsPlatform);
                }
            } else if r#type == ObjectType::DestroyableDepot {
                if HudObjectInfo::is_unvisited_solar(simple) {
                    return;
                }
                if filter == ContactFilter::Loot || filter == ContactFilter::All || hostile_nearby {
                    add(ContactKind::Depot);
                }
            }
        }
    }
    pub fn build(&self) {
        if FrameTiming::is_game_suspended() {
            return;
        }
        for old in self.entries.take() {
            old.delete();
        }
        let Some(player) = Space::get_player() else {
            return;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return;
        };
        let filter = self.filter.get();
        let position = player.get_position();
        ContactEntry::set_list_position(position);
        ContactEntry::set_list_target_id(ObjectId::none());
        ContactEntry::set_list_target_found(false);

        let mut objective_id = ObjectId::none();
        if filter == ContactFilter::Important || filter == ContactFilter::All {
            if let Some(target) = ship.get_target() {
                ContactEntry::set_list_target_id(
                    target
                        .required_common_object()
                        .as_simple_object()
                        .expect("Specified cast is not valid.")
                        .get_id(),
                );
            }
            if Player::get_objective_count() > 0
                && let Some(object) =
                    Player::get_objective(0).and_then(|objective| objective.get_object())
            {
                objective_id = object.get_id();
            }
        }

        let mut range = Self::DEFAULT_SCANNER_RANGE;
        if let Some(scanner) = self.scanner.borrow().as_ref() {
            range = scanner.get_radar_range();
        }
        let mut short_scanner_range = false;
        let mut max_range = 1e30;
        if range < Self::DEFAULT_SCANNER_RANGE {
            max_range = range;
            short_scanner_range = true;
        }
        let range_squared = range * range;

        if HudTarget::required().get_mode(false) == TargetWindowMode::Formation {
            if GameMode::is_single_player() {
                let leader = ship.formation_leader.get();
                if let Some(leader) = leader
                    && let Some(leader_ship) =
                        Ship::cast_game_object_2(leader.get_common_object().as_ref())
                {
                    let leader_object = ObjectDatabase::find_object_kind(
                        Some(&leader.read_only_space_object_rc()),
                        ObjectKind::Ship,
                    );
                    self.add_ship(
                        &leader_ship.simple_object_rc(),
                        leader_object
                            .map(|object| object.space_object_rc())
                            .as_ref(),
                    );
                    let count = leader_ship.formation_followers.borrow().len();
                    for follower_index in 0..count {
                        let watcher =
                            leader_ship.formation_followers.borrow()[follower_index].clone();
                        let Some(follower) = watcher.get() else {
                            continue;
                        };
                        let Some(object) = ObjectDatabase::find_object_kind(
                            Some(&follower.read_only_space_object_rc()),
                            ObjectKind::Ship,
                        ) else {
                            continue;
                        };
                        if let Some(follower_ship) =
                            Ship::cast_game_object_2(object.common_object().as_ref())
                        {
                            self.add_ship(
                                &follower_ship.simple_object_rc(),
                                Some(&object.space_object_rc()),
                            );
                        }
                    }
                }
            } else {
                let count = Player::get_formation_count();
                if ship.formation_leader.get().is_some()
                    || (count != 0 && Player::get_formation_ship(0) == ship.get_id())
                {
                    for formation_index in 0..count {
                        let id = Player::get_formation_ship(formation_index);
                        if id == ObjectId::none() {
                            continue;
                        }
                        let Some(object) = ObjectDatabase::find_by_id(id, ObjectKind::Ship) else {
                            continue;
                        };
                        if let Some(member) =
                            Ship::cast_game_object_2(object.common_object().as_ref())
                        {
                            self.add_ship(
                                &member.simple_object_rc(),
                                Some(&object.space_object_rc()),
                            );
                        }
                    }
                }
            }
        } else {
            if filter == ContactFilter::Important
                || filter == ContactFilter::Ships
                || filter == ContactFilter::All
            {
                let mut next = ObjectDatabase::first(ObjectKind::Ship);
                while let Some(object) = next {
                    next = object.client_game_object_base().next.borrow().clone();
                    let Some(other) = Ship::cast_game_object_2(object.common_object().as_ref())
                    else {
                        continue;
                    };
                    if other.is_cloaked() || other.get_id() == objective_id {
                        continue;
                    }
                    let delta = other.get_position() - position;
                    if same_client_object(Some(&object), Some(&player))
                        || !(delta.magnitude_squared() < range_squared || other.is_player())
                    {
                        continue;
                    }
                    let hostile = object.get_standing() == Standing::Hostile;
                    if !other.is_player() {
                        let mut affiliation = ReputationGroupId::default();
                        if !ReputationVibe::get_affiliation(
                            other.get_vibe(),
                            &mut affiliation,
                            false,
                        ) || affiliation == ReputationGroupId::none()
                        {
                            continue;
                        }
                    }
                    let r#type = other.get_object_type();
                    let space_object = object.space_object_rc();
                    if other.is_player() {
                        if filter != ContactFilter::Important && filter != ContactFilter::All {
                            continue;
                        }
                        if other.player_group_id.get() != 0
                            && ship.player_group_id.get() == other.player_group_id.get()
                        {
                            self.add_entry(ContactKind::GroupPlayer, &space_object);
                        } else {
                            self.add_entry(ContactKind::Player, &space_object);
                        }
                        continue;
                    }
                    let mut kind = ContactKind::Ship;
                    if matches!(r#type, ObjectType::Freighter | ObjectType::Mining) {
                        kind = ContactKind::Freighter;
                    } else if r#type == ObjectType::Transport {
                        kind = ContactKind::Transport;
                    } else if r#type == ObjectType::Capital {
                        kind = ContactKind::Battleship;
                    } else if Self::is_nomad(Some(&other.simple_object_rc())) {
                        kind = ContactKind::Nomad;
                    }
                    if hostile || filter == ContactFilter::Ships || filter == ContactFilter::All {
                        self.add_entry(kind, &space_object);
                    }
                }
            }

            if filter == ContactFilter::Loot || filter == ContactFilter::All {
                let mut next = ObjectDatabase::first(ObjectKind::Loot);
                while let Some(object) = next {
                    next = object.client_game_object_base().next.borrow().clone();
                    if object.get_id() == objective_id {
                        continue;
                    }
                    if short_scanner_range {
                        let mut center = Vector::default();
                        let radius = object
                            .required_common_object()
                            .get_physical_radius(&mut center);
                        if ((center - position).magnitude() - radius).abs() > max_range {
                            continue;
                        }
                    } else if (object.get_position() - position).magnitude_squared()
                        > Self::NEAR_RANGE_SQUARED
                    {
                        continue;
                    }
                    self.add_entry(ContactKind::Loot, &object.space_object_rc());
                }
            }

            if filter == ContactFilter::Important
                || filter == ContactFilter::Solars
                || filter == ContactFilter::All
                || filter == ContactFilter::Loot
            {
                let is_part = |object: &Rc<dyn ClientGameObject>| {
                    Solar::cast_game_object_2(object.common_object().as_ref())
                        .is_some_and(|solar| !solar.get_parent_nickname().is_empty())
                };
                let large = LargeObjects::new();
                let mut next = large.first();
                while let Some(object) = next {
                    let equipped_object = object
                        .required_common_object()
                        .as_equipped_object()
                        .expect("Specified cast is not valid.");
                    if equipped_object
                        .equipped_object_base()
                        .cloak_percentage
                        .get()
                        .partial_cmp(&1.0)
                        .is_none_or(Ordering::is_lt)
                        && !is_part(&object)
                        && object.get_id() != objective_id
                    {
                        self.add_solar(
                            &object,
                            &equipped_object.simple_object_rc(),
                            short_scanner_range,
                            max_range,
                        );
                    }
                    next = large.next();
                }

                let spatial = ObjectDatabase::instance().require_spatial(ObjectTypeSet::solars());
                let found = SpatialPartitionQueryResult::new();
                if spatial.query(
                    GeometrySphere::new_sphere_center_sphere_radius(position, Self::NEAR_RANGE),
                    &found,
                ) > 0
                {
                    for found_index in 0..found.size() {
                        let object = found.require(found_index).require_client_game_object();
                        if ObjectDatabase::is_large(&object) || object.get_id() == objective_id {
                            continue;
                        }
                        let common = object.common_object();
                        if EquippedObjectBase::cast_game_object(common.as_ref()).is_some_and(
                            |equipped_object| {
                                equipped_object
                                    .equipped_object_base()
                                    .cloak_percentage
                                    .get()
                                    >= 1.0
                            },
                        ) {
                            continue;
                        }
                        let Some(simple) = SimpleObjectBase::cast(common.as_ref()) else {
                            continue;
                        };
                        if is_part(&object) {
                            continue;
                        }
                        self.add_solar(&object, &simple, short_scanner_range, max_range);
                    }
                }
            }

            if filter == ContactFilter::Important || filter == ContactFilter::All {
                let count = Player::waypoint_count();
                for waypoint_index in 0..count {
                    if Player::get_waypoint(waypoint_index)
                        .is_some_and(|waypoint| waypoint.system_id.get() == Player::system())
                    {
                        let entry = ContactEntry::new(
                            ContactKind::Waypoint,
                            None,
                            0.0,
                            ObjectId::none(),
                            waypoint_index,
                        );
                        self.entries.borrow_mut().push(entry);
                        break;
                    }
                }
                let mut objectives = Player::get_objective_count();
                if objectives > 1 {
                    objectives = 1;
                }
                let system = Universe::require_system(Player::system());
                for objective_index in 0..objectives {
                    let objective = Player::require_objective(objective_index);
                    let mut location = Vector::default();
                    let mut location_system = SystemId::none();
                    if objective.get_object().is_some()
                        || (objective.get_location(&mut location, &mut location_system)
                            && location_system == system.get_id())
                    {
                        let entry = ContactEntry::new(
                            ContactKind::Objective,
                            None,
                            0.0,
                            ObjectId::none(),
                            objective_index,
                        );
                        self.entries.borrow_mut().push(entry);
                    }
                }
            }
        }

        let mut watched_object_gone = false;
        for watched_object in NeuroNet::with_watched_objects(|cell| cell.borrow().clone()) {
            let Some(watched) = watched_object.get() else {
                watched_object_gone = true;
                continue;
            };
            let Some(simple) = SimpleObjectBase::cast(watched.common_object().as_ref()) else {
                continue;
            };
            if simple.get_id() == objective_id {
                continue;
            }
            let kind = self.get_kind(Some(&simple));
            if kind == ContactKind::None {
                continue;
            }
            let wanted = match filter {
                ContactFilter::Loot => kind == ContactKind::Loot,
                ContactFilter::Ships => matches!(
                    kind,
                    ContactKind::Ship
                        | ContactKind::Battleship
                        | ContactKind::Freighter
                        | ContactKind::Transport
                        | ContactKind::Nomad
                ),
                ContactFilter::Solars => {
                    matches!(
                        kind,
                        ContactKind::Planet
                            | ContactKind::Station
                            | ContactKind::JumpGate
                            | ContactKind::TradeLane
                            | ContactKind::WeaponsPlatform
                            | ContactKind::Depot
                    )
                }
                _ => true,
            };
            if !wanted {
                continue;
            }
            let object = watched.space_object_rc();
            let listed = self
                .entries
                .borrow()
                .iter()
                .find(|entry| same_client_object(entry.object.get().as_ref(), Some(&object)))
                .cloned();
            if let Some(entry) = listed {
                entry.watched.set(true);
            } else {
                let entry = ContactEntry::new(kind, Some(&object), 0.0, ObjectId::none(), 0);
                entry.watched.set(true);
                self.entries.borrow_mut().push(entry);
            }
        }
        if watched_object_gone {
            NeuroNet::unwatch(None);
        }

        let formation = HudTarget::required().get_mode(false) == TargetWindowMode::Formation;
        if !formation
            && (filter == ContactFilter::Important || filter == ContactFilter::All)
            && let Some(target) = ship.get_target()
            && !ContactEntry::list_target_found()
        {
            let simple = SimpleObjectBase::cast(target.get_common_object().as_ref());
            let kind = self.get_kind(simple.as_ref());
            if kind != ContactKind::None
                && let Some(simple) = simple
                && let Some(object) =
                    ObjectDatabase::find_kind(Some(&simple.game_object_rc()), ObjectKind::Any)
            {
                self.add_entry(kind, &object.space_object_rc());
            }
        }
        if !formation {
            self.entries.borrow_mut().sort_by(|left, right| {
                let (left, right) = (left.distance.get(), right.distance.get());
                left.partial_cmp(&right)
                    .unwrap_or_else(|| right.is_nan().cmp(&left.is_nan()))
            });
        }
    }
    pub fn set_row_icon(
        &self,
        row: i32,
        entry: &Rc<ContactEntry>,
        object: Option<&Rc<dyn ClientGameObject>>,
    ) {
        let kind = entry.kind as usize;
        let mut model = Self::CONTACT_MODELS[kind];
        let mut icon = self.icons.borrow()[kind].clone();
        if object.is_some_and(|object| HudReceiver::is_speaker(object.get_id())) {
            model = Self::CHAT_MODEL;
            icon = self.chat_icon.borrow().clone();
        }
        let button = self.icon_buttons.borrow()[row as usize].clone();
        let changed = *button.window_control_base().model_file.borrow() != model;
        if changed {
            button.set_model(model.to_string(), None);
            *button.button_control_base().icon.borrow_mut() = icon;
        }
    }
    pub fn set_row_color(&self, row: i32, color: Rgba, active: bool) {
        let icon_button = self.icon_buttons.borrow()[row as usize].clone();
        let range_text = self.range_texts.borrow()[row as usize].clone();
        let name_text = self.name_texts.borrow()[row as usize].clone();
        let mut color = color;
        if active {
            color = InterfaceColors::yellow();
        } else {
            let mut direction = Vector::default();
            MouseRay::pixel_direction(&mut direction);
            if (icon_button.hit_test(direction)
                || range_text.hit_test(direction)
                || name_text.hit_test(direction))
                && !NeuroNet::is_unavailable()
            {
                color = InterfaceColors::blink_color(color);
            }
        }
        icon_button.set_custom_color(color, true);
        range_text.set_custom_color(color, true);
        name_text.set_custom_color(color, true);
    }
    pub fn swap_blocks(&self) {
        for (block, text) in self
            .object_name_blocks
            .borrow_mut()
            .iter_mut()
            .zip(self.name_texts.borrow().iter())
        {
            if let Some(new_block) = block.take() {
                *block = Some(text.block());
                text.set_block_text_block(Some(new_block));
            }
        }
    }
    pub fn get_kind(&self, object: Option<&Rc<dyn SimpleObject>>) -> ContactKind {
        let Some(object) = object else {
            return ContactKind::None;
        };
        let r#type = object.simple_object_base().r#type.get();
        if let Some(ship) = object.game_object_rc().downcast::<Ship>() {
            if ship.player.get() {
                if ship.player_group_id.get() != 0
                    && let Some(player) = Space::get_player()
                    && player
                        .required_common_object()
                        .downcast::<Ship>()
                        .expect("Specified cast is not valid.")
                        .player_group_id
                        .get()
                        == ship.player_group_id.get()
                {
                    return ContactKind::GroupPlayer;
                }
                return ContactKind::Player;
            }
            if matches!(r#type, ObjectType::Freighter | ObjectType::Mining) {
                return ContactKind::Freighter;
            }
            if Self::is_nomad(Some(object)) {
                return ContactKind::Nomad;
            }
            if r#type == ObjectType::Transport {
                return ContactKind::Transport;
            }
            return if r#type == ObjectType::Capital {
                ContactKind::Battleship
            } else {
                ContactKind::Ship
            };
        }
        if r#type == ObjectType::TradelaneRing {
            return ContactKind::TradeLane;
        }
        if matches!(r#type, ObjectType::Moon | ObjectType::Planet) {
            return ContactKind::Planet;
        }
        if r#type.is_gate() {
            return ContactKind::JumpGate;
        }
        if r#type.is_dockable() {
            return ContactKind::Station;
        }
        if matches!(
            r#type,
            ObjectType::Satellite | ObjectType::WeaponsPlatform | ObjectType::MissionSatellite
        ) {
            return ContactKind::WeaponsPlatform;
        }
        if r#type == ObjectType::DestroyableDepot {
            return ContactKind::Depot;
        }
        if r#type == ObjectType::Loot {
            ContactKind::Loot
        } else {
            ContactKind::None
        }
    }
}

impl LinkTree<dyn Window3D> for HudContactList {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudContactList {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        for entry in self.entries.borrow().iter() {
            entry.delete();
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
        for model in Self::CONTACT_MODELS {
            ModelCache::instance().load(Some(model));
        }

        let title = self.create_text(
            Some("FormationTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.189, 0.043, 0.0),
                hardpoint: None,
                width: 0.269,
                height: 0.015,
                ids: Self::IDS_FORMATION,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        title.hide();
        let _ = self.formation_title.set(title);

        for row in 0..Self::ROW_COUNT {
            let y = 0.016 - (row + 1) as f32 * Self::ROW_HEIGHT;
            let name = format!("ContactListRangeText{row}");
            let range_text = self.create_text(
                Some(&name),
                TextSpec {
                    font: Some("HudSmall"),
                    position: Vector::new(-0.126, 0.0075 + y, 0.0),
                    hardpoint: None,
                    width: 0.043,
                    height: 0.015,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            );
            range_text.set_clickable(true);
            self.range_texts.borrow_mut().push(range_text);
            let name = format!("ContactListNameText{row}");
            let position = Vector::new(-0.107, 0.015 + y, 0.0);
            let name_text = self.create_text(
                Some(&name),
                TextSpec {
                    font: Some("HudSmall"),
                    position,
                    hardpoint: None,
                    width: Self::NAME_SIZE,
                    height: Self::ROW_HEIGHT,
                    ids: StringId::None,
                    justification: TextAlignment::Near,
                    tool_tip: StringId::None,
                },
                true,
            );
            name_text.window_control_base().home_position.set(position);
            name_text.set_clickable(true);
            name_text.set_max_lines(1);
            self.name_texts.borrow_mut().push(name_text);
        }
        for row in 0..Self::ROW_COUNT {
            let button = self.create_button_control(
                Some(&format!("ContactListIcon{row}")),
                ButtonSpec {
                    model: Some("Interface\\hud\\HUD_contactwaypoint.3db"),
                    toggled_model: None,
                    sound: Some("ui_select_item"),
                    event_name: None,
                    offset: Vector::new(-0.17, 0.019 - (row + 1) as f32 * Self::ROW_HEIGHT, 0.0),
                    hardpoint: None,
                    size: Vector::new(0.006, 0.006, 0.0),
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: FormattedStringIds::IDS_SPACE,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            );
            self.icon_buttons.borrow_mut().push(button);
        }

        let button_size = Vector::new(0.014, 0.014, 0.0);
        let filter_button = |name: &str, model: &str, x: f32, tool_tip: StringId| {
            self.create_button_control(
                Some(name),
                ButtonSpec {
                    model: Some(model),
                    toggled_model: None,
                    sound: Some("ui_filter_select"),
                    event_name: None,
                    offset: Vector::new(x, 0.024, 0.0),
                    hardpoint: None,
                    size: button_size,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            )
        };
        let _ = self.important_button.set(filter_button(
            "ImportantFilterButton",
            "interface\\HUD\\HUD_contactimportant.3db",
            -0.128,
            Self::IDS_IMPORTANT,
        ));
        let _ = self.ships_button.set(filter_button(
            "ShipsFilterButton",
            "interface\\HUD\\HUD_contactship.3db",
            -0.094,
            Self::IDS_SHIPS,
        ));
        let _ = self.solar_button.set(filter_button(
            "SolarFilterButton",
            "interface\\HUD\\HUD_contactstation.3db",
            -0.06,
            Self::IDS_SOLARS,
        ));
        let _ = self.loot_button.set(filter_button(
            "LootFilterButton",
            "interface\\HUD\\HUD_contactloot.3db",
            -0.026,
            Self::IDS_LOOT,
        ));
        let _ = self.all_button.set(filter_button(
            "AllFilterButton",
            "interface\\HUD\\HUD_contactall.3db",
            0.008,
            Self::IDS_ALL,
        ));
        self.all_button
            .get()
            .unwrap()
            .set_shown(!GameMode::is_single_player());

        let _ = self.scroll.set(self.create_scroll(
            Some("ContactListScroll"),
            Vector::new(-0.267, -0.234, -1.0),
            0.016,
            0.118,
            ScrollRange {
                first: 0,
                last: 5,
                page: Self::ROW_COUNT,
            },
            false,
        ));

        self.set_offset(Vector::new(-0.323, -0.241, -1.0));
        self.move_to(self.base.base.transform.get().translation);
        self.set_hidden(true);

        self.add(UserCommand::NextTarget);
        self.add(UserCommand::PreviousTarget);

        *self.icons.borrow_mut() = Self::CONTACT_MODELS
            .iter()
            .map(|model| ButtonIcons::find(Some(model)))
            .collect();
        *self.chat_icon.borrow_mut() = ButtonIcons::find(Some(Self::CHAT_MODEL));

        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if !NeuroNet::is_unavailable() {
            self.update_own();
        }
    }
    fn update_disabled(&self) {
        let mode = HudTarget::required().get_mode(false);
        if (mode == TargetWindowMode::ContactList || mode == TargetWindowMode::Formation)
            && Mouse::is_enabled()
            && Space::get_player().is_some()
            && !Letterbox::is_on()
        {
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
        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::Hud)
            || !Mouse::is_enabled()
            || Space::get_player().is_none()
            || Letterbox::is_on()
        {
            return;
        }
        if Self::objectives_changed() {
            self.rebuild_pending.set(true);
            Self::set_objectives_changed(false);
        }
        self.seconds_since_name_refresh
            .set(self.seconds_since_name_refresh.get() + FrameTiming::get_delta() as f32);
        self.object_name_blocks.borrow_mut().fill(None);
        for (button, filter) in self.filter_buttons() {
            button.set_selected(self.filter.get() == filter);
        }

        let mut rebuilt = false;
        self.seconds_since_refresh
            .set(self.seconds_since_refresh.get() + FrameTiming::get_delta() as f32);
        if self.seconds_since_refresh.get() >= Self::REFRESH_INTERVAL || self.rebuild_pending.get()
        {
            self.seconds_since_refresh
                .set(self.seconds_since_refresh.get() - Self::REFRESH_INTERVAL);
            if self.seconds_since_refresh.get() < 0.0 {
                self.seconds_since_refresh.set(0.0);
            }
            self.build();
            self.rebuild_pending.set(false);
            rebuilt = true;
        }

        let mut target_id = ObjectId::none();
        let player = Space::get_player();
        if let Some(ship) = Ship::cast_game_object_2(
            player
                .as_ref()
                .and_then(|player| player.common_object())
                .as_ref(),
        ) && let Some(object) = ship.get_target()
        {
            target_id = object.get_id();
        }

        let entries = self.entries.borrow().clone();
        let mut max_first_row = 0;
        if entries.len() as i32 > Self::ROW_COUNT {
            max_first_row = entries.len() as u32 - Self::ROW_COUNT as u32;
        }
        if self.first_row.get() as u32 > max_first_row {
            self.first_row.set(max_first_row as i32);
        }
        let shown = entries.iter().skip(self.first_row.get() as usize);
        let mut row = 0;
        let set_block = |row: i32, block: &Rc<TextBlock>| {
            self.object_name_blocks.borrow_mut()[row as usize] = Some(block.clone())
        };
        let include_named_objects = self.filter.get() != ContactFilter::All;
        let is_place = |entry: &Rc<ContactEntry>| {
            entry.kind == ContactKind::Waypoint || entry.kind == ContactKind::Objective
        };

        if Self::last_first_row() == self.first_row.get() && !rebuilt {
            for entry in shown {
                let object = entry
                    .object
                    .get()
                    .map(|object| object.require_client_game_object());
                if object.is_none() && !is_place(entry) {
                    self.rebuild_pending.set(true);
                    continue;
                }
                if let Some(object) = object.as_ref().filter(|object| object.text_valid()) {
                    set_block(row, &object.client_game_object_base().text);
                }
                let active = ContactEntry::matches(entry, target_id, include_named_objects);
                self.set_row_icon(row, entry, object.as_ref());
                let color;
                if is_place(entry) {
                    color = InterfaceColors::waypoint();
                } else {
                    color = NeuroNet::get_object_color(player.as_ref(), object.as_ref());
                    let white = InterfaceColors::white();
                    if color.r == white.r
                        && color.g == white.g
                        && color.b == white.b
                        && let Some(ship) = Ship::cast_game_object_2(
                            object
                                .as_ref()
                                .and_then(|object| object.common_object())
                                .as_ref(),
                        )
                        && !ship.player.get()
                    {
                        let mut affiliation = ReputationGroupId::default();
                        if !ReputationVibe::get_affiliation(
                            ship.get_vibe(),
                            &mut affiliation,
                            false,
                        ) || affiliation == ReputationGroupId::none()
                        {
                            self.rebuild_pending.set(true);
                            continue;
                        }
                    }
                }
                self.set_row_color(row, color, active);
                row += 1;
                if row >= Self::ROW_COUNT {
                    break;
                }
            }
            self.swap_blocks();
            window_control_draw(self);
            self.swap_blocks();
            return;
        }

        Self::set_last_first_row(self.first_row.get());
        let mut refresh_trade_lane_names = false;
        if self.seconds_since_name_refresh.get() > Self::NAME_REFRESH_INTERVAL {
            self.seconds_since_name_refresh.set(0.0);
            refresh_trade_lane_names = true;
        }
        let small_font = self.small_font.borrow().clone();
        let player_name_font = self.player_name_font.borrow().clone();
        for entry in shown {
            let icon_button = self.icon_buttons.borrow()[row as usize].clone();
            let range_text = self.range_texts.borrow()[row as usize].clone();
            let text = self.name_texts.borrow()[row as usize].clone();
            icon_button.show();
            range_text.show();
            text.show();
            let object = entry
                .object
                .get()
                .map(|object| object.require_client_game_object());
            if object.is_none() && !is_place(entry) {
                self.rebuild_pending.set(true);
                continue;
            }

            let range = FloatConversion::float_to_int(entry.distance.get());
            if range < 2000 {
                range_text.set_text_ascii(&format!("{range}"));
            } else if range < 10000 {
                range_text.set_text_ascii(&format!("{}.{}K", range / 1000, range % 1000 / 100));
            } else if range < 99999 {
                range_text.set_text_ascii(&format!("{}K", range / 1000));
            } else {
                range_text.replace_text_ids(Self::IDS_FAR);
            }

            let mut name = String::new();
            let mut name_found = false;
            if let Some(object) = &object {
                let common = object.common_object();
                let block = &object.client_game_object_base().text;
                if object.text_valid()
                    && !(refresh_trade_lane_names && entry.kind == ContactKind::TradeLane)
                {
                    set_block(row, block);
                } else {
                    if let Some(ship) = Ship::cast_game_object_2(common.as_ref()) {
                        let first = FormattedText::new();
                        let second = FormattedText::new();
                        let mut vibe_name = None;
                        if ship.player.get() || entry.watched.get() {
                            if entry.watched.get()
                                && Self::append_faction(
                                    &mut name,
                                    Self::faction_short_name(ship.get_vibe()),
                                )
                            {
                                name_found = true;
                                name.push_str(" - ");
                            }
                            if player
                                .as_ref()
                                .is_none_or(|player| entry.object_id.get() != player.get_id())
                            {
                                if ReputationVibe::get_name(
                                    ship.get_vibe(),
                                    &first,
                                    &second,
                                    &mut vibe_name,
                                ) {
                                    name.push_str(vibe_name.as_deref().unwrap_or(""));
                                    name_found = true;
                                }
                            } else {
                                Player::with_name(|player_name| {
                                    name.push_str(&player_name.borrow())
                                });
                                name_found = true;
                            }
                        } else {
                            let short_name = Self::faction_short_name(ship.get_vibe());
                            if ReputationVibe::get_name(
                                ship.get_vibe(),
                                &first,
                                &second,
                                &mut vibe_name,
                            ) && first.string_id.get() == StringId::None
                                && second.string_id.get() != StringId::None
                            {
                                if HudObjectText::is_shown_faction(short_name) {
                                    Self::append_resource(&mut name, short_name);
                                    name.push_str(" - ");
                                }
                                let mut pilot = String::new();
                                second.format(&mut pilot, 255);
                                name.push_str(&pilot);
                                name_found = true;
                            } else {
                                name_found = Self::append_faction(&mut name, short_name);
                                if name_found {
                                    name.push_str(" - ");
                                }
                                Self::append_resource(
                                    &mut name,
                                    ObjectNames::get_name_resource_id(Some(
                                        &ship.simple_object_rc(),
                                    )),
                                );
                                name_found = true;
                            }
                        }
                        if name_found {
                            object.set_text_valid(true);
                            block.set_font(if ship.player.get() {
                                player_name_font.clone()
                            } else {
                                small_font.clone()
                            });
                            Self::set_name(block, &mut name);
                            set_block(row, block);
                        }
                    }
                    if !name_found {
                        if matches!(
                            entry.kind,
                            ContactKind::Ship | ContactKind::Freighter | ContactKind::Transport
                        ) {
                            continue;
                        }
                        if let Some(simple) = SimpleObjectBase::cast(common.as_ref()) {
                            let r#type = simple.simple_object_base().r#type.get();
                            if entry.kind == ContactKind::Nomad && r#type.is_ship() {
                                continue;
                            }
                            if HudObjectInfo::is_unvisited_solar(&simple) {
                                Self::append_resource(
                                    &mut name,
                                    HudObjectInfo::get_type_name(&simple),
                                );
                            } else {
                                let lane_name = WString::new();
                                if r#type == ObjectType::TradelaneRing
                                    && HudObjectText::get(
                                        &simple,
                                        &lane_name,
                                        ObjectTextLines::Details,
                                        false,
                                    )
                                {
                                    name = lane_name.required_text();
                                } else {
                                    Self::append_resource(
                                        &mut name,
                                        ObjectNames::get_name_resource_id(Some(&simple)),
                                    );
                                }
                                object.set_text_valid(true);
                                block.set_font(small_font.clone());
                                Self::set_name(block, &mut name);
                                set_block(row, block);
                            }
                            name_found = true;
                        }
                    }
                }
            } else {
                if entry.kind == ContactKind::Waypoint {
                    if let Some(waypoint) = Player::get_waypoint(entry.waypoint_or_objective_index)
                    {
                        let format = ResourceStrings::load(Self::IDS_PLAYER_WAYPOINT, 64);
                        name =
                            ResourceFormat::format_wide(&format, &[waypoint.number.get().into()]);
                    } else {
                        name = ResourceStrings::load(ResourceStrings::IDS_WAYPOINT, 255);
                    }
                } else {
                    name = ResourceStrings::load(Self::IDS_MISSION_WAYPOINT, 255);
                }
                name_found = true;
            }
            if !name_found {
                name.push_str("???");
            }

            let has_block = self.object_name_blocks.borrow()[row as usize].is_some();
            let player_row =
                entry.kind == ContactKind::Player || entry.kind == ContactKind::GroupPlayer;
            if !has_block {
                text.set_font(if player_row {
                    player_name_font.as_ref()
                } else {
                    small_font.as_ref()
                });
            }
            let text_base = text.window_control_base();
            let mut offset = text_base.home_position.get();
            if player_row {
                offset.y = (offset.y as f64 - 0.004) as f32;
            }
            text_base.offset.set(offset);
            text.set_model_offset(offset);
            if !has_block {
                text.replace_text(Some(&name));
            }

            let active = ContactEntry::matches(entry, target_id, include_named_objects);
            self.set_row_icon(row, entry, object.as_ref());
            let color = if is_place(entry) {
                InterfaceColors::waypoint()
            } else {
                NeuroNet::get_object_color(player.as_ref(), object.as_ref())
            };
            self.set_row_color(row, color, active);
            icon_button.set_tool_tip(Self::CONTACT_TOOL_TIPS[entry.kind as usize]);
            row += 1;
            if row >= Self::ROW_COUNT {
                break;
            }
        }
        for row in row as usize..Self::ROW_COUNT as usize {
            self.range_texts.borrow()[row].hide();
            self.name_texts.borrow()[row].hide();
            self.icon_buttons.borrow()[row].hide();
        }
        self.scroll
            .get()
            .unwrap()
            .set_scroll_range(0, entries.len() as i32 - 1);
        self.swap_blocks();
        window_control_draw(self);
        self.swap_blocks();
    }
}

impl WindowControl for HudContactList {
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
        match message {
            ControlNotification::Clicked => {
                if NeuroNet::is_unavailable() {
                    return false;
                }
                for (button, filter) in self.filter_buttons() {
                    if is_sender(sender, button) {
                        self.filter.set(filter);
                        self.rebuild_pending.set(true);
                        return true;
                    }
                }
                for row in 0..Self::ROW_COUNT {
                    if self.is_row(row, sender) {
                        self.choose_entry(self.first_row.get() + row);
                        InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
                        return true;
                    }
                }
            }
            ControlNotification::DoubleClicked => {
                for row in 0..Self::ROW_COUNT {
                    if self.is_row(row, sender) {
                        self.choose_entry(self.first_row.get() + row);
                        HudTarget::required().mode.set(TargetWindowMode::Target);
                        InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
                        return true;
                    }
                }
            }
            ControlNotification::ScrollChanged
                if !NeuroNet::is_unavailable() && is_sender(sender, self.scroll.get().unwrap()) =>
            {
                self.first_row.set(value);
            }
            _ => {}
        }
        false
    }
}

impl IDataViewOwner for HudContactList {}

impl IHudItem for HudContactList {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
    fn render(&self, _delta: f32) {
        let mode = HudTarget::required().get_mode(false);
        if mode != TargetWindowMode::ContactList && mode != TargetWindowMode::Formation {
            self.shown_target_mode.set(TargetWindowMode::None);
            self.hide();
            return;
        }
        self.show();
        if mode == self.shown_target_mode.get() {
            return;
        }

        self.shown_target_mode.set(mode);
        self.rebuild_pending.set(true);
        let formation = mode == TargetWindowMode::Formation;
        for (button, _) in self.filter_buttons() {
            if formation {
                button.hide();
            } else {
                button.show();
            }
        }
        let title = self.formation_title.get().unwrap();
        if formation {
            title.show();
        } else {
            title.hide();
        }
    }
}

impl EventIHandler for HudContactList {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() {
            return false;
        }
        let Some(player) = Space::get_player()
            .filter(|player| player.client_game_object_base().kind == ObjectKind::Ship)
        else {
            return false;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return false;
        };
        let entries = self.entries.borrow().clone();
        let count = entries.len() as i32;
        if count == 0 {
            return false;
        }

        if let Some(target) = ship.get_target() {
            let id = target.get_id();
            let is_player = |index: i32| entries[index as usize].object_id.get() == player.get_id();
            for (index, entry) in entries.iter().enumerate() {
                if !ContactEntry::matches(entry, id, true) {
                    continue;
                }
                let next = |index: i32| if index + 1 >= count { 0 } else { index + 1 };
                let previous = |index: i32| if index - 1 < 0 { count - 1 } else { index - 1 };
                let mut index = index as i32;
                if event == UserCommand::NextTarget {
                    index = next(index);
                    if is_player(index) {
                        index = next(index);
                    }
                } else if event == UserCommand::PreviousTarget {
                    index = previous(index);
                    if is_player(index) {
                        index = previous(index);
                    }
                } else {
                    return false;
                }
                self.choose_entry(index);
                return true;
            }
        }
        self.choose_entry(0);
        true
    }
}
