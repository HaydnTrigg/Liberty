use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::NpcDirectives;
use crate::content::bases::BaseInfo;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::directives::npc_goto_directive_of;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::space::RoutePlanning;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct RouteBehaviorBase {
    pub base: MetaBehaviorBase,
    pub home: Cell<ObjectId>,
    pub destination: Cell<ObjectId>,
    pub home_base: RefCell<Option<Rc<BaseInfo>>>,
    pub destination_base: RefCell<Option<Rc<BaseInfo>>>,
}

impl RouteBehaviorBase {
    pub const MAX_TRADE_DISTANCE: f32 = 10000.0;
    pub const MAX_TRADE_DISTANCE_SQUARED: f32 = 100000000.0;
    pub const APPROACH_MARGIN: f32 = 3000.0;
    pub fn new(parameters: &Rc<MetaBehaviorParameters>) -> Self {
        let info: Rc<dyn MetaBehaviorInfo> = parameters.clone();
        let mut home = ObjectId::default();
        let mut destination = ObjectId::default();
        let mut home_base = None;
        let mut destination_base = None;
        parameters.get_route(
            &mut home,
            &mut destination,
            &mut home_base,
            &mut destination_base,
        );
        Self {
            base: MetaBehaviorBase::new_info(&info),
            home: Cell::new(home),
            destination: Cell::new(destination),
            home_base: RefCell::new(home_base),
            destination_base: RefCell::new(destination_base),
        }
    }
    pub fn new_other(other: &Rc<dyn RouteBehavior>) -> Self {
        let behavior: Rc<dyn MetaBehavior> = other.clone();
        let other = other.route_behavior_base();
        Self {
            base: MetaBehaviorBase::new(&behavior),
            home: Cell::new(other.home.get()),
            destination: Cell::new(other.destination.get()),
            home_base: RefCell::new(other.home_base.borrow().clone()),
            destination_base: RefCell::new(other.destination_base.borrow().clone()),
        }
    }
}

pub trait RouteBehavior: MetaBehavior {
    fn route_behavior_base(&self) -> &RouteBehaviorBase;
    fn route_behavior_rc(&self) -> Rc<dyn RouteBehavior>;
    fn get_waypoints_left(&self) -> i32 {
        route_behavior_get_waypoints_left(self)
    }
    fn reverse_route(&self) {
        route_behavior_everse_route(self)
    }
    fn dock(&self) {
        route_behavior_dock(self)
    }
    fn launch(&self) {
        route_behavior_launch(self)
    }
    fn wait(&self) {
        route_behavior_wait(self)
    }
}

pub fn route_behavior_eset<This: RouteBehavior + ?Sized>(_this: &This) {}

pub fn route_behavior_get_waypoints_left<This: RouteBehavior + ?Sized>(_this: &This) -> i32 {
    0
}

pub fn route_behavior_everse_route<This: RouteBehavior + ?Sized>(this: &This) {
    let base = this.route_behavior_base();
    let home = base.home.get();
    base.home.set(base.destination.get());
    base.destination.set(home);
    base.home_base.swap(&base.destination_base);
}

pub fn route_behavior_get_route<This: RouteBehavior + ?Sized>(
    this: &This,
    home: &mut ObjectId,
    destination: &mut ObjectId,
    home_base: &mut Option<Rc<BaseInfo>>,
    destination_base: &mut Option<Rc<BaseInfo>>,
) {
    let base = this.route_behavior_base();
    *home = base.home.get();
    *destination = base.destination.get();
    *home_base = base.home_base.borrow().clone();
    *destination_base = base.destination_base.borrow().clone();
}

fn route_behavior_restart_with<This: RouteBehavior + ?Sized>(
    this: &This,
    directive: Rc<dyn NpcDirective>,
) {
    this.required_owner().cancel_directives();
    this.required_owner().add_directive(&directive);
    this.required_owner().restart_directives();
}

pub fn route_behavior_dock<This: RouteBehavior + ?Sized>(this: &This) {
    let directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_dock_directive_directive_priority(NpcDirectiveType::Dock, ShipAiDirectivePriority::MayFight);
    directive.set_target(
        this.route_behavior_base().destination.get(),
        ObjectId::none(),
    );
    route_behavior_restart_with(this, directive);
}

pub fn route_behavior_launch<This: RouteBehavior + ?Sized>(this: &This) {
    let directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_launch_directive_directive_priority(NpcDirectiveType::Launch, ShipAiDirectivePriority::MayFight);
    route_behavior_restart_with(this, directive);
}

pub fn route_behavior_wait<This: RouteBehavior + ?Sized>(this: &This) {
    let directive = NpcDirectiveBase::create_with_priority(
        NpcDirectiveType::Delay,
        ShipAiDirectivePriority::MayFight,
    );
    let seconds = GameRandom::next_minimum_limit(20, 31) as u32;
    directive.set_delay(seconds as f32);
    route_behavior_restart_with(this, directive);
}

pub fn route_behavior_get_destination<This: RouteBehavior + ?Sized>(
    this: &This,
    kind: &mut FleeDestinationType,
    position: &mut Vector,
    object_id: &mut ObjectId,
    radius: &mut f32,
) -> bool {
    let base = this.route_behavior_base();
    if base.home.get() == ObjectId::none() || base.destination.get() == ObjectId::none() {
        return false;
    }

    let mut home_position = Vector::default();
    let mut orientation = Matrix3::default();
    SpaceObjects::get_location_orientation(base.home.get(), &mut home_position, &mut orientation);
    let home_distance = (this.required_owner().get_position() - home_position).magnitude_squared();

    let mut destination_position = Vector::default();
    SpaceObjects::get_location_orientation(
        base.destination.get(),
        &mut destination_position,
        &mut orientation,
    );
    let destination_distance =
        (this.required_owner().get_position() - destination_position).magnitude_squared();

    let directives = DirectiveList::new();
    const RANGE: f32 = 2500.0;
    if home_distance < destination_distance {
        RoutePlanning::plan_route(
            &this.required_owner().required_system(),
            this.required_owner().get_position(),
            home_position,
            &directives,
            RANGE,
        );
        this.reverse_route();
    } else {
        RoutePlanning::plan_route(
            &this.required_owner().required_system(),
            this.required_owner().get_position(),
            destination_position,
            &directives,
            RANGE,
        );
    }

    let first = directives.base.borrow().first().cloned();
    let Some(first) = first else {
        return false;
    };
    match first.get_directive_type() {
        NpcDirectiveType::Dock => {
            if let Ok(dock) = (first as Rc<dyn Any>).downcast::<NpcDockDirective>() {
                *kind = FleeDestinationType::Dock;
                *object_id = dock.operation.target.get();
                return true;
            }
        }
        NpcDirectiveType::GotoPosition => {
            *kind = FleeDestinationType::Position;
            *position = npc_goto_directive_of(&first)
                .expect("Specified cast is not valid.")
                .npc_goto_directive_base()
                .operation
                .position
                .get();
            *radius = 2000.0;
            return true;
        }
        _ => {}
    }
    false
}
