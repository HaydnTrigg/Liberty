use crate::common::BehaviorEvent;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::ReadOnlySpaceObject;
use crate::common::Reputation;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseFollowerBehavior;
use crate::common::ai::BaseFollowerBehaviorBase;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::base_follower_behavior_activate;
use crate::common::ai::base_follower_behavior_deactivate;
use crate::server::ShipAiOperation;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FormationBehavior {
    pub this: Weak<Self>,
    pub base: BaseFollowerBehaviorBase,
    pub look_ahead_distance: f32,
    pub cruise_look_ahead_distance: f32,
    pub turning: Cell<bool>,
    pub turn_input: Cell<Vector>,
}

impl FormationBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let base = BaseFollowerBehaviorBase::new(owner, manager, pilot);
        base.left_lane.set(false);
        base.in_lane.set(false);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            look_ahead_distance: 200.0,
            cruise_look_ahead_distance: 500.0,
            turning: Cell::new(false),
            turn_input: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for FormationBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let follower = &self.base;
        let pilot = &follower.base.pilot;
        let mut status = EvaluateResult::Refused;
        if follower.leader_left_system.get() {
            status = EvaluateResult::Allowed;
        }
        if pilot.formation.get_follow_leader().is_none() {
            follower.leader.set_t(pilot.formation.get_leader().as_ref());
        } else {
            follower.leader.set_t(None);
        }
        if follower.leader.get().is_some() {
            status = EvaluateResult::Allowed;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        crate::common::ai::base_follower_behavior_update(self)
    }
    fn frame_update(&self) {
        crate::common::ai::base_follower_behavior_frame_update(self)
    }
    fn set_directive(&self, _directive: &Rc<dyn ShipAiOperation>) -> bool {
        self.set_directed(true);
        true
    }
    fn update_direction(&self, direction: Vector) {
        if direction.magnitude_squared() > 0.0 {
            self.turning.set(true);
            let mut turn_input = self.turn_input.get();
            TurnHelper::get_input_turn_throttle(
                &self.base.base.manager(),
                direction,
                &mut turn_input,
            );
            turn_input.z = -direction.z;
            self.turn_input.set(turn_input);
        } else {
            self.turning.set(false);
        }
    }
    fn object_destroyed(&self, id: ObjectId) {
        crate::common::ai::base_follower_behavior_object_destroyed(self, id)
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        crate::common::ai::base_follower_behavior_notify(self, event)
    }
    fn destruct(&self) {
        crate::common::ai::base_follower_behavior_destruct(self)
    }
    fn activate(&self) {
        base_follower_behavior_activate(self);
        let follower = &self.base;
        let mut offset = follower.offset.get();
        follower.base.owner().get_formation_offset(&mut offset);
        follower.offset.set(offset);
        if follower.base.pilot.own_ship.is_player() {
            follower.keep_throttle.set(true);
            follower.r#match.keep_throttle.set(true);
            follower.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
        }
        self.turning.set(false);
    }
    fn deactivate(&self) {
        base_follower_behavior_deactivate(self);
        let pilot = &self.base.base.pilot;
        if pilot.own_ship.is_player() {
            pilot.formation.leave();
            let owner = self.base.base.owner();
            let id = owner.get_id();
            owner.request_cancel(ShipRequest::Formation, id);
        }
    }
    fn update_afterburner(&self, engaged: bool) {
        crate::common::ai::base_follower_behavior_update_afterburner(self, engaged)
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        let owner = self.base.base.owner();
        let mut target: Option<Rc<dyn SpaceObject>> = None;
        owner.get_target(&mut target);
        let ship = Ship::cast_game_object_2(owner.get_common_object().as_ref());
        let group_id = if let Some(ship) = &ship {
            ship.player_group_id.get()
        } else {
            0
        };
        if let Some(target) = &target {
            let mut using_lane = false;
            owner.is_using_tradelane(&mut using_lane);
            if !using_lane
                && BaseFollowerBehaviorBase::can_follow(&owner, Some(target))
                && TurnHelper::get_object_type(Some(target)).is_ship()
            {
                let target_ship = Ship::cast_game_object_2(target.get_common_object().as_ref());
                let allowed = match (&ship, &target_ship) {
                    (Some(_), Some(target_ship)) => {
                        !target_ship.player.get()
                            || (group_id != 0 && target_ship.player_group_id.get() == group_id)
                    }
                    _ => true,
                };
                if allowed {
                    let to_target =
                        target.get_position() - self.base.base.pilot.own_ship.get_center();
                    if to_target.magnitude_squared() <= 25000000.0 {
                        let mut attitude = 0.0f32;
                        let observer: Rc<dyn ReadOnlySpaceObject> = owner.clone();
                        target.get_attitude_towards(&mut attitude, Some(&observer));
                        if attitude > Reputation::HOSTILE_REPUTATION {
                            return EvaluateResult::Allowed;
                        }
                    }
                }
            }
        }
        EvaluateResult::Refused
    }
    fn update_slide_strafe_burst(&self, direction: StrafeDirection) {
        crate::common::ai::base_follower_behavior_update_slide_strafe_burst(self, direction)
    }
}

impl BaseFollowerBehavior for FormationBehavior {
    fn base_follower_behavior_base(&self) -> &BaseFollowerBehaviorBase {
        &self.base
    }
    fn base_follower_behavior_rc(&self) -> Rc<dyn BaseFollowerBehavior> {
        self.rc()
    }
    fn fly_to_leader(&self) {
        let follower = &self.base;
        let pilot = &follower.base.pilot;
        let owner = follower.base.owner();
        let delta_time = follower.base.delta_time.get();
        follower.leader.set_t(pilot.formation.get_leader().as_ref());
        let Some(leader) = follower.leader.get() else {
            return;
        };
        let leader_orientation = TurnHelper::get_orientation(&leader);
        let center = TurnHelper::get_center(Some(&leader));
        let mut offset = follower.offset.get();
        owner.get_formation_offset(&mut offset);
        follower.offset.set(offset);
        let mut leader_offset = Vector::new(0.0, 0.0, 0.0);
        leader.get_formation_offset(&mut leader_offset);
        let origin = center - leader_orientation * leader_offset;
        let formation_point = leader_orientation * offset + origin;
        let leader_heading = TurnHelper::get_heading(Some(&leader));
        let mut cruise = false;
        let mut charging = false;
        owner.is_cruise_active_charging(&mut cruise, &mut charging);
        let ahead = if cruise && !charging {
            self.cruise_look_ahead_distance
        } else {
            self.look_ahead_distance
        };
        let mut look_ahead = 0.0f32;
        if Vector::dot(leader_heading, pilot.own_ship.get_heading()) > 0.0 {
            look_ahead = pilot.own_ship.get_radius() + ahead;
            if look_ahead < 0.0 {
                look_ahead = 0.0;
            }
        }
        let mut look_offset = offset;
        look_offset.z -= look_ahead;
        follower
            .face
            .face_position(leader_orientation * look_offset + origin);
        if pilot.surroundings.roll_active() {
            follower.face.set_up_direction(Vector::new(0.0, 0.0, 1.0));
        }
        if self.turning.get() {
            follower.face.turn(self.turn_input.get());
            follower
                .r#move
                .set_direction(-pilot.own_ship.get_orientation().get_k());
        }
        follower.face.update(delta_time);
        follower.r#match.set_target(&leader, formation_point);
        follower.r#match.update(delta_time);
    }
    fn get_leader_offset(&self, leader: &Rc<dyn SpaceObject>) -> Vector {
        let mut offset = Vector::new(0.0, 0.0, 0.0);
        self.base.base.owner().get_formation_offset(&mut offset);
        TurnHelper::get_orientation(leader) * offset
    }
}
