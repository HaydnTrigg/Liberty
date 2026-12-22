use crate::common::BaseWatcher;
use crate::common::BehaviorEvent;
use crate::common::GameMode;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::BreakAwayIdea;
use crate::common::ai::BreakAwayStyle;
use crate::common::ai::FaceIdea;
use crate::common::ai::FormationInfo;
use crate::common::ai::MatchThrottleIdea;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::TradelaneEvent;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::FormationExitMode;
use crate::server::GotoType;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiOperation;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

pub struct BaseFollowerBehaviorBase {
    pub base: BehaviorBase,
    pub leader: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub r#match: Rc<MatchThrottleIdea>,
    pub face: Rc<FaceIdea>,
    pub r#move: Rc<MoveIdea>,
    pub break_away: Rc<BreakAwayIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub left_lane: Cell<bool>,
    pub in_lane: Cell<bool>,
    pub docking: Cell<bool>,
    pub catch_up: Cell<bool>,
    pub goto_active: Cell<bool>,
    pub leader_left_system: Cell<bool>,
    pub keep_throttle: Cell<bool>,
    pub offset: Cell<Vector>,
}

impl BaseFollowerBehaviorBase {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Self {
        let leader = Watcher::new(None);
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        leader.set_t(None);
        let face = FaceIdea::new(owner, pilot, manager);
        let r#match = MatchThrottleIdea::new(owner, pilot, manager);
        r#match.match_nudge.set(true);
        r#match.use_afterburner.set(true);
        let r#move = MoveIdea::new(owner, pilot, manager);
        let break_away = BreakAwayIdea::new(owner, pilot, manager);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        Self {
            base,
            leader,
            r#match,
            face,
            r#move,
            break_away,
            afterburner,
            left_lane: Cell::new(false),
            in_lane: Cell::new(false),
            docking: Cell::new(false),
            catch_up: Cell::new(false),
            goto_active: Cell::new(false),
            leader_left_system: Cell::new(false),
            keep_throttle: Cell::new(false),
            offset: Cell::new(Vector::default()),
        }
    }
    pub fn can_follow(
        follower: &Rc<dyn SpaceObject>,
        leader: Option<&Rc<dyn SpaceObject>>,
    ) -> bool {
        let Some(leader) = leader else {
            return false;
        };
        if !GameMode::is_single_player() {
            let ship = Ship::cast_game_object_2(follower.get_common_object().as_ref());
            let leader_ship = Ship::cast_game_object_2(leader.get_common_object().as_ref());
            if let (Some(ship), Some(leader_ship)) = (ship, leader_ship)
                && ship.player.get()
                && leader_ship.player.get()
                && (ship.player_group_id.get() == 0
                    || leader_ship.player_group_id.get() == 0
                    || ship.player_group_id.get() != leader_ship.player_group_id.get())
            {
                return false;
            }
        }
        let mut r#type = ObjectType::None;
        if leader.query_object_type(&mut r#type) != ObjectResult::Ok
            || !r#type.is_ship()
            || r#type == ObjectType::Capital
        {
            return false;
        }
        let behavior = leader.get_behavior_id();
        if behavior == BehaviorType::Follow || behavior == BehaviorType::Launch {
            return false;
        }
        let mut next: Option<Rc<dyn SpaceObject>> = None;
        let mut current = Some(leader.clone());
        while let Some(current_object) = current {
            current_object.get_follow_leader(&mut next);
            if next.is_none() {
                current_object.get_formation_leader(&mut next);
            }
            if next.as_ref().is_some_and(|next_object| {
                std::ptr::addr_eq(Rc::as_ptr(next_object), Rc::as_ptr(&current_object))
            }) {
                break;
            }
            if let Some(next_object) = &next
                && next_object.get_id() == follower.get_id()
            {
                return false;
            }
            current = next.clone();
        }
        true
    }
}

pub trait BaseFollowerBehavior: Behavior {
    fn base_follower_behavior_base(&self) -> &BaseFollowerBehaviorBase;
    fn base_follower_behavior_rc(&self) -> Rc<dyn BaseFollowerBehavior>;
    fn fly_to_leader(&self);
    fn get_leader_offset(&self, leader: &Rc<dyn SpaceObject>) -> Vector;
    fn exit_formation(&self, delta_time: f32) {
        let follower = self.base_follower_behavior_base();
        let pilot = &follower.base.pilot;
        let formation = pilot.personality.formation.clone();
        match formation.formation_exit_mode.get() {
            FormationExitMode::BreakAwayFromCenter
            | FormationExitMode::BreakAwayFromCenterAfterburner => {
                if formation.formation_exit_mode.get()
                    == FormationExitMode::BreakAwayFromCenterAfterburner
                {
                    follower.afterburner.update(delta_time);
                }
                follower.face.face_direction(
                    pilot.own_ship.get_center()
                        - TurnHelper::get_center(follower.leader.get().as_ref()),
                );
                follower
                    .face
                    .set_throttle(formation.formation_exit_top_turn_break_away_throttle.get());
                follower.face.update(delta_time);
                follower
                    .r#move
                    .set_direction(-pilot.own_ship.get_orientation().get_k());
                follower.r#move.update(delta_time);
            }
            FormationExitMode::BrakeReverse => {
                pilot.thrust().set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
                pilot.thrust().set_throttle(-1.0, ThrottleType::Engine);
            }
            FormationExitMode::Outrun => {
                follower
                    .break_away
                    .set_roll_throttle(formation.formation_exit_roll_outrun_throttle.get());
                follower.break_away.set_style(BreakAwayStyle::Sideways);
                follower.break_away.update(delta_time);
            }
            FormationExitMode::Nothing => {}
        }
    }
}

pub fn base_follower_behavior_destruct<This: BaseFollowerBehavior + ?Sized>(this: &This) {
    let follower = this.base_follower_behavior_base();
    follower.break_away.delete();
    follower.r#move.delete();
    follower.face.delete();
    follower.r#match.delete();
    follower.leader.delete();
    behavior_destruct(this);
}

pub fn base_follower_behavior_activate<This: BaseFollowerBehavior + ?Sized>(this: &This) {
    behavior_activate(this);
    let follower = this.base_follower_behavior_base();
    let pilot = &follower.base.pilot;
    follower.leader_left_system.set(false);
    follower.in_lane.set(false);
    follower.left_lane.set(false);
    pilot.thrust().set_strafe_direction(StrafeDirection::None);
    pilot.thrust().engage_afterburner(false);
    this.set_avoidance(true);
    follower.docking.set(false);
    follower.goto_active.set(false);
    if pilot.own_ship.is_player() {
        follower.catch_up.set(true);
    }
}

pub fn base_follower_behavior_deactivate<This: BaseFollowerBehavior + ?Sized>(this: &This) {
    let follower = this.base_follower_behavior_base();
    let owner = follower.base.owner();
    if follower.in_lane.get()
        && owner.is_player()
        && let Some(ship) = Ship::cast_game_object_2(owner.get_common_object().as_ref())
    {
        ship.request_exit_tradelane();
    }
    follower.in_lane.set(false);
    follower.face.stop();
    follower.r#match.stop();
    follower.r#move.stop();
    follower.break_away.stop();
    follower.afterburner.stop();
    if follower.docking.get() {
        follower.base.manager().dock().deactivate();
    }
    if follower.goto_active.get() {
        follower.base.manager().goto().deactivate();
    }
    follower.docking.set(false);
    follower.goto_active.set(false);
    behavior_deactivate(this);
}

pub fn base_follower_behavior_frame_update<This: BaseFollowerBehavior + ?Sized>(this: &This) {
    let follower = this.base_follower_behavior_base();
    if !follower.docking.get() && !follower.in_lane.get() {
        follower.r#match.update_cruise();
    }
}

pub fn base_follower_behavior_update<This: BaseFollowerBehavior + ?Sized>(
    this: &This,
) -> BehaviorStatus {
    let follower = this.base_follower_behavior_base();
    let base = &follower.base;
    let set_result = |status: BehaviorStatus| {
        base.result.set(status);
        status
    };
    if follower.leader_left_system.get() {
        return set_result(BehaviorStatus::Committed);
    }
    let pilot = &base.pilot;
    let owner = base.owner();
    let manager = base.manager();
    follower
        .leader
        .set_t(pilot.formation.get_formation_leader().as_ref());
    if pilot.own_ship.is_player()
        && !BaseFollowerBehaviorBase::can_follow(&owner, follower.leader.get().as_ref())
    {
        return set_result(BehaviorStatus::Failed);
    }

    if pilot.formation.leader_docking.get() {
        follower.r#match.stop();
        follower.face.stop();
        return set_result(BehaviorStatus::Running);
    }
    let Some(leader) = follower.leader.get() else {
        return set_result(BehaviorStatus::Finished);
    };

    if follower.catch_up.get() {
        if !TurnHelper::is_reachable(&pilot.own_ship, &leader, 200.0)
            && leader.get_velocity().magnitude_squared() < 100.0
        {
            let goto = manager.goto();
            if !follower.goto_active.get() {
                let directive = ShipAiGotoDirective::new();
                directive.goto_type.set(GotoType::Object);
                directive.target.set(leader.get_id());
                directive.range.set(100.0);
                let operation: Rc<dyn ShipAiOperation> = directive;
                goto.set_directive(&operation);
                goto.activate();
                follower.goto_active.set(true);
            }
            goto.behavior_base().delta_time.set(base.delta_time.get());
            let result = goto.update();
            if result == BehaviorStatus::Running || result == BehaviorStatus::Committed {
                return set_result(result);
            }
            follower.catch_up.set(false);
        } else {
            follower.catch_up.set(false);
        }
    } else if follower.goto_active.get() {
        follower.goto_active.set(false);
        manager.goto().deactivate();
    }

    if follower.docking.get() {
        let dock = manager.dock();
        dock.behavior_base().delta_time.set(base.delta_time.get());
        let result = dock.update();
        if result == BehaviorStatus::Running || result == BehaviorStatus::Committed {
            return set_result(result);
        }
        follower.docking.set(false);
        dock.deactivate();
    }

    let formation_info = FormationInfo::new();
    pilot.formation.get_formation_info(&formation_info);
    if follower.in_lane.get() {
        if formation_info.in_lane.get() || !follower.left_lane.get() {
            return set_result(BehaviorStatus::Committed);
        }
        follower.left_lane.set(false);
        follower.in_lane.set(false);
    } else if let Some(ring) = if formation_info.in_lane.get() {
        pilot.surroundings.find(formation_info.ring.get())
    } else {
        None
    } {
        let mut radius = 0.0f32;
        let mut ring_center = Vector::default();
        ring.get_physical_radius(&mut radius, &mut ring_center);
        if formation_info.instant.get()
            || (pilot.own_ship.get_center() - ring_center).magnitude() < radius
        {
            let next_ring = pilot.surroundings.find(formation_info.next_ring.get());
            let entrance: Rc<dyn ReadOnlySpaceObject> = ring.clone();
            let exit = next_ring.map(|next_ring| next_ring as Rc<dyn ReadOnlySpaceObject>);
            if owner.go_tradelane(Some(&entrance), exit.as_ref(), formation_info.instant.get())
                == ObjectResult::Ok
            {
                follower.in_lane.set(true);
                return set_result(BehaviorStatus::Committed);
            }
        } else {
            let directive = ShipAiDockDirective::new();
            directive.target.set(formation_info.ring.get());
            directive.direction_ring.set(formation_info.next_ring.get());
            let dock = manager.dock();
            let operation: Rc<dyn ShipAiOperation> = directive;
            dock.set_directive(&operation);
            dock.set_formation_offset(this.get_leader_offset(&leader));
            dock.activate();
            follower.docking.set(true);
        }
        return set_result(BehaviorStatus::Running);
    }

    if pilot.formation.leader_gone.get() {
        pilot.formation.leader_gone.set(false);
        follower.leader_left_system.set(true);
        return set_result(BehaviorStatus::Committed);
    }
    if pilot.formation.is_exiting() && pilot.personality.job.force_attack_formation.get() {
        this.exit_formation(base.delta_time.get());
        return set_result(BehaviorStatus::Running);
    }
    this.fly_to_leader();
    set_result(BehaviorStatus::Running)
}

pub fn base_follower_behavior_notify<This: BaseFollowerBehavior + ?Sized>(
    this: &This,
    event: &Rc<dyn BehaviorEvent>,
) {
    let follower = this.base_follower_behavior_base();
    let manager = follower.base.manager();
    if follower.docking.get() {
        manager.dock().notify(event);
    }
    if let Ok(lane_event) = (event.clone() as Rc<dyn Any>).downcast::<TradelaneEvent>() {
        let pilot = &follower.base.pilot;
        let owner = follower.base.owner();
        let leader = pilot.formation.get_formation_leader();
        let leader_id = if let Some(leader) = &leader {
            leader.get_id()
        } else {
            ObjectId::none()
        };
        if !lane_event.enter.get()
            && leader_id == lane_event.ship.get()
            && lane_event.exit_lane.get()
        {
            let mut using_lane = false;
            owner.is_using_tradelane(&mut using_lane);
            if using_lane {
                let owner_object: &dyn ReadOnlySpaceObject = &*owner;
                owner_object
                    .require_common_object::<Ship>()
                    .request_exit_tradelane();
            } else if follower.docking.get() {
                follower.docking.set(false);
                manager.dock().deactivate();
            }
        }
        if pilot.own_ship.get_id() == lane_event.ship.get() && !lane_event.enter.get() {
            follower.left_lane.set(true);
            if !follower.docking.get() {
                owner.request_cancel(ShipRequest::Lane, ObjectId::none());
            }
        }
    }
}

pub fn base_follower_behavior_update_afterburner<This: BaseFollowerBehavior + ?Sized>(
    _this: &This,
    _engaged: bool,
) {
}

pub fn base_follower_behavior_update_slide_strafe_burst<This: BaseFollowerBehavior + ?Sized>(
    this: &This,
    _direction: StrafeDirection,
) {
    this.base_follower_behavior_base()
        .base
        .pilot
        .thrust()
        .set_strafe_direction(StrafeDirection::None);
}

pub fn base_follower_behavior_object_destroyed<This: BaseFollowerBehavior + ?Sized>(
    this: &This,
    id: ObjectId,
) {
    let follower = this.base_follower_behavior_base();
    if let Some(leader) = follower.leader.get()
        && leader.get_id() == id
    {
        follower.leader.set_t(None);
    }
}
