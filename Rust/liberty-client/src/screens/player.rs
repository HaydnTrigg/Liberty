use crate::ClientMain;
use crate::bases::ScriptSequence;
use crate::bases::ShipObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientSolar;
use crate::flight::HudContactList;
use crate::flight::HudWaypoint;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::screens::MissionObjective;
use crate::screens::MissionObjectives;
use crate::screens::NeuroNetStoryStar;
use crate::screens::PlayerWaypoint;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::Costume;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::GoodList;
use liberty_game::common::ObjectId;
use liberty_game::common::RoomId;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::VisitState;
use liberty_game::common::Watcher;
use liberty_game::server::BestPath;
use liberty_game::server::BestPathWaypoint;
use liberty_game::server::VisitEntry;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static PLAYER_CLIENT_ID: Cell<ClientId> = Cell::new(Default::default());
    static PLAYER_SHIP_ID: Cell<ObjectId> = Cell::new(Default::default());
    static PLAYER_NAME: RefCell<String> = RefCell::new("".to_string());
    static PLAYER_GROUP_MISSION_OFFER: Cell<u32> = Cell::new(Default::default());
    static PLAYER_GROUP_MISSION_LEADER: Cell<ClientId> = Cell::new(Default::default());
    static PLAYER_GROUP_MISSION_SEQUENCE: RefCell<Option<Rc<ScriptSequence>>> = RefCell::new(Default::default());
    static PLAYER_MISSION_OBJECTIVES_BY_ID: RefCell<BTreeMap<u32, Rc<MissionObjectives>>> = RefCell::new(Default::default());
    static PLAYER_VISITED_STATES: RefCell<IndexMap<u32, VisitState>> = RefCell::new(Default::default());
    static PLAYER_POSITION: Cell<Vector> = Cell::new(Default::default());
    static PLAYER_ORIENTATION: Cell<Matrix3> = Cell::new(Default::default());
    static PLAYER_WAYPOINTS: RefCell<Vec<Rc<PlayerWaypoint>>> = RefCell::new((0..Player::MAX_WAYPOINTS).map(|_| PlayerWaypoint::new()).collect());
    static PLAYER_WAYPOINT_COUNT: Cell<i32> = Cell::new(Default::default());
    static PLAYER_BEST_PATH_OBJECT: Cell<ObjectId> = Cell::new(Default::default());
    static PLAYER_COLLISION_GROUPS: RefCell<Vec<CollisionGroupState>> = RefCell::new(Default::default());
    static PLAYER_EQUIPMENT: RefCell<Rc<EquipmentItemList>> = RefCell::new(Player::initial_equipment());
    static PLAYER_EQUIPMENT_VERSION: Cell<i32> = Cell::new(Default::default());
    static PLAYER_COLLISION_GROUPS_VERSION: Cell<i32> = Cell::new(Default::default());
    static PLAYER_COMM_COSTUME: RefCell<Costume> = RefCell::new(Costume::new());
    static PLAYER_SYSTEM: Cell<SystemId> = Cell::new(Default::default());
    static PLAYER_BASE_ID: Cell<BaseId> = Cell::new(Default::default());
    static PLAYER_LOCATION: Cell<RoomId> = Cell::new(Default::default());
    static PLAYER_VOICE: Cell<u32> = Cell::new(Default::default());
    static PLAYER_CASH: Cell<i32> = Cell::new(Default::default());
    static PLAYER_REPUTATION: Cell<i32> = const { Cell::new(-1) };
    static PLAYER_SHIP_ARCHETYPE: Cell<ArchetypeId> = Cell::new(Default::default());
    static PLAYER_HULL_STATUS: Cell<f32> = Cell::new(Default::default());
    static PLAYER_RANK_LEVEL: Cell<u32> = Cell::new(Default::default());
    static PLAYER_FORMATION_SHIPS: RefCell<Vec<ObjectId>> = RefCell::new(Default::default());
    static PLAYER_OBJECTIVE_BASE: Cell<BaseId> = Cell::new(Default::default());
    static PLAYER_OBJECTIVE_SYSTEM: Cell<SystemId> = Cell::new(Default::default());
    static PLAYER_OBJECTIVE_SOLAR: Rc<Watcher<Rc<dyn SpaceObject>>> = Player::initial_objective_solar();
}

pub struct Player;

impl Player {
    pub fn client_id() -> ClientId {
        PLAYER_CLIENT_ID.with(Cell::get)
    }
    pub fn set_client_id(value: ClientId) {
        PLAYER_CLIENT_ID.with(|cell| cell.set(value));
    }
    pub fn ship_id() -> ObjectId {
        PLAYER_SHIP_ID.with(Cell::get)
    }
    pub fn set_ship_id(value: ObjectId) {
        PLAYER_SHIP_ID.with(|cell| cell.set(value));
    }
    pub fn with_name<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        PLAYER_NAME.with(f)
    }
    pub fn group_mission_offer() -> u32 {
        PLAYER_GROUP_MISSION_OFFER.with(Cell::get)
    }
    pub fn set_group_mission_offer(value: u32) {
        PLAYER_GROUP_MISSION_OFFER.with(|cell| cell.set(value));
    }
    pub fn group_mission_leader() -> ClientId {
        PLAYER_GROUP_MISSION_LEADER.with(Cell::get)
    }
    pub fn set_group_mission_leader(value: ClientId) {
        PLAYER_GROUP_MISSION_LEADER.with(|cell| cell.set(value));
    }
    pub fn with_group_mission_sequence<R>(
        f: impl FnOnce(&RefCell<Option<Rc<ScriptSequence>>>) -> R,
    ) -> R {
        PLAYER_GROUP_MISSION_SEQUENCE.with(f)
    }
    pub const MAX_WAYPOINTS: i32 = 99;
    pub fn with_mission_objectives_by_id<R>(
        f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<MissionObjectives>>>) -> R,
    ) -> R {
        PLAYER_MISSION_OBJECTIVES_BY_ID.with(f)
    }
    pub fn with_visited_states<R>(f: impl FnOnce(&RefCell<IndexMap<u32, VisitState>>) -> R) -> R {
        PLAYER_VISITED_STATES.with(f)
    }
    pub fn static_position() -> Vector {
        PLAYER_POSITION.with(Cell::get)
    }
    pub fn set_static_position(value: Vector) {
        PLAYER_POSITION.with(|cell| cell.set(value));
    }
    pub fn static_orientation() -> Matrix3 {
        PLAYER_ORIENTATION.with(Cell::get)
    }
    pub fn set_static_orientation(value: Matrix3) {
        PLAYER_ORIENTATION.with(|cell| cell.set(value));
    }
    pub fn with_waypoints<R>(f: impl FnOnce(&RefCell<Vec<Rc<PlayerWaypoint>>>) -> R) -> R {
        PLAYER_WAYPOINTS.with(f)
    }
    fn initial_equipment() -> Rc<EquipmentItemList> {
        EquipmentItemList::new()
    }
    pub fn with_static_comm_costume<R>(f: impl FnOnce(&RefCell<Costume>) -> R) -> R {
        PLAYER_COMM_COSTUME.with(f)
    }
    pub fn base_id() -> BaseId {
        PLAYER_BASE_ID.with(Cell::get)
    }
    pub fn set_base_id(value: BaseId) {
        PLAYER_BASE_ID.with(|cell| cell.set(value));
    }
    pub fn with_formation_ships<R>(f: impl FnOnce(&RefCell<Vec<ObjectId>>) -> R) -> R {
        PLAYER_FORMATION_SHIPS.with(f)
    }
    pub fn objective_base() -> BaseId {
        PLAYER_OBJECTIVE_BASE.with(Cell::get)
    }
    pub fn set_objective_base(value: BaseId) {
        PLAYER_OBJECTIVE_BASE.with(|cell| cell.set(value));
    }
    pub fn objective_system() -> SystemId {
        PLAYER_OBJECTIVE_SYSTEM.with(Cell::get)
    }
    pub fn set_objective_system(value: SystemId) {
        PLAYER_OBJECTIVE_SYSTEM.with(|cell| cell.set(value));
    }
    fn initial_objective_solar() -> Rc<Watcher<Rc<dyn SpaceObject>>> {
        Watcher::new(None)
    }
    pub fn objective_solar() -> Rc<Watcher<Rc<dyn SpaceObject>>> {
        PLAYER_OBJECTIVE_SOLAR.with(Clone::clone)
    }
    pub fn request_modify_item(
        id: u16,
        hardpoint: &CacheString,
        count: i32,
        status: f32,
        equipped: bool,
    ) {
        ClientMain::server().request_modify_item(
            id,
            Some(&hardpoint.value),
            count,
            status,
            equipped,
            Self::client_id(),
        );
        Self::modify_item(id, hardpoint, count, status, equipped);
    }
    pub fn find_equipment(id: u16) -> Option<Rc<EquipmentItem>> {
        Self::equipment().find_equipment_item_id(id)
    }
    pub fn find_cargo(archetype_id: ArchetypeId) -> Option<Rc<EquipmentItem>> {
        let equipment = Self::equipment();
        let mut item = equipment.next_of_archetype(archetype_id, None);
        while let Some(found) = item {
            if !found.temporary.get() {
                return Some(found);
            }
            item = equipment.next_of_archetype(archetype_id, Some(&found));
        }
        None
    }
    pub fn get_cargo_capacity() -> f32 {
        let ship = if Self::ship_archetype() != ArchetypeId::none() {
            Archetype::get_ship(Self::ship_archetype())
        } else {
            None
        };
        ship.map_or(0.0, |ship| ship.hold_size.get())
    }
    pub fn get_cargo_space_occupied() -> f32 {
        Self::equipment().get_cargo_space_occupied()
    }
    pub fn request_set_cash(amount: i32) {
        ClientMain::server().request_set_cash(amount, Self::client_id());
    }
    pub fn set_cash_i32_bool(amount: i32, silent: bool) {
        if !silent && amount > Self::cash() {
            InterfaceSound::play_or_restart(InterfaceSoundId::ReceiveMoney);
        }
        Self::set_cash(amount);
    }
    pub fn request_add_cash(amount: i32) {
        ClientMain::server().request_change_cash(amount, Self::client_id());
    }
    pub fn request_remove_cash(amount: i32) {
        ClientMain::server().request_change_cash(amount.wrapping_neg(), Self::client_id());
    }
    pub fn is_docked() -> bool {
        Self::base_id().is_valid()
    }
    pub fn set_system_system_id(system: SystemId) {
        Self::set_system(system);
        Self::visit_system(system);
    }
    pub fn get_base() -> BaseId {
        Self::base_id()
    }
    pub fn set_base(base: BaseId) {
        Self::set_base_id(base);
        let universe_base = if base.is_valid() {
            Universe::get_base(base)
        } else {
            None
        };
        if let Some(universe_base) = universe_base {
            Self::set_system(universe_base.get_system());
            Self::visit_system(Self::system());
        }
    }
    pub fn get_position() -> Vector {
        Self::static_position()
    }
    pub fn set_position(value: Vector) {
        Self::set_static_position(value);
    }
    pub fn get_orientation() -> Matrix3 {
        Self::static_orientation()
    }
    pub fn set_orientation(value: Matrix3) {
        Self::set_static_orientation(value);
    }
    pub fn get_visited_state(id: u32, state: &mut VisitState) -> bool {
        let found = Self::with_visited_states(|states| states.borrow().get(&id).copied());
        *state = found.unwrap_or_default();
        found.is_some()
    }
    pub fn set_visited_state(id: u32, visit: VisitState, send_to_server: bool) {
        let mut state = VisitState::default();
        if Self::get_visited_state(id, &mut state) && state.contains(visit) {
            return;
        }

        Self::with_visited_states(|states| {
            let mut states = states.borrow_mut();
            let state = states.get(&id).copied().unwrap_or_default();
            states.insert(id, state | visit);
        });
        if send_to_server {
            ClientMain::server().set_visited_state(Self::client_id(), &[VisitEntry { id, visit }]);
        }
    }
    pub fn get_route_waypoint(index: i32) -> Rc<PlayerWaypoint> {
        Self::with_waypoints(|waypoints| waypoints.borrow()[index as usize].clone())
    }
    pub fn get_waypoint(index: i32) -> Option<Rc<PlayerWaypoint>> {
        if index < 0 || index >= Self::waypoint_count() {
            return None;
        }

        Some(Self::get_route_waypoint(index))
    }
    pub fn clear_objectives() {
        let objectives: Vec<Rc<MissionObjectives>> =
            Self::with_mission_objectives_by_id(|objectives| {
                objectives.borrow().values().cloned().collect()
            });
        for objectives in objectives.iter().rev() {
            objectives.delete();
        }
        Self::with_mission_objectives_by_id(|objectives| objectives.borrow_mut().clear());
    }
    pub fn clear_waypoints() {
        if Self::waypoint_count() > 0 {
            Self::set_waypoint_count(0);
            HudWaypoint::on_waypoints_cleared();
        }
    }
    pub fn remove_waypoint(index: i32) {
        if index < 0 || index >= Self::waypoint_count() {
            return;
        }

        Self::set_waypoint_count(Self::waypoint_count() - 1);
        for waypoint_index in index..Self::waypoint_count() {
            Self::get_route_waypoint(waypoint_index)
                .copy_from(&Self::get_route_waypoint(waypoint_index + 1));
        }
        HudContactList::set_objectives_changed(true);
    }
    pub fn get_last_waypoint_number() -> i32 {
        let mut number = 0;
        for waypoint_index in 0..Self::waypoint_count() {
            let waypoint = Self::get_route_waypoint(waypoint_index);
            if waypoint.number.get() > number {
                number = waypoint.number.get();
            }
        }
        number
    }
    pub fn add_waypoint(position: Vector, system: SystemId, object: ObjectId) {
        if Self::waypoint_count() >= Self::MAX_WAYPOINTS {
            return;
        }

        let number = Self::get_last_waypoint_number();
        if number >= Self::MAX_WAYPOINTS {
            return;
        }

        let waypoint = Self::get_route_waypoint(Self::waypoint_count());
        Self::set_waypoint_count(Self::waypoint_count() + 1);
        waypoint.position.set(position);
        waypoint.object_id.set(object);
        waypoint.number.set(number + 1);
        waypoint.system_id.set(system);
    }
    pub fn request_best_path(
        from: Vector,
        destination: Vector,
        object: ObjectId,
        system: SystemId,
    ) {
        Self::set_best_path_object(object);
        let request = BestPath::new();
        request.id.set(Self::reputation() as u32);
        request.waypoints.borrow_mut().push(BestPathWaypoint {
            position: from,
            object: ObjectId::none(),
            system: Self::system(),
        });
        request.waypoints.borrow_mut().push(BestPathWaypoint {
            position: destination,
            object: ObjectId::none(),
            system,
        });
        ClientMain::server().request_best_path(Self::client_id(), &request);
    }
    pub fn get_objectives() -> Option<Rc<MissionObjectives>> {
        Self::with_mission_objectives_by_id(|objectives| {
            objectives.borrow().values().next().cloned()
        })
    }
    pub fn get_objective_count() -> i32 {
        Self::get_objectives().map_or(0, |objectives| objectives.objectives.borrow().len() as i32)
    }
    pub fn require_objective(index: i32) -> Rc<MissionObjective> {
        Self::get_objective(index).expect("The shown mission has no objective at the index.")
    }
    pub fn get_objective(index: i32) -> Option<Rc<MissionObjective>> {
        let objectives = Self::get_objectives()?;
        let list = objectives.objectives.borrow();
        if index >= 0 && index < list.len() as i32 {
            Some(list[index as usize].clone())
        } else {
            None
        }
    }
    pub fn get_objective_hash(index: i32) -> i32 {
        let Some(objective) = Self::get_objective(index) else {
            return 0;
        };

        let mut hash = objective.text.string_id.get().0;
        let mut next = objective.text.arguments.borrow().clone();
        while let Some(argument) = next {
            hash = hash.rotate_left(1);
            let kind = argument.r#type.get();
            if kind != FormattedArgumentType::ReputationInstance
                && kind != FormattedArgumentType::NavigationMarker
                && kind != FormattedArgumentType::Text
            {
                hash = hash.wrapping_add(argument.number.get());
            }
            next = argument.next.borrow().clone();
        }
        hash as i32
    }
    pub fn has_mission_text() -> bool {
        if Self::get_objective_count() == 0 {
            return false;
        }
        Self::get_objectives().is_some_and(|objectives| {
            let string_id = objectives.text.string_id.get();
            string_id != StringId::None && string_id != FormattedStringIds::IDS_SPACE
        })
    }
    pub fn request_rank_level() {
        Self::set_rank_level(u32::MAX);
        ClientMain::server().request_rank_level(Self::client_id());
    }
    pub fn clear_formation() {
        Self::with_formation_ships(|ships| ships.borrow_mut().clear());
    }
    pub fn add_formation_ship(ship: ObjectId) {
        Self::with_formation_ships(|ships| ships.borrow_mut().push(ship));
    }
    pub fn get_formation_count() -> i32 {
        Self::with_formation_ships(|ships| ships.borrow().len() as i32)
    }
    pub fn get_formation_ship(index: i32) -> ObjectId {
        Self::with_formation_ships(|ships| {
            let ships = ships.borrow();
            if index >= 0 && index < ships.len() as i32 {
                ships[index as usize]
            } else {
                ObjectId::none()
            }
        })
    }
    pub fn clear_group_mission() {
        Self::set_group_mission_offer(0);
        Self::set_group_mission_leader(ClientId::none());
        drop(Self::with_group_mission_sequence(|sequence| {
            sequence.borrow_mut().take()
        }));
    }
    pub fn reset() {
        Self::set_ship_archetype(ArchetypeId::none());
        Self::set_hull_status(0.0);
        Self::clear_waypoints();
        Self::reset_lists();
    }
    pub fn reset_lists() {
        Self::set_collision_groups(Vec::new());
        Self::equipment().equip.borrow_mut().clear();
        Self::clear_objectives();
        Self::with_visited_states(|states| states.borrow_mut().clear());
        NeuroNetStoryStar::clear_objectives();
        NeuroNetStoryStar::set_new_rank(0);
    }
    pub fn set_comm_costume(costume: Costume) {
        Self::with_static_comm_costume(|cell| *cell.borrow_mut() = costume);
    }
    pub fn get_comm_costume() -> Costume {
        Self::with_static_comm_costume(|cell| cell.borrow().clone())
    }
    pub fn request_ship_archetype(archetype_id: ArchetypeId) {
        ClientMain::server().request_ship_archetype(archetype_id, Self::client_id());
    }
    pub fn set_ship_archetype_archetype_id(archetype_id: ArchetypeId) {
        if Self::ship_archetype() == archetype_id {
            return;
        }

        Self::set_ship_archetype(archetype_id);
        let mut groups = Vec::new();
        if archetype_id.is_valid() {
            if let Some(ship) = Archetype::get_ship(archetype_id) {
                ship.get_undamaged_collision_group_list(&mut groups);
            } else {
                Log::error(&format!("Error retrieving ship type {archetype_id}"));
            }
        }
        Self::set_collision_groups(groups);

        if let Some(player_ship) = ShipObject::get_player() {
            player_ship.set_equipment(&Self::equipment());
            player_ship.set_ship(Self::ship_archetype());
            player_ship.load();
        }
    }
    pub fn request_collision_groups(groups: &[CollisionGroupState]) {
        ClientMain::server().request_collision_groups(groups, Self::client_id());
    }
    pub fn set_collision_groups_list(groups: &[CollisionGroupState]) {
        Self::set_collision_groups(groups.to_vec());
        Self::set_collision_groups_version(Self::collision_groups_version().wrapping_add(1));
        if let Some(ship) = ShipObject::get_player() {
            ship.reload();
        }
    }
    pub fn set_collision_group_health(id: u16, health: f32) {
        PLAYER_COLLISION_GROUPS.with(|cell| {
            if let Some(group) = cell.borrow_mut().iter_mut().find(|group| group.id == id) {
                group.health = health;
            }
        });
        Self::set_collision_groups_version(Self::collision_groups_version().wrapping_add(1));
    }
    pub fn request_hull_status(status: f32) {
        ClientMain::server().request_hull_status(status, Self::client_id());
    }
    pub fn request_equipment(list: &Rc<EquipmentItemList>) {
        ClientMain::server().request_equipment(list, Self::client_id());
    }
    pub fn set_equipment_equipment_item_list(list: &Rc<EquipmentItemList>) {
        let equipment = Self::equipment();
        equipment.equip.borrow_mut().clear();
        equipment.copy_from(list);
        Self::set_equipment_version(Self::equipment_version().wrapping_add(1));
    }
    pub fn add_item(item: &Rc<EquipmentItem>) {
        Self::set_equipment_version(Self::equipment_version().wrapping_add(1));
        let combined = Self::equipment()
            .add_equipment_item(item, GoodList::is_combinable(item.get_archetype_id()));
        if let Some(ship) = ShipObject::get_player() {
            ship.add_item(combined, item.get_archetype_id(), &item.get_hardpoint());
        }
    }
    pub fn remove_item(id: u16, count: i32) -> bool {
        let equipment = Self::equipment();
        let Some(item) = equipment.find_equipment_item_id(id) else {
            return false;
        };

        Self::set_equipment_version(Self::equipment_version().wrapping_add(1));
        let result = equipment.remove_equipment_item(id, count);
        if let Some(ship) = ShipObject::get_player() {
            ship.remove_item(result, &item.get_hardpoint());
        }
        true
    }
    pub fn request_remove_item(id: u16, count: i32) {
        ClientMain::server().request_remove_item(id, count, Self::client_id());
        Self::remove_item(id, count);
    }
    fn cargo_bay_hardpoint() -> String {
        EquipmentItem::with_cargo_bay_hardpoint_name(|name| name.borrow().value.clone())
    }
    pub fn request_mount_item(archetype_id: ArchetypeId, hardpoint: &CacheString, status: f32) {
        ClientMain::server().request_add_item(
            archetype_id,
            Some(&hardpoint.value),
            1,
            status,
            true,
            Self::client_id(),
        );
    }
    pub fn request_add_internal_item(archetype_id: ArchetypeId, status: f32) {
        ClientMain::server().request_add_item(
            archetype_id,
            Some(&Self::cargo_bay_hardpoint()),
            1,
            status,
            true,
            Self::client_id(),
        );
    }
    pub fn request_add_cargo(archetype_id: ArchetypeId, count: i32, status: f32) {
        ClientMain::server().request_add_item(
            archetype_id,
            Some(&Self::cargo_bay_hardpoint()),
            count,
            status,
            false,
            Self::client_id(),
        );
    }
    pub fn modify_item(id: u16, hardpoint: &CacheString, count: i32, status: f32, equipped: bool) {
        let equipment = Self::equipment();
        let Some(item) = equipment.find_equipment_item_id(id) else {
            return;
        };

        Self::set_equipment_version(Self::equipment_version().wrapping_add(1));
        if item.get_hardpoint().value != hardpoint.value {
            let moved = EquipmentItem::duplicate(&item);
            let before_move = EquipmentItem::duplicate(&item);
            let removed = equipment.remove_equipment_item(item.id.get(), -1);
            moved.set_hardpoint(hardpoint);
            moved.set_count(count);
            moved.status.set(status);
            moved.equipped.set(equipped);
            let combined = equipment
                .add_equipment_item(&moved, GoodList::is_combinable(moved.archetype_id.get()));
            if let Some(ship) = ShipObject::get_player() {
                ship.remove_item(removed, &before_move.get_hardpoint());
                ship.add_item(combined, moved.archetype_id.get(), hardpoint);
            }
        } else {
            item.set_count(count);
            item.status.set(status);
            item.equipped.set(equipped);
        }
    }
    pub fn waypoint_count() -> i32 {
        PLAYER_WAYPOINT_COUNT.with(Cell::get)
    }
    pub fn set_waypoint_count(value: i32) {
        PLAYER_WAYPOINT_COUNT.with(|cell| cell.set(value));
    }
    pub fn best_path_object() -> ObjectId {
        PLAYER_BEST_PATH_OBJECT.with(Cell::get)
    }
    pub fn set_best_path_object(value: ObjectId) {
        PLAYER_BEST_PATH_OBJECT.with(|cell| cell.set(value));
    }
    pub fn collision_groups() -> Vec<CollisionGroupState> {
        PLAYER_COLLISION_GROUPS.with(|cell| cell.borrow().clone())
    }
    pub fn set_collision_groups(value: Vec<CollisionGroupState>) {
        PLAYER_COLLISION_GROUPS.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn equipment() -> Rc<EquipmentItemList> {
        PLAYER_EQUIPMENT.with(|cell| cell.borrow().clone())
    }
    pub fn set_equipment(value: Rc<EquipmentItemList>) {
        PLAYER_EQUIPMENT.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn equipment_version() -> i32 {
        PLAYER_EQUIPMENT_VERSION.with(Cell::get)
    }
    pub fn set_equipment_version(value: i32) {
        PLAYER_EQUIPMENT_VERSION.with(|cell| cell.set(value));
    }
    pub fn collision_groups_version() -> i32 {
        PLAYER_COLLISION_GROUPS_VERSION.with(Cell::get)
    }
    pub fn set_collision_groups_version(value: i32) {
        PLAYER_COLLISION_GROUPS_VERSION.with(|cell| cell.set(value));
    }
    pub fn system() -> SystemId {
        PLAYER_SYSTEM.with(Cell::get)
    }
    pub fn set_system(value: SystemId) {
        PLAYER_SYSTEM.with(|cell| cell.set(value));
    }
    pub fn location() -> RoomId {
        PLAYER_LOCATION.with(Cell::get)
    }
    pub fn set_location(value: RoomId) {
        PLAYER_LOCATION.with(|cell| cell.set(value));
    }
    pub fn voice() -> u32 {
        PLAYER_VOICE.with(Cell::get)
    }
    pub fn set_voice(value: u32) {
        PLAYER_VOICE.with(|cell| cell.set(value));
    }
    pub fn cash() -> i32 {
        PLAYER_CASH.with(Cell::get)
    }
    pub fn set_cash(value: i32) {
        PLAYER_CASH.with(|cell| cell.set(value));
    }
    pub fn reputation() -> i32 {
        PLAYER_REPUTATION.with(Cell::get)
    }
    pub fn set_reputation(value: i32) {
        PLAYER_REPUTATION.with(|cell| cell.set(value));
    }
    pub fn ship_archetype() -> ArchetypeId {
        PLAYER_SHIP_ARCHETYPE.with(Cell::get)
    }
    pub fn set_ship_archetype(value: ArchetypeId) {
        PLAYER_SHIP_ARCHETYPE.with(|cell| cell.set(value));
    }
    pub fn hull_status() -> f32 {
        PLAYER_HULL_STATUS.with(Cell::get)
    }
    pub fn set_hull_status(value: f32) {
        PLAYER_HULL_STATUS.with(|cell| cell.set(value));
    }
    pub fn rank_level() -> u32 {
        PLAYER_RANK_LEVEL.with(Cell::get)
    }
    pub fn set_rank_level(value: u32) {
        PLAYER_RANK_LEVEL.with(|cell| cell.set(value));
    }
    pub fn find_objective_solar() {
        let mut next = ObjectDatabase::first(ObjectKind::Solar);
        while let Some(object) = next {
            next = object.client_game_object_base().next.borrow().clone();
            let solar = object.require_client::<ClientSolar>();
            if solar.common_solar().base.base_2.get() == Self::objective_base() {
                Self::objective_solar().copy_from(Some(&(object as Rc<dyn SpaceObject>)));
                return;
            }
        }
    }
    pub fn get_base_solar(base: BaseId) -> Option<Rc<dyn SpaceObject>> {
        let objective_solar = Self::objective_solar();
        if Self::objective_base() != base {
            Self::set_objective_base(base);
            Self::set_objective_system(
                Universe::get_base(base).map_or(SystemId::none(), |base| base.get_system()),
            );
            objective_solar.copy_from(None);
        }
        if objective_solar.get().is_none() && Self::objective_system() == Self::system() {
            Self::find_objective_solar();
        }
        objective_solar.get()
    }
    pub fn visit_system(system: SystemId) {
        if let Some(star_system) = Universe::get_system(system) {
            let visit = star_system.get_visit();
            if !visit.contains(VisitState::Seen) && !visit.contains(VisitState::Never) {
                Self::set_visited_state(system.value, visit | VisitState::Seen, true);
            }
        }
    }
}
