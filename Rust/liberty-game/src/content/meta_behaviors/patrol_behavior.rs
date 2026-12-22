use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::BehaviorTask;
use crate::content::BehaviorTaskStatus;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::IReferenceCounted;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::bases::BaseInfo;
use crate::content::docking::DockRequests;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::PathTask;
use crate::content::meta_behaviors::PatrolState;
use crate::content::meta_behaviors::RouteBehavior;
use crate::content::meta_behaviors::RouteBehaviorBase;
use crate::content::meta_behaviors::ScanTask;
use crate::content::space::ShipQueue;
use crate::server::ControllerMessage;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PatrolBehavior {
    pub this: Weak<Self>,
    pub base: RouteBehaviorBase,
    pub underway: Cell<bool>,
    pub scan_enabled: Cell<bool>,
    pub state: Cell<PatrolState>,
    pub path: Rc<PathTask>,
    pub scan: Rc<ScanTask>,
}

impl PatrolBehavior {
    pub fn new(parameters: &Rc<MetaBehaviorParameters>) -> Rc<Self> {
        let base = RouteBehaviorBase::new(parameters);
        let path = PathTask::new(parameters);
        let owner = parameters.base.owner.borrow().clone();
        let scan = ScanTask::new(owner.as_ref());
        let behavior = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            underway: Cell::new(true),
            scan_enabled: Cell::new(true),
            state: Cell::new(PatrolState::default()),
            path,
            scan,
        });
        ShipQueue::add_guided_ship(behavior.base.base.owner().as_ref());
        behavior
    }
    pub fn new_patrol_behavior(other: &Rc<PatrolBehavior>) -> Rc<Self> {
        let route: Rc<dyn RouteBehavior> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RouteBehaviorBase::new_other(&route),
            underway: Cell::new(other.underway.get()),
            scan_enabled: Cell::new(other.scan_enabled.get()),
            state: Cell::new(other.state.get()),
            path: PathTask::duplicate(&other.path),
            scan: ScanTask::duplicate(&other.scan),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn scan_active(&self) -> bool {
        if self.scan_enabled.get() {
            self.underway.get()
        } else {
            false
        }
    }
    pub fn duplicate(&self) -> Rc<PatrolBehavior> {
        PatrolBehavior::new_patrol_behavior(&self.rc())
    }
}

impl MetaBehavior for PatrolBehavior {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        Some(PatrolBehavior::duplicate(self))
    }
    fn apply(&self) {
        let mut done = false;

        while !done {
            match self.state.get() {
                PatrolState::Start => {
                    self.state.set(PatrolState::FlyingPath);
                }
                PatrolState::FlyingPath => {
                    let directives = DirectiveList::new();
                    if self.path.update(&directives) == BehaviorTaskStatus::Done {
                        self.state.set(PatrolState::Dock);
                    } else {
                        self.required_owner()
                            .set_directives(&directives, ShipAiDirectivePriority::HoldFire);
                        done = true;
                    }
                }
                PatrolState::Scanning => {
                    let directives = DirectiveList::new();
                    if self.scan.update(&directives) == BehaviorTaskStatus::Running {
                        if !directives.base.borrow().is_empty() {
                            self.required_owner()
                                .set_directives(&directives, ShipAiDirectivePriority::HoldFire);
                        }
                        done = true;
                    } else {
                        self.state.set(PatrolState::FlyingPath);
                    }
                }
                PatrolState::Dock => {
                    self.underway.set(false);
                    self.scan.set_enabled(self.scan_active());
                    self.dock();
                    self.state.set(PatrolState::Docking);
                    done = true;
                }
                PatrolState::Docking => {
                    let mut target = ObjectId::none();
                    let mut index = 0u32;
                    if !DockRequests::find_dock_reservation(
                        self.required_owner().get_id(),
                        &mut target,
                        &mut index,
                    ) {
                        self.reverse_route();
                        self.state.set(PatrolState::FlyingPath);
                    } else {
                        self.wait();
                        self.state.set(PatrolState::Launch);
                        done = true;
                    }
                }
                PatrolState::Launch => {
                    self.launch();
                    self.reverse_route();

                    let mut points: Vec<i32> = Vec::new();
                    self.path
                        .required_path()
                        .get_object_points(self.base.destination.get(), &mut points);
                    let count = points.len() as i32;
                    self.path.turn(if count != 0 {
                        points[GameRandom::next(count) as usize]
                    } else {
                        self.path.end_point_index.get()
                    });

                    self.state.set(PatrolState::FlyingPath);
                    self.underway.set(true);
                    self.scan.set_enabled(self.scan_active());
                    done = true;
                }
            }
        }
    }
    fn reset(&self) {
        self.state.set(PatrolState::Start);
    }
    fn directive_event(&self) {
        self.apply();
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        let status = self.scan.get_status();
        let result = self.scan.handle_event(message);

        if result == BehaviorTaskStatus::Running {
            self.state.set(PatrolState::Scanning);
            self.apply();
        } else if status != result {
            self.state.set(PatrolState::FlyingPath);
            self.apply();
        }
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        let current = self.base.base.owner();
        if current.is_some() {
            ShipQueue::remove_guided_ship(current.as_ref());
        }
        *self.base.base.owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
        self.path.set_owner(owner.clone());
        self.scan.set_owner(owner);
        let current = self.base.base.owner();
        if current.is_some() {
            ShipQueue::add_guided_ship(current.as_ref());
        }
    }
    fn scan_state_change(&self, scanning: bool) {
        self.scan_enabled.set(scanning);
        self.scan.set_enabled(scanning && self.underway.get());
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        if !self.path.get_destination(kind, position, object_id, radius) {
            *kind = FleeDestinationType::Dock;
            *object_id = self.base.destination.get();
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
        let owner = self.base.base.owner();
        if owner.is_some() {
            ShipQueue::remove_guided_ship(owner.as_ref());
        }
        self.path.delete();
        self.scan.delete();
        crate::content::meta_behaviors::meta_behavior_destruct(self);
    }
}

impl RouteBehavior for PatrolBehavior {
    fn route_behavior_base(&self) -> &RouteBehaviorBase {
        &self.base
    }
    fn route_behavior_rc(&self) -> Rc<dyn RouteBehavior> {
        self.rc()
    }
    fn get_waypoints_left(&self) -> i32 {
        self.path.get_points_left()
    }
}

impl IReferenceCounted for PatrolBehavior {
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
