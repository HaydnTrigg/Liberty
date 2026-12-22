use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use crate::common::ai::CombatState;
use crate::common::ai::FleeDestinationType;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::GuideBehavior;
use crate::content::GuideBehaviorBase;
use crate::content::GuideWaypoint;
use crate::content::GuideWaypointKind;
use crate::content::IReferenceCounted;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::ShipClasses;
use crate::content::comms::GcsLineParts;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::directives::NpcGuideDirective;
use crate::content::messages::CombatStateMessage;
use crate::content::meta_behaviors::GotoGuideDefinition;
use crate::content::meta_behaviors::GuideState;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::meta_behaviors::meta_behavior_destruct;
use crate::content::players::ContentPlayer;
use crate::content::space::LaneRingFinder;
use crate::content::space::RoutePlanning;
use crate::content::space::ShipQueue;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::messages::FormationRequestMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::LaneRequestMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GotoGuideBehaviorBase {
    pub this: Weak<Self>,
    pub base: GuideBehaviorBase,
    pub offset: Vector,
    pub destination: Cell<Vector>,
    pub radius: f32,
    pub target_name: RefCell<String>,
    pub target: Cell<ObjectId>,
    pub lead: bool,
    pub directive: RefCell<Option<Rc<dyn NpcDirective>>>,
    pub state: Cell<GuideState>,
    pub last_state: Cell<GuideState>,
    pub priority: ShipAiDirectivePriority,
    pub waypoints: RefCell<Vec<Rc<GuideWaypoint>>>,
    pub join_point: Cell<Vector>,
    pub time_since_get_going_call: Cell<f32>,
    pub get_going_call_count: Cell<i32>,
    pub attackers: RefCell<Vec<ObjectId>>,
    pub state_changed: Cell<bool>,
    pub node_end_called: Cell<bool>,
}

impl GotoGuideBehaviorBase {
    pub const GUIDE_RANGE: f32 = 1500.0;
    pub const WAYPOINT_RANGE: f32 = 1500.0;
    pub const LANE_ENTRY_RANGE: f32 = 3000.0;
    pub const COMMAND_INTERVAL: f32 = 30.0;
    pub fn new(other: &Rc<dyn GotoGuideBehavior>) -> Self {
        let guide: Rc<dyn GuideBehavior> = other.clone();
        let source = other.goto_guide_behavior_base();
        Self {
            this: Weak::new(),
            base: GuideBehaviorBase::new_other(&guide),
            offset: source.offset,
            destination: Cell::new(source.destination.get()),
            radius: source.radius,
            target_name: RefCell::new(
                NameLimits::cut(Some(&other.target_name()), NameLimits::NICKNAME)
                    .unwrap_or_default(),
            ),
            target: Cell::new(source.target.get()),
            lead: source.lead,
            directive: RefCell::new(source.directive.borrow().clone()),
            state: Cell::new(source.state.get()),
            last_state: Cell::new(source.last_state.get()),
            priority: source.priority,
            waypoints: RefCell::new(
                source
                    .waypoints
                    .borrow()
                    .iter()
                    .map(|waypoint| GuideWaypoint::duplicate(waypoint))
                    .collect(),
            ),
            join_point: Cell::new(source.join_point.get()),
            time_since_get_going_call: Cell::new(source.time_since_get_going_call.get()),
            get_going_call_count: Cell::new(source.get_going_call_count.get()),
            attackers: RefCell::new(source.attackers.borrow().clone()),
            state_changed: Cell::new(source.state_changed.get()),
            node_end_called: Cell::new(source.node_end_called.get()),
        }
    }
    pub fn new_rc(other: &Rc<dyn GotoGuideBehavior>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(other);
            value.this = this.clone();
            value
        })
    }
    pub fn new_definition(definition: &Rc<dyn GotoGuideDefinition>) -> Self {
        let meta_definition: Rc<dyn MetaBehaviorDefinition> = definition.clone();
        let source = definition.goto_guide_definition_base();
        let value = Self {
            this: Weak::new(),
            base: GuideBehaviorBase::new(&meta_definition),
            offset: source.offset.get(),
            destination: Cell::new(source.destination.get()),
            radius: source.radius.get(),
            target_name: RefCell::new(
                NameLimits::cut(Some(&definition.target()), NameLimits::NICKNAME)
                    .unwrap_or_default(),
            ),
            target: Cell::new(ObjectId::none()),
            lead: source.lead.get(),
            directive: RefCell::new(None),
            state: Cell::new(GuideState::Start),
            last_state: Cell::new(GuideState::None),
            priority: source.priority.get(),
            waypoints: RefCell::new(
                source
                    .waypoints
                    .borrow()
                    .iter()
                    .map(|waypoint| GuideWaypoint::duplicate(waypoint))
                    .collect(),
            ),
            join_point: Cell::new(Vector::default()),
            time_since_get_going_call: Cell::new(0.0),
            get_going_call_count: Cell::new(0),
            attackers: RefCell::new(Vec::new()),
            state_changed: Cell::new(false),
            node_end_called: Cell::new(false),
        };

        if let Some(owner) = value.base.base.owner() {
            value.refresh_own();

            if let Some(system) = owner.get_system()
                && value.waypoints.borrow().is_empty()
            {
                Self::plan_guide_waypoints_into(
                    &system,
                    owner.get_position(),
                    value.destination.get(),
                    &value.waypoints,
                );
            }
            ShipQueue::add_guided_ship(Some(&owner));
        }
        value
    }
    pub fn new_definition_rc(definition: &Rc<dyn GotoGuideDefinition>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new_definition(definition);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn plan_guide_waypoints(
        system: &Rc<SystemInfo>,
        origin: Vector,
        destination: Vector,
        waypoints: &mut Vec<Rc<GuideWaypoint>>,
    ) {
        waypoints.clear();
        RoutePlanning::plan_waypoints(system, origin, destination, waypoints, 1000.0);
    }
    pub fn plan_guide_waypoints_into(
        system: &Rc<SystemInfo>,
        origin: Vector,
        destination: Vector,
        waypoints: &RefCell<Vec<Rc<GuideWaypoint>>>,
    ) {
        let mut planned = std::mem::take(&mut *waypoints.borrow_mut());
        Self::plan_guide_waypoints(system, origin, destination, &mut planned);
        *waypoints.borrow_mut() = planned;
    }
    pub fn say_guide_line(owner: &Rc<NpcShip>, target: ObjectId, line: &str) {
        let mut voice = 0;
        SpaceObjects::get_voice_id(owner.get_id(), &mut voice);

        if let Some(system) = owner.get_system() {
            let (found, text) = GcsLineParts::get_line_variant_variant(line, "-", voice);
            if found {
                system.send_comm(
                    owner.get_id(),
                    target,
                    GameApi::get_nickname_id(Some(&text)),
                    CommSpeaker::default(),
                    0.5,
                );
            }
        }
    }
}

pub trait GotoGuideBehavior: GuideBehavior {
    fn goto_guide_behavior_base(&self) -> &GotoGuideBehaviorBase;
    fn goto_guide_behavior_rc(&self) -> Rc<dyn GotoGuideBehavior>;
    fn current_waypoint(&self) -> Rc<GuideWaypoint> {
        let first = self
            .goto_guide_behavior_base()
            .waypoints
            .borrow()
            .first()
            .cloned();
        match first {
            None => GuideWaypoint::new(),
            Some(first) => GuideWaypoint::duplicate(&first),
        }
    }
    fn target_in_group(&self) -> bool {
        let Some(system) = self.required_owner().get_system() else {
            return false;
        };
        let ship = system.find_ship(self.goto_guide_behavior_base().target.get());
        match ship {
            Some(ship) => {
                ship.npc_directives_base().leader.get()
                    == self.required_owner().npc_directives_base().leader.get()
            }
            None => false,
        }
    }
    fn set_state(&self, state: GuideState) {
        let base = self.goto_guide_behavior_base();
        if state == base.state.get() {
            return;
        }
        base.last_state.set(base.state.get());
        base.state.set(state);
        base.state_changed.set(true);
    }
    fn target_name(&self) -> String {
        self.goto_guide_behavior_base().target_name.borrow().clone()
    }
    fn set_target_name(&self, value: String) {
        *self.goto_guide_behavior_base().target_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn clone(&self) -> Rc<dyn GotoGuideBehavior> {
        GotoGuideBehaviorBase::new_rc(&self.goto_guide_behavior_rc())
    }
    fn refresh(&self) {
        goto_guide_behavior_efresh(self)
    }
    fn refresh_own(&self) {
        if self.meta_behavior_base().owner().is_some() {
            let owner = self.required_owner();
            let target = owner
                .required_system()
                .find_object_id(&self.target_name(), owner.npc_directives_base().controller);
            self.goto_guide_behavior_base().target.set(target);
        }
    }
    fn check_target(&self, maneuver: BehaviorType, object_id: ObjectId) -> bool {
        if maneuver != BehaviorType::Dock {
            return self.target_in_group();
        }

        let waypoint = self.current_waypoint();
        let system = self.required_owner().get_system();
        let Some(system) = system.filter(|_| waypoint.kind.get() == GuideWaypointKind::TradeLane)
        else {
            return false;
        };

        let mut rings = Vec::new();
        if system.get_trade_lane(object_id, &mut rings) {
            for ring in &rings {
                if ring.ring.get() == waypoint.start_ring.get()
                    || ring.ring.get() == waypoint.end_ring.get()
                {
                    return true;
                }
            }
        }
        false
    }
    fn find_lane_entry(&self) -> bool {
        let base = self.goto_guide_behavior_base();
        let waypoint = self.current_waypoint();
        if waypoint.kind.get() != GuideWaypointKind::TradeLane {
            return false;
        }

        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(base.target.get(), &mut position, &mut orientation);

        let Some(system) = self.required_owner().get_system() else {
            return false;
        };

        let mut rings = Vec::new();
        if !system.get_trade_lane(waypoint.start_ring.get(), &mut rings) {
            return false;
        }

        let ring = LaneRingFinder::find_nearest_ring(position, &rings, None);
        if (position - ring.position.get()).magnitude_squared()
            < GotoGuideBehaviorBase::LANE_ENTRY_RANGE * GotoGuideBehaviorBase::LANE_ENTRY_RANGE
        {
            base.join_point.set(ring.position.get());
            return true;
        }
        false
    }
    fn find_near_waypoint(&self) -> bool {
        let base = self.goto_guide_behavior_base();
        if base.waypoints.borrow().is_empty() {
            return false;
        }

        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(base.target.get(), &mut position, &mut orientation);

        let range_squared =
            GotoGuideBehaviorBase::WAYPOINT_RANGE * GotoGuideBehaviorBase::WAYPOINT_RANGE;
        let mut index = 0;
        while index < base.waypoints.borrow().len() {
            let waypoint = base.waypoints.borrow()[index].clone();
            if index != 0
                && (position - waypoint.start.get()).magnitude_squared() < range_squared
                && (self.required_owner().get_position() - position).magnitude_squared()
                    >= 4000000.0
            {
                base.join_point.set(waypoint.start.get());
                return true;
            }
            if (position - waypoint.end.get()).magnitude_squared() < range_squared
                && (self.required_owner().get_position() - position).magnitude_squared()
                    >= 4000000.0
            {
                base.join_point.set(waypoint.end.get());
                return true;
            }
            index += 1;
        }
        false
    }
}

fn message_as<T: 'static>(message: &Rc<dyn ControllerMessage>) -> Option<Rc<T>> {
    (message.clone() as Rc<dyn Any>).downcast::<T>().ok()
}

fn remove_attacker(attackers: &RefCell<Vec<ObjectId>>, attacker: ObjectId) {
    let mut attackers = attackers.borrow_mut();
    if let Some(index) = attackers.iter().position(|value| *value == attacker) {
        attackers.remove(index);
    }
}

pub fn goto_guide_behavior_directive_event<This: GotoGuideBehavior + ?Sized>(_this: &This) {}

pub fn goto_guide_behavior_destruct<This: GotoGuideBehavior + ?Sized>(this: &This) {
    ShipAi::lock_maneuvers(this.goto_guide_behavior_base().target.get(), false);
    ShipQueue::remove_guided_ship(this.meta_behavior_base().owner().as_ref());
    meta_behavior_destruct(this);
}

pub fn goto_guide_behavior_clone_behavior<This: GotoGuideBehavior + ?Sized>(
    this: &This,
) -> Option<Rc<dyn MetaBehavior>> {
    Some(GotoGuideBehavior::clone(this) as Rc<dyn MetaBehavior>)
}

pub fn goto_guide_behavior_set_owner<This: GotoGuideBehavior + ?Sized>(
    this: &This,
    owner: Option<Rc<NpcShip>>,
) {
    let base = this.goto_guide_behavior_base();
    let current = this.meta_behavior_base().owner();
    let first = current.is_none();
    if !first {
        ShipQueue::remove_guided_ship(current.as_ref());
    }

    *this.meta_behavior_base().owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
    if let Some(owner) = owner {
        if first {
            this.refresh();
        }

        if let Some(system) = owner.get_system() {
            GotoGuideBehaviorBase::plan_guide_waypoints_into(
                &system,
                owner.get_position(),
                base.destination.get(),
                &base.waypoints,
            );
        }
        ShipQueue::add_guided_ship(Some(&owner));
    }
}

pub fn goto_guide_behavior_efresh<This: GotoGuideBehavior + ?Sized>(this: &This) {
    this.refresh_own();
}

pub fn goto_guide_behavior_eset<This: GotoGuideBehavior + ?Sized>(this: &This) {
    let base = this.goto_guide_behavior_base();
    base.state.set(GuideState::Start);
    base.last_state.set(GuideState::None);
}

pub fn goto_guide_behavior_get_destination<This: GotoGuideBehavior + ?Sized>(
    this: &This,
    kind: &mut FleeDestinationType,
    position: &mut Vector,
    _object_id: &mut ObjectId,
    radius: &mut f32,
) -> bool {
    let base = this.goto_guide_behavior_base();
    let mut found = false;

    let first = base.waypoints.borrow().first().cloned();
    let Some(first) = first else {
        return false;
    };

    let waypoint = GuideWaypoint::duplicate(&first);
    while !found && !base.waypoints.borrow().is_empty() {
        match base.last_state.get() {
            GuideState::ToWaypoint => {
                if (this.required_owner().get_position() - waypoint.start.get()).magnitude()
                    < GotoGuideBehaviorBase::GUIDE_RANGE
                {
                    if base.state.get() == GuideState::ToFreeWaypointEnd {
                        return false;
                    }
                    this.set_state(GuideState::ToFreeWaypointEnd);
                } else {
                    *kind = FleeDestinationType::Position;
                    *position = waypoint.start.get();
                    *radius = GotoGuideBehaviorBase::GUIDE_RANGE;
                    found = true;
                }
            }
            GuideState::Waiting | GuideState::ToLaneEntry => {
                *kind = FleeDestinationType::Position;
                *position = waypoint.end.get();
                *radius = GotoGuideBehaviorBase::GUIDE_RANGE;
                found = true;
            }
            GuideState::ToFreeWaypointEnd => {
                if (this.required_owner().get_position() - waypoint.end.get()).magnitude()
                    < GotoGuideBehaviorBase::GUIDE_RANGE
                {
                    if base.state.get() == GuideState::AtWaypointEnd {
                        return false;
                    }
                    this.set_state(GuideState::AtWaypointEnd);
                } else {
                    *kind = FleeDestinationType::Position;
                    *position = waypoint.end.get();
                    *radius = GotoGuideBehaviorBase::GUIDE_RANGE;
                    found = true;
                }
            }
            GuideState::AtWaypointEnd => {
                base.waypoints.borrow_mut().remove(0);
                let empty = base.waypoints.borrow().is_empty();
                this.set_state(if empty {
                    GuideState::AtDestination
                } else {
                    GuideState::ToWaypoint
                });
            }
            _ => return false,
        }
    }

    found
}

pub fn goto_guide_behavior_handle_event<This: GotoGuideBehavior + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let base = this.goto_guide_behavior_base();
    let range = if GotoGuideBehaviorBase::GUIDE_RANGE < base.radius {
        base.radius
    } else {
        GotoGuideBehaviorBase::GUIDE_RANGE
    };

    let Some(owner) = this.meta_behavior_base().owner() else {
        return;
    };

    if base.waypoints.borrow().is_empty() {
        this.set_state(GuideState::AtDestination);
    }
    let waypoint = this.current_waypoint();
    let kind = waypoint.kind.get();
    let target = base.target.get();
    let state = base.state.get();

    if let Some(request) = message_as::<LaneRequestMessage>(message) {
        if state >= GuideState::ToWaypoint
            && state <= GuideState::ToLaneEntry
            && request.ship.get() == target
            && this.check_target(BehaviorType::Dock, request.target.get())
        {
            this.set_state(GuideState::ThroughLane);
        }
    } else if let Some(lane) = message_as::<TradelaneEnterMessage>(message) {
        if lane.base.ship.get() == target
            && this.check_target(BehaviorType::Dock, lane.base.first_ring.get())
        {
            ShipAi::lock_maneuvers(target, true);
        }
    } else if let Some(request) = message_as::<FormationRequestMessage>(message) {
        if state == GuideState::Waiting
            && target == request.base.ship.get()
            && owner.get_id() == request.base.target.get()
        {
            this.set_state(GuideState::ThroughLane);
        }
    } else if let Some(destroyed) = message_as::<ObjectDestroyedMessage>(message) {
        if state == GuideState::UnderAttack {
            remove_attacker(&base.attackers, destroyed.object.get());
            if base.attackers.borrow().is_empty() {
                owner.set_quiet(false);
                this.set_state(base.last_state.get());
            }
        }
    } else if let Some(heartbeat) = message_as::<HeartbeatMessage>(message) {
        let range_squared = range * range;
        match state {
            GuideState::Start => this.set_state(GuideState::ToWaypoint),
            GuideState::ToWaypoint => {
                if (owner.get_position() - waypoint.start.get()).magnitude_squared() < range_squared
                {
                    if kind == GuideWaypointKind::TradeLane {
                        if let Some(player) = ContentPlayer::find_by_ship(target) {
                            if this
                                .check_target(player.maneuver.get(), player.maneuver_target.get())
                            {
                                this.set_state(GuideState::ThroughLane);
                            } else {
                                GotoGuideBehaviorBase::say_guide_line(
                                    &owner,
                                    target,
                                    "mb_gg_cmd_enter_tl",
                                );
                                this.set_state(GuideState::Waiting);
                            }
                        }
                    } else if kind == GuideWaypointKind::StraightFlight {
                        this.set_state(GuideState::ToFreeWaypointEnd);
                    }
                } else if this.find_near_waypoint() {
                    this.set_state(GuideState::ToJoinPoint);
                }
            }
            GuideState::Waiting => {
                if (this.find_lane_entry() || this.target_in_group())
                    && !owner.is_class_member(ShipClasses::large_ships())
                {
                    base.time_since_get_going_call.set(0.0);
                    base.get_going_call_count.set(0);
                    this.set_state(GuideState::ToLaneEntry);
                } else if this.find_near_waypoint() {
                    base.time_since_get_going_call.set(0.0);
                    base.get_going_call_count.set(0);
                    this.set_state(GuideState::ToJoinPoint);
                } else if base.time_since_get_going_call.get()
                    >= GotoGuideBehaviorBase::COMMAND_INTERVAL
                {
                    if base.get_going_call_count.get() >= 5 {
                        if kind == GuideWaypointKind::TradeLane {
                            this.set_state(GuideState::ThroughLane);
                        } else if kind == GuideWaypointKind::StraightFlight {
                            this.set_state(GuideState::ToFreeWaypointEnd);
                        }
                    } else {
                        GotoGuideBehaviorBase::say_guide_line(
                            &owner,
                            target,
                            "mb_gg_cmd_get_going",
                        );
                        base.get_going_call_count
                            .set(base.get_going_call_count.get().wrapping_add(1));
                    }
                    base.time_since_get_going_call.set(0.0);
                }
                base.time_since_get_going_call
                    .set(base.time_since_get_going_call.get() + heartbeat.seconds);
            }
            GuideState::ToLaneEntry => {
                let player = ContentPlayer::find_by_ship(target);
                if this.find_lane_entry() || this.target_in_group() {
                    if player.as_ref().is_some_and(|player| {
                        this.check_target(player.maneuver.get(), player.maneuver_target.get())
                    }) {
                        this.set_state(GuideState::ThroughLane);
                    } else if (owner.get_position() - waypoint.end.get()).magnitude_squared()
                        < range_squared
                    {
                        this.set_state(GuideState::AtWaypointEnd);
                    }
                } else {
                    this.set_state(GuideState::Waiting);
                }
            }
            GuideState::ToFreeWaypointEnd | GuideState::ThroughLane => {
                if (owner.get_position() - waypoint.end.get()).magnitude_squared() < range_squared {
                    this.set_state(GuideState::AtWaypointEnd);
                }
            }
            GuideState::ToJoinPoint => {
                if (owner.get_position() - base.join_point.get()).magnitude_squared()
                    < range_squared
                {
                    if let Some(system) = owner.get_system() {
                        GotoGuideBehaviorBase::plan_guide_waypoints_into(
                            &system,
                            owner.get_position(),
                            base.destination.get(),
                            &base.waypoints,
                        );
                    }
                    this.set_state(GuideState::ToWaypoint);
                }
            }
            GuideState::AtWaypointEnd => {
                let mut ship = None;
                if let Some(system) = owner.get_system() {
                    ship = system.find_ship(target);
                }

                if this.find_near_waypoint() {
                    base.node_end_called.set(false);
                    this.set_state(GuideState::ToJoinPoint);
                } else if ship.is_some_and(|ship| {
                    (ship.get_position() - owner.get_position()).magnitude_squared() < 4000000.0
                }) {
                    base.node_end_called.set(false);
                    base.waypoints.borrow_mut().remove(0);
                    let empty = base.waypoints.borrow().is_empty();
                    this.set_state(if empty {
                        GuideState::AtDestination
                    } else {
                        GuideState::ToWaypoint
                    });
                } else if !base.node_end_called.get() {
                    base.node_end_called.set(true);
                    GotoGuideBehaviorBase::say_guide_line(&owner, target, "mb_gg_cmd_at_node_end");
                }
            }
            GuideState::AtDestination => this.meta_behavior_base().done.set(true),
            _ => {}
        }
    } else if let Some(lane) = message_as::<TradelaneLeaveMessage>(message) {
        if lane.base.ship.get() == target {
            ShipAi::lock_maneuvers(target, false);
        }
        if lane.base.ship.get() == owner.get_id()
            && base.state.get() == GuideState::ThroughLane
            && (owner.get_position() - waypoint.end.get()).magnitude_squared() > range * range
        {
            this.set_state(GuideState::Waiting);
        }
    } else if let Some(combat) = message_as::<CombatStateMessage>(message) {
        let r#type = combat.r#type.get();
        let attacker = combat.sender.get();
        let involved = attacker == target
            || attacker == owner.get_id()
            || combat.receiver.get() == target
            || combat.receiver.get() == owner.get_id();

        match state {
            GuideState::UnderAttack => {
                if r#type == CombatState::NoTarget {
                    remove_attacker(&base.attackers, attacker);
                    if base.attackers.borrow().is_empty() {
                        owner.set_quiet(false);
                        this.set_state(base.last_state.get());
                    }
                } else if r#type == CombatState::Attacking
                    && involved
                    && !base.attackers.borrow().contains(&attacker)
                {
                    base.attackers.borrow_mut().push(attacker);
                }
            }
            GuideState::ToWaypoint
            | GuideState::Waiting
            | GuideState::ToLaneEntry
            | GuideState::ThroughLane
                if r#type == CombatState::Attacking && involved =>
            {
                if !base.attackers.borrow().contains(&attacker) {
                    base.attackers.borrow_mut().push(attacker);
                }
                if base.state.get() == GuideState::ThroughLane {
                    base.state.set(GuideState::Waiting);
                }
                owner.set_quiet(true);
                this.set_state(GuideState::UnderAttack);
            }
            _ => {}
        }
    }

    if base.state_changed.get() {
        this.apply();
    }
}

pub fn goto_guide_behavior_apply<This: GotoGuideBehavior + ?Sized>(this: &This) {
    let base = this.goto_guide_behavior_base();
    let waypoint = this.current_waypoint();

    if !base.state_changed.get() || this.required_owner().in_trade_lane() {
        return;
    }

    base.state_changed.set(false);
    let directives = DirectiveList::new();
    let target = base.target.get();

    let set_directive = |directive: Rc<dyn NpcDirective>| {
        *base.directive.borrow_mut() = Some(directive.clone());
        directives.base.borrow_mut().push(directive);
    };

    match base.state.get() {
        GuideState::ToWaypoint => {
            let guide_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_guide_directive_directive_priority(NpcDirectiveType::Guide, base.priority);
            guide_directive.setup(
                target,
                base.offset,
                waypoint.start.get(),
                500.0,
                base.lead,
                false,
            );
            set_directive(guide_directive);
        }
        GuideState::Waiting => {
            this.required_owner().cancel_directives();
        }
        GuideState::ToLaneEntry => {
            let guide_directive = (NpcDirectiveBase::require(NpcDirectiveType::Guide)
                as Rc<dyn Any>)
                .downcast::<NpcGuideDirective>()
                .expect("Specified cast is not valid.");
            guide_directive.setup(
                target,
                base.offset,
                base.join_point.get(),
                500.0,
                base.lead,
                false,
            );
            set_directive(guide_directive);
        }
        GuideState::ToFreeWaypointEnd => {
            let guide_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_guide_directive_directive_priority(NpcDirectiveType::Guide, base.priority);
            guide_directive.setup(
                target,
                base.offset,
                waypoint.end.get(),
                500.0,
                base.lead,
                true,
            );
            set_directive(guide_directive);
        }
        GuideState::ThroughLane => {
            if let Some(system) = this.required_owner().get_system() {
                let mut rings = Vec::new();
                system.get_trade_lane(waypoint.end_ring.get(), &mut rings);
                let ring = LaneRingFinder::find_nearest_ring(
                    this.required_owner().get_position(),
                    &rings,
                    None,
                );

                let dock = (NpcDirectiveBase::require(NpcDirectiveType::Dock) as Rc<dyn Any>)
                    .downcast::<NpcDockDirective>()
                    .expect("Specified cast is not valid.");
                dock.set_target(ring.ring.get(), waypoint.end_ring.get());
                set_directive(dock);
            }
        }
        GuideState::ToJoinPoint => {
            if let Some(system) = this.required_owner().get_system() {
                RoutePlanning::plan_route(
                    &system,
                    this.required_owner().get_position(),
                    base.join_point.get(),
                    &directives,
                    base.radius,
                );
            }
        }
        GuideState::AtDestination => {
            let guide_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_guide_directive_directive_priority(NpcDirectiveType::Guide, base.priority);
            guide_directive.setup(
                target,
                base.offset,
                base.destination.get(),
                base.radius,
                base.lead,
                false,
            );
            set_directive(guide_directive);
        }
        _ => {}
    }

    this.required_owner()
        .set_directives(&directives, ShipAiDirectivePriority::HoldFire);
}

impl MetaBehavior for GotoGuideBehaviorBase {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        goto_guide_behavior_clone_behavior(self)
    }
    fn apply(&self) {
        goto_guide_behavior_apply(self)
    }
    fn reset(&self) {
        goto_guide_behavior_eset(self)
    }
    fn directive_event(&self) {
        goto_guide_behavior_directive_event(self)
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        goto_guide_behavior_handle_event(self, message)
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        goto_guide_behavior_set_owner(self, owner)
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        goto_guide_behavior_get_destination(self, kind, position, object_id, radius)
    }
    fn destruct(&self) {
        goto_guide_behavior_destruct(self)
    }
}

impl GuideBehavior for GotoGuideBehaviorBase {
    fn guide_behavior_base(&self) -> &GuideBehaviorBase {
        &self.base
    }
    fn guide_behavior_rc(&self) -> Rc<dyn GuideBehavior> {
        self.rc()
    }
}

impl GotoGuideBehavior for GotoGuideBehaviorBase {
    fn goto_guide_behavior_base(&self) -> &GotoGuideBehaviorBase {
        self
    }
    fn goto_guide_behavior_rc(&self) -> Rc<dyn GotoGuideBehavior> {
        self.rc()
    }
}

impl IReferenceCounted for GotoGuideBehaviorBase {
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
