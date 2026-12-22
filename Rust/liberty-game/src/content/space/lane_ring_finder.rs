use crate::GameRandom;
use crate::common::ObjectId;
use crate::content::PathDirection;
use crate::content::SystemZone;
use crate::content::TradeLaneRing;
use crate::content::TradeLaneRings;
use crate::content::VectorSet;
use crate::content::space::SpawnLocation;
use crate::content::space::SpawnZoneKind;
use crate::content::systems::SystemInfo;
use crate::server::space::SpaceObjects;
use crate::server::space::Zones;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cmp::Ordering;
use std::rc::Rc;

pub struct LaneRingFinder;

impl LaneRingFinder {
    pub const MIN_LANE_SPAWN_DISTANCE: f32 = 5000.0;
    pub const LANE_SPAWN_RANGE: f32 = 5000.0;
    pub const PLAYER_NEAR_RANGE: f32 = 4000.0;
    pub const PLAYER_VIEW_ANGLE: f32 = 70.0;
    pub const LANE_SHIP_GAP: f32 = 15000.0;
    pub const LANE_IDLE_TIME: f32 = 7.0;
    pub const LANE_SPAWN_OFFSET: f32 = 255.0;
    pub fn find_nearest_lane_ring(system: &Rc<SystemInfo>, position: Vector) -> Rc<TradeLaneRing> {
        let lanes = system.get_trade_lanes();
        let nearest = TradeLaneRing::new();
        let mut nearest_distance = -1.0f32;
        for lane in &lanes {
            let rings = lane.rings.base.borrow().clone();
            let ring = Self::find_nearest_ring(position, &rings, None);
            let distance = (ring.position.get() - position).magnitude_squared();
            if nearest_distance == -1.0 || distance < nearest_distance {
                nearest_distance = distance;
                nearest.copy_from(&ring);
            }
        }
        nearest
    }
    pub fn find_nearest_lane_end(system: &Rc<SystemInfo>, position: Vector) -> Rc<TradeLaneRing> {
        let lanes = system.get_trade_lanes();
        let nearest = TradeLaneRing::new();
        let mut nearest_distance = -1.0f32;
        for lane in &lanes {
            let (first, last) = {
                let rings = lane.rings.base.borrow();
                (rings[0].clone(), rings[rings.len() - 1].clone())
            };
            let first_distance = (first.position.get() - position).magnitude_squared();
            let last_distance = (last.position.get() - position).magnitude_squared();
            if nearest_distance == -1.0 || first_distance < nearest_distance {
                nearest_distance = first_distance;
                nearest.copy_from(&first);
            }
            if last_distance < nearest_distance {
                nearest_distance = last_distance;
                nearest.copy_from(&last);
            }
        }
        nearest
    }
    pub fn find_nearest_ring(
        position: Vector,
        rings: &[Rc<TradeLaneRing>],
        destination: Option<Vector>,
    ) -> Rc<TradeLaneRing> {
        let nearest = TradeLaneRing::new();
        let mut nearest_distance = -1.0f32;
        let between = TradeLaneRing::new();
        let mut between_distance = -1.0f32;
        for ring in rings {
            let distance = (ring.position.get() - position).magnitude_squared();
            if distance < nearest_distance || nearest_distance == -1.0 {
                nearest.copy_from(ring);
                nearest_distance = distance;
            }
            if let Some(target) = destination {
                let mut normal = ring.transform.get().orientation * Vector::new(0.0, 0.0, -1.0);
                let length = normal.magnitude();
                normal.x /= length;
                normal.y /= length;
                normal.z /= length;
                let plane = -Vector::dot(normal, ring.position.get());
                if (Vector::dot(normal, target) + plane) * (Vector::dot(normal, position) + plane)
                    < 0.0
                    && (distance < between_distance || between_distance == -1.0)
                {
                    between.copy_from(ring);
                    between_distance = distance;
                }
            }
        }
        if destination.is_some() && between.ring.get().is_valid() {
            nearest.copy_from(&between);
        }
        nearest
    }
    pub fn get_lane_of_ring(system: &Rc<SystemInfo>, ring: ObjectId, lane: &Rc<TradeLaneRings>) {
        let lanes = system.get_trade_lanes();
        for trade_lane in &lanes {
            let found = trade_lane
                .rings
                .base
                .borrow()
                .iter()
                .any(|lane_ring| lane_ring.ring.get() == ring);
            if found {
                lane.copy_from(&trade_lane.rings);
                return;
            }
        }
    }
    pub fn get_lane_ring(system: &Rc<SystemInfo>, ring: ObjectId, result: &Rc<TradeLaneRing>) {
        let lane = TradeLaneRings::new();
        Self::get_lane_of_ring(system, ring, &lane);
        let rings = lane.base.borrow().clone();
        for lane_ring in &rings {
            if lane_ring.ring.get() == ring {
                result.copy_from(lane_ring);
                break;
            }
        }
    }
    pub fn find_lane_spawn(
        system: &Rc<SystemInfo>,
        zone: Option<&Rc<SystemZone>>,
        spawn: &Rc<SpawnLocation>,
        entry: &mut ObjectId,
        exit: &mut ObjectId,
        placement: &mut Transform,
        distance_behind_ring: f32,
    ) {
        let found = VectorSet::<Rc<TradeLaneRings>>::new();
        *entry = ObjectId::none();
        let reverse = match zone {
            Some(zone) => zone.is_trade_lane.get() && spawn.zone_kind == SpawnZoneKind::Zone,
            None => false,
        };
        system.find_lane_rings(
            spawn.transform.get().translation,
            Self::LANE_SPAWN_RANGE,
            &found,
        );
        let mut lanes = found.base.borrow().clone();
        if reverse && let Some(zone) = zone {
            lanes.retain(|lane| {
                Zones::classify_point(zone.zone, lane.base.borrow()[0].position.get())
                    .partial_cmp(&1.0)
                    .is_none_or(Ordering::is_le)
            });
        }
        if lanes.is_empty() {
            return;
        }
        loop {
            let mut lane_index = GameRandom::element_index(&lanes);
            let mut entry_index: u32 = 0;
            let mut exit_index: i32 = 0;
            while lane_index != -1 {
                let rings = lanes[lane_index as usize].base.borrow().clone();
                if Self::pick_lane_entry(
                    system,
                    &rings,
                    spawn,
                    reverse,
                    &mut entry_index,
                    &mut exit_index,
                ) {
                    break;
                }
                lanes.remove(lane_index as usize);
                lane_index = GameRandom::element_index(&lanes);
            }
            if lane_index == -1 {
                *exit = ObjectId::none();
                *entry = *exit;
                return;
            }
            let lane = lanes[lane_index as usize].base.borrow().clone();
            let mut entry_position = Vector::default();
            let mut entry_orientation = Matrix3::default();
            let mut exit_position = Vector::default();
            let mut exit_orientation = Matrix3::default();
            SpaceObjects::get_location_orientation(
                lane[entry_index as usize].ring.get(),
                &mut entry_position,
                &mut entry_orientation,
            );
            *entry = lane[entry_index as usize].ring.get();
            SpaceObjects::get_location_orientation(
                lane[exit_index as usize].ring.get(),
                &mut exit_position,
                &mut exit_orientation,
            );
            *exit = lane[exit_index as usize].ring.get();
            let size = lane.len() as i32;
            let entry_ring = entry_index as i32;
            let near_end = (exit_index < entry_ring && (entry_ring == 1 || entry_ring == 2))
                || (exit_index > entry_ring && (entry_ring == size - 2 || entry_ring == size - 3));
            let direction =
                if Vector::dot(exit_position - entry_position, entry_orientation.get_k()) < 0.0 {
                    PathDirection::Forward
                } else {
                    PathDirection::Backward
                };
            let side = if direction == PathDirection::Forward {
                -distance_behind_ring
            } else {
                distance_behind_ring
            };
            let start = entry_position + entry_orientation * Vector::new(0.0, 0.0, side);
            let idle = system.get_lane_idle_time(direction, *entry);
            let mut gap = 0.0f32;
            if (!system.get_nearest_lane_ship(direction, *entry, start, &mut gap)
                || (gap as f64).abs() > Self::LANE_SHIP_GAP as f64)
                && (!near_end || idle >= Self::LANE_IDLE_TIME || idle < 0.0)
            {
                placement.orientation = entry_orientation;
                if direction == PathDirection::Forward {
                    placement.translation = entry_position
                        + entry_orientation * Vector::new(0.0, Self::LANE_SPAWN_OFFSET, side);
                } else {
                    let i = placement.orientation.get_i();
                    placement.orientation.set_i(-i);
                    let k = placement.orientation.get_k();
                    placement.orientation.set_k(-k);
                    placement.translation = entry_position
                        + entry_orientation * Vector::new(0.0, -Self::LANE_SPAWN_OFFSET, side);
                }
                return;
            }
            lanes.remove(lane_index as usize);
        }
    }
    pub fn find_ring_away(
        lane: &[Rc<TradeLaneRing>],
        index: u32,
        direction: PathDirection,
        position: Vector,
        found: &mut u32,
        previous: &mut i32,
    ) -> bool {
        let mut index = index;
        let step = direction.0 as u32;
        while index < lane.len() as u32 {
            if ((direction == PathDirection::Forward && index > 0)
                || (direction == PathDirection::Backward && index < (lane.len() as i32 - 1) as u32))
                && (lane[index as usize].position.get() - position).magnitude()
                    > Self::MIN_LANE_SPAWN_DISTANCE
            {
                *found = index;
                *previous = found.wrapping_sub(step) as i32;
                return true;
            }
            index = index.wrapping_add(step);
        }
        *found = u32::MAX;
        *previous = -1;
        false
    }
    pub fn is_hidden_from_players(system: &Rc<SystemInfo>, position: Vector) -> bool {
        let mut nearest = 0.0;
        !(system.is_near_player(position, Self::PLAYER_NEAR_RANGE, &mut nearest)
            || system.is_seen_by_player(position, Self::PLAYER_NEAR_RANGE, Self::PLAYER_VIEW_ANGLE)
            || system.is_near_player_lane_end(position, Self::PLAYER_NEAR_RANGE))
    }
    pub fn pick_lane_entry(
        system: &Rc<SystemInfo>,
        lane: &[Rc<TradeLaneRing>],
        spawn: &Rc<SpawnLocation>,
        reverse: bool,
        entry: &mut u32,
        exit: &mut i32,
    ) -> bool {
        let origin = spawn.transform.get().translation;
        let mut nearest_distance = -1.0f32;
        let mut nearest: i32 = -1;
        let mut index = 0;
        while index < lane.len() {
            let distance = (origin - lane[index].position.get()).magnitude_squared();
            if nearest_distance == -1.0 || nearest_distance > distance {
                nearest = index as i32;
                nearest_distance = distance;
            } else if nearest_distance < distance {
                break;
            }
            index += 1;
        }
        let last = lane.len() as i32 - 1;
        let reversed =
            spawn.zone_kind != SpawnZoneKind::Zone || (reverse && nearest != 0 && nearest != last);
        if nearest == 0 {
            return Self::find_ring_away(lane, 0, PathDirection::Forward, origin, entry, exit)
                && reversed == Self::is_hidden_from_players(system, lane[0].position.get());
        }
        if nearest == last {
            return Self::find_ring_away(
                lane,
                nearest as u32,
                PathDirection::Backward,
                origin,
                entry,
                exit,
            ) && reversed
                == Self::is_hidden_from_players(system, lane[lane.len() - 1].position.get());
        }
        let direction = if GameRandom::index(2) == 1 {
            PathDirection::Forward
        } else {
            PathDirection::Backward
        };
        if !Self::find_ring_away(lane, nearest as u32, direction, origin, entry, exit)
            && !Self::find_ring_away(
                lane,
                nearest as u32,
                PathDirection(direction.0.wrapping_neg()),
                origin,
                entry,
                exit,
            )
        {
            return false;
        }
        let end = if *exit > *entry as i32 {
            lane[lane.len() - 1].position.get()
        } else {
            lane[0].position.get()
        };
        reversed == Self::is_hidden_from_players(system, end)
    }
}
