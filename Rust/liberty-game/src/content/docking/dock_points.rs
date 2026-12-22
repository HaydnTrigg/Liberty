use crate::GameRandom;
use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::content::ContentModule;
use crate::content::NpcDirectives;
use crate::content::ReputationScale;
use crate::content::ShipClasses;
use crate::content::VectorSet;
use crate::content::bases::BaseInfo;
use crate::content::docking::GateLocks;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::DockHostResponse;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsTerminalInfo;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cmp::Ordering;
use std::rc::Rc;

pub struct DockPoints;

impl DockPoints {
    pub fn get_class_set(ship: &Rc<dyn NpcDirectives>) -> Rc<VectorSet<u32>> {
        let members = ship.npc_directives_base().members.borrow().clone();
        let set = VectorSet::new();
        *set.base.borrow_mut() = members;
        set
    }
    pub fn is_in_dock_range(
        system: SystemId,
        ship: ObjectId,
        target: ObjectId,
        index: i32,
    ) -> bool {
        let terminal = SpaceObjectsTerminalInfo::new();
        if !SpaceObjects::get_terminal_info(target, index, &terminal) {
            return false;
        }

        let mut point = Vector::default();
        let mut orientation = Matrix3::default();
        if !SpaceObjects::get_hardpoint_orientation(
            target,
            Some(&terminal.hardpoint.borrow()),
            &mut point,
            &mut orientation,
        ) {
            return false;
        }

        if SystemInfo::require(system).find_ship(ship).is_none() {
            return false;
        }

        let mut position = Vector::default();
        if !SpaceObjects::get_location(ship, &mut position) {
            return false;
        }

        match terminal.r#type.get() {
            TerminalType::Berth
            | TerminalType::MoorSmall
            | TerminalType::MoorMedium
            | TerminalType::MoorLarge => (position - point).magnitude_squared() < 200.0 * 200.0,
            TerminalType::Jump => (position - point).magnitude_squared() < 2500.0 * 2500.0,
            TerminalType::Airlock => (position - point).magnitude_squared() < 500.0 * 500.0,
            TerminalType::Ring => {
                let over_landing_pad = ((point.x - position.x).abs() as f64) < 10.0
                    && ((point.z - position.z).abs() as f64) < 10.0;
                if over_landing_pad {
                    return true;
                }

                let bay = Transform::new(orientation, point);
                let far_end = bay.rotate_translate(Vector::new(0.0, 0.0, -5000.0));
                let on_approach_line = ((5000.0f32
                    - ((position - far_end).magnitude() + (position - point).magnitude()))
                .abs() as f64)
                    < 25.0;
                if on_approach_line {
                    return true;
                }

                let mut radius = 0.0f32;
                let mut center = Vector::default();
                SpaceObjects::get_radius(target, &mut radius, &mut center);
                (position - point).magnitude() < radius * 1.85
            }
            _ => false,
        }
    }
    pub fn pick_dock_point(
        classes: &Rc<VectorSet<u32>>,
        target: ObjectId,
        position: Option<Vector>,
        index: &mut i32,
    ) -> DockHostResponse {
        let mut point_exists = false;
        let mut usable_point_exists = false;
        let mut free_points: Vec<i32> = Vec::new();
        let terminal = SpaceObjectsTerminalInfo::new();

        if *index == -1 {
            let mut terminal_index = 0;
            while SpaceObjects::get_terminal_info(target, terminal_index, &terminal) {
                point_exists = true;
                if DockPoints::can_use_dock_point(classes, terminal.r#type.get()) {
                    usable_point_exists = true;
                    if !DockPoints::is_dock_point_reserved(target, terminal_index) {
                        free_points.push(terminal_index);
                    }
                }
                terminal_index += 1;
            }
        } else if SpaceObjects::get_terminal_info(target, *index, &terminal) {
            point_exists = true;
            if DockPoints::can_use_dock_point(classes, terminal.r#type.get()) {
                usable_point_exists = true;
                if !DockPoints::is_dock_point_reserved(target, *index) {
                    free_points.push(*index);
                }
            }
        }

        let mut result = if point_exists {
            DockHostResponse::DockDenied
        } else {
            DockHostResponse::Dock
        };
        if usable_point_exists {
            if free_points.is_empty() {
                result = DockHostResponse::DockInUse;
            } else {
                result = DockHostResponse::ProceedDock;
                match position {
                    Some(from) if *index == -1 => {
                        let mut nearest = -1;
                        let mut nearest_distance = f32::MAX;
                        for point_index in &free_points {
                            let mut point = Vector::default();
                            SpaceObjects::get_terminal_info(target, *point_index, &terminal);
                            SpaceObjects::get_hardpoint(
                                target,
                                Some(&terminal.hardpoint.borrow()),
                                &mut point,
                            );
                            point -= from;
                            let distance = point.magnitude_squared();
                            if distance < nearest_distance {
                                nearest = *point_index;
                                nearest_distance = distance;
                            }
                        }
                        *index = nearest;
                    }
                    _ => {
                        *index = free_points[GameRandom::element_index(&free_points) as usize];
                    }
                }
            }
        }

        if result != DockHostResponse::ProceedDock {
            *index = -1;
        }
        result
    }
    pub fn check_dock(
        classes: &Rc<VectorSet<u32>>,
        reputation: i32,
        ship: ObjectId,
        position: Option<Vector>,
        target: ObjectId,
        index: &mut i32,
    ) -> DockHostResponse {
        let player = ContentPlayer::find_by_ship(ship);
        let mut may_dock = true;
        if let Some(player) = &player {
            may_dock = player.may_dock(target);
        }

        if GateLocks::is_dock_locked(ship, target) || (player.is_some() && !may_dock) {
            if let Some(player) = &player {
                if player.mission.get() != 0 && !may_dock {
                    Player::send_neural_net_message(
                        player.client,
                        GameApi::get_nickname_id(Some("dock_disallowed")),
                    );
                } else {
                    Player::send_neural_net_message(
                        player.client,
                        GameApi::get_nickname_id(Some("info_access_denied")),
                    );
                }
            }
            *index = -1;
            return DockHostResponse::AccessDenied;
        }

        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(target, &mut r#type);
        if !r#type.is_gate()
            && DockPoints::get_object_attitude(target, reputation)
                .partial_cmp(&ReputationScale::HOSTILE)
                .is_none_or(Ordering::is_le)
        {
            *index = -1;
            if let Some(player) = &player {
                Player::send_neural_net_message(
                    player.client,
                    GameApi::get_nickname_id(Some("nnv_dock_denied_destination_hostile")),
                );
            }
            return DockHostResponse::Hostile;
        }

        GateLocks::stop_locked_followers(ship, target);
        let mut result = DockPoints::pick_dock_point(classes, target, position, index);
        if result == DockHostResponse::ProceedDock {
            let terminal = SpaceObjectsTerminalInfo::new();
            SpaceObjects::get_terminal_info(target, *index, &terminal);

            let mut velocity = Vector::default();
            let mut angular_velocity = Vector::default();
            if SpaceObjects::get_motion(target, &mut velocity, &mut angular_velocity)
                && (velocity.magnitude() as f64 > 0.01
                    || angular_velocity.magnitude() as f64 > 0.01)
            {
                result = DockHostResponse::DockInUse;
            }
        }
        result
    }
    pub fn is_docked_at_faction_base(faction: ReputationGroupId, object_id: ObjectId) -> bool {
        let mut base = BaseId::none();
        SpaceObjects::get_docking_target(object_id, &mut base);
        if base == BaseId::none() {
            return false;
        }
        let info = BaseInfo::find(base);
        info.is_some_and(|info| info.find_faction(faction).is_some())
    }
    pub fn base_has_faction(reputation: i32, base: BaseId) -> bool {
        let mut faction = ReputationGroupId::default();
        Reputations::get_affiliation(reputation, &mut faction);
        let info = BaseInfo::find(base);
        info.is_some_and(|info| info.find_faction(faction).is_some())
    }
    pub fn can_dock_with(
        classes: &Rc<VectorSet<u32>>,
        affiliation: ReputationGroupId,
        ship: ObjectId,
        object_id: ObjectId,
    ) -> bool {
        if GateLocks::is_dock_locked(ship, object_id) {
            return false;
        }

        DockPoints::get_object_reputation(object_id, affiliation) > ReputationScale::HOSTILE
            && DockPoints::has_dock_point_for(classes, object_id)
    }
    pub fn get_dock_type(object_id: ObjectId, classes: &Rc<VectorSet<u32>>) -> TerminalType {
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(object_id, &mut r#type);
        if r#type == ObjectType::JumpGate || r#type == ObjectType::JumpHole {
            return TerminalType::Jump;
        }
        if r#type == ObjectType::AirlockGate {
            return TerminalType::Airlock;
        }
        let classes = classes.base.borrow();
        if r#type == ObjectType::DockingRing {
            return if classes.contains(&ShipClasses::can_use_berths()) {
                TerminalType::Ring
            } else {
                TerminalType::None
            };
        }
        if classes.contains(&ShipClasses::can_use_berths()) {
            return TerminalType::Berth;
        }
        if classes.contains(&ShipClasses::can_use_small_moors()) {
            return TerminalType::MoorSmall;
        }
        if classes.contains(&ShipClasses::can_use_medium_moors()) {
            return TerminalType::MoorMedium;
        }
        if classes.contains(&ShipClasses::can_use_large_moors()) {
            TerminalType::MoorLarge
        } else {
            TerminalType::None
        }
    }
    pub fn can_use_dock_point(classes: &Rc<VectorSet<u32>>, r#type: TerminalType) -> bool {
        let classes = classes.base.borrow();
        match r#type {
            TerminalType::Berth | TerminalType::Unnamed | TerminalType::Ring => {
                classes.contains(&ShipClasses::can_use_berths())
            }
            TerminalType::MoorSmall => classes.contains(&ShipClasses::can_use_small_moors()),
            TerminalType::MoorMedium => classes.contains(&ShipClasses::can_use_medium_moors()),
            TerminalType::MoorLarge => classes.contains(&ShipClasses::can_use_large_moors()),
            TerminalType::Jump | TerminalType::Airlock => true,
            _ => false,
        }
    }
    pub fn has_dock_point_for(classes: &Rc<VectorSet<u32>>, object_id: ObjectId) -> bool {
        let terminal = SpaceObjectsTerminalInfo::new();
        let mut point_index = 0;
        while SpaceObjects::get_terminal_info(object_id, point_index, &terminal) {
            if DockPoints::can_use_dock_point(classes, terminal.r#type.get()) {
                return true;
            }
            point_index += 1;
        }
        false
    }
    pub fn is_dock_point_reserved(target: ObjectId, index: i32) -> bool {
        for reservation in ContentModule::current().dock_requests.values() {
            if reservation.dock_point_index.get() == index && reservation.target.get() == target {
                return true;
            }
        }
        false
    }
    pub fn get_object_attitude(object_id: ObjectId, reputation: i32) -> f32 {
        let mut attitude = 1.0f32;
        if reputation != -1 {
            let mut object_reputation = 0;
            SpaceObjects::get_reputation(object_id, &mut object_reputation);
            Reputations::get_attitude(object_reputation, reputation, &mut attitude);
        }
        attitude
    }
    pub fn get_object_reputation(object_id: ObjectId, affiliation: ReputationGroupId) -> f32 {
        let mut reputation = 1.0f32;
        if affiliation != ReputationGroupId::none() {
            let mut object_reputation = 0;
            let mut faction = ReputationGroupId::default();
            SpaceObjects::get_reputation(object_id, &mut object_reputation);
            Reputations::get_affiliation(object_reputation, &mut faction);
            if faction != ReputationGroupId::none() {
                Reputations::get_reputation_group_other_feelings(
                    faction,
                    affiliation,
                    &mut reputation,
                );
            }
        }
        reputation
    }
}
