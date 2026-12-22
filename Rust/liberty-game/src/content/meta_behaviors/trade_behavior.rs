use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::BehaviorTask;
use crate::content::BehaviorTaskStatus;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::GuideWaypoint;
use crate::content::GuideWaypointKind;
use crate::content::IReferenceCounted;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::bases::BaseInfo;
use crate::content::docking::DockRequests;
use crate::content::meta_behaviors::ApproachState;
use crate::content::meta_behaviors::ApproachTask;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::RouteBehavior;
use crate::content::meta_behaviors::RouteBehaviorBase;
use crate::content::meta_behaviors::TradeState;
use crate::content::space::RoutePlanning;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeBehavior {
    pub this: Weak<Self>,
    pub base: RouteBehaviorBase,
    pub state: Cell<TradeState>,
    pub task: Rc<dyn BehaviorTask>,
    pub good: Cell<GoodId>,
    pub wanted_good: Cell<GoodId>,
}

impl TradeBehavior {
    pub fn new(other: &Rc<TradeBehavior>) -> Rc<Self> {
        let route: Rc<dyn RouteBehavior> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RouteBehaviorBase::new_other(&route),
            state: Cell::new(other.state.get()),
            task: other.task.clone_task(),
            good: Cell::new(other.good.get()),
            wanted_good: Cell::new(other.wanted_good.get()),
        })
    }
    pub fn new_parameters(parameters: &Rc<MetaBehaviorParameters>) -> Rc<Self> {
        let base = RouteBehaviorBase::new(parameters);
        let good = parameters.good.get();
        let wanted_good = parameters.wanted_good.get();

        let mut radius = 0.0f32;
        let mut center = Vector::default();
        SpaceObjects::get_radius(base.destination.get(), &mut radius, &mut center);
        let owner = parameters.base.owner.borrow().clone();
        let task: Rc<dyn BehaviorTask> = ApproachTask::new_owner_position_radius(
            owner.as_ref(),
            center,
            radius + RouteBehaviorBase::APPROACH_MARGIN,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            state: Cell::new(TradeState::default()),
            task,
            good: Cell::new(good),
            wanted_good: Cell::new(wanted_good),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_good(&self) -> GoodId {
        self.good.get()
    }
    pub fn get_wanted_good(&self) -> GoodId {
        self.wanted_good.get()
    }
    pub fn duplicate(&self) -> Rc<TradeBehavior> {
        TradeBehavior::new(&self.rc())
    }
}

impl MetaBehavior for TradeBehavior {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        Some(TradeBehavior::duplicate(self))
    }
    fn apply(&self) {
        let mut done = false;

        while !done {
            match self.state.get() {
                TradeState::Approaching => {
                    let steps = DirectiveList::new();
                    if self.task.update(&steps) == BehaviorTaskStatus::Done {
                        self.state.set(TradeState::Dock);
                    } else {
                        self.required_owner()
                            .set_directives(&steps, ShipAiDirectivePriority::HoldFire);
                        done = true;
                    }
                    steps.base.borrow_mut().clear();
                }
                TradeState::Dock => {
                    self.dock();
                    self.state.set(TradeState::Docking);
                    done = true;
                }
                TradeState::Docking => {
                    let mut target = ObjectId::none();
                    let mut index = 0u32;
                    if !DockRequests::find_dock_reservation(
                        self.required_owner().get_id(),
                        &mut target,
                        &mut index,
                    ) {
                        self.reverse_route();
                        self.state.set(TradeState::Approaching);
                    } else {
                        self.wait();
                        self.state.set(TradeState::Launch);
                        done = true;
                    }
                }
                TradeState::Launch => {
                    self.launch();
                    self.reverse_route();
                    self.state.set(TradeState::Approaching);
                    done = true;
                }
            }
        }
    }
    fn reset(&self) {
        self.state.set(TradeState::Approaching);
    }
    fn directive_event(&self) {
        self.apply();
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        *self.base.base.owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
        self.task.set_owner(owner);
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        let mut waypoints: Vec<Rc<GuideWaypoint>> = Vec::new();
        let from = self.required_owner().get_position();
        let mut destination = Vector::default();
        let mut orientation = Matrix3::default();

        SpaceObjects::get_location_orientation(
            self.base.destination.get(),
            &mut destination,
            &mut orientation,
        );
        RoutePlanning::plan_waypoints(
            &self.required_owner().required_system(),
            from,
            destination,
            &mut waypoints,
            1500.0,
        );

        if waypoints.is_empty() || waypoints[0].kind.get() == GuideWaypointKind::StraightFlight {
            *kind = FleeDestinationType::Dock;
            *object_id = self.base.destination.get();
            return true;
        }

        let waypoint = waypoints[0].clone();
        let mut ring = Vector::default();
        let mut ring_orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(
            waypoint.start_ring.get(),
            &mut ring,
            &mut ring_orientation,
        );

        if (ring - from).magnitude_squared() > RouteBehaviorBase::MAX_TRADE_DISTANCE_SQUARED {
            let mut offset = ring - from;
            offset.normalize();
            *position = offset * RouteBehaviorBase::MAX_TRADE_DISTANCE + from;
            *kind = FleeDestinationType::Position;
            *radius = 500.0;
        } else {
            *kind = FleeDestinationType::Dock;
            *object_id = waypoint.start_ring.get();
        }
        true
    }
    fn get_route(
        &self,
        home: &mut ObjectId,
        destination: &mut ObjectId,
        home_base: &mut Option<Rc<BaseInfo>>,
        destination_base: &mut Option<Rc<BaseInfo>>,
    ) {
        crate::content::meta_behaviors::route_behavior_get_route(
            self,
            home,
            destination,
            home_base,
            destination_base,
        )
    }
    fn destruct(&self) {
        self.task.delete();
        crate::content::meta_behaviors::meta_behavior_destruct(self);
    }
}

impl RouteBehavior for TradeBehavior {
    fn route_behavior_base(&self) -> &RouteBehaviorBase {
        &self.base
    }
    fn route_behavior_rc(&self) -> Rc<dyn RouteBehavior> {
        self.rc()
    }
    fn reverse_route(&self) {
        let good = self.good.get();
        self.good.set(self.wanted_good.get());
        self.wanted_good.set(good);
        crate::content::meta_behaviors::route_behavior_everse_route(self);

        let approach = (self.task.clone() as Rc<dyn Any>)
            .downcast::<ApproachTask>()
            .expect("Specified cast is not valid.");
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        let mut radius = 0.0f32;
        let mut center = Vector::default();

        SpaceObjects::get_location_orientation(
            self.base.destination.get(),
            &mut position,
            &mut orientation,
        );
        SpaceObjects::get_radius(self.base.destination.get(), &mut radius, &mut center);
        approach
            .radius
            .set(radius + RouteBehaviorBase::APPROACH_MARGIN);
        approach.position.set(position);
        approach.state.set(ApproachState::Start);
    }
}

impl IReferenceCounted for TradeBehavior {
    fn reference_count(&self) -> i32 {
        crate::content::meta_behaviors::meta_behavior_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::meta_behaviors::meta_behavior_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::meta_behaviors::meta_behavior_delete(self)
    }
}
