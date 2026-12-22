use crate::common::ObjectId;
use crate::content::DirectiveList;
use crate::content::GuideWaypoint;
use crate::content::GuideWaypointKind;
use crate::content::TradeLaneRing;
use crate::content::TradeLaneRings;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::space::LaneRingFinder;
use crate::content::space::RoutePlanner;
use crate::content::systems::SystemInfo;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;

pub struct RoutePlanning;

impl RoutePlanning {
    pub const CRUISE_SPEED: f32 = 300.0;
    pub const LANE_SPEED: f32 = 2500.0;
    pub const LANE_END_RANGE_SQUARED: f32 = 121000000.0;
    pub fn plan_waypoints(
        system: &Rc<SystemInfo>,
        origin: Vector,
        destination: Vector,
        waypoints: &mut Vec<Rc<GuideWaypoint>>,
        radius: f32,
    ) -> bool {
        let target = LaneRingFinder::find_nearest_lane_end(system, destination);
        let planner = RoutePlanner::new(origin, destination);
        if !planner.start_routes(system) {
            return Self::straight_route(origin, destination, radius, waypoints);
        }
        let current = TradeLaneRing::new();
        planner.pick_route(system, &current);
        planner.remove_lane(current.ring.get());
        let mut arrived = (current.position.get() - target.position.get()).magnitude_squared()
            <= Self::LANE_END_RANGE_SQUARED;
        while current.ring.get() != target.ring.get()
            && !planner.routes.borrow().is_empty()
            && !arrived
        {
            planner.extend(&current);
            planner.pick_route(system, &current);
            planner.remove_lane(current.ring.get());
            arrived = (current.position.get() - target.position.get()).magnitude_squared()
                <= Self::LANE_END_RANGE_SQUARED;
        }
        planner.get_route(&current, waypoints, false);
        waypoints.push(GuideWaypoint::new_start_end(
            current.position.get(),
            destination,
        ));
        if planner.get_cost(system, waypoints)
            > (origin - destination).magnitude() / Self::CRUISE_SPEED
        {
            return Self::straight_route(origin, destination, radius, waypoints);
        }
        if !waypoints.is_empty() {
            let first = waypoints[0].clone();
            let rings = TradeLaneRings::new();
            LaneRingFinder::get_lane_of_ring(system, first.start_ring.get(), &rings);
            let ring_list = rings.base.borrow().clone();
            let nearest =
                LaneRingFinder::find_nearest_ring(origin, &ring_list, Some(first.end.get()));
            first.start_ring.set(nearest.ring.get());
            first.start.set(nearest.position.get());
            if first.start_ring.get() == first.end_ring.get() {
                waypoints.remove(0);
                if waypoints.is_empty() {
                    waypoints.push(GuideWaypoint::new_start_end(origin, destination));
                }
            }
        }
        true
    }
    pub fn find_player_path(
        system: &Rc<SystemInfo>,
        origin: Vector,
        destination: Vector,
        path: &mut Vec<Rc<GuideWaypoint>>,
        radius: f32,
    ) -> bool {
        let found = Self::plan_waypoints(system, origin, destination, path, radius);
        if !found {
            path.clear();
            path.push(GuideWaypoint::new_start_end(origin, destination));
        }
        found
    }
    pub fn plan_route(
        system: &Rc<SystemInfo>,
        origin: Vector,
        destination: Vector,
        directives: &Rc<DirectiveList>,
        radius: f32,
    ) {
        let mut waypoints = Vec::new();
        Self::plan_waypoints(system, origin, destination, &mut waypoints, radius);
        for waypoint in &waypoints {
            if waypoint.kind.get() == GuideWaypointKind::TradeLane {
                let directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_dock_directive_directive_priority(NpcDirectiveType::Dock, ShipAiDirectivePriority::MayFight);
                directive.set_target(waypoint.start_ring.get(), waypoint.end_ring.get());
                directives.base.borrow_mut().push(directive);
            } else if waypoint.kind.get() == GuideWaypointKind::StraightFlight {
                let directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, ShipAiDirectivePriority::MayFight);
                directive.set_target_vector_f32_f32_object_id_bool_bool(
                    waypoint.end.get(),
                    radius,
                    -1.0,
                    ObjectId::none(),
                    false,
                    false,
                );
                directives.base.borrow_mut().push(directive);
            }
        }
    }
    pub fn clone_waypoints(route: &[Rc<GuideWaypoint>]) -> Vec<Rc<GuideWaypoint>> {
        route
            .iter()
            .map(|waypoint| GuideWaypoint::duplicate(waypoint))
            .collect()
    }
    pub fn reversed(leg: &Rc<GuideWaypoint>) -> Rc<GuideWaypoint> {
        let reverse = GuideWaypoint::new();
        reverse.kind.set(GuideWaypointKind::TradeLane);
        reverse.start_ring.set(leg.end_ring.get());
        reverse.end_ring.set(leg.start_ring.get());
        reverse.start.set(leg.end.get());
        reverse.end.set(leg.start.get());
        reverse
    }
    pub fn straight_route(
        origin: Vector,
        destination: Vector,
        radius: f32,
        waypoints: &mut Vec<Rc<GuideWaypoint>>,
    ) -> bool {
        waypoints.clear();
        if (origin - destination).magnitude_squared() > radius * radius {
            waypoints.push(GuideWaypoint::new_start_end(origin, destination));
            return true;
        }
        false
    }
}
