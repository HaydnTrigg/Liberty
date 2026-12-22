use crate::common::FormationRequestResult;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::Formation;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcShipInfo;
use crate::content::docking::DockRequests;
use crate::content::docking::GateLocks;
use crate::content::players::ContentPlayer;
use crate::content::space::SpaceSupport;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::ShipAi;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::ListSort;
use std::rc::Rc;

pub struct NpcGroups;

fn same_npc(first: &Rc<dyn NpcDirectives>, second: &Rc<dyn NpcDirectives>) -> bool {
    std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second))
}

impl NpcGroups {
    pub fn collect_followers(leader: i32) -> Vec<Rc<dyn NpcDirectives>> {
        let mut followers: Vec<Rc<dyn NpcDirectives>> = Vec::new();
        if leader == -1 {
            return followers;
        }
        for system in SystemInfo::get_all().values() {
            let ships = system.ships.borrow().clone();
            for ship in ships {
                if ship.npc_directives_base().leader.get() == leader {
                    followers.push(ship);
                }
            }
        }
        let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship
                && ship.npc_directives_base().leader.get() == leader
            {
                followers.push(ship);
            }
        }
        Self::sort_by_formation_position(&followers)
    }
    pub fn collect_wing(leader: i32) -> Vec<Rc<dyn NpcDirectives>> {
        let mut wing: Vec<Rc<dyn NpcDirectives>> = Vec::new();
        if leader == -1 {
            return wing;
        }
        for system in SystemInfo::get_all().values() {
            let ships = system.ships.borrow().clone();
            for ship in ships {
                if ship.npc_directives_base().leader.get() == leader {
                    wing.push(ship);
                }
            }
        }
        Self::sort_by_formation_position(&wing)
    }
    pub fn join_formation(
        ship_id: ObjectId,
        leader_id: ObjectId,
        system: &Rc<SystemInfo>,
    ) -> FormationRequestResult {
        let Some(leader) = system.find_ship(leader_id) else {
            return FormationRequestResult::LeaderNotFound;
        };
        let Some(ship) = system.find_ship(ship_id) else {
            return FormationRequestResult::ShipNotFound;
        };
        let ship_group = ship.npc_directives_base().leader.get();
        let mut group = leader.npc_directives_base().leader.get();
        let ship_lead = ship.get_leader();
        let leader_lead = leader.get_leader();
        let player = ContentPlayer::find_by_ship(ship_id);
        let leader_player = ContentPlayer::find_by_ship(leader_id);
        let multiplayer =
            !GameApi::single_player() && (player.is_some() || leader_player.is_some());
        let multiplayer_formation =
            Formation::find(NicknameId::create(Some("multiplayer_freighter")));
        let formation = Formation::find(NicknameId::create(Some("freighter_basic")));
        let (Some(multiplayer_formation), Some(formation)) = (multiplayer_formation, formation)
        else {
            return FormationRequestResult::Refused;
        };
        if !multiplayer {
            if group == -1 {
                group = GameSupport::next_serial_number() as i32;
                leader.set_leader(group, 0, Some(formation));
                Self::update_formation(&leader);
            }
            if ship_group == group {
                return FormationRequestResult::AlreadyMember;
            }
            let members = Self::collect_followers(group);
            let first = members[0].clone();
            if NpcDirectivesBase::is_follower(&first) {
                return FormationRequestResult::Refused;
            }
            let mut target = ObjectId::none();
            let mut dock_index: u32 = 0;
            DockRequests::find_dock_reservation(first.get_id(), &mut target, &mut dock_index);
            if target.is_valid() {
                let mut r#type = ObjectType::None;
                SpaceObjects::get_type(target, &mut r#type);
                if let Some(player) = &player
                    && (GateLocks::is_gate_locked(player.client, target)
                        || r#type == ObjectType::Station
                        || r#type == ObjectType::DockingRing)
                {
                    return FormationRequestResult::LeaderDocking;
                }
            }
            let group_formation = first.required_formation();
            let count = group_formation.positions.borrow().len() as i32;
            for position in 0..count {
                if !Self::is_position_taken(&members, position)
                    && group_formation.is_player_position(position as u32) == player.is_some()
                {
                    ship.set_leader(
                        first.get_leader_id(),
                        position as u32,
                        Some(group_formation.clone()),
                    );
                    return FormationRequestResult::Joined;
                }
            }
            return FormationRequestResult::NoFreePosition;
        }
        if let (Some(player), Some(leader_player)) = (&player, &leader_player)
            && !player.is_group_member(leader_player.client)
        {
            return FormationRequestResult::Refused;
        }
        if same_npc(&ship_lead, &leader_lead) {
            return FormationRequestResult::AlreadyMember;
        }
        if group == -1 {
            group = GameSupport::next_serial_number() as i32;
            leader.set_leader(group, 0, Some(multiplayer_formation.clone()));
            Self::update_formation(&leader);
        }
        let joining: Vec<Rc<dyn NpcDirectives>>;
        if same_npc(&ship_lead, &ship) && ship_group != -1 {
            joining = Self::collect_followers(ship_group);
            for member in &joining {
                Self::leave_group(member);
            }
        } else {
            joining = vec![ship.clone()];
        }
        let mut group_members = Self::collect_followers(group);
        let position_count = multiplayer_formation.positions.borrow().len() as i32;
        for member in joining {
            let mut position = 0;
            while position < position_count && Self::is_position_taken(&group_members, position) {
                position += 1;
            }
            if position == position_count {
                return FormationRequestResult::NoFreePosition;
            }
            member.set_leader(group, position as u32, Some(multiplayer_formation.clone()));
            Self::update_formation(&member);
            group_members.push(member);
        }
        FormationRequestResult::Joined
    }
    pub fn form_up_ships(
        ships: &[Rc<NpcShipInfo>],
        formation: Option<Rc<Formation>>,
        spawn: Transform,
    ) {
        let required = || formation.clone().expect("The ship group has no formation.");
        let leader = GameSupport::next_serial_number() as i32;
        for (index, ship) in (0..).zip(ships) {
            if !Self::is_player_position(&required(), index) {
                ship.base.formation_position.set(index as u32);
                *ship.base.formation.borrow_mut() = formation.clone();
                ship.base.leader.set(leader);
            }
        }
        let mut position = Vector::new(0.0, 0.0, 0.0);
        let mut orientation = Matrix3::identity();
        for ship in ships {
            required().get_placement(
                ship.base.formation_position.get(),
                &mut position,
                &mut orientation,
            );
            ship.position.set(spawn * position);
            ship.orientation.set(spawn.orientation * orientation);
        }
    }
    pub fn add_group_players(npc: &Rc<dyn NpcDirectives>, ships: &mut Vec<Rc<dyn NpcDirectives>>) {
        let group = Self::collect_followers(npc.npc_directives_base().leader.get());
        for member in &group {
            if member.get_id() == npc.get_id() {
                continue;
            }
            let player = ContentPlayer::find_by_ship(member.get_id());
            if let Some(player) = player {
                let ship = player.ship.borrow().clone();
                if let Some(ship) = ship {
                    ships.push(ship);
                }
            }
            Self::break_formation(member);
        }
    }
    pub fn form_ships(
        ships: &mut Vec<Rc<dyn NpcDirectives>>,
        formation: &Rc<Formation>,
        join: bool,
    ) {
        if ships.is_empty() {
            return;
        }
        let first = ships[0].clone();
        if first.npc_directives_base().leader.get() != -1 && first.is_npc_ship() {
            Self::add_group_players(&first, ships);
        }
        let leader = GameSupport::next_serial_number() as i32;
        let count = formation.positions.borrow().len() as i32;
        let mut index = 0;
        let mut ship_index = 0;
        while ship_index < ships.len() {
            let ship = ships[ship_index].clone();
            if ContentPlayer::find_by_ship(ship.get_id()).is_none()
                && !Self::is_player_position(formation, index)
            {
                if join && ship.npc_directives_base().formation_position.get() == 0 {
                    Self::add_group_players(&ship, ships);
                }
                ship.set_leader(leader, index as u32, Some(formation.clone()));
                index += 1;
                Self::update_formation(&ship);
            }
            ship_index += 1;
        }
        let list = ships.clone();
        for ship in list {
            if ContentPlayer::find_by_ship(ship.get_id()).is_none() {
                continue;
            }
            while index < count && !formation.is_player_position(index as u32) {
                index += 1;
            }
            if index < count {
                ship.set_leader(leader, index as u32, Some(formation.clone()));
                Self::update_formation(&ship);
            }
        }
    }
    pub fn break_formation(npc: &Rc<dyn NpcDirectives>) {
        let leader = npc.npc_directives_base().leader.get();
        if Self::find_group_leader(leader).is_some_and(|found| same_npc(&found, npc)) {
            let group = Self::collect_followers(leader);
            for member in &group {
                Self::leave_group(member);
                Self::update_formation(member);
            }
        } else if leader != -1 {
            npc.set_leader(-1, u32::MAX, None);
            Self::update_formation(npc);
        }
    }
    pub fn update_formation(npc: &Rc<dyn NpcDirectives>) {
        let formation = npc.npc_directives_base().formation.borrow().clone();
        let leader = npc.npc_directives_base().leader.get();
        let mut offset = Vector::new(0.0, 0.0, 0.0);
        if let Some(formation) = formation {
            offset = formation.get_position(npc.get_formation_position() as u32);
        }
        let parameters = ShipAiSetPersonalityParameters::new();
        if NpcDirectivesBase::is_follower(npc) {
            if let Some(lead) = Self::find_group_leader(leader) {
                parameters.state_graph.set(StateGraphs::get_state_graph_id(
                    ShipAi::get_state_graph_id(npc.get_id()),
                    StateGraphsGraphType::Escort,
                ));
                ShipAi::submit_state(
                    npc.get_id(),
                    &(parameters.clone() as Rc<dyn ShipAiOperation>),
                );
                ShipAi::update_formation_state(npc.get_id(), lead.get_id(), offset);
            }
        } else {
            parameters.state_graph.set(StateGraphs::get_state_graph_id(
                ShipAi::get_state_graph_id(npc.get_id()),
                StateGraphsGraphType::Leader,
            ));
            ShipAi::submit_state(
                npc.get_id(),
                &(parameters.clone() as Rc<dyn ShipAiOperation>),
            );
            ShipAi::update_formation_state(
                npc.get_id(),
                if leader == -1 {
                    ObjectId::none()
                } else {
                    npc.get_id()
                },
                offset,
            );
        }
    }
    pub fn find_group_leader(leader: i32) -> Option<Rc<dyn NpcDirectives>> {
        for system in SystemInfo::get_all().values() {
            let ships = system.ships.borrow().clone();
            for ship in ships {
                let ship = ship as Rc<dyn NpcDirectives>;
                if ship.get_leader_id() == leader && !NpcDirectivesBase::is_follower(&ship) {
                    return Some(ship);
                }
            }
        }
        let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            if player.has_ship() {
                let ship = player.required_ship() as Rc<dyn NpcDirectives>;
                if ship.get_leader_id() == leader && !NpcDirectivesBase::is_follower(&ship) {
                    return Some(ship);
                }
            }
        }
        None
    }
    pub fn relocate_ship(ship: ObjectId, system: SystemId, position: Vector, orientation: Matrix3) {
        SpaceObjects::relocate(ship, system, position, orientation);
        if system == SystemId::none() {
            DockRequests::cancel_dock(ship, false);
        }
        DockRequests::update_dock_reservations();
    }
    pub fn is_in_view(position: Vector, view: Transform, range: f32, angle: f32) -> bool {
        Self::is_in_view_cone(position, view, range, angle)
    }
    pub fn count_ships_in_view(
        system: &Rc<SystemInfo>,
        view: Transform,
        near_range: f32,
        range: f32,
        ship_class: &[u32],
    ) -> i32 {
        let near_squared = near_range * near_range;
        let mut count = 0;
        let ships = system.ships.borrow().clone();
        for ship in ships {
            let position = ship.get_position();
            if ((view.translation - position).magnitude_squared() <= near_squared
                || (range > 0.0 && Self::is_in_view_cone(position, view, range, 70.0)))
                && (ship_class.is_empty() || ship.is_member(ship_class[0]))
            {
                count += 1;
            }
        }
        count
    }
    pub fn sort_by_formation_position(
        group: &[Rc<dyn NpcDirectives>],
    ) -> Vec<Rc<dyn NpcDirectives>> {
        let mut group = group.to_vec();
        ListSort::sort_as_visual_cpp(&mut group, |first, second| {
            (first.npc_directives_base().formation_position.get() as i32)
                < (second.npc_directives_base().formation_position.get() as i32)
        });
        group
    }
    pub fn is_player_position(formation: &Rc<Formation>, index: i32) -> bool {
        index < formation.positions.borrow().len() as i32
            && formation.is_player_position(index as u32)
    }
    pub fn is_position_taken(members: &[Rc<dyn NpcDirectives>], index: i32) -> bool {
        for member in members {
            if member.get_formation_position() == index {
                return true;
            }
        }
        false
    }
    pub fn leave_group(npc: &Rc<dyn NpcDirectives>) {
        SpaceSupport::leave_leader(npc.required_system().find_ship(npc.get_id()).as_ref());
    }
    pub fn is_in_view_cone(position: Vector, view: Transform, range: f32, angle: f32) -> bool {
        let offset = position - view.translation;
        if offset.magnitude() > range {
            return false;
        }
        let forward = -view.orientation.get_k();
        let cosine = Vector::dot(forward, offset) / (forward.magnitude() * offset.magnitude());
        cosine as f64 >= ((angle * 0.5 * MathConstants::DEGREES_TO_RADIANS) as f64).cos()
    }
}
