use crate::common::ObjectId;
use crate::content::GuideWaypoint;
use crate::content::GuideWaypointKind;
use crate::content::TradeLaneRing;
use crate::content::TradeLaneRings;
use crate::content::space::LaneRingFinder;
use crate::content::space::RoutePlanning;
use crate::content::systems::SystemInfo;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoutePlanner {
    pub this: Weak<Self>,
    pub routes: RefCell<Vec<Vec<Rc<GuideWaypoint>>>>,
    pub legs: RefCell<Vec<Rc<GuideWaypoint>>>,
    pub start: Vector,
    pub end: Vector,
}

impl RoutePlanner {
    pub fn new(origin: Vector, destination: Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            routes: RefCell::new(Default::default()),
            legs: RefCell::new(Default::default()),
            start: origin,
            end: destination,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn start_routes(&self, system: &Rc<SystemInfo>) -> bool {
        let lanes = system.get_trade_lanes();
        for lane in &lanes {
            let leg = GuideWaypoint::new();
            leg.kind.set(GuideWaypointKind::TradeLane);
            let rings = lane.rings.base.borrow();
            leg.start_ring.set(if !rings.is_empty() {
                rings[0].ring.get()
            } else {
                ObjectId::none()
            });
            leg.end_ring.set(if !rings.is_empty() {
                rings[rings.len() - 1].ring.get()
            } else {
                ObjectId::none()
            });
            leg.start.set(lane.start.get());
            leg.end.set(lane.end.get());
            self.legs.borrow_mut().push(leg);
        }
        if !self.routes.borrow().is_empty() {
            return true;
        }
        let first = LaneRingFinder::find_nearest_lane_ring(system, self.start);
        let last = TradeLaneRing::new();
        if !self.get_lane_end(system, &first, self.end, &last) {
            return false;
        }
        let mut position = Vector::default();
        let mut index = 0;
        while index < self.legs.borrow().len() {
            let leg = self.legs.borrow()[index].clone();
            if last.ring.get() == leg.start_ring.get() {
                position = leg.end.get();
                self.routes
                    .borrow_mut()
                    .push(vec![RoutePlanning::reversed(&leg)]);
                self.legs.borrow_mut().remove(index);
                break;
            }
            if last.ring.get() == leg.end_ring.get() {
                position = leg.start.get();
                self.routes
                    .borrow_mut()
                    .push(vec![GuideWaypoint::duplicate(&leg)]);
                self.legs.borrow_mut().remove(index);
                break;
            }
            index += 1;
        }
        if self.routes.borrow().is_empty() {
            return false;
        }
        let legs = self.legs.borrow().clone();
        let mut kept = Vec::with_capacity(legs.len());
        for leg in legs {
            if (position - leg.start.get()).magnitude_squared()
                < RoutePlanning::LANE_END_RANGE_SQUARED
            {
                self.routes
                    .borrow_mut()
                    .push(vec![GuideWaypoint::duplicate(&leg)]);
                continue;
            }
            if (position - leg.end.get()).magnitude_squared()
                < RoutePlanning::LANE_END_RANGE_SQUARED
            {
                self.routes
                    .borrow_mut()
                    .push(vec![RoutePlanning::reversed(&leg)]);
                continue;
            }
            kept.push(leg);
        }
        *self.legs.borrow_mut() = kept;
        true
    }
    pub fn pick_route(&self, system: &Rc<SystemInfo>, ring: &Rc<TradeLaneRing>) {
        let mut best = -1.0f32;
        let routes = self.routes.borrow().clone();
        for route in &routes {
            let mut cost = 0.0f32;
            for waypoint in route {
                cost += ((waypoint.start.get() - self.start).magnitude_squared()
                    + (waypoint.start.get() - self.end).magnitude_squared())
                    + ((waypoint.end.get() - self.start).magnitude_squared()
                        + (waypoint.end.get() - self.end).magnitude_squared());
            }
            if cost < best || best < 0.0 {
                best = cost;
                LaneRingFinder::get_lane_ring(system, route[route.len() - 1].end_ring.get(), ring);
            }
        }
    }
    pub fn get_lane_end(
        &self,
        system: &Rc<SystemInfo>,
        ring: &Rc<TradeLaneRing>,
        position: Vector,
        lane_end: &Rc<TradeLaneRing>,
    ) -> bool {
        let lane = TradeLaneRings::new();
        LaneRingFinder::get_lane_of_ring(system, ring.ring.get(), &lane);
        if lane.base.borrow().is_empty() {
            lane_end.position.set(Vector::new(0.0, 0.0, 0.0));
            lane_end.ring.set(ObjectId::none());
            return false;
        }
        let (first, last) = {
            let rings = lane.base.borrow();
            (rings[0].clone(), rings[rings.len() - 1].clone())
        };
        if first.ring.get() != ring.ring.get()
            && (last.ring.get() == ring.ring.get()
                || (first.position.get() - position).magnitude_squared()
                    < (last.position.get() - position).magnitude_squared())
        {
            lane_end.copy_from(&first);
        } else {
            lane_end.copy_from(&last);
        }
        true
    }
    pub fn get_cost(&self, system: &Rc<SystemInfo>, route: &[Rc<GuideWaypoint>]) -> f32 {
        let mut cost = 0.0f32;
        for (index, waypoint) in route.iter().enumerate() {
            if index == 0 {
                let lane = TradeLaneRings::new();
                LaneRingFinder::get_lane_of_ring(system, waypoint.start_ring.get(), &lane);
                if !lane.base.borrow().is_empty() {
                    let rings = lane.base.borrow().clone();
                    let nearest =
                        LaneRingFinder::find_nearest_ring(self.start, &rings, Some(self.end));
                    cost += (nearest.position.get() - self.start).magnitude()
                        / RoutePlanning::CRUISE_SPEED;
                }
            }
            if waypoint.kind.get() == GuideWaypointKind::StraightFlight {
                cost += (waypoint.start.get() - waypoint.end.get()).magnitude()
                    / RoutePlanning::CRUISE_SPEED;
            } else {
                cost += (waypoint.start.get() - waypoint.end.get()).magnitude()
                    / RoutePlanning::LANE_SPEED;
            }
        }
        cost
    }
    pub fn extend(&self, ring: &Rc<TradeLaneRing>) {
        let mut route = Vec::new();
        self.get_route(ring, &mut route, true);
        let legs = self.legs.borrow().clone();
        for leg in &legs {
            if (leg.start.get() - ring.position.get()).magnitude_squared()
                <= RoutePlanning::LANE_END_RANGE_SQUARED
            {
                let mut extended = RoutePlanning::clone_waypoints(&route);
                extended.push(GuideWaypoint::duplicate(leg));
                self.routes.borrow_mut().push(extended);
            } else if (leg.end.get() - ring.position.get()).magnitude_squared()
                <= RoutePlanning::LANE_END_RANGE_SQUARED
            {
                let mut extended = RoutePlanning::clone_waypoints(&route);
                extended.push(RoutePlanning::reversed(leg));
                self.routes.borrow_mut().push(extended);
            }
        }
    }
    pub fn get_route(
        &self,
        ring: &Rc<TradeLaneRing>,
        route: &mut Vec<Rc<GuideWaypoint>>,
        remove: bool,
    ) {
        let count = self.routes.borrow().len();
        for index in 0..count {
            let candidate = self.routes.borrow()[index].clone();
            if candidate[candidate.len() - 1].end_ring.get() == ring.ring.get() {
                route.clear();
                route.extend(RoutePlanning::clone_waypoints(&candidate));
                if remove {
                    self.routes.borrow_mut().remove(index);
                }
                return;
            }
        }
    }
    pub fn remove_lane(&self, ring: ObjectId) {
        let index = self
            .legs
            .borrow()
            .iter()
            .position(|leg| leg.end_ring.get() == ring);
        if let Some(index) = index {
            self.legs.borrow_mut().remove(index);
        }
    }
}
