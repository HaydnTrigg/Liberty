use crate::common::BehaviorEvent;
use crate::common::EvaluateResult;
use crate::common::IRequestCallback;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FollowerOrder;
use crate::common::ai::LaneStep;
use crate::common::ai::PilotState;
use crate::common::ai::TradelaneEvent;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::server::DockHostResponse;
use crate::server::ShipAiInstantTradelaneDirective;
use crate::server::ShipAiOperation;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct InstantTradeLaneBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub lane_state: Cell<LaneStep>,
    pub ring: RefCell<Option<Rc<dyn SpaceObject>>>,
    pub next_ring: RefCell<Option<Rc<dyn SpaceObject>>>,
    pub in_lane: Cell<bool>,
    pub granted: Cell<bool>,
}

impl InstantTradeLaneBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone()),
            lane_state: Cell::new(LaneStep::Start),
            ring: RefCell::new(None),
            next_ring: RefCell::new(None),
            in_lane: Cell::new(false),
            granted: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cancel_request(&self) {
        if self.granted.get() {
            let id = self.required_ring().get_id();
            self.base.owner().request_cancel(ShipRequest::Lane, id);
            self.granted.set(false);
        }
    }
    fn required_ring(&self) -> Rc<dyn SpaceObject> {
        self.ring
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The behavior has no lane ring."))
    }
}

impl Behavior for InstantTradeLaneBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let mut status = EvaluateResult::Refused;
        if self.in_lane.get() {
            status = EvaluateResult::Allowed;
        }
        let ring = self.ring.borrow().clone();
        if let Some(ring) = ring {
            let mut r#type = ObjectType::None;
            ring.query_object_type(&mut r#type);
            if r#type == ObjectType::TradelaneRing {
                status = EvaluateResult::Allowed;
            }
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        if self.finished() {
            self.base.result.set(BehaviorStatus::Finished);
            return BehaviorStatus::Finished;
        }
        let owner = self.base.owner();
        let mut result = BehaviorStatus::Running;
        match self.lane_state.get() {
            LaneStep::Start => {
                if self.next_ring.borrow().is_none() {
                    let mut start: Option<Rc<dyn ReadOnlySpaceObject>> = None;
                    let mut lane_position = Vector::default();
                    let mut lane_direction = Vector::default();
                    let ring = self
                        .ring
                        .borrow()
                        .clone()
                        .map(|ring| ring as Rc<dyn ReadOnlySpaceObject>);
                    if owner.get_lane_start(
                        ring.as_ref(),
                        &mut start,
                        &mut lane_position,
                        &mut lane_direction,
                    ) != ObjectResult::Ok
                    {
                        self.base.result.set(BehaviorStatus::Failed);
                        return BehaviorStatus::Failed;
                    }
                    *self.next_ring.borrow_mut() = start.map(|start| {
                        start.as_space_object().unwrap_or_else(|| {
                            panic!("Unable to cast the lane start to SpaceObject.")
                        })
                    });
                }
                self.lane_state.set(LaneStep::Enter);
                self.granted.set(true);
            }
            LaneStep::Enter => {
                let ring = self
                    .ring
                    .borrow()
                    .clone()
                    .map(|ring| ring as Rc<dyn ReadOnlySpaceObject>);
                let next_ring = self
                    .next_ring
                    .borrow()
                    .clone()
                    .map(|ring| ring as Rc<dyn ReadOnlySpaceObject>);
                if owner.go_tradelane(ring.as_ref(), next_ring.as_ref(), true) == ObjectResult::Ok {
                    self.base
                        .manager()
                        .notify_followers(Some(&owner), FollowerOrder::Regroup, 0.0);
                    result = BehaviorStatus::Committed;
                    self.in_lane.set(true);
                    self.lane_state.set(LaneStep::InLane);
                } else {
                    self.lane_state.set(LaneStep::Failed);
                }
            }
            LaneStep::Failed | LaneStep::Left => {
                self.set_finished(true);
                self.deactivate();
                self.base
                    .manager()
                    .set_behavior_result(BehaviorType::InstantTradeLane);
                result = BehaviorStatus::Finished;
            }
            LaneStep::InLane => {}
        }
        self.base.result.set(result);
        result
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let lane = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiInstantTradelaneDirective>()
            .unwrap_or_else(|_| {
                panic!("Unable to cast the directive to ShipAi.InstantTradelaneDirective.")
            });
        self.set_finished(false);
        let surroundings = &self.base.pilot.surroundings;
        *self.ring.borrow_mut() = surroundings.find(lane.target.get());
        *self.next_ring.borrow_mut() = surroundings.find(lane.next_ring.get());
        if self.ring.borrow().is_some() {
            self.set_directed(true);
            return true;
        }
        self.set_directed(false);
        false
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        if let Ok(lane_event) = (event.clone() as Rc<dyn Any>).downcast::<TradelaneEvent>() {
            let owner = self.base.owner();
            if !lane_event.enter.get() && owner.get_id() == lane_event.ship.get() {
                self.lane_state.set(LaneStep::Left);
                let ring = self.ring.borrow().clone();
                if let Some(ring) = ring {
                    let id = ring.get_id();
                    owner.request_cancel(ShipRequest::Lane, id);
                }
            }
        }
    }
    fn activate(&self) {
        self.set_avoidance(false);
        self.lane_state.set(LaneStep::Start);
        behavior_activate(self);
        self.base.pilot.thrust().engage_cruise(false);
    }
    fn deactivate(&self) {
        self.granted.set(false);
        self.set_finished(true);
        if self.in_lane.get() {
            self.in_lane.set(false);
            let owner = self.base.owner();
            let owner_object: &dyn ReadOnlySpaceObject = &*owner;
            owner_object
                .require_common_object::<Ship>()
                .request_exit_tradelane();
        }
        behavior_deactivate(self);
        *self.ring.borrow_mut() = None;
        self.set_avoidance(false);
    }
}

impl IRequestCallback for InstantTradeLaneBehavior {
    fn dock_response(&self, _type: ShipRequest, _response: DockHostResponse, port: i32) -> bool {
        if port != -1 {
            self.granted.set(true);
            self.lane_state.set(LaneStep::Enter);
            return false;
        }
        self.lane_state.set(LaneStep::Failed);
        self.cancel_request();
        if self.in_lane.get() {
            self.in_lane.set(false);
            self.lane_state.set(LaneStep::Failed);
        }
        false
    }
}
